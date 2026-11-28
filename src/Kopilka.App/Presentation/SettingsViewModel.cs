using System.Globalization;
using System.IO;
using Kopilka.Core.Data;
using Kopilka.Core.Domain;

namespace Kopilka.App.Presentation;

/// <summary>
/// Окно настроек: счёт по умолчанию для новых транзакций и полное
/// удаление данных. Удаление — только после подтверждения: база
/// стирается и создаётся заново с предустановленными справочниками,
/// окно перечитывает список счетов. Не знает о View.
/// </summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private readonly IAccountRepository _accounts;
    private readonly ISettingsRepository _settings;
    private readonly IDataEraser _eraser;
    private readonly IDialogService _dialogs;

    private IReadOnlyList<AccountPick> _accountOptions = Array.Empty<AccountPick>();
    private AccountPick? _selectedAccount;
    private string _statusText = string.Empty;

    public SettingsViewModel(
        IAccountRepository accounts,
        ISettingsRepository settings,
        IDataEraser eraser,
        IDialogService dialogs)
    {
        _accounts = accounts;
        _settings = settings;
        _eraser = eraser;
        _dialogs = dialogs;

        _accountOptions = accounts.ListAll()
            .Select(a => new AccountPick(a.Id, a.Name))
            .ToList();
        SelectedAccount = _accountOptions.FirstOrDefault(a => a.Id == DefaultAccountId())
            ?? _accountOptions.FirstOrDefault();

        ApplyCommand = new RelayCommand(Apply);
        EraseAllDataCommand = new RelayCommand(EraseAllData);
    }

    /// <summary>Счета, из которых выбирается счёт по умолчанию.</summary>
    public IReadOnlyList<AccountPick> Accounts
    {
        get => _accountOptions;
        private set => SetProperty(ref _accountOptions, value);
    }

    public AccountPick? SelectedAccount
    {
        get => _selectedAccount;
        set => SetProperty(ref _selectedAccount, value);
    }

    /// <summary>Сообщение последней операции.</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public RelayCommand ApplyCommand { get; }

    public RelayCommand EraseAllDataCommand { get; }

    private long? DefaultAccountId()
    {
        string? raw = _settings.Get(SettingsKeys.DefaultAccountId);
        return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id)
            ? id
            : null;
    }

    private void Apply()
    {
        if (SelectedAccount is null)
        {
            StatusText = "Выберите счёт.";
            return;
        }

        _settings.Set(
            SettingsKeys.DefaultAccountId,
            SelectedAccount.Id.ToString(CultureInfo.InvariantCulture));
        StatusText = $"Сохранено: новые транзакции будут на счёт «{SelectedAccount.Name}».";
    }

    private void EraseAllData()
    {
        bool confirmed = _dialogs.Confirm(
            "Удалить все данные",
            "Все транзакции, бюджеты, шаблоны и настройки будут стёрты без возможности " +
            "восстановления. Справочники вернутся к предустановленным. Продолжить?");
        if (!confirmed)
        {
            StatusText = string.Empty;
            return;
        }

        try
        {
            _eraser.EraseAll();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = $"Не удалось удалить данные: {ex.Message}";
            return;
        }

        // База пересоздана с сидом: перечитываем счета и сбрасываем
        // выбор на первый — прежней настройки больше нет.
        Accounts = _accounts.ListAll()
            .Select(a => new AccountPick(a.Id, a.Name))
            .ToList();
        SelectedAccount = Accounts.FirstOrDefault();
        StatusText = "Данные удалены: база пересоздана с предустановленными справочниками.";
    }
}
