using System.Globalization;
using Kopilka.App.Presentation;
using Kopilka.Core.Domain;
using Xunit;

namespace Kopilka.App.Tests;

/// <summary>
/// Контракт счёта по умолчанию: настройка, сохранённая окном,
/// подхватывается новым диалогом; битое значение не мешает открыть
/// диалог. Чтение повторяет мост WpfDialogService — private-метод
/// без UI не вызывается, проверяется модель диалога.
/// </summary>
public class DefaultAccountContractTests
{
    private static long? ReadDefaultAccountId(FakeSettingsRepository settings)
    {
        string? raw = settings.Get(SettingsKeys.DefaultAccountId);
        return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id)
            ? id
            : null;
    }

    private static TransactionEditViewModel CreateDialog(FakeSettingsRepository settings) =>
        new(
            Fakes.Accounts(),
            Fakes.Categories(),
            Fakes.Transactions(),
            Fakes.Clock(),
            ReadDefaultAccountId(settings));

    [Fact]
    public void SettingChangedBetweenDialogs_EachDialogUsesCurrentAccount()
    {
        FakeSettingsRepository settings = Fakes.Settings();
        var settingsViewModel = new SettingsViewModel(
            Fakes.Accounts(), settings, Fakes.Eraser(), Fakes.Dialog(result: false));

        settingsViewModel.SelectedAccount = settingsViewModel.Accounts[1];
        settingsViewModel.ApplyCommand.Execute(null);
        TransactionEditViewModel firstDialog = CreateDialog(settings);
        Assert.Equal(2, firstDialog.SelectedAccount!.Id);

        settingsViewModel.SelectedAccount = settingsViewModel.Accounts[0];
        settingsViewModel.ApplyCommand.Execute(null);
        TransactionEditViewModel secondDialog = CreateDialog(settings);
        Assert.Equal(1, secondDialog.SelectedAccount!.Id);
        Assert.NotSame(firstDialog, secondDialog);
    }

    [Fact]
    public void NonNumericSetting_DialogOpensWithFirstAccountWithoutException()
    {
        FakeSettingsRepository settings = Fakes.Settings();
        settings.Set(SettingsKeys.DefaultAccountId, "абв");

        TransactionEditViewModel dialog = CreateDialog(settings);

        Assert.Equal(1, dialog.SelectedAccount!.Id);
        Assert.Equal(2, dialog.Accounts.Count);
        Assert.Equal(6, dialog.Categories.Count);
    }

    [Fact]
    public void EditMode_IgnoresDefaultAccountAndUsesTransactionAccount()
    {
        FakeTransactionRepository transactions = Fakes.Transactions();
        long id = transactions.Add(1, 3, 100_00, new DateOnly(2026, 11, 5), "старая");
        var viewModel = new TransactionEditViewModel(
            Fakes.Accounts(), Fakes.Categories(), transactions, Fakes.Clock(), defaultAccountId: 2);

        viewModel.BeginEdit(transactions.GetById(id)!);

        Assert.True(viewModel.IsEditing);
        Assert.Equal(1, viewModel.SelectedAccount!.Id);
    }
}
