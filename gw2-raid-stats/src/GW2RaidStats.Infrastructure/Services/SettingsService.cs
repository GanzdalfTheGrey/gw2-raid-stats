using LinqToDB;
using LinqToDB.Async;
using GW2RaidStats.Infrastructure.Database;
using GW2RaidStats.Infrastructure.Database.Entities;

namespace GW2RaidStats.Infrastructure.Services;

public class SettingsService
{
    private readonly RaidStatsDb _db;

    // Setting keys
    public const string AutoIncludeThresholdKey = "auto_include_threshold";
    public const string RecapIncludeAllBossesKey = "recap_include_all_bosses";
    public const string RecapPublishedYearKey = "recap_published_year";
    public const string GuildNameKey = "guild_name";

    // Default values
    public const int DefaultAutoIncludeThreshold = 300;
    public const bool DefaultRecapIncludeAllBosses = false;
    public const string DefaultGuildName = "GW2 Raid Stats";

    public SettingsService(RaidStatsDb db)
    {
        _db = db;
    }

    /// <summary>
    /// Get the auto-include threshold (minimum encounters for auto-inclusion)
    /// </summary>
    public async Task<int> GetAutoIncludeThresholdAsync(CancellationToken ct = default)
    {
        var setting = await _db.Settings
            .Where(s => s.Key == AutoIncludeThresholdKey)
            .FirstOrDefaultAsync(ct);

        if (setting != null && int.TryParse(setting.Value, out var threshold))
        {
            return threshold;
        }

        return DefaultAutoIncludeThreshold;
    }

    /// <summary>
    /// Set the auto-include threshold
    /// </summary>
    public async Task SetAutoIncludeThresholdAsync(int threshold, CancellationToken ct = default)
    {
        var existing = await _db.Settings
            .Where(s => s.Key == AutoIncludeThresholdKey)
            .FirstOrDefaultAsync(ct);

        if (existing != null)
        {
            await _db.Settings
                .Where(s => s.Key == AutoIncludeThresholdKey)
                .Set(s => s.Value, threshold.ToString())
                .Set(s => s.UpdatedAt, DateTimeOffset.UtcNow)
                .UpdateAsync(ct);
        }
        else
        {
            await _db.InsertAsync(new SettingsEntity
            {
                Key = AutoIncludeThresholdKey,
                Value = threshold.ToString(),
                UpdatedAt = DateTimeOffset.UtcNow
            }, token: ct);
        }
    }

    /// <summary>
    /// Get whether recap should include all bosses (ignoring the ignored bosses list)
    /// </summary>
    public async Task<bool> GetRecapIncludeAllBossesAsync(CancellationToken ct = default)
    {
        var setting = await _db.Settings
            .Where(s => s.Key == RecapIncludeAllBossesKey)
            .FirstOrDefaultAsync(ct);

        if (setting != null && bool.TryParse(setting.Value, out var value))
        {
            return value;
        }

        return DefaultRecapIncludeAllBosses;
    }

    /// <summary>
    /// Set whether recap should include all bosses
    /// </summary>
    public async Task SetRecapIncludeAllBossesAsync(bool includeAll, CancellationToken ct = default)
    {
        var existing = await _db.Settings
            .Where(s => s.Key == RecapIncludeAllBossesKey)
            .FirstOrDefaultAsync(ct);

        if (existing != null)
        {
            await _db.Settings
                .Where(s => s.Key == RecapIncludeAllBossesKey)
                .Set(s => s.Value, includeAll.ToString().ToLower())
                .Set(s => s.UpdatedAt, DateTimeOffset.UtcNow)
                .UpdateAsync(ct);
        }
        else
        {
            await _db.InsertAsync(new SettingsEntity
            {
                Key = RecapIncludeAllBossesKey,
                Value = includeAll.ToString().ToLower(),
                UpdatedAt = DateTimeOffset.UtcNow
            }, token: ct);
        }
    }

