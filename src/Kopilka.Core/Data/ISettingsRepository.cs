namespace Kopilka.Core.Data;

/// <summary>Доступ к настройкам вида «ключ—значение».</summary>
public interface ISettingsRepository
{
    /// <summary>Значение ключа или null, если он не задан.</summary>
    string? Get(string key);

    /// <summary>Все настройки одним словарём.</summary>
    IReadOnlyDictionary<string, string> GetAll();

    /// <summary>Сохраняет значение: ключ есть — обновляется, нет — создаётся.</summary>
    void Set(string key, string value);

    /// <summary>Удаляет ключ. Возвращает false, если его не было.</summary>
    bool Remove(string key);
}
