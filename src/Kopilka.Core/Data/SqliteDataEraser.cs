using Kopilka.Core.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Kopilka.Core.Data;

/// <summary>
/// Очистка данных SQLite: файл базы (вместе с WAL-спутниками) стёрт,
/// пул соединений закрыт — Windows не держит файл, — затем миграции
/// EF создают базу заново с чистым сидом.
/// </summary>
public sealed class SqliteDataEraser : IDataEraser
{
    private readonly IDbContextFactory<KopilkaDbContext> _contextFactory;
    private readonly string _databasePath;

    public SqliteDataEraser(
        IDbContextFactory<KopilkaDbContext> contextFactory,
        AppPaths paths)
    {
        _contextFactory = contextFactory;
        _databasePath = paths.DatabasePath;
    }

    public void EraseAll()
    {
        // Открытые соединения из пула держат файл: закрываем пул
        // до удаления, иначе Windows откажет в доступе.
        SqliteConnection.ClearAllPools();

        foreach (string suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            string path = _databasePath + suffix;
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        // Чистая база: схема, индексы и предустановленные справочники
        // создаются миграцией, как при первом запуске.
        using KopilkaDbContext context = _contextFactory.CreateDbContext();
        context.Database.Migrate();
    }
}
