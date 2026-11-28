using Kopilka.Core.Data;
using Kopilka.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kopilka.Core.Tests;

/// <summary>
/// Контракт репозитория настроек: значение хранится без обрезки,
/// длинные тексты не теряются, повторный Set обновляет одну строку.
/// Ключи чистятся в конструкторе: sqlite-фикстура их не сбрасывает.
/// </summary>
public class EfSettingsRepositoryContractTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _fixture;

    public EfSettingsRepositoryContractTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
        _fixture.ResetToSeed();

        var clearing = new EfSettingsRepository(_fixture.ContextFactory);
        foreach (string key in clearing.GetAll().Keys)
        {
            clearing.Remove(key);
        }
    }

    private EfSettingsRepository Repository => new(_fixture.ContextFactory);

    [Fact]
    public void Set_UnicodeValueWithSurroundingSpaces_StoredAndReadVerbatim()
    {
        var repository = Repository;
        const string key = "contract_unicode";
        const string value = "  Привет, мир — ёжик 🦔  ";

        repository.Set(key, value);

        Assert.Equal(value, repository.Get(key));
        Assert.Equal(value, repository.GetAll()[key]);
    }

    [Fact]
    public void Set_LongValue_ReadBackWhole()
    {
        var repository = Repository;
        const string key = "contract_long";
        string value = string.Concat(Enumerable.Repeat("Копилка-настройка-", 512)) + "конец";

        repository.Set(key, value);

        Assert.True(value.Length > 4096);
        Assert.Equal(value, repository.Get(key));
    }

    [Fact]
    public void Set_SameKeyTwice_KeepsSingleRowAndGetAllSeesLatest()
    {
        var repository = Repository;
        const string key = "contract_duplicate";

        repository.Set(key, "первое");
        repository.Set(key, "второе");

        using KopilkaDbContext context = _fixture.ContextFactory.CreateDbContext();
        Assert.Single(context.Settings.Where(s => s.Key == key).ToList());
        Assert.Equal("второе", repository.GetAll()[key]);
    }

    [Fact]
    public void Set_EmptyValue_StoredAsEmptyNotNull()
    {
        var repository = Repository;
        const string key = "contract_empty";

        repository.Set(key, string.Empty);

        Assert.Equal(string.Empty, repository.Get(key));
        Assert.True(repository.GetAll().ContainsKey(key));
    }

    [Fact]
    public void Remove_ExistingKey_ThenGetAllLosesIt()
    {
        var repository = Repository;
        repository.Set(SettingsKeys.DefaultAccountId, "2");

        Assert.True(repository.Remove(SettingsKeys.DefaultAccountId));

        Assert.Null(repository.Get(SettingsKeys.DefaultAccountId));
        Assert.False(repository.GetAll().ContainsKey(SettingsKeys.DefaultAccountId));
    }
}
