using Kopilka.App.Presentation;
using Kopilka.Core.Data;
using Kopilka.Core.Domain;
using Xunit;

namespace Kopilka.App.Tests;

/// <summary>
/// Контракт окна настроек: повторное сохранение без изменений,
/// перечитывание «похудевшего» списка счетов после очистки, пустой
/// статус при отказе и повтор удаления после ошибки.
/// </summary>
public class SettingsViewModelContractTests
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
    public void Apply_TwiceWithoutChanges_StatusStaysSavedAndSingleSetting()
    {
        (SettingsViewModel viewModel, FakeSettingsRepository settings, FakeDataEraser eraser, _) = Create();
        viewModel.SelectedAccount = viewModel.Accounts[1];

        viewModel.ApplyCommand.Execute(null);
        string firstStatus = viewModel.StatusText;
        viewModel.ApplyCommand.Execute(null);

        Assert.Contains("Сохранено", firstStatus);
        Assert.Equal(firstStatus, viewModel.StatusText);
        Assert.Equal("2", settings.Get(SettingsKeys.DefaultAccountId));
        Assert.Single(settings.GetAll());
        Assert.Equal(0, eraser.Calls);
    }

    [Fact]
    public void EraseAllData_ThinnedAccountRepository_ListRereadAndSelectionResetToFirst()
    {
        FakeAccountRepository accounts = Fakes.Accounts();
        var eraser = new ThinningDataEraser(accounts);
        var viewModel = new SettingsViewModel(
            accounts, Fakes.Settings(), eraser, Fakes.Dialog(result: true));
        viewModel.SelectedAccount = viewModel.Accounts[1]; // «Карта»

        viewModel.EraseAllDataCommand.Execute(null);

        Assert.Equal(1, eraser.Calls);
        Assert.Single(viewModel.Accounts);
        Assert.Equal(1, viewModel.Accounts[0].Id);
        Assert.Equal(1, viewModel.SelectedAccount!.Id);
        Assert.Contains("Данные удалены", viewModel.StatusText);
    }

    [Fact]
    public void EraseAllData_Declined_StatusEmptyAndNoEraseCall()
    {
        (SettingsViewModel viewModel, _, FakeDataEraser eraser, FakeDialogService dialog) = Create();
        dialog.ConfirmResult = false;

        viewModel.EraseAllDataCommand.Execute(null);

        Assert.Equal(0, eraser.Calls);
        Assert.Equal(string.Empty, viewModel.StatusText);
        Assert.Equal(2, viewModel.Accounts.Count);
        Assert.Equal(1, viewModel.SelectedAccount!.Id);
    }

    [Fact]
    public void EraseAllData_FailureThenRetry_ShowsReasonThenSucceeds()
    {
        (SettingsViewModel viewModel, _, FakeDataEraser eraser, _) = Create();
        viewModel.SelectedAccount = viewModel.Accounts[1];
        eraser.Failure = new IOException("файл занят");

        viewModel.EraseAllDataCommand.Execute(null);

        Assert.Contains("Не удалось удалить данные", viewModel.StatusText);
        Assert.Contains("файл занят", viewModel.StatusText);
        Assert.Equal(1, eraser.Calls);
        Assert.Equal(2, viewModel.Accounts.Count);
        Assert.Equal(2, viewModel.SelectedAccount!.Id);

        eraser.Failure = null;
        viewModel.EraseAllDataCommand.Execute(null);

        Assert.Contains("Данные удалены", viewModel.StatusText);
        Assert.Equal(2, eraser.Calls);
        Assert.Equal(1, viewModel.SelectedAccount!.Id);
    }

    [Fact]
    public void Constructor_NonNumericSetting_FallsBackToFirstAccount()
    {
        FakeSettingsRepository settings = Fakes.Settings();
        settings.Set(SettingsKeys.DefaultAccountId, "абв");

        var viewModel = new SettingsViewModel(
            Fakes.Accounts(), settings, Fakes.Eraser(), Fakes.Dialog(result: true));

        Assert.Equal(1, viewModel.SelectedAccount!.Id);
    }

    [Fact]
    public void Apply_WithoutSelectedAccount_ShowsChoiceErrorAndDoesNotSave()
    {
        (SettingsViewModel viewModel, FakeSettingsRepository settings, _, _) = Create();
        viewModel.SelectedAccount = null;

        viewModel.ApplyCommand.Execute(null);

        Assert.Equal("Выберите счёт.", viewModel.StatusText);
        Assert.Null(settings.Get(SettingsKeys.DefaultAccountId));
    }

    private sealed class ThinningDataEraser(FakeAccountRepository accounts) : IDataEraser
    {
        public int Calls { get; private set; }

        public void EraseAll()
        {
            Calls++;
            accounts.Delete(2);
        }
    }
}
