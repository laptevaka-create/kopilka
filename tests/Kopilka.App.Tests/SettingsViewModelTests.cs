using Kopilka.App.Presentation;
using Kopilka.Core.Domain;
using Xunit;

namespace Kopilka.App.Tests;

/// <summary>
/// Окно настроек (шаг 7): выбор счёта по умолчанию, сохранение,
/// полное удаление данных только после подтверждения, перечитывание
/// справочников после очистки, ошибка очистки без падения.
/// </summary>
public class SettingsViewModelTests
{
    private static (SettingsViewModel ViewModel, FakeSettingsRepository Settings, FakeDataEraser Eraser, FakeDialogService Dialog) Create()
    {
        FakeSettingsRepository settings = Fakes.Settings();
        FakeDataEraser eraser = Fakes.Eraser();
        FakeDialogService dialog = Fakes.Dialog(result: true);
        var viewModel = new SettingsViewModel(Fakes.Accounts(), settings, eraser, dialog);
        return (viewModel, settings, eraser, dialog);
    }

    [Fact]
    public void Constructor_ListsAccounts_AndSelectsFirstWithoutSetting()
    {
        (SettingsViewModel viewModel, _, _, _) = Create();

        Assert.Equal(new[] { "Наличные", "Карта" }, viewModel.Accounts.Select(a => a.Name).ToArray());
        Assert.Equal(1, viewModel.SelectedAccount!.Id);
        Assert.Equal(string.Empty, viewModel.StatusText);
    }

    [Fact]
    public void Constructor_WithSavedSetting_SelectsThatAccount()
    {
        FakeSettingsRepository settings = Fakes.Settings();
        settings.Set(SettingsKeys.DefaultAccountId, "2");
        var viewModel = new SettingsViewModel(
            Fakes.Accounts(), settings, Fakes.Eraser(), Fakes.Dialog(result: true));

        Assert.Equal(2, viewModel.SelectedAccount!.Id);
    }

    [Fact]
    public void Constructor_WithDeletedAccountSetting_FallsBackToFirst()
    {
        FakeSettingsRepository settings = Fakes.Settings();
        settings.Set(SettingsKeys.DefaultAccountId, "999");
        var viewModel = new SettingsViewModel(
            Fakes.Accounts(), settings, Fakes.Eraser(), Fakes.Dialog(result: true));

        Assert.Equal(1, viewModel.SelectedAccount!.Id);
    }

    [Fact]
    public void Apply_SavesSelectedAccount()
    {
        (SettingsViewModel viewModel, FakeSettingsRepository settings, _, _) = Create();
        viewModel.SelectedAccount = viewModel.Accounts[1]; // «Карта»

        viewModel.ApplyCommand.Execute(null);

        Assert.Equal("2", settings.Get(SettingsKeys.DefaultAccountId));
        Assert.Contains("Карта", viewModel.StatusText);
    }

    [Fact]
    public void EraseAllData_WhenDeclined_DoesNothing()
    {
        (SettingsViewModel viewModel, _, FakeDataEraser eraser, FakeDialogService dialog) = Create();
        dialog.ConfirmResult = false;

        viewModel.EraseAllDataCommand.Execute(null);

        Assert.Equal(0, eraser.Calls);
        Assert.Equal(string.Empty, viewModel.StatusText);
        Assert.Equal(2, viewModel.Accounts.Count);
    }

    [Fact]
    public void EraseAllData_WhenConfirmed_ErasesAndReloadsAccounts()
    {
        (SettingsViewModel viewModel, FakeSettingsRepository settings, FakeDataEraser eraser, _) = Create();
        settings.Set(SettingsKeys.DefaultAccountId, "2");
        viewModel.SelectedAccount = viewModel.Accounts[1];

        viewModel.EraseAllDataCommand.Execute(null);

        Assert.Equal(1, eraser.Calls);
        Assert.Contains("Данные удалены", viewModel.StatusText);
        // Выбор сброшен на первый счёт: настройки больше нет.
        Assert.Equal(1, viewModel.SelectedAccount!.Id);
        Assert.Equal(2, viewModel.Accounts.Count);
    }

    [Fact]
    public void EraseAllData_WhenFileLocked_ShowsReasonInsteadOfCrash()
    {
        (SettingsViewModel viewModel, _, FakeDataEraser eraser, _) = Create();
        eraser.Failure = new IOException("файл занят");

        viewModel.EraseAllDataCommand.Execute(null);

        Assert.Contains("Не удалось удалить данные", viewModel.StatusText);
        Assert.Contains("файл занят", viewModel.StatusText);
    }
}
