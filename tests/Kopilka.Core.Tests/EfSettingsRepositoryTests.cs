using Kopilka.Core.Data;
using Kopilka.Core.Domain;
using Xunit;

namespace Kopilka.Core.Tests;

/// <summary>
/// Репозиторий настроек на реальной SQLite-базе: сохранение,
/// обновление, удаление, словарь целиком.
/// </summary>
public class EfSettingsRepositoryTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _fixture;

    public EfSettingsRepositoryTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
        _fixture.ResetToSeed();
        // Настройки — часть пользовательских данных: чистим перед
        // каждым тестом, чтобы тесты не зависели друг от друга.
        var clearing = new EfSettingsRepository(_fixture.ContextFactory);
        foreach (string key in clearing.GetAll().Keys)
        {
            clearing.Remove(key);
        }
    }

    private EfSettingsRepository Repository => new(_fixture.ContextFactory);

    [Fact]
    public void Get_UnknownKey_ReturnsNull()
    {
        Assert.Null(Repository.Get("нет-такого-ключа"));
    }

    [Fact]
    public void Set_NewKey_IsReadBack()
    {
        var repository = Repository;

        repository.Set(SettingsKeys.DefaultAccountId, "2");

        Assert.Equal("2", repository.Get(SettingsKeys.DefaultAccountId));
    }

    [Fact]
    public void Set_ExistingKey_UpdatesWithoutDuplicate()
    {
        var repository = Repository;
        repository.Set("test_key", "первое");

        repository.Set("test_key", "второе");

        Assert.Equal("второе", repository.Get("test_key"));
        Assert.Single(repository.GetAll());
    }

    [Fact]
    public void Remove_Existing_ReturnsTrue()
    {
        var repository = Repository;
        repository.Set("test_key", "значение");

        Assert.True(repository.Remove("test_key"));
        Assert.Null(repository.Get("test_key"));
        Assert.False(repository.Remove("test_key"));
    }

    [Fact]
    public void GetAll_ReturnsDictionary()
    {
        var repository = Repository;
        repository.Set("test_key", "1");
        repository.Set(SettingsKeys.DefaultAccountId, "2");

        IReadOnlyDictionary<string, string> all = repository.GetAll();

        Assert.Equal(2, all.Count);
        Assert.Equal("1", all["test_key"]);
        Assert.Equal("2", all[SettingsKeys.DefaultAccountId]);
    }
}
