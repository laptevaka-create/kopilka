using Kopilka.Core.Data;
using Kopilka.Core.Demo;
using Kopilka.Core.Domain;
using Kopilka.Core.Engines;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kopilka.Core.Tests;

/// <summary>
/// Демо-сидер (шаг 8) на собственной временной базе: реалистичный
/// месяц — 32 транзакции с ожидаемыми суммами, три бюджета в трёх
/// разных статусах, три шаблона с уже проставленными начислениями,
/// счёт по умолчанию. Повторный запуск не дублирует, начисления
/// следующего месяца работают по шаблонам.
/// </summary>
public class DemoSeederTests : IDisposable
{
    private readonly string _directory;
    private readonly IDbContextFactory<KopilkaDbContext> _factory;

    public DemoSeederTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "kopilka-demo-tests", Guid.NewGuid().ToString("N"));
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

    private static readonly DateOnly DemoToday = new(2026, 11, 15);

    [Fact]
    public void Seed_FillsMonthWithExpectedTotals()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();

        Assert.True(DemoSeeder.Seed(context, DemoToday));

        Assert.Equal(32, context.Transactions.Count());
        IReadOnlyDictionary<long, long> sums = new EfTransactionRepository(_factory)
            .SumByCategory(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));
        Assert.Equal(85_000_00, sums[1]);  // Зарплата
        Assert.Equal(5_550_00, sums[2]);   // Прочие доходы: подарок + кэшбэк + проценты
        Assert.Equal(13_574_25, sums[3]);  // Продукты
        Assert.Equal(1_850_00, sums[4]);   // Транспорт
        Assert.Equal(4_200_00, sums[5]);   // Развлечения
        Assert.Equal(30_650_00, sums[6]);  // Прочие расходы
    }

    [Fact]
    public void Seed_ThreeBudgetsInThreeDifferentStatuses()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();
        DemoSeeder.Seed(context, DemoToday);

        var budgets = new EfBudgetRepository(_factory).ListByMonth("2026-11");
        Assert.Equal(3, budgets.Count);

        IReadOnlyDictionary<long, long> spent = new EfTransactionRepository(_factory)
            .SumByCategory(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        BudgetSnapshot products = BudgetEngine.Compute(
            Limit(budgets, 3), spent[3], 15, 30);
        BudgetSnapshot transport = BudgetEngine.Compute(
            Limit(budgets, 4), spent[4], 15, 30);
        BudgetSnapshot fun = BudgetEngine.Compute(
            Limit(budgets, 5), spent[5], 15, 30);

        // Демо-сценарий: три категории в разных статусах.
        Assert.Equal(BudgetStatus.Ok, products.Status);
        Assert.Equal(BudgetStatus.Exceeded, transport.Status);
        Assert.Equal(BudgetStatus.Attention, fun.Status);
        // «Доступно в день» есть у живых статусов.
        Assert.NotNull(products.AvailablePerDayKopecks);
        Assert.NotNull(fun.AvailablePerDayKopecks);
    }

    private static long Limit(IReadOnlyList<Budget> budgets, long categoryId) =>
        budgets.Single(b => b.CategoryId == categoryId).LimitKopecks;

    [Fact]
    public void Seed_CreatesTemplatesWithAppliedDates_AndDefaultAccountSetting()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();
        DemoSeeder.Seed(context, DemoToday);

        List<RecurringPayment> templates = context.RecurringPayments.OrderBy(r => r.DayOfMonth).ToList();
        Assert.Equal(3, templates.Count);
        Assert.Equal(new DateOnly(2026, 11, 5), templates[0].LastApplied);   // аренда
        Assert.Equal(new DateOnly(2026, 11, 15), templates[1].LastApplied);  // интернет
        Assert.Equal(new DateOnly(2026, 11, 20), templates[2].LastApplied);  // подписка
        Assert.All(templates, template => Assert.True(template.IsActive));

        Assert.Equal("2", new EfSettingsRepository(_factory)
            .Get(SettingsKeys.DefaultAccountId));
    }

    [Fact]
    public void Seed_AllDatesInsideShownMonth_AndNotLaterThan28()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();
        DemoSeeder.Seed(context, DemoToday);

        Assert.All(
            context.Transactions.ToList(),
            transaction =>
            {
                Assert.Equal(2026, transaction.Date.Year);
                Assert.Equal(11, transaction.Date.Month);
                Assert.InRange(transaction.Date.Day, 1, 28);
            });
    }

    [Fact]
    public void Seed_SecondRun_DoesNotDuplicate()
    {
        using (KopilkaDbContext first = _factory.CreateDbContext())
        {
            Assert.True(DemoSeeder.Seed(first, DemoToday));
        }

        using KopilkaDbContext second = _factory.CreateDbContext();
        Assert.False(DemoSeeder.Seed(second, DemoToday));
        Assert.Equal(32, second.Transactions.Count());
    }

    [Fact]
    public void Seed_BudgetWithoutTransactions_SkipsInsteadOfThrowing()
    {
        // Пользователь только задал лимит, транзакций нет: демо не
        // должно пытаться добавить второй бюджет на ту же пару
        // (категория, месяц) — иначе уникальный индекс бросит
        // исключение и приложение не откроется.
        new EfBudgetRepository(_factory).Set(3, "2026-11", 18_000_00);

        using KopilkaDbContext context = _factory.CreateDbContext();
        Assert.False(DemoSeeder.Seed(context, DemoToday));

        using KopilkaDbContext check = _factory.CreateDbContext();
        Assert.Single(check.Budgets);
        Assert.Equal(18_000_00, check.Budgets.Single().LimitKopecks);
        Assert.Empty(check.Transactions);
    }

    [Fact]
    public void Seed_OnlySettings_SkipsInsteadOfThrowing()
    {
        // Та же история с настройками: ключ в таблице один, второй
        // Add по существующему ключу — исключение.
        new EfSettingsRepository(_factory).Set(SettingsKeys.DefaultAccountId, "1");

        using KopilkaDbContext context = _factory.CreateDbContext();
        Assert.False(DemoSeeder.Seed(context, DemoToday));

        using KopilkaDbContext check = _factory.CreateDbContext();
        Assert.Equal("1", new EfSettingsRepository(_factory).Get(SettingsKeys.DefaultAccountId));
        Assert.Empty(check.Transactions);
    }

    [Fact]
    public void Accrual_ThisMonth_NoDuplicates_NextMonth_CreatesThree()
    {
        using KopilkaDbContext context = _factory.CreateDbContext();
        DemoSeeder.Seed(context, DemoToday);
        var accruer = new RecurringAccruer(_factory);

        // Начисления текущего месяца уже в журнале (LastApplied).
        Assert.Equal(0, accruer.AccrueUpTo(DemoToday, new DateOnly(2026, 11, 30)));

        // Открытие следующего месяца: три шаблона дают три начисления.
        Assert.Equal(3, accruer.AccrueUpTo(DemoToday, new DateOnly(2026, 12, 31)));

        using KopilkaDbContext check = _factory.CreateDbContext();
        Assert.Equal(35, check.Transactions.Count());
        Assert.Equal(
            new[] { new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 20) },
            check.Transactions
                .Where(t => t.Date.Month == 12)
                .OrderBy(t => t.Date)
                .Select(t => t.Date)
                .ToArray());
    }

    private sealed class SimpleFactory(DbContextOptions<KopilkaDbContext> options) : IDbContextFactory<KopilkaDbContext>
    {
        public KopilkaDbContext CreateDbContext() => new(options);
    }
}