    /// <summary>
    /// Get the guild name
    /// </summary>
    public async Task<string> GetGuildNameAsync(CancellationToken ct = default)
    {
        var setting = await _db.Settings
            .Where(s => s.Key == GuildNameKey)
            .FirstOrDefaultAsync(ct);

        return setting?.Value ?? DefaultGuildName;
    }

    /// <summary>
    /// Set the guild name
    /// </summary>
    public async Task SetGuildNameAsync(string guildName, CancellationToken ct = default)
    {
        var existing = await _db.Settings
            .Where(s => s.Key == GuildNameKey)
            .FirstOrDefaultAsync(ct);

        if (existing != null)
        {
            await _db.Settings
                .Where(s => s.Key == GuildNameKey)
                .Set(s => s.Value, guildName)
                .Set(s => s.UpdatedAt, DateTimeOffset.UtcNow)
                .UpdateAsync(ct);
        }
        else
        {
            await _db.InsertAsync(new SettingsEntity
            {
                Key = GuildNameKey,
                Value = guildName,
                UpdatedAt = DateTimeOffset.UtcNow
            }, token: ct);
        }
    }

    /// <summary>
    /// Get a setting value by key
    /// </summary>
    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        var setting = await _db.Settings
            .Where(s => s.Key == key)
            .FirstOrDefaultAsync(ct);

        return setting?.Value;
    }

    /// <summary>
    /// Set a setting value
    /// </summary>
    public async Task SetAsync(string key, string value, CancellationToken ct = default)
    {
        var existing = await _db.Settings
            .Where(s => s.Key == key)
            .FirstOrDefaultAsync(ct);

        if (existing != null)
        {
            await _db.Settings
                .Where(s => s.Key == key)
                .Set(s => s.Value, value)
                .Set(s => s.UpdatedAt, DateTimeOffset.UtcNow)
                .UpdateAsync(ct);
        }
        else
        {
            await _db.InsertAsync(new SettingsEntity
            {
                Key = key,
                Value = value,
                UpdatedAt = DateTimeOffset.UtcNow
            }, token: ct);
        }
    }

    private static string RecapExcludedAccountsKey(int year) => $"recap_excluded_accounts_{year}";

    /// <summary>
    /// Accounts left out of one year's recap (e.g. members who stopped raiding), on top of the
    /// usual guild member rules.
    /// </summary>
    public async Task<HashSet<string>> GetRecapExcludedAccountsAsync(int year, CancellationToken ct = default)
    {
        var value = await GetAsync(RecapExcludedAccountsKey(year), ct);
        return new HashSet<string>(
            (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.OrdinalIgnoreCase);
    }

    public Task SetRecapExcludedAccountsAsync(int year, IEnumerable<string> accounts, CancellationToken ct = default) =>
        SetAsync(RecapExcludedAccountsKey(year),
            string.Join(",", accounts.Select(a => a.Trim()).Where(a => a.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)),
            ct);

    /// <summary>
    /// The current-year recap an admin has published early (before the year is over), or null.
    /// </summary>
    public async Task<int?> GetRecapPublishedYearAsync(CancellationToken ct = default)
    {
        var setting = await _db.Settings
            .Where(s => s.Key == RecapPublishedYearKey)
            .FirstOrDefaultAsync(ct);

        return setting != null && int.TryParse(setting.Value, out var year) ? year : null;
    }

    /// <summary>
    /// Publish (year) or unpublish (null) the current-year recap.
    /// </summary>
    public async Task SetRecapPublishedYearAsync(int? year, CancellationToken ct = default)
    {
        var value = year?.ToString() ?? "";
        var updated = await _db.Settings
            .Where(s => s.Key == RecapPublishedYearKey)
            .Set(s => s.Value, value)
            .Set(s => s.UpdatedAt, DateTimeOffset.UtcNow)
            .UpdateAsync(ct);

        if (updated == 0)
        {
            await _db.InsertAsync(new SettingsEntity
            {
                Key = RecapPublishedYearKey,
                Value = value,
                UpdatedAt = DateTimeOffset.UtcNow
            }, token: ct);
        }
    }
}
