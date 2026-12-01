using Kopilka.App.Presentation;
using Kopilka.Core.Domain;
using Kopilka.Core.Engines;
using Xunit;

namespace Kopilka.App.Tests;

/// <summary>
/// Контракт демо-подобных данных в фейках: 32 транзакции месяца дают
/// ожидаемые итоги журнала, три бюджета — статусы «в норме»/«внимание»/
/// «превышен», отчёт месяца — суммы и доли категорий.
/// </summary>
public class DemoDataContractTests
{
    [Fact]
    public void MainViewModel_DemoMonth_JournalTotalsAndBudgetStatuses()
    {
        (MainViewModel viewModel, _) = CreateMain();

        Assert.Equal(32, viewModel.Transactions.Count);
        Assert.Equal(90_550_00, viewModel.IncomeKopecks);
        Assert.Equal(50_274_25, viewModel.ExpenseKopecks);
        Assert.Equal(40_275_75, viewModel.BalanceKopecks);
        Assert.Equal("90\u00A0550,00 ₽", viewModel.IncomeText);
        Assert.Equal("50\u00A0274,25 ₽", viewModel.ExpenseText);
        Assert.Equal("40\u00A0275,75 ₽", viewModel.BalanceText);

        Assert.Equal(3, viewModel.Budgets.Count);
        BudgetRowViewModel products = viewModel.Budgets.Single(row => row.CategoryId == 3);
        BudgetRowViewModel transport = viewModel.Budgets.Single(row => row.CategoryId == 4);
        BudgetRowViewModel fun = viewModel.Budgets.Single(row => row.CategoryId == 5);

        Assert.Equal(BudgetStatus.Ok, products.Snapshot!.Status);
        Assert.Equal("в норме", products.StatusText);
        Assert.Equal(13_574_25, products.SpentKopecks);
        Assert.Equal(18_000_00, products.LimitKopecks);
        Assert.Equal("276,60 ₽", products.AvailablePerDayText);

        Assert.Equal(BudgetStatus.Exceeded, transport.Snapshot!.Status);
        Assert.Equal("превышен", transport.StatusText);
        Assert.Equal(1_850_00, transport.SpentKopecks);
        Assert.Equal(1_200_00, transport.LimitKopecks);
        Assert.Equal("—", transport.AvailablePerDayText);

        Assert.Equal(BudgetStatus.Attention, fun.Snapshot!.Status);
        Assert.Equal("внимание", fun.StatusText);
        Assert.Equal(4_200_00, fun.SpentKopecks);
        Assert.Equal(4_500_00, fun.LimitKopecks);
        Assert.Equal("18,75 ₽", fun.AvailablePerDayText);
    }

    [Fact]
    public void ReportViewModel_DemoMonth_ExpenseRowsAndShares()
    {
        FakeTransactionRepository transactions = Fakes.Transactions();
        AddDemoTransactions(transactions);

        var report = new ReportViewModel(transactions, Fakes.Categories(), 2026, 11);

        Assert.Equal(90_550_00, report.IncomeTotalKopecks);
        Assert.Equal(50_274_25, report.ExpenseTotalKopecks);
        Assert.Equal("90\u00A0550,00 ₽", report.IncomeTotalText);
        Assert.Equal("50\u00A0274,25 ₽", report.ExpenseTotalText);
        Assert.Equal("40\u00A0275,75 ₽", report.BalanceText);

        IReadOnlyDictionary<string, ReportViewModel.ReportRowViewModel> expenses =
            report.ExpenseRows.ToDictionary(row => row.CategoryName);
        Assert.Equal(4, expenses.Count);

        Assert.Equal("13\u00A0574,25 ₽", expenses["Продукты"].SumText);
        Assert.Equal("27,0 %", expenses["Продукты"].ShareText);
        Assert.Equal("1\u00A0850,00 ₽", expenses["Транспорт"].SumText);
        Assert.Equal("3,7 %", expenses["Транспорт"].ShareText);
        Assert.Equal("4\u00A0200,00 ₽", expenses["Развлечения"].SumText);
        Assert.Equal("8,4 %", expenses["Развлечения"].ShareText);
        Assert.Equal("30\u00A0650,00 ₽", expenses["Прочие расходы"].SumText);
        Assert.Equal("61,0 %", expenses["Прочие расходы"].ShareText);
    }

