using Kopilka.App.Presentation;
using Xunit;

namespace Kopilka.App.Tests;

/// <summary>
/// Кнопка «Настройки» главного окна (шаг 7): открывает окно
/// и перечитывает журнал — настройки могли стереть все данные.
/// </summary>
public class MainViewModelSettingsTests
{
    private static (MainViewModel ViewModel, FakeTransactionRepository Transactions, FakeDialogService Dialog) Create()
    {
        FakeTransactionRepository transactions = Fakes.Transactions();
        FakeDialogService dialog = Fakes.Dialog(result: true);
        var viewModel = new MainViewModel(
            transactions,
            Fakes.Accounts(),
            Fakes.Categories(),
            Fakes.Budgets(),
            Fakes.Accruer(),
            dialog,
            Fakes.Clock());
        return (viewModel, transactions, dialog);
    }

    [Fact]
    public void ShowSettings_OpensWindow()
    {
        (MainViewModel viewModel, _, FakeDialogService dialog) = Create();

        viewModel.ShowSettingsCommand.Execute(null);

        Assert.Equal(1, dialog.SettingsShownCount);
    }

    [Fact]
    public void ShowSettings_ReloadsJournalAfterWindowCloses()
    {
        // Окно настроек «удалило данные и добавило запись»: журнал
        // должен показать состояние после окна, а не до.
        (MainViewModel viewModel, FakeTransactionRepository transactions, FakeDialogService dialog) = Create();
        transactions.Add(1, 3, 100_00, new DateOnly(2026, 11, 5), "старая");
        viewModel.Reload();
        Assert.Single(viewModel.Transactions);

        dialog.OnShowSettings = () =>
        {
            foreach (Kopilka.Core.Domain.Transaction transaction in transactions.All.ToList())
            {
                transactions.Delete(transaction.Id);
            }
        };

        viewModel.ShowSettingsCommand.Execute(null);

        Assert.Empty(viewModel.Transactions);
        Assert.Equal(0, viewModel.ExpenseKopecks);
    }

    [Fact]
    public void ShowSettings_AfterDataErase_DropsDeletedCategoryFromFilter()
    {
        // Фильтр стоял на пользовательской категории; в настройках
        // удалили все данные — категории вернулись к сиду. Выпадающий
        // список не должен помнить удалённую категорию, иначе журнал
        // молча пустеет: фильтр по несуществующему id.
        FakeTransactionRepository transactions = Fakes.Transactions();
        FakeCategoryRepository categories = Fakes.Categories();
        long userCategoryId = categories.Add("Кафе", Kopilka.Core.Domain.CategoryKind.Expense,
            hasLimit: false, sortOrder: 4);
        transactions.Add(1, userCategoryId, 100_00, new DateOnly(2026, 11, 5), "кафе");
        transactions.Add(1, 4, 200_00, new DateOnly(2026, 11, 6), "проезд");
        FakeDialogService dialog = Fakes.Dialog(result: true);
        var viewModel = new MainViewModel(
            transactions,
            Fakes.Accounts(),
            categories,
            Fakes.Budgets(),
            Fakes.Accruer(),
            dialog,
            Fakes.Clock());
        viewModel.SelectedFilterCategory = viewModel.FilterCategories.First(c => c.Id == userCategoryId);
        Assert.Single(viewModel.Transactions);

        // «Удаление всех данных»: пользовательская категория и её
        // транзакция стёрты, справочник — предустановленный.
        dialog.OnShowSettings = () =>
        {
            Kopilka.Core.Domain.Transaction? cafe = transactions.All
                .FirstOrDefault(t => t.CategoryId == userCategoryId);
            if (cafe is not null)
            {
                transactions.Delete(cafe.Id);
            }

            categories.Delete(userCategoryId);
        };

        viewModel.ShowSettingsCommand.Execute(null);

        Assert.DoesNotContain(viewModel.FilterCategories, c => c.Id == userCategoryId);
        Assert.Equal("Все категории", viewModel.SelectedFilterCategory!.Display);
        // Журнал показывает оставшуюся строку: фильтр не сужает
        // по удалённой категории.
        TransactionRowViewModel row = Assert.Single(viewModel.Transactions);
        Assert.Equal("Транспорт", row.CategoryName);
        Assert.Equal(200_00, viewModel.ExpenseKopecks);
    }
}
