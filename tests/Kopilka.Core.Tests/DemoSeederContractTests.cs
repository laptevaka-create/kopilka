using Kopilka.Core.Data;
using Kopilka.Core.Demo;
using Kopilka.Core.Domain;
using Kopilka.Core.Engines;
using Kopilka.Core.Storage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kopilka.Core.Tests;

/// <summary>
/// Контракт демо-сидера на собственной временной базе: февраль и 29–31
/// числа, отказ на заполненной базе, восстановление после полного
/// удаления, отсутствие повторов «день+категория» и согласованность
/// итогов с BudgetEngine/отчётом.
/// </summary>
public class DemoSeederContractTests : IDisposable
{
    private static readonly DateOnly DemoToday = new(2026, 11, 15);

    private readonly string _directory;
    private readonly IDbContextFactory<KopilkaDbContext> _factory;

    public DemoSeederContractTests()
    {
        _directory = Path.Combine(
            Path.GetTempPath(), "kopilka-demo-contract-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);

        DbContextOptions<KopilkaDbContext> options = new DbContextOptionsBuilder<KopilkaDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_directory, "demo.db")}")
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
        _factory, new AppPaths(_directory, "demo.db", isDemo: true));

    [Fact]
    public void Seed_February15_AllThirtyTwoDatesInsideFebruary()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();

        Assert.True(DemoSeeder.Seed(context, new DateOnly(2026, 2, 15)));

        List<Transaction> transactions = context.Transactions.ToList();
        Assert.Equal(32, transactions.Count);
        AssertAllDatesInMonth(transactions, 2026, 2);
        Assert.Equal(3, new EfBudgetRepository(_factory).ListByMonth("2026-02").Count);
    }

    [Fact]
    public void Seed_TodayJanuary31_AllDatesInsideJanuary()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();

        Assert.True(DemoSeeder.Seed(context, new DateOnly(2026, 1, 31)));

        List<Transaction> transactions = context.Transactions.ToList();
        Assert.Equal(32, transactions.Count);
        AssertAllDatesInMonth(transactions, 2026, 1);
        Assert.Equal(3, new EfBudgetRepository(_factory).ListByMonth("2026-01").Count);
    }

    [Fact]
    public void Seed_TodayLeapFebruary29_AllDatesInsideFebruary()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();

        Assert.True(DemoSeeder.Seed(context, new DateOnly(2028, 2, 29)));

        List<Transaction> transactions = context.Transactions.ToList();
        Assert.Equal(32, transactions.Count);
        AssertAllDatesInMonth(transactions, 2028, 2);
        Assert.Equal(3, new EfBudgetRepository(_factory).ListByMonth("2028-02").Count);
    }

    [Fact]
    public void Seed_DatabaseWithOneUserTransaction_ReturnsFalseAndAddsNothing()
    {
        var transactions = new EfTransactionRepository(_factory);
        long userId = transactions.Add(
            1, 3, 100_00, new DateOnly(2026, 11, 5), "моя транзакция");

        using KopilkaDbContext context = _factory.CreateDbContext();
        Assert.False(DemoSeeder.Seed(context, DemoToday));

        Assert.Single(context.Transactions.ToList());
        Assert.Equal(userId, context.Transactions.Single().Id);
        Assert.Empty(context.Budgets);
        Assert.Empty(context.RecurringPayments);
        Assert.Empty(context.Settings);
    }

    [Fact]
    public void EraseAll_ThenSeedAgain_RestoresSameDemoTotals()
    {
        using (KopilkaDbContext context = _factory.CreateDbContext())
        {
            Assert.True(DemoSeeder.Seed(context, DemoToday));
        }

        (long Income, long Expense, long Products, long Transport, long Fun, long Other) before =
            Totals(2026, 11);

        Eraser.EraseAll();

        using KopilkaDbContext restored = _factory.CreateDbContext();
        Assert.True(DemoSeeder.Seed(restored, DemoToday));
        Assert.Equal(32, restored.Transactions.Count());

        Assert.Equal(before, Totals(2026, 11));
        Assert.Equal(3, new EfBudgetRepository(_factory).ListByMonth("2026-11").Count);
        Assert.Equal(3, restored.RecurringPayments.Count());
        Assert.Equal("2", new EfSettingsRepository(_factory).Get(SettingsKeys.DefaultAccountId));
    }

    [Fact]
    public void Seed_Transactions_HaveNoRepeatedDayAndCategory()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();
        DemoSeeder.Seed(context, DemoToday);

        List<string> duplicates = context.Transactions
            .ToList()
            .GroupBy(t => new { t.Date.Day, t.CategoryId })
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key.Day:00}.{group.Key.CategoryId}")
            .ToList();

        Assert.Empty(duplicates);
    }

    [Fact]
    public void BudgetStatuses_FebruaryDemo_DoNotDependOnCurrentDay()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();
        DemoSeeder.Seed(context, new DateOnly(2026, 2, 15));

        IReadOnlyDictionary<long, long> sums = Sums(2026, 2);
        IReadOnlyList<Budget> budgets = new EfBudgetRepository(_factory).ListByMonth("2026-02");
        long productsLimit = Limit(budgets, 3);
        long transportLimit = Limit(budgets, 4);
        long funLimit = Limit(budgets, 5);

        BudgetSnapshot[] products = new[] { 1, 15, 28 }
            .Select(day => BudgetEngine.Compute(productsLimit, sums[3], day, 28))
            .ToArray();
        BudgetSnapshot[] transport = new[] { 1, 15, 28 }
            .Select(day => BudgetEngine.Compute(transportLimit, sums[4], day, 28))
            .ToArray();
        BudgetSnapshot[] fun = new[] { 1, 15, 28 }
            .Select(day => BudgetEngine.Compute(funLimit, sums[5], day, 28))
            .ToArray();

        Assert.All(products, snapshot => Assert.Equal(BudgetStatus.Ok, snapshot.Status));
        Assert.All(transport, snapshot => Assert.Equal(BudgetStatus.Exceeded, snapshot.Status));
        Assert.All(fun, snapshot => Assert.Equal(BudgetStatus.Attention, snapshot.Status));

        Assert.All(products, snapshot => Assert.NotNull(snapshot.AvailablePerDayKopecks));
        Assert.All(fun, snapshot => Assert.NotNull(snapshot.AvailablePerDayKopecks));
        Assert.All(transport, snapshot => Assert.Null(snapshot.AvailablePerDayKopecks));

        Assert.NotEqual(products[0].AvailablePerDayKopecks, products[1].AvailablePerDayKopecks);
        Assert.NotEqual(fun[0].AvailablePerDayKopecks, fun[1].AvailablePerDayKopecks);
        Assert.Equal(31_612, products[1].AvailablePerDayKopecks);
        Assert.Equal(2_142, fun[1].AvailablePerDayKopecks);
    }

    [Fact]
    public void DemoMonthTotals_ExpenseShares_MatchDocumentedPercentages()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();
        DemoSeeder.Seed(context, DemoToday);

        IReadOnlyDictionary<long, long> sums = Sums(2026, 11);
        long income = sums[1] + sums[2];
        long expense = sums[3] + sums[4] + sums[5] + sums[6];

        Assert.Equal(90_550_00, income);
        Assert.Equal(50_274_25, expense);
        Assert.Equal(13_574_25, sums[3]);
        Assert.Equal(1_850_00, sums[4]);
        Assert.Equal(4_200_00, sums[5]);
        Assert.Equal(30_650_00, sums[6]);

        Assert.Equal(27.0m, Share(sums[3], expense));
        Assert.Equal(3.7m, Share(sums[4], expense));
        Assert.Equal(8.4m, Share(sums[5], expense));
        Assert.Equal(61.0m, Share(sums[6], expense));
    }

    private static void AssertAllDatesInMonth(
        IEnumerable<Transaction> transactions, int year, int month)
    {
        Assert.All(transactions, transaction =>
        {
            Assert.Equal(year, transaction.Date.Year);
            Assert.Equal(month, transaction.Date.Month);
            Assert.InRange(transaction.Date.Day, 1, 28);
        });
    }

    private IReadOnlyDictionary<long, long> Sums(int year, int month) =>
        new EfTransactionRepository(_factory).SumByCategory(
            new DateOnly(year, month, 1),
            new DateOnly(year, month, DateTime.DaysInMonth(year, month)));

    private (long Income, long Expense, long Products, long Transport, long Fun, long Other)
        Totals(int year, int month)
    {
        IReadOnlyDictionary<long, long> sums = Sums(year, month);
        return (
            sums[1] + sums[2],
            sums[3] + sums[4] + sums[5] + sums[6],
            sums[3],
            sums[4],
            sums[5],
            sums[6]);
    }

    private static long Limit(IReadOnlyList<Budget> budgets, long categoryId) =>
        budgets.Single(budget => budget.CategoryId == categoryId).LimitKopecks;

    private static decimal Share(long sum, long total) =>
        Math.Round(sum * 100m / total, 1, MidpointRounding.AwayFromZero);

    private sealed class SimpleFactory(DbContextOptions<KopilkaDbContext> options)
        : IDbContextFactory<KopilkaDbContext>
    {
        public KopilkaDbContext CreateDbContext() => new(options);
    }
}
