using Kopilka.Core.Data;
using Kopilka.Core.Domain;
using Kopilka.Core.Storage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kopilka.Core.Tests;

/// <summary>
/// Полное удаление данных на собственной временной базе (фикстуру
/// не трогаем — тест стирает файл): файл уничтожен, база пересоздана
/// с чистым сидом и рабочей схемой. WAL-спутники после очистки —
/// принадлежность новой базы, а не остатки старой: база снова пишет
/// и читает (проверено тестом WAL).
/// </summary>
public class SqliteDataEraserTests : IDisposable
{
    private readonly string _directory;
    private readonly string _databasePath;
    private readonly IDbContextFactory<KopilkaDbContext> _factory;

    public SqliteDataEraserTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "kopilka-erase-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _databasePath = Path.Combine(_directory, "test.db");
        DbContextOptions<KopilkaDbContext> options = new DbContextOptionsBuilder<KopilkaDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .Options;
        _factory = new SimpleFactory(options);
        using KopilkaDbContext context = _factory.CreateDbContext();
        context.Database.Migrate();
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Временная папка системе не мешает.
        }
    }

    private IDataEraser Eraser => new SqliteDataEraser(
        _factory, new AppPaths(_directory, "test.db", isDemo: false));

    [Fact]
    public void EraseAll_RemovesUserRows_AndRecreatesCleanDatabase()
    {
        var transactions = new EfTransactionRepository(_factory);
        var settings = new EfSettingsRepository(_factory);
        transactions.Add(1, 3, 1_000_00, new DateOnly(2026, 11, 5), "до очистки");
        settings.Set(SettingsKeys.DefaultAccountId, "2");

        Eraser.EraseAll();

        using KopilkaDbContext context = _factory.CreateDbContext();
        Assert.Empty(context.Transactions.ToList());
        Assert.Empty(context.Budgets.ToList());
        Assert.Empty(context.RecurringPayments.ToList());
        Assert.Empty(context.Settings.ToList());
        // Сид вернулся: два счёта и шесть категорий.
        Assert.Equal(2, context.Accounts.Count());
        Assert.Equal(6, context.Categories.Count());
        // Схема создана миграцией заново, журнал миграций на месте.
        Assert.Contains(
            context.Database.GetAppliedMigrations(),
            name => name.EndsWith("InitialCreate"));
    }

    [Fact]
    public void EraseAll_ThenRepositoryWorks_NewRowsAreStored()
    {
        Eraser.EraseAll();

        var transactions = new EfTransactionRepository(_factory);
        long id = transactions.Add(2, 4, 500_00, new DateOnly(2026, 11, 6), "после очистки");

        Assert.Equal(500_00, transactions.GetById(id)!.AmountKopecks);
    }

    [Fact]
    public void EraseAll_AfterWalMode_NewDatabaseWorksFine()
    {
        // WAL-режим хранится в файле базы; после стёрки файлов
        // спутники создаются заново провайдером — старая жизнь
        // в них не читается, новая база пишет и читает штатно.
        using (KopilkaDbContext context = _factory.CreateDbContext())
        {
            context.Database.ExecuteSqlRaw("PRAGMA journal_mode = WAL;");
        }

        Eraser.EraseAll();

        var transactions = new EfTransactionRepository(_factory);
        long id = transactions.Add(1, 5, 750_00, new DateOnly(2026, 11, 7), "новая жизнь");
        Assert.Equal(750_00, transactions.GetById(id)!.AmountKopecks);
        using KopilkaDbContext check = _factory.CreateDbContext();
        Assert.Single(check.Transactions.ToList());
        Assert.Equal(2, check.Accounts.Count());
    }

    /// <summary>Фабрика контекста с фиксированными опциями пути.</summary>
    private sealed class SimpleFactory(DbContextOptions<KopilkaDbContext> options) : IDbContextFactory<KopilkaDbContext>
    {
        public KopilkaDbContext CreateDbContext() => new(options);
    }
}