    private static (MainViewModel ViewModel, FakeTransactionRepository Transactions) CreateMain()
    {
        FakeTransactionRepository transactions = Fakes.Transactions();
        AddDemoTransactions(transactions);

        FakeCategoryRepository categories = Fakes.Categories();
        SetLimit(categories, 3);
        SetLimit(categories, 4);
        SetLimit(categories, 5);

        FakeBudgetRepository budgets = Fakes.Budgets();
        budgets.Set(3, "2026-11", 18_000_00);
        budgets.Set(4, "2026-11", 1_200_00);
        budgets.Set(5, "2026-11", 4_500_00);

        var viewModel = new MainViewModel(
            transactions,
            Fakes.Accounts(),
            categories,
            budgets,
            Fakes.Accruer(),
            Fakes.Dialog(result: false),
            Fakes.Clock());
        return (viewModel, transactions);
    }

    private static void SetLimit(FakeCategoryRepository categories, long categoryId)
    {
        Category category = categories.GetById(categoryId)!;
        categories.Update(new Category
        {
            Id = category.Id,
            Name = category.Name,
            Kind = category.Kind,
            HasLimit = true,
            SortOrder = category.SortOrder,
        });
    }

    private static void AddDemoTransactions(FakeTransactionRepository transactions)
    {
        Add(transactions, 2, 1, 85_000_00, 5, "зарплата за прошлый месяц");
        Add(transactions, 1, 2, 3_500_00, 20, "подарок");
        Add(transactions, 2, 2, 850_00, 25, "кэшбэк");
        Add(transactions, 2, 2, 1_200_00, 10, "проценты по вкладу");

        Add(transactions, 1, 3, 1_250_50, 2, "пятёрочка");
        Add(transactions, 2, 3, 890_20, 3, "магнит");
        Add(transactions, 1, 3, 420_60, 5, "хлеб и молоко");
        Add(transactions, 2, 3, 2_340_80, 8, "закупка на неделю");
        Add(transactions, 1, 3, 760_40, 11, "овощи и фрукты");
        Add(transactions, 2, 3, 1_120_90, 13, "продукты на выходные");
        Add(transactions, 1, 3, 980_00, 16, "магнит");
        Add(transactions, 2, 3, 1_450_30, 19, "закупка на неделю");
        Add(transactions, 1, 3, 640_10, 22, "хлеб и молоко");
        Add(transactions, 2, 3, 1_780_00, 24, "пятёрочка");
        Add(transactions, 1, 3, 1_050_45, 26, "рыба и мясо");
        Add(transactions, 2, 3, 890_00, 28, "продукты на выходные");

        Add(transactions, 1, 4, 400_00, 3, "проездной на месяц");
        Add(transactions, 2, 4, 250_00, 9, "такси");
        Add(transactions, 1, 4, 350_00, 15, "парковка");
        Add(transactions, 2, 4, 300_00, 17, "бензин");
        Add(transactions, 1, 4, 250_00, 24, "такси");
        Add(transactions, 2, 4, 300_00, 28, "мойка");

        Add(transactions, 2, 5, 1_800_00, 7, "кино и ужин");
        Add(transactions, 2, 5, 2_400_00, 21, "концерт");

        Add(transactions, 1, 6, 1_100_00, 4, "аптека");
        Add(transactions, 2, 6, 25_000_00, 5, "аренда квартиры");
        Add(transactions, 2, 6, 600_00, 11, "связь");
        Add(transactions, 1, 6, 700_00, 14, "подарки");
        Add(transactions, 2, 6, 900_00, 15, "интернет");
        Add(transactions, 2, 6, 950_00, 18, "ремонт");
        Add(transactions, 2, 6, 600_00, 20, "подписка на сервис");
        Add(transactions, 1, 6, 800_00, 23, "книги");
    }

    private static void Add(
        FakeTransactionRepository transactions,
        long account,
        long category,
        long amountKopecks,
        int day,
        string comment) =>
        transactions.Add(
            account, category, amountKopecks, new DateOnly(2026, 11, day), comment);
}
