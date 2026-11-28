using Kopilka.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Kopilka.Core.Data;

/// <summary>Настройки поверх EF Core: таблица settings, ключ — первичный.</summary>
public sealed class EfSettingsRepository : ISettingsRepository
{
    private readonly IDbContextFactory<KopilkaDbContext> _contextFactory;

    public EfSettingsRepository(IDbContextFactory<KopilkaDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public string? Get(string key)
    {
        using KopilkaDbContext context = _contextFactory.CreateDbContext();

        return context.Settings
            .AsNoTracking()
            .FirstOrDefault(s => s.Key == key)
            ?.Value;
    }

    public IReadOnlyDictionary<string, string> GetAll()
    {
        using KopilkaDbContext context = _contextFactory.CreateDbContext();

        return context.Settings
            .AsNoTracking()
            .ToDictionary(s => s.Key, s => s.Value);
    }

    public void Set(string key, string value)
    {
        using KopilkaDbContext context = _contextFactory.CreateDbContext();
        Setting? existing = context.Settings.Find(key);
        if (existing is null)
        {
            context.Settings.Add(new Setting { Key = key, Value = value });
        }
        else
        {
            existing.Value = value;
        }

        context.SaveChanges();
    }

    public bool Remove(string key)
    {
        using KopilkaDbContext context = _contextFactory.CreateDbContext();
        Setting? existing = context.Settings.Find(key);
        if (existing is null)
        {
            return false;
        }

        context.Settings.Remove(existing);
        context.SaveChanges();

        return true;
    }
}
