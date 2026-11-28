namespace Kopilka.Core.Data;

/// <summary>Полное удаление данных приложения.</summary>
public interface IDataEraser
{
    /// <summary>
    /// Стирает файл базы и создаёт его заново: чистая схема
    /// и предустановленные справочники. Настройки и все записи
    /// пропадают безвозвратно.
    /// </summary>
    void EraseAll();
}
