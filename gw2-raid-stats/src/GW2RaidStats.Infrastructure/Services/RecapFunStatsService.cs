using LinqToDB;
using LinqToDB.Async;
using GW2RaidStats.Infrastructure.Database;
using GW2RaidStats.Infrastructure.Database.Entities;

namespace GW2RaidStats.Infrastructure.Services;

public class RecapFunStatsService
{
    private readonly RaidStatsDb _db;

    public RecapFunStatsService(RaidStatsDb db)
    {
        _db = db;
    }

    /// <summary>
    /// Every mechanic in the logs, per boss, with how often it happened. With a year, only
    /// that year's logs are counted (and mechanics that didn't happen that year are left out).
    /// </summary>
    public async Task<List<AvailableMechanic>> GetAvailableMechanicsAsync(int? year = null, CancellationToken ct = default)
    {
        var query = _db.MechanicEvents
            .InnerJoin(_db.Encounters, (m, e) => m.EncounterId == e.Id, (m, e) => new { m, e });

        if (year.HasValue)
        {
            var (yearStart, yearEnd) = RecapService.GetYearBounds(year.Value);
            query = query.Where(x => x.e.EncounterTime >= yearStart && x.e.EncounterTime < yearEnd);
        }

        var rows = await query
            .GroupBy(x => new { x.m.MechanicName, x.m.MechanicFullName, x.m.Description, x.e.TriggerId, x.e.BossName })
            .Select(g => new
            {
                g.Key.MechanicName,
                g.Key.MechanicFullName,
                g.Key.Description,
                g.Key.TriggerId,
                g.Key.BossName,
                Count = g.Count()
            })
            .ToListAsync(ct);

        // A boss's name can differ between NM and CM logs; show one name per trigger
        return rows
            .GroupBy(r => new { r.MechanicName, r.TriggerId })
            .Select(g => new AvailableMechanic(
                g.Key.MechanicName,
                g.Select(r => r.MechanicFullName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                g.Select(r => r.Description).FirstOrDefault(d => !string.IsNullOrWhiteSpace(d)),
                g.Sum(r => r.Count),
                g.Key.TriggerId,
                g.OrderByDescending(r => r.Count).First().BossName))
            .OrderByDescending(m => m.Count)
            .ToList();
    }

    /// <summary>
    /// Get all configured fun stats
    /// </summary>
    public async Task<List<RecapFunStatDto>> GetAllAsync(CancellationToken ct = default)
    {
        var stats = await _db.RecapFunStats
            .OrderBy(s => s.DisplayOrder)
            .ThenBy(s => s.CreatedAt)
            .ToListAsync(ct);

        return await ToDtosAsync(stats, ct);
    }

    /// <summary>
    /// Enabled fun stats in a given recap year's lineup, in display order
    /// </summary>
    public async Task<List<RecapFunStatDto>> GetEnabledForYearAsync(int year, CancellationToken ct = default)
    {
        var stats = await _db.RecapFunStats
            .Where(s => s.IsEnabled
                && (s.FromYear == null || s.FromYear <= year)
                && (s.ToYear == null || s.ToYear >= year))
            .OrderBy(s => s.DisplayOrder)
            .ThenBy(s => s.CreatedAt)
            .ToListAsync(ct);

        return await ToDtosAsync(stats, ct);
    }

    /// <summary>
    /// Add a new fun stat
    /// </summary>
    public async Task<RecapFunStatDto> AddAsync(
        string mechanicName,
        string displayTitle,
        string? description,
        bool isPositive,
        int? fromYear,
        int? toYear,
        int? triggerId,
        string? emoji,
        CancellationToken ct = default)
    {
        // Get max display order
        var maxOrder = await _db.RecapFunStats
            .Select(s => (int?)s.DisplayOrder)
            .MaxAsync(ct) ?? -1;

        var entity = new RecapFunStatEntity
        {
            Id = Guid.NewGuid(),
            MechanicName = mechanicName,
            DisplayTitle = displayTitle,
            Description = description,
            IsPositive = isPositive,
            DisplayOrder = maxOrder + 1,
            IsEnabled = true,
            FromYear = fromYear,
            ToYear = toYear,
            TriggerId = triggerId,
            Emoji = string.IsNullOrWhiteSpace(emoji) ? null : emoji.Trim(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        await _db.InsertAsync(entity, token: ct);

        return (await ToDtosAsync(new List<RecapFunStatEntity> { entity }, ct))[0];
    }

    /// <summary>
    /// Update an existing fun stat
    /// </summary>
    public async Task<bool> UpdateAsync(
        Guid id,
        string displayTitle,
        string? description,
        bool isPositive,
        bool isEnabled,
        int? fromYear,
        int? toYear,
        string? emoji,
        string? manualWinner = null,
        string? manualValue = null,
        CancellationToken ct = default)
    {
        var updated = await _db.RecapFunStats
            .Where(s => s.Id == id)
            .Set(s => s.DisplayTitle, displayTitle)
            .Set(s => s.Description, description)
            .Set(s => s.IsPositive, isPositive)
            .Set(s => s.IsEnabled, isEnabled)
            .Set(s => s.FromYear, fromYear)
            .Set(s => s.ToYear, toYear)
            .Set(s => s.Emoji, string.IsNullOrWhiteSpace(emoji) ? null : emoji.Trim())
            .Set(s => s.ManualWinner, string.IsNullOrWhiteSpace(manualWinner) ? null : manualWinner.Trim())
            .Set(s => s.ManualValue, string.IsNullOrWhiteSpace(manualValue) ? null : manualValue.Trim())
            .Set(s => s.UpdatedAt, DateTimeOffset.UtcNow)
            .UpdateAsync(ct);

        return updated > 0;
    }

    /// <summary>
    /// Update display order of fun stats
    /// </summary>
    public async Task UpdateOrderAsync(List<Guid> orderedIds, CancellationToken ct = default)
    {
        for (var i = 0; i < orderedIds.Count; i++)
        {
            var id = orderedIds[i];
            var order = i;
            await _db.RecapFunStats
                .Where(s => s.Id == id)
                .Set(s => s.DisplayOrder, order)
                .Set(s => s.UpdatedAt, DateTimeOffset.UtcNow)
                .UpdateAsync(ct);
        }
    }

    /// <summary>
    /// Remove a fun stat
    /// </summary>
    public async Task<bool> RemoveAsync(Guid id, CancellationToken ct = default)
    {
        var deleted = await _db.RecapFunStats
            .Where(s => s.Id == id)
            .DeleteAsync(ct);

        return deleted > 0;
    }

    private async Task<List<RecapFunStatDto>> ToDtosAsync(List<RecapFunStatEntity> stats, CancellationToken ct)
    {
        // Boss names for stats limited to one boss
        var triggerIds = stats.Where(s => s.TriggerId.HasValue).Select(s => s.TriggerId!.Value).Distinct().ToList();
        var bossNames = triggerIds.Count == 0
            ? new Dictionary<int, string>()
            : (await _db.Encounters
                    .Where(e => triggerIds.Contains(e.TriggerId))
                    .Select(e => new { e.TriggerId, e.BossName })
                    .Distinct()
                    .ToListAsync(ct))
                .GroupBy(e => e.TriggerId)
                .ToDictionary(g => g.Key, g => g.OrderBy(e => e.BossName.Length).First().BossName);

        return stats.Select(s => new RecapFunStatDto(
            s.Id,
            s.MechanicName,
            s.DisplayTitle,
            s.Description,
            s.IsPositive,
            s.DisplayOrder,
            s.IsEnabled,
            s.CreatedAt,
            s.FromYear,
            s.ToYear,
            s.TriggerId,
            s.TriggerId.HasValue ? bossNames.GetValueOrDefault(s.TriggerId.Value) : null,
            s.Emoji,
            s.ManualWinner,
            s.ManualValue
        )).ToList();
    }

    /// <summary>
    /// Get leaderboard for a specific mechanic within a year
    /// </summary>
    public async Task<List<MechanicLeaderboardEntry>> GetMechanicLeaderboardAsync(
        string mechanicName,
        int year,
        HashSet<string> includedAccounts,
        int limit = 10,
        int? triggerId = null,
        CancellationToken ct = default)
    {
        var (yearStart, yearEnd) = RecapService.GetYearBounds(year);

        // Get player IDs for included accounts
        var playerIds = await _db.Players
            .Where(p => includedAccounts.Contains(p.AccountName))
            .Select(p => p.Id)
            .ToListAsync(ct);

        // Check if this mechanic has a known ICD for grouping
        var icd = MechanicIcdHelper.GetIcd(mechanicName);

        var query = _db.MechanicEvents
            .InnerJoin(_db.Encounters, (m, e) => m.EncounterId == e.Id, (m, e) => new { m, e })
            .InnerJoin(_db.Players, (x, p) => x.m.PlayerId == p.Id, (x, p) => new { x.m, x.e, p })
            .Where(x => x.m.MechanicName == mechanicName
                && x.e.EncounterTime >= yearStart
                && x.e.EncounterTime < yearEnd
                && x.m.PlayerId != null
                && playerIds.Contains(x.m.PlayerId.Value));

        if (triggerId.HasValue)
        {
            query = query.Where(x => x.e.TriggerId == triggerId.Value);
        }

        List<MechanicLeaderboardEntry> leaderboard;

        if (icd > 0)
        {
            // Fetch individual events and apply ICD grouping in memory
            var events = await query
                .Select(x => new { x.p.Id, x.p.AccountName, x.m.EncounterId, x.m.EventTimeMs })
                .ToListAsync(ct);

            // Group by player and apply ICD counting within each encounter: event times are
            // relative to the start of the fight, so pooling encounters would merge unrelated hits
            leaderboard = events
                .GroupBy(e => new { e.Id, e.AccountName })
                .Select(g => new MechanicLeaderboardEntry(
                    g.Key.AccountName,
                    g.GroupBy(e => e.EncounterId)
                        .Sum(enc => MechanicIcdHelper.CountWithIcd(enc.Select(e => e.EventTimeMs).ToList(), icd))
                ))
                .OrderByDescending(e => e.Count)
                .Take(limit)
                .ToList();
        }
        else
        {
            // No ICD - use simple count at database level
            leaderboard = await query
                .GroupBy(x => new { x.p.Id, x.p.AccountName })
                .Select(g => new MechanicLeaderboardEntry(
                    g.Key.AccountName,
                    g.Count()
                ))
                .OrderByDescending(e => e.Count)
                .Take(limit)
                .ToListAsync(ct);
        }

        return leaderboard;
    }
}

public record AvailableMechanic(
    string MechanicName,
    string? MechanicFullName,
    string? Description,
    int Count,
    int TriggerId,
    string BossName
);

public record RecapFunStatDto(
    Guid Id,
    string MechanicName,
    string DisplayTitle,
    string? Description,
    bool IsPositive,
    int DisplayOrder,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    int? FromYear,
    int? ToYear,
    int? TriggerId,
    string? BossName,
    string? Emoji,
    string? ManualWinner = null,
    string? ManualValue = null
);

public record MechanicLeaderboardEntry(
    string AccountName,
    int Count
);
