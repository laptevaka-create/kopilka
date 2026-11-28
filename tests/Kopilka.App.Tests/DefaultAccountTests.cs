using Kopilka.App.Presentation;
using Xunit;

namespace Kopilka.App.Tests;

/// <summary>
/// Счёт по умолчанию (шаг 7): диалог новой транзакции подставляет
/// сохранённый счёт; без настройки или с удалённым счётом — первый.
/// </summary>
public class DefaultAccountTests
{
    private static TransactionEditViewModel Create(long? defaultAccountId) =>
        new(Fakes.Accounts(), Fakes.Categories(), Fakes.Transactions(), Fakes.Clock(), defaultAccountId);

    [Fact]
    public void DefaultAccount_IsPreselected()
    {
        TransactionEditViewModel viewModel = Create(defaultAccountId: 2);

        Assert.Equal(2, viewModel.SelectedAccount!.Id);
        Assert.Equal("Карта", viewModel.SelectedAccount.Name);
    }

    [Fact]
    public void NoSetting_FirstAccountIsPreselected()
    {
        TransactionEditViewModel viewModel = Create(defaultAccountId: null);

        Assert.Equal(1, viewModel.SelectedAccount!.Id);
    }

    [Fact]
    public void DeletedAccount_FallsBackToFirst()
    {
        TransactionEditViewModel viewModel = Create(defaultAccountId: 999);

        Assert.Equal(1, viewModel.SelectedAccount!.Id);
    }

    [Fact]
    public void Save_UsesPreselectedDefaultAccount()
    {
        FakeTransactionRepository transactions = Fakes.Transactions();
        var viewModel = new TransactionEditViewModel(
            Fakes.Accounts(), Fakes.Categories(), transactions, Fakes.Clock(), defaultAccountId: 2);
        viewModel.SelectedCategory = viewModel.Categories.First(c => c.Id == 3);
        viewModel.AmountText = "100";

        Assert.True(viewModel.Save());
        Assert.Equal(2, Assert.Single(transactions.All).AccountId);
    }
}
