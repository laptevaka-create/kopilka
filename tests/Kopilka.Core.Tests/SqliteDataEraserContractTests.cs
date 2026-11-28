using Kopilka.Core.Data;
using Kopilka.Core.Domain;
using Kopilka.Core.Storage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kopilka.Core.Tests;

/// <summary>
/// Контракт полного удаления на собственной временной базе: файл
/// пересоздаётся миграцией, sqlite_sequence начинается заново, повторная
/// очистка безопасна, демо-файл не трогает соседнюю основную базу.
/// </summary>
public class SqliteDataEraserContractTests : IDisposable
{
    private readonly string _directory;
    private readonly string _mainPath;
    private readonly string _demoPath;
    private readonly IDbContextFactory<KopilkaDbContext> _mainFactory;
    private readonly IDbContextFactory<KopilkaDbContext> _demoFactory;

    public SqliteDataEraserContractTests()
    {
        _directory = Path.Combine(
            Path.GetTempPath(), "kopilka-erase-contract-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _mainPath = Path.Combine(_directory, "kopilka.db");
        _demoPath = Path.Combine(_directory, "kopilka.demo.db");
        _mainFactory = new SimpleFactory(_mainPath);
        _demoFactory = new SimpleFactory(_demoPath);

        using KopilkaDbContext main = _mainFactory.CreateDbContext();
        main.Database.Migrate();
        using KopilkaDbContext demo = _demoFactory.CreateDbContext();
        demo.Database.Migrate();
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

    private IDataEraser Eraser(IDbContextFactory<KopilkaDbContext> factory, string fileName, bool isDemo) =>
        new SqliteDataEraser(factory, new AppPaths(_directory, fileName, isDemo));

    [Fact]
    public void EraseAll_FilledDatabase_NewIdsStartFromOneAndSeedReturns()
    {
        var settings = new EfSettingsRepository(_mainFactory);
        var transactions = new EfTransactionRepository(_mainFactory);
        long beforeId = transactions.Add(1, 3, 100_00, new DateOnly(2026, 11, 5), "до очистки");
        settings.Set(SettingsKeys.DefaultAccountId, "2");
        Assert.Equal(1, beforeId);

        Eraser(_mainFactory, "kopilka.db", isDemo: false).EraseAll();

        var transactionsAfter = new EfTransactionRepository(_mainFactory);
        long afterId = transactionsAfter.Add(2, 4, 200_00, new DateOnly(2026, 11, 6), "после очистки");
        Assert.Equal(1, afterId);

        using KopilkaDbContext context = _mainFactory.CreateDbContext();
        Assert.Single(context.Transactions.ToList());
        Assert.Empty(context.Settings.ToList());
        Assert.Equal(2, context.Accounts.Count());
        Assert.Equal(6, context.Categories.Count());
        Assert.Empty(context.Budgets.ToList());
        Assert.Empty(context.RecurringPayments.ToList());
    }

    [Fact]
    public void EraseAll_TwiceInARow_DatabaseRemainsUsable()
    {
        IDataEraser eraser = Eraser(_mainFactory, "kopilka.db", isDemo: false);

        eraser.EraseAll();
        eraser.EraseAll();

        var transactions = new EfTransactionRepository(_mainFactory);
        long id = transactions.Add(1, 3, 300_00, new DateOnly(2026, 11, 7), "после двух очисток");
        Assert.Equal(1, id);
        Assert.Equal(300_00, transactions.GetById(id)!.AmountKopecks);

        using KopilkaDbContext context = _mainFactory.CreateDbContext();
        Assert.Equal(2, context.Accounts.Count());
        Assert.Equal(6, context.Categories.Count());
    }

    [Fact]
    public void EraseAll_DemoPath_DoesNotTouchAdjacentMainDatabase()
    {
        var mainTransactions = new EfTransactionRepository(_mainFactory);
        var demoTransactions = new EfTransactionRepository(_demoFactory);
        long mainId = mainTransactions.Add(1, 3, 900_00, new DateOnly(2026, 11, 5), "основная");
        long demoId = demoTransactions.Add(1, 4, 700_00, new DateOnly(2026, 11, 5), "демо");
        Assert.Equal(1, mainId);
        Assert.Equal(1, demoId);

        Eraser(_demoFactory, "kopilka.demo.db", isDemo: true).EraseAll();

        Assert.True(File.Exists(_mainPath));
        Assert.True(File.Exists(_demoPath));

        using KopilkaDbContext main = _mainFactory.CreateDbContext();
        Transaction mainTransaction = Assert.Single(main.Transactions.ToList());
        Assert.Equal("основная", mainTransaction.Comment);
        Assert.Equal(900_00, mainTransaction.AmountKopecks);
        Assert.Equal(6, main.Categories.Count());

        using KopilkaDbContext demo = _demoFactory.CreateDbContext();
        Assert.Empty(demo.Transactions.ToList());
        Assert.Equal(2, demo.Accounts.Count());
        Assert.Equal(6, demo.Categories.Count());
    }

    private sealed class SimpleFactory : IDbContextFactory<KopilkaDbContext>
    {
        private readonly DbContextOptions<KopilkaDbContext> _options;

        public SimpleFactory(string databasePath)
        {
            _options = new DbContextOptionsBuilder<KopilkaDbContext>()
                .UseSqlite($"Data Source={databasePath}")
                .Options;
        }

        public KopilkaDbContext CreateDbContext() => new(_options);
    }
}
