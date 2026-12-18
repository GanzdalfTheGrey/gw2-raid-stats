using System.Text.Json;
using LinqToDB;
using LinqToDB.Async;
using GW2RaidStats.Infrastructure.Database;

namespace GW2RaidStats.Infrastructure.Services;

public class RecapService
{
    private readonly RaidStatsDb _db;
    private readonly IncludedPlayerService _includedPlayerService;
    private readonly IgnoredBossService _ignoredBossService;
    private readonly SettingsService _settingsService;
    private readonly RecapFunStatsService _funStatsService;

    public RecapService(
        RaidStatsDb db,
        IncludedPlayerService includedPlayerService,
        IgnoredBossService ignoredBossService,
        SettingsService settingsService,
        RecapFunStatsService funStatsService)
    {
        _db = db;
        _includedPlayerService = includedPlayerService;
        _ignoredBossService = ignoredBossService;
        _settingsService = settingsService;
        _funStatsService = funStatsService;
    }

    private static string GetBaseClass(string profession) => ProfessionHelper.GetBaseClass(profession);

    /// <summary>
    /// From 2026 a recap year runs from midnight Jan 1 to midnight Jan 1 in the guild's time zone,
    /// so a New Year's Eve raid night (which runs past midnight UTC) stays in the year it belongs to.
    /// Earlier years keep their original UTC boundaries so their published recaps don't change.
    /// </summary>
    internal static (DateTimeOffset Start, DateTimeOffset End) GetYearBounds(int year)
    {
        if (year < 2026)
        {
            var utcStart = new DateTimeOffset(year, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return (utcStart, utcStart.AddYears(1));
        }

        static DateTimeOffset LocalMidnight(int y)
        {
            var local = new DateTime(y, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
            return new DateTimeOffset(local, HtcmProgService.SessionTimeZone.GetUtcOffset(local));
        }

        return (LocalMidnight(year), LocalMidnight(year + 1));
    }

    public Task<YearlyRecap> GetYearlyRecapAsync(int year, CancellationToken ct = default) =>
        BuildYearlyRecapAsync(year, ct);

    /// <summary>
    /// The recap as JSON, with account names (Name.1234) swapped for the gamer names admins
    /// have set, everywhere: award winners, duos, lists, fun facts. Account names always end in
    /// ".1234", so a plain text swap can't hit anything else.
    /// </summary>
    public async Task<string> GetYearlyRecapJsonAsync(int year, JsonSerializerOptions options, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(await BuildYearlyRecapAsync(year, ct), options);

        var names = await _db.Players
            .Where(p => p.DisplayName != null && p.DisplayName != "")
            .Select(p => new { p.AccountName, p.DisplayName })
            .ToListAsync(ct);
        foreach (var n in names.OrderByDescending(n => n.AccountName.Length))
        {
            // Compare in the serializer's escaped form so names with quotes or unicode still match
            var from = JsonSerializer.Serialize(n.AccountName, options)[1..^1];
            var to = JsonSerializer.Serialize(n.DisplayName!, options)[1..^1];
            json = json.Replace(from, to, StringComparison.Ordinal);
        }
        return json;
    }

    /// <summary>The guild members in a year's recap, with their gamer names (if set).</summary>
    public async Task<List<RecapGamerName>> GetGamerNamesAsync(int year, CancellationToken ct = default)
    {
        var accounts = await _includedPlayerService.GetIncludedAccountNamesAsync(ct);
        accounts.ExceptWith(await _settingsService.GetRecapExcludedAccountsAsync(year, ct));
        var players = await _db.Players
            .Where(p => accounts.Contains(p.AccountName))
            .Select(p => new RecapGamerName(p.AccountName, p.DisplayName))
            .ToListAsync(ct);
        return players.OrderBy(p => p.AccountName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Sets (or clears, when blank) gamer names by account name.</summary>
    public async Task SetGamerNamesAsync(IEnumerable<RecapGamerName> names, CancellationToken ct = default)
    {
        foreach (var n in names)
        {
            var display = string.IsNullOrWhiteSpace(n.DisplayName) ? null : n.DisplayName.Trim();
            await _db.Players
                .Where(p => p.AccountName == n.AccountName)
                .Set(p => p.DisplayName, display)
                .UpdateAsync(ct);
        }
    }

    private async Task<YearlyRecap> BuildYearlyRecapAsync(int year, CancellationToken ct)
    {
        var (yearStart, yearEnd) = GetYearBounds(year);

        // Get included players and check boss filter setting
        var includedAccounts = await _includedPlayerService.GetIncludedAccountNamesAsync(ct);
        includedAccounts.ExceptWith(await _settingsService.GetRecapExcludedAccountsAsync(year, ct));
        var includeAllBosses = await _settingsService.GetRecapIncludeAllBossesAsync(ct);
        var ignoredBosses = includeAllBosses
            ? new HashSet<(int, bool)>()
            : await _ignoredBossService.GetIgnoredKeysAsync(ct);

        // Get all encounters for the year
        var allEncounters = await _db.Encounters
            .Where(e => e.EncounterTime >= yearStart && e.EncounterTime < yearEnd)
            .ToListAsync(ct);

        // Filter out ignored bosses (unless includeAllBosses is true)
        var encounters = allEncounters
            .Where(e => !ignoredBosses.Contains((e.TriggerId, e.IsCM)))
            .ToList();

        if (encounters.Count == 0)
        {
            return new YearlyRecap(year, IsEmpty: true);
        }

        // Get player encounters for included players only
        var playerIds = await _db.Players
            .Where(p => includedAccounts.Contains(p.AccountName))
            .Select(p => p.Id)
            .ToListAsync(ct);

        var encounterIds = encounters.Select(e => e.Id).ToList();

        var playerEncounters = await _db.PlayerEncounters
            .Where(pe => encounterIds.Contains(pe.EncounterId) && playerIds.Contains(pe.PlayerId))
            .InnerJoin(_db.Encounters, (pe, e) => pe.EncounterId == e.Id, (pe, e) => new { pe, e })
            .InnerJoin(_db.Players, (x, p) => x.pe.PlayerId == p.Id, (x, p) => new { x.pe, x.e, p })
            .Select(x => new
            {
                x.pe.Id,
                x.pe.PlayerId,
                x.pe.EncounterId,
                x.pe.Profession,
                x.pe.Dps,
                x.pe.Deaths,
                x.pe.Damage,
                x.pe.BreakbarDamage,
                x.pe.Resurrects,
                x.pe.DamageTaken,
                x.pe.Downs,
                x.pe.CondiCleanse,
                x.pe.BoonStrips,
                x.pe.Healing,
                x.pe.StackDistance,
                x.pe.Role,
                x.pe.SquadGroup,
                x.pe.ResurrectTime,
                x.pe.DownDurationMs,
                x.pe.DeathDurationMs,
                x.e.BossName,
                x.e.TriggerId,
                x.e.IsCM,
                x.e.Success,
                x.e.DurationMs,
                x.e.EncounterTime,
                x.p.AccountName
            })
            .ToListAsync(ct);

        // Total stats
        var totalEncounters = encounters.Count;
        var totalKills = encounters.Count(e => e.Success);
        var totalWipes = totalEncounters - totalKills;
        var successRate = totalEncounters > 0 ? (decimal)totalKills / totalEncounters * 100 : 0;

        // Time raided (sum of encounter durations in hours)
        var totalDurationMs = encounters.Sum(e => (long)e.DurationMs);
        var hoursRaided = totalDurationMs / 3600000.0;

        // Most killed boss
        var bossKills = encounters
            .Where(e => e.Success)
            .GroupBy(e => new { e.BossName, e.IsCM })
            .Select(g => new BossKillStat(g.Key.BossName, g.Key.IsCM, g.Count()))
            .OrderByDescending(b => b.Kills)
            .ToList();
        var mostKilledBoss = bossKills.FirstOrDefault();

        // Most wiped boss
        var bossWipes = encounters
            .Where(e => !e.Success)
            .GroupBy(e => new { e.BossName, e.IsCM })
            .Select(g => new BossWipeStat(g.Key.BossName, g.Key.IsCM, g.Count()))
            .OrderByDescending(b => b.Wipes)
            .ToList();
        var mostWipedBoss = bossWipes.FirstOrDefault();

        // Most attempted bosses (total attempts with clear count)
        var mostAttemptedBosses = encounters
            .GroupBy(e => new { e.BossName, e.IsCM })
            .Select(g => new BossAttemptStat(
                g.Key.BossName,
                g.Key.IsCM,
                g.Count(),
                g.Count(e => e.Success)))
            .OrderByDescending(b => b.Attempts)
            .Take(5)
            .ToList();

        // Most played subclass (elite spec) across all included players
        var subclassPlays = playerEncounters
            .GroupBy(pe => pe.Profession)
            .Select(g => new ClassPlayStat(g.Key, g.Count()))
            .OrderByDescending(c => c.Count)
            .ToList();
        var favoriteSubclass = subclassPlays.FirstOrDefault();

        // Most played base class (Mesmer, Guardian, etc)
        var baseClassPlays = playerEncounters
            .GroupBy(pe => GetBaseClass(pe.Profession))
            .Select(g => new ClassPlayStat(g.Key, g.Count()))
            .OrderByDescending(c => c.Count)
            .ToList();
        var favoriteBaseClass = baseClassPlays.FirstOrDefault();

        // Top DPS performance
        var topDpsPerformance = playerEncounters
            .Where(pe => pe.Success)
            .OrderByDescending(pe => pe.Dps)
            .Take(1)
            .Select(pe => new TopDpsPerformance(
                pe.AccountName,
                pe.BossName,
                pe.IsCM,
                pe.Dps,
                pe.Profession,
                pe.EncounterTime
            ))
            .FirstOrDefault();

        // Total deaths
        var totalDeaths = playerEncounters.Sum(pe => pe.Deaths);

        // Player with most deaths
        var deathsByPlayer = playerEncounters
            .GroupBy(pe => pe.AccountName)
            .Select(g => new PlayerDeathStat(g.Key, g.Sum(pe => pe.Deaths)))
            .OrderByDescending(p => p.Deaths)
            .ToList();
        var mostDeathsPlayer = deathsByPlayer.FirstOrDefault();

        // Total damage done
        var totalDamage = playerEncounters.Sum(pe => pe.Damage);

        // Top 5 players by damage
        var topDamagePlayers = playerEncounters
            .GroupBy(pe => pe.AccountName)
            .Select(g => new PlayerDamageStat(g.Key, g.Sum(pe => pe.Damage)))
            .OrderByDescending(p => p.Damage)
            .Take(5)
            .ToList();

        // Total breakbar damage
        var totalBreakbarDamage = playerEncounters.Sum(pe => pe.BreakbarDamage ?? 0);

        // Top 5 players by breakbar damage
        var topBreakbarPlayers = playerEncounters
            .GroupBy(pe => pe.AccountName)
            .Select(g => new PlayerBreakbarStat(g.Key, g.Sum(pe => pe.BreakbarDamage ?? 0)))
            .OrderByDescending(p => p.BreakbarDamage)
            .Take(5)
            .ToList();

        // Total damage taken
        var totalDamageTaken = playerEncounters.Sum(pe => pe.DamageTaken);

        // Top 5 players by damage taken
        var topDamageTakenPlayers = playerEncounters
            .GroupBy(pe => pe.AccountName)
            .Select(g => new PlayerDamageTakenStat(g.Key, g.Sum(pe => pe.DamageTaken)))
            .OrderByDescending(p => p.DamageTaken)
            .Take(5)
            .ToList();

        // Clutch saves (most resurrects)
        var totalResurrects = playerEncounters.Sum(pe => pe.Resurrects);
        var clutchSavesPlayer = playerEncounters
            .GroupBy(pe => pe.AccountName)
            .Select(g => new PlayerResurrectStat(g.Key, g.Sum(pe => pe.Resurrects)))
            .OrderByDescending(p => p.Resurrects)
            .FirstOrDefault();

        // Most diverse player (played most different specs)
        var mostDiversePlayer = playerEncounters
            .GroupBy(pe => pe.AccountName)
            .Select(g => new PlayerDiversityStat(
                g.Key,
                g.Select(pe => pe.Profession).Distinct().Count(),
                g.Select(pe => pe.Profession).Distinct().ToList()))
            .OrderByDescending(p => p.UniqueSpecs)
            .FirstOrDefault();

        // Unique players that participated
        var uniquePlayers = playerEncounters.Select(pe => pe.AccountName).Distinct().Count();

        // First encounter of the year
        var firstEncounter = encounters.OrderBy(e => e.EncounterTime).FirstOrDefault();
        var lastEncounter = encounters.OrderByDescending(e => e.EncounterTime).FirstOrDefault();

        // Longest fight
        var longestFight = encounters.OrderByDescending(e => e.DurationMs).FirstOrDefault();

        // Fun facts
        var funFacts = GenerateFunFacts(
            hoursRaided,
            totalDeaths,
            totalKills,
            totalWipes,
            uniquePlayers
        );

        // Get fun stats (mechanic-based achievements)
        var (funStatsAchievements, funStatAwards) = await GetFunStatsAchievementsAsync(year, includedAccounts, ct);

        // ----- 2026 story sections -----
        // Kills where a player was busy with a job (pylon, kiting, tank…), from the mechanics they triggered
        var jobTriggers = RecapStoryBuilder.JobRules.Select(r => r.TriggerId).ToHashSet();
        var jobs = await GetJobsAsync(encounters.Where(e => jobTriggers.Contains(e.TriggerId)).Select(e => e.Id).ToList(), ct);

        var rows = playerEncounters
            .Select(pe => new RecapPlayerRow(
                pe.AccountName, pe.EncounterId, pe.Profession, pe.Dps, pe.Damage, pe.Deaths, pe.Downs,
                pe.DamageTaken, pe.Resurrects, pe.CondiCleanse, pe.BoonStrips, pe.Healing,
                pe.BreakbarDamage ?? 0, pe.StackDistance, pe.Role, pe.Success, pe.EncounterTime, pe.SquadGroup,
                pe.ResurrectTime,
                // Logs imported with older Elite Insights versions stored this 1000× too big
                // (see migration 039); a downed time longer than the fight is one of those
                pe.DownDurationMs > pe.DurationMs ? pe.DownDurationMs / 1000 : pe.DownDurationMs,
                pe.TriggerId,
                pe.IsCM,
                pe.DurationMs,
                // Same 1000× problem as downed time on older logs
                pe.DeathDurationMs > pe.DurationMs ? pe.DeathDurationMs / 1000 : pe.DeathDurationMs,
                jobs.GetValueOrDefault((pe.EncounterId, pe.PlayerId))))
            .ToList();

        var calendar = RecapStoryBuilder.BuildCalendar(encounters);
        var killedBeforeYear = (await _db.Encounters
                .Where(e => e.Success && e.EncounterTime < yearStart)
                .Select(e => new { e.TriggerId, e.IsCM, e.IsLegendaryCM })
                .Distinct()
                .ToListAsync(ct))
            .Select(k => (k.TriggerId, k.IsCM, k.IsLegendaryCM))
            .ToHashSet();

        var awards = RecapStoryBuilder.BuildAwards(rows, totalEncounters);
        awards.AddRange(funStatAwards);

        var previousYear = await GetYearComparisonAsync(year - 1, playerIds, ignoredBosses, ct);
        var prog = await GetProgYearRecapAsync(year, yearStart, yearEnd, includedAccounts, ct);
        var toots = await GetTootsAsync(yearStart, yearEnd, playerIds, ct);

        return new YearlyRecap(
            Year: year,
            IsEmpty: false,
            TotalEncounters: totalEncounters,
            TotalKills: totalKills,
            TotalWipes: totalWipes,
            SuccessRate: successRate,
            HoursRaided: hoursRaided,
            UniqueRaiders: uniquePlayers,
            TotalDeaths: totalDeaths,
            TotalDamage: totalDamage,
            TotalBreakbarDamage: totalBreakbarDamage,
            MostKilledBoss: mostKilledBoss,
            MostWipedBoss: mostWipedBoss,
            MostAttemptedBosses: mostAttemptedBosses,
            FavoriteBaseClass: favoriteBaseClass,
            FavoriteSubclass: favoriteSubclass,
            TopDpsPerformance: topDpsPerformance,
            MostDeathsPlayer: mostDeathsPlayer,
            TopDamagePlayers: topDamagePlayers,
            TopBreakbarPlayers: topBreakbarPlayers,
            TotalDamageTaken: totalDamageTaken,
            TopDamageTakenPlayers: topDamageTakenPlayers,
            TotalResurrects: totalResurrects,
            ClutchSavesPlayer: clutchSavesPlayer,
            MostDiversePlayer: mostDiversePlayer,
            FirstEncounter: firstEncounter != null ? new EncounterSnapshot(firstEncounter.BossName, firstEncounter.IsCM, firstEncounter.Success, firstEncounter.EncounterTime) : null,
            LastEncounter: lastEncounter != null ? new EncounterSnapshot(lastEncounter.BossName, lastEncounter.IsCM, lastEncounter.Success, lastEncounter.EncounterTime) : null,
            LongestFight: longestFight != null ? new LongestFightStat(longestFight.BossName, longestFight.IsCM, longestFight.DurationMs / 1000.0) : null,
            TopBaseClasses: baseClassPlays.Take(5).ToList(),
            TopSubclasses: subclassPlays.Take(5).ToList(),
            FunFacts: funFacts,
            FunStatsAchievements: funStatsAchievements,
            RaidNights: calendar.Count,
            RaidCalendar: calendar,
            BiggestNight: RecapStoryBuilder.BuildBiggestNight(encounters, rows),
            BusiestMonth: RecapStoryBuilder.BuildBusiestMonth(encounters),
            FirstKills: RecapStoryBuilder.BuildFirstKills(encounters, killedBeforeYear),
            PreviousYear: previousYear,
            Awards: awards,
            Prog: prog,
            Toots: toots
        );
    }

    /// <summary>
    /// The year's record toots (see <see cref="RecapStoryBuilder.BuildToots"/>). Reads every
    /// guild kill up to the end of the year, since earlier years set the records to beat.
    /// </summary>
    private async Task<RecapToots?> GetTootsAsync(
        DateTimeOffset yearStart, DateTimeOffset yearEnd, List<Guid> playerIds, CancellationToken ct)
    {
        var kills = (await _db.PlayerEncounters
                .Where(pe => playerIds.Contains(pe.PlayerId))
                .InnerJoin(_db.Encounters, (pe, e) => pe.EncounterId == e.Id, (pe, e) => new { pe, e })
                .Where(x => x.e.Success && x.e.EncounterTime < yearEnd)
                .InnerJoin(_db.Players, (x, p) => x.pe.PlayerId == p.Id, (x, p) => new
                {
                    x.e.TriggerId,
                    x.e.IsCM,
                    x.e.BossName,
                    x.e.EncounterTime,
                    p.AccountName,
                    x.pe.Dps,
                    x.pe.QuicknessGeneration,
                    x.pe.AlacracityGeneration,
                    x.pe.HealingPowerStat
                })
                .ToListAsync(ct))
            .Where(k => LeaderboardService.IsLeaderboardEncounter(k.BossName))
            .Select(k => new RecapKillRow(
                k.TriggerId,
                k.IsCM,
                HtcmProgService.GetSessionDate(k.EncounterTime),
                k.AccountName,
                k.Dps,
                (k.QuicknessGeneration ?? 0) >= LeaderboardService.BoonSupportThreshold
                    || (k.AlacracityGeneration ?? 0) >= LeaderboardService.BoonSupportThreshold,
                k.HealingPowerStat >= LeaderboardService.HealerStatThreshold))
            .ToList();

        var patchStarts = (await _db.LeaderboardPatches
                .Where(p => p.StartDate < yearEnd)
                .Select(p => p.StartDate)
                .ToListAsync(ct))
            .Select(HtcmProgService.GetSessionDate)
            .ToList();

        return RecapStoryBuilder.BuildToots(kills,
            HtcmProgService.GetSessionDate(yearStart), HtcmProgService.GetSessionDate(yearEnd.AddTicks(-1)), patchStarts);
    }

    private async Task<(List<FunStatAchievement> Achievements, List<RecapAward> Awards)> GetFunStatsAchievementsAsync(
        int year,
        HashSet<string> includedAccounts,
        CancellationToken ct)
    {
        var achievements = new List<FunStatAchievement>();
        var awards = new List<RecapAward>();

        // Get the enabled fun stats in this year's lineup
        var enabledStats = await _funStatsService.GetEnabledForYearAsync(year, ct);

        foreach (var stat in enabledStats)
        {
            // Hand-picked award: no mechanic to count
            if (!string.IsNullOrWhiteSpace(stat.ManualWinner))
            {
                awards.Add(new RecapAward(
                    stat.DisplayTitle,
                    stat.Emoji ?? (stat.IsPositive ? "🏆" : "🤡"),
                    stat.Description ?? stat.DisplayTitle,
                    stat.IsPositive,
                    stat.ManualWinner,
                    stat.ManualValue ?? "∞",
                    null,
                    null));
                continue;
            }

            // Get top player for this mechanic
            var leaderboard = await _funStatsService.GetMechanicLeaderboardAsync(
                stat.MechanicName,
                year,
                includedAccounts,
                limit: 2,
                triggerId: stat.TriggerId,
                ct: ct);

            var winner = leaderboard.FirstOrDefault();
            var runnerUp = leaderboard.Skip(1).FirstOrDefault(r => r.Count > 0);
            if (winner != null && winner.Count > 0)
            {
                achievements.Add(new FunStatAchievement(
                    stat.DisplayTitle,
                    stat.Description,
                    stat.MechanicName,
                    stat.IsPositive,
                    winner.AccountName,
                    winner.Count
                ));
                // EI short names ("Lckt", "Shield.C") read badly on a card; the description says what it was
                var where = stat.BossName != null ? $" on {stat.BossName}" : "";
                awards.Add(new RecapAward(
                    stat.DisplayTitle,
                    stat.Emoji ?? (stat.IsPositive ? "🏆" : "🤡"),
                    stat.Description ?? stat.MechanicName,
                    stat.IsPositive,
                    winner.AccountName,
                    $"{winner.Count:N0} {(winner.Count == 1 ? "time" : "times")}{where}",
                    runnerUp?.AccountName,
                    runnerUp != null ? $"{runnerUp.Count:N0} {(runnerUp.Count == 1 ? "time" : "times")}{where}" : null));
            }
        }

        return (achievements, awards);
    }

    /// <summary>
    /// Headline numbers for another year, used for the "vs last year" slide. Null when that
    /// year has no encounters.
    /// </summary>
    private async Task<RecapYearComparison?> GetYearComparisonAsync(
        int year,
        List<Guid> playerIds,
        HashSet<(int, bool)> ignoredBosses,
        CancellationToken ct)
    {
        var (start, end) = GetYearBounds(year);

        var encounters = (await _db.Encounters
                .Where(e => e.EncounterTime >= start && e.EncounterTime < end)
                .Select(e => new { e.Id, e.TriggerId, e.IsCM, e.Success, e.DurationMs, e.EncounterTime })
                .ToListAsync(ct))
            .Where(e => !ignoredBosses.Contains((e.TriggerId, e.IsCM)))
            .ToList();

        if (encounters.Count == 0) return null;

        var ids = encounters.Select(e => e.Id).ToList();
        var players = await _db.PlayerEncounters
            .Where(pe => ids.Contains(pe.EncounterId) && playerIds.Contains(pe.PlayerId))
            .Select(pe => new { pe.PlayerId, pe.Deaths })
            .ToListAsync(ct);

        return new RecapYearComparison(
            year,
            encounters.Count,
            encounters.Count(e => e.Success),
            encounters.Sum(e => (long)e.DurationMs) / 3600000.0,
            encounters.Select(e => HtcmProgService.GetSessionDate(e.EncounterTime)).Distinct().Count(),
            players.Sum(p => p.Deaths),
            players.Select(p => p.PlayerId).Distinct().Count());
    }

    // ----- Progression boss chapter -----

    /// <summary>
    /// The CM the guild was progging in each recap year. Each one gets its own chapter;
    /// years without an entry have no progression chapter.
    /// </summary>
    private static readonly Dictionary<int, ProgBoss> ProgBossByYear = new()
    {
        [2025] = new ProgBoss(
            Key: "decima",
            BossName: "Godsquall Decima (CM)",
            ChapterTitle: "Into the Storm",
            ChapterSubtitle: "Godsquall Decima CM: the prog",
            Theme: "storm",
            KillLine: "Decima is down. The storm has passed.",
            ShameLead: "The storm's favourite ways to kill you"),
        [2026] = new ProgBoss(
            Key: "htcm",
            BossName: "Harvest Temple CM",
            ChapterTitle: "Into the Void",
            ChapterSubtitle: "Harvest Temple CM: the prog",
            Theme: "void",
            KillLine: "Soo-Won is down. The void is quiet.",
            ShameLead: "The void's favourite ways to kill you",
            DeathTallyLead: "On the void's menu",
            DeathTally:
            [
                new("🦖", "Fed to Primordus", ["Primordus Jaws"]),
                new("🐝", "Stung by the bees", ["Heart Bees"]),
                new("🌀", "Lost in a void pool", ["Void Pool", "Soo-Won Void Pool", "Kralkatorrik Void Pool"]),
                new("🐍", "Mordremoth's shockwave", ["Mordremoth Shockwave"]),
                new("🌊", "Swept away by Soo-Won", ["Soo-Won Tsunami"]),
                new("😱", "Zhaitan's scream", ["Zhaitan Scream"]),
                new("❄️", "Jormag's breath", ["Jormag Breath"]),
                new("🟢", "Drowned in goop", ["Heart Goop"]),
            ]),
    };

    private const int DecimaNmTriggerId = 26774;
    private const int GodsquallDecimaTriggerId = 26867;

    // HTCM milestones in fight order, on the 0-100 progress scale (canonical phase index / 10).
    // Giants uses the per-giant phase name so pulls parsed by older EI versions still count.
    private static readonly (string Label, double Progress)[] HtcmMilestones =
        new (string Label, string Phase)[]
        {
            ("Jormag", "Jormag"),
            ("Primordus", "Primordus"),
            ("Kralkatorrik", "Kralkatorrik"),
            ("Void Time Caster", "Void Time Caster"),
            ("Mordremoth", "Mordremoth"),
            ("Giants", "Void Giant 1"),
            ("Zhaitan", "Zhaitan"),
            ("Void Saltspray Dragon", "Void Saltspray Dragon"),
            ("Soo-Won", "Soo-Won 1"),
            ("Void Amalgamate", "Void Amalgamate"),
            ("Soo-Won (final phase)", "Soo-Won 2"),
        }
        .Select(m => (m.Label, HtcmProgService.GetCanonicalPhaseIndex(m.Phase) / 10.0))
        .ToArray();

    // Decima is one boss bar, so progress is simply how much of her health was burned.
    private static readonly (string Label, double Progress)[] DecimaMilestones =
    {
        ("Below 75% HP", 25),
        ("Below 50% HP", 50),
        ("Below 25% HP", 75),
        ("Below 10% HP", 90),
    };

    private static readonly List<ProgChartGuide> HtcmGuides = new()
    {
        // Each dragon is a sixth of the fight's health
        new("Primordus down", 100.0 / 3), new("Kralkatorrik down", 50), new("Mordremoth down", 200.0 / 3), new("Zhaitan down", 500.0 / 6), new("Kill", 100),
    };

    private static readonly List<ProgChartGuide> DecimaGuides = new()
    {
        new("75% HP", 25), new("50% HP", 50), new("25% HP", 75), new("Kill", 100),
    };

    // Generic EI mechanics that aren't boss mechanics, left out of the hall of shame.
    private static readonly HashSet<string> NonBossMechanics = new(StringComparer.OrdinalIgnoreCase)
    {
        "Dead", "Downed", "Got up", "Despawn", "Res", "Respawn", "DC", "Disconnect",
    };

    /// <summary>
    /// The guild's journey on the year's progression boss. Null when the year has no
    /// progression boss or there were no pulls. Always included, even when the boss is on
    /// the ignored bosses list.
    /// </summary>
    private async Task<ProgYearRecap?> GetProgYearRecapAsync(
        int year,
        DateTimeOffset yearStart,
        DateTimeOffset yearEnd,
        HashSet<string> includedAccounts,
        CancellationToken ct)
    {
        if (!ProgBossByYear.TryGetValue(year, out var boss)) return null;
        var isHtcm = boss.Key == "htcm";

        var query = _db.Encounters
            .Where(e => e.DurationMs >= HtcmProgService.MinDurationMs && e.EncounterTime < yearEnd);
        query = isHtcm
            ? query.Where(e => e.TriggerId == HtcmProgService.HtcmTriggerId && e.IsCM)
            : query.Where(e => e.TriggerId == GodsquallDecimaTriggerId || (e.TriggerId == DecimaNmTriggerId && e.IsCM));

        var allPulls = (await query
                .Select(e => new { e.Id, e.EncounterTime, e.DurationMs, e.Success, e.FurthestPhase, e.BossHealthPercentRemaining })
                .ToListAsync(ct))
            .Select(e =>
            {
                var hp = e.BossHealthPercentRemaining ?? 100;
                // 0-100 progress score: 100 is a kill.
                var progress = e.Success ? 100.0
                    : isHtcm ? Math.Min(99.9, HtcmProgService.GetCanonicalPhaseIndex(e.FurthestPhase) / 10.0)
                    : Math.Min(99.9, 100 - (double)hp);
                return new
                {
                    e.Id, e.EncounterTime, e.DurationMs, e.Success, Hp = hp, Progress = progress,
                    Label = e.Success ? "Kill" : isHtcm ? e.FurthestPhase ?? "Unknown" : $"{hp:F1}% HP",
                    Night = HtcmProgService.GetSessionDate(e.EncounterTime)
                };
            })
            .ToList();

        var pulls = allPulls.Where(e => e.EncounterTime >= yearStart).OrderBy(e => e.EncounterTime).ToList();
        if (pulls.Count == 0) return null;

        var bestBeforeYear = allPulls
            .Where(e => e.EncounterTime < yearStart)
            .Select(e => e.Progress)
            .DefaultIfEmpty(0)
            .Max();

        // First time each milestone was reached this year
        var milestones = new List<ProgMilestone>();
        foreach (var (label, threshold) in isHtcm ? HtcmMilestones : DecimaMilestones)
        {
            var index = pulls.FindIndex(p => p.Progress >= threshold);
            if (index < 0) break;
            milestones.Add(new ProgMilestone(label, pulls[index].Night, index + 1, bestBeforeYear < threshold));
        }
        var killIndex = pulls.FindIndex(p => p.Success);
        if (killIndex >= 0)
        {
            milestones.Add(new ProgMilestone("KILL", pulls[killIndex].Night, killIndex + 1, bestBeforeYear < 100));
        }

        var best = pulls.OrderByDescending(p => p.Progress).ThenBy(p => p.Hp).First();

        // Night-by-night chart: how much of the boss's total health was burned on the night's
        // best pull. For HTCM that's across all six dragons (see CalculateBossHpRemaining), so
        // it shows real progress rather than just which phase was reached.
        var nightlyBest = pulls
            .GroupBy(p => p.Night)
            .Select(g =>
            {
                var top = g.OrderBy(p => p.Success ? -1 : p.Hp).ThenByDescending(p => p.Progress).First();
                var burned = top.Success ? 100.0 : Math.Min(99.9, 100 - (double)top.Hp);
                var label = top.Success ? "Kill"
                    : isHtcm ? $"{top.Label}, {top.Hp:F1}% HP left" : top.Label;
                return new ProgNightBest(g.Key, g.Count(), burned, label);
            })
            .ToList();

        // Who was there
        var pullIds = pulls.Select(p => p.Id).ToList();
        var nightById = pulls.ToDictionary(p => p.Id, p => p.Night);
        var everyone = await _db.PlayerEncounters
            .Where(pe => pullIds.Contains(pe.EncounterId))
            .InnerJoin(_db.Players, (pe, p) => pe.PlayerId == p.Id,
                (pe, p) => new { pe.EncounterId, p.AccountName, pe.Profession })
            .ToListAsync(ct);
        var participants = everyone.Where(x => includedAccounts.Contains(x.AccountName)).ToList();

        var topAttendees = participants
            .GroupBy(x => x.AccountName)
            .Select(g => new ProgAttendee(g.Key, g.Select(x => nightById[x.EncounterId]).Distinct().Count(), g.Count()))
            .OrderByDescending(a => a.Nights)
            .ThenByDescending(a => a.Pulls)
            .Take(5)
            .ToList();

        // The fills: people outside the recap who joined the prog squad more than a night's
        // worth of pulls, with the best the boss was brought to while they were there
        var pullById = pulls.ToDictionary(p => p.Id);
        var fills = everyone
            .Where(x => !includedAccounts.Contains(x.AccountName))
            .GroupBy(x => x.AccountName)
            .Where(g => g.Count() >= MinFillPulls)
            .Select(g => new ProgFill(
                g.Key,
                g.GroupBy(x => x.Profession).OrderByDescending(p => p.Count()).First().Key,
                g.Select(x => nightById[x.EncounterId]).Distinct().Count(),
                g.Count(),
                g.Min(x => pullById[x.EncounterId].Success ? 0m : pullById[x.EncounterId].Hp)))
            .OrderByDescending(f => f.Pulls)
            .Take(8)
            .ToList();

        // Hall of shame: what actually killed the squad most, and who died to it most
        var deaths = await GetDeathsAsync(pullIds, includedAccounts, ct);
        // Ranked by deaths; a squad-wide wipe then shows how many times it wiped the squad
        var mechanicShame = deaths
            .GroupBy(d => d.Cause)
            .OrderByDescending(g => g.Count())
            .Take(3)
            .Select(g => ToTally(g.Key, g.ToList()))
            .ToList();
        var shameIsDeaths = mechanicShame.Count > 0;

        // The boss's own menu: deaths to its signature mechanics (HTCM: fed to Primordus, bees…)
        var deathTally = (boss.DeathTally ?? [])
            .Select(t =>
            {
                var causes = t.Causes.ToHashSet(StringComparer.OrdinalIgnoreCase);
                var matching = deaths.Where(d => causes.Contains(d.Cause)).ToList();
                var top = matching.GroupBy(d => d.AccountName).OrderByDescending(p => p.Count()).FirstOrDefault();
                return new ProgDeathTally(t.Emoji, t.Label, matching.Count, top?.Key, top?.Count() ?? 0);
            })
            .Where(t => t.Deaths > 0)
            .ToList();

        // Fallback when no death can be tied to a hit: the most common mechanic failures.
        // HTCM uses the curated tracked list; other bosses use every boss mechanic.
        if (!shameIsDeaths)
        {
            var htcmShame = HtcmProgService.TrackedMechanics.Where(m => m != "Debilitated").ToList();
            var mechanicQuery = _db.MechanicEvents
                .Where(m => pullIds.Contains(m.EncounterId) && m.PlayerId != null);
            if (isHtcm)
            {
                mechanicQuery = mechanicQuery.Where(m => htcmShame.Contains(m.MechanicName));
            }
            var mechanicEvents = (await mechanicQuery
                    .InnerJoin(_db.Players, (m, p) => m.PlayerId == p.Id,
                        (m, p) => new { m.MechanicName, m.MechanicFullName, p.AccountName })
                    .ToListAsync(ct))
                .Where(x => includedAccounts.Contains(x.AccountName) && !NonBossMechanics.Contains(x.MechanicName))
                .ToList();

            mechanicShame = mechanicEvents
                .GroupBy(x => x.MechanicName)
                .Select(g =>
                {
                    var top = g.GroupBy(x => x.AccountName).OrderByDescending(p => p.Count()).First();
                    var name = g.Select(x => x.MechanicFullName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? g.Key;
                    return new ProgMechanicShame(name, g.Count(), top.Key, top.Count());
                })
                .OrderByDescending(m => m.SquadTotal)
                .Take(3)
                .ToList();
        }

        return new ProgYearRecap(
            Key: boss.Key,
            BossName: boss.BossName,
            ChapterTitle: boss.ChapterTitle,
            ChapterSubtitle: boss.ChapterSubtitle,
            Theme: boss.Theme,
            KillLine: boss.KillLine,
            ShameLead: boss.ShameLead,
            TotalPulls: pulls.Count,
            Nights: nightlyBest.Count,
            Hours: pulls.Sum(p => (long)p.DurationMs) / 3600000.0,
            Killed: killIndex >= 0,
            FirstKillDate: killIndex >= 0 ? pulls[killIndex].Night : null,
            BestPhase: isHtcm ? best.Label : null,
            BestBossHpRemaining: best.Hp,
            BestPullDate: best.Night,
            Milestones: milestones,
            NightlyBest: nightlyBest,
            ChartGuides: isHtcm ? HtcmGuides : DecimaGuides,
            TopAttendees: topAttendees,
            MechanicShame: mechanicShame,
            ShameIsDeaths: shameIsDeaths,
            DeathTally: deathTally,
            DeathTallyLead: boss.DeathTallyLead,
            Fills: fills);
    }

    /// <summary>Pulls someone outside the recap needs on the prog boss to count as a fill.</summary>
    private const int MinFillPulls = 10;

    /// <summary>
    /// A cause that kills this many players per pull on average wipes the whole squad at once
    /// (e.g. HTCM's Magic Discharge wave). It's counted in wipes, not deaths, and names nobody:
    /// its "top offender" would just be whoever attended most.
    /// </summary>
    private const double SquadWideDeathsPerPull = 4;

    private static ProgMechanicShame ToTally(string cause, List<(string Cause, string AccountName, Guid EncounterId)> deaths)
    {
        var pulls = deaths.Select(d => d.EncounterId).Distinct().Count();
        if ((double)deaths.Count / pulls >= SquadWideDeathsPerPull)
        {
            return new ProgMechanicShame(cause, pulls, null, 0, IsSquadWipe: true);
        }
        var top = deaths.GroupBy(d => d.AccountName).OrderByDescending(p => p.Count()).First();
        return new ProgMechanicShame(cause, deaths.Count, top.Key, top.Count());
    }

    /// <summary>How long before going down a boss hit still counts as the cause of death.</summary>
    private const int DeathCauseWindowMs = 2000;

    /// <summary>
    /// Every death across the pulls with its cause. A death is blamed on the last boss hit
    /// ("*.H" mechanic, by full name) the player took within <see cref="DeathCauseWindowMs"/>
    /// before going down (or dying outright). Deaths with no such hit — mostly /gg at the end
    /// of a wipe — aren't included.
    /// </summary>
    private async Task<List<(string Cause, string AccountName, Guid EncounterId)>> GetDeathsAsync(
        List<Guid> pullIds, HashSet<string> includedAccounts, CancellationToken ct)
    {
        var events = (await _db.MechanicEvents
                .Where(m => pullIds.Contains(m.EncounterId) && m.PlayerId != null
                    && (m.MechanicName == "Dead" || m.MechanicName == "Downed" || m.MechanicName == "Got up"
                        || m.MechanicName.EndsWith(".H")))
                .InnerJoin(_db.Players, (m, p) => m.PlayerId == p.Id,
                    (m, p) => new { m.EncounterId, p.AccountName, m.MechanicName, m.MechanicFullName, m.EventTimeMs })
                .ToListAsync(ct))
            .Where(x => includedAccounts.Contains(x.AccountName))
            .ToList();

        var deaths = new List<(string Cause, string AccountName, Guid EncounterId)>();
        foreach (var player in events.GroupBy(x => (x.EncounterId, x.AccountName)))
        {
            var timeline = player.OrderBy(x => x.EventTimeMs).ToList();
            for (var i = 0; i < timeline.Count; i++)
            {
                if (timeline[i].MechanicName != "Dead") continue;
                var deathMs = timeline[i].EventTimeMs;

                // The death starts when they went down, if they did (and didn't get back up)
                var startMs = deathMs;
                for (var j = i - 1; j >= 0 && deathMs - timeline[j].EventTimeMs <= 60000; j--)
                {
                    if (timeline[j].MechanicName == "Got up" || timeline[j].MechanicName == "Dead") break;
                    if (timeline[j].MechanicName == "Downed") { startMs = timeline[j].EventTimeMs; break; }
                }

                var hit = timeline.LastOrDefault(x => x.MechanicName.EndsWith(".H")
                    && x.EventTimeMs <= startMs && startMs - x.EventTimeMs <= DeathCauseWindowMs);
                if (hit != null)
                {
                    deaths.Add((string.IsNullOrWhiteSpace(hit.MechanicFullName) ? hit.MechanicName : hit.MechanicFullName,
                        player.Key.AccountName, player.Key.EncounterId));
                }
            }
        }

        return deaths;
    }

    /// <summary>
    /// The job each player did in each fight (kill or wipe), if any (see <see cref="RecapStoryBuilder.JobRules"/>).
    /// </summary>
    private async Task<Dictionary<(Guid EncounterId, Guid PlayerId), string>> GetJobsAsync(
        List<Guid> encounterIds, CancellationToken ct)
    {
        var rules = RecapStoryBuilder.JobRules;
        var mechanics = rules.Select(r => r.Mechanic).Distinct().ToList();
        var events = await _db.MechanicEvents
            .Where(m => encounterIds.Contains(m.EncounterId) && m.PlayerId != null && mechanics.Contains(m.MechanicName))
            .InnerJoin(_db.Encounters, (m, e) => m.EncounterId == e.Id,
                (m, e) => new { m.EncounterId, PlayerId = m.PlayerId!.Value, m.MechanicName, e.TriggerId })
            .ToListAsync(ct);

        var jobs = new Dictionary<(Guid, Guid), string>();
        foreach (var g in events.GroupBy(x => (x.EncounterId, x.PlayerId, x.TriggerId, x.MechanicName)))
        {
            var rule = rules.FirstOrDefault(r => r.TriggerId == g.Key.TriggerId && r.Mechanic == g.Key.MechanicName);
            if (rule != null && g.Count() >= rule.MinCount)
            {
                jobs[(g.Key.EncounterId, g.Key.PlayerId)] = rule.Job;
            }
        }
        return jobs;
    }

    private record ProgBoss(
        string Key,
        string BossName,
        string ChapterTitle,
        string ChapterSubtitle,
        string Theme,
        string KillLine,
        string ShameLead,
        string? DeathTallyLead = null,
        IReadOnlyList<DeathTallyEntry>? DeathTally = null);

    /// <summary>A themed death count: deaths whose cause is any of <paramref name="Causes"/> (EI full names).</summary>
    private record DeathTallyEntry(string Emoji, string Label, string[] Causes);

    /// <summary>
    /// Years with a recap available to everyone: completed years, plus the current year
    /// once an admin has published it.
    /// </summary>
    public async Task<List<int>> GetAvailableYearsAsync(CancellationToken ct = default)
    {
        var currentYear = DateTime.UtcNow.Year;
        var publishedYear = await _settingsService.GetRecapPublishedYearAsync(ct);

        var years = await _db.Encounters
            .Select(e => e.EncounterTime.Year)
            .Distinct()
            .OrderByDescending(y => y)
            .ToListAsync(ct);

        return years.Where(y => y < currentYear || y == publishedYear).ToList();
    }

    private static List<string> GenerateFunFacts(
        double hoursRaided,
        int totalDeaths,
        int totalKills,
        int totalWipes,
        int uniquePlayers)
    {
        var facts = new List<string>();

        // Time comparisons
        if (hoursRaided > 100)
        {
            var days = hoursRaided / 24;
            facts.Add($"You spent {days:F1} full days raiding. That's dedication!");
        }
        else if (hoursRaided > 50)
        {
            facts.Add($"You could have watched {(int)(hoursRaided / 2)} movies in that raid time!");
        }
        else if (hoursRaided > 10)
        {
            var marathons = hoursRaided / 4.5;
            facts.Add($"That's enough time to run {marathons:F1} marathons!");
        }

        // Death facts
        if (totalDeaths > 500)
        {
            facts.Add($"With {totalDeaths} deaths, you've funded Dhuum's retirement plan!");
        }
        else if (totalDeaths > 200)
        {
            facts.Add($"{totalDeaths} deaths? The waypoint system thanks you for the business!");
        }
        else if (totalDeaths > 50)
        {
            facts.Add($"Only {totalDeaths} deaths? Your healers deserve a raise!");
        }

        // Kill/wipe ratios
        if (totalKills > totalWipes * 3)
        {
            facts.Add("3:1 kill ratio or better - you're basically speedrunners!");
        }
        else if (totalWipes > totalKills)
        {
            facts.Add("More wipes than kills? We call that 'learning opportunities'!");
        }

        // Team size
        if (uniquePlayers >= 20)
        {
            facts.Add($"With {uniquePlayers} different raiders, you're basically running a small army!");
        }
        else if (uniquePlayers >= 10)
        {
            facts.Add($"{uniquePlayers} raiders strong - a perfect raiding guild!");
        }

        return facts;
    }
}

public record RecapGamerName(string AccountName, string? DisplayName);

public record YearlyRecap(
    int Year,
    bool IsEmpty,
    int TotalEncounters = 0,
    int TotalKills = 0,
    int TotalWipes = 0,
    decimal SuccessRate = 0,
    double HoursRaided = 0,
    int UniqueRaiders = 0,
    int TotalDeaths = 0,
    long TotalDamage = 0,
    decimal TotalBreakbarDamage = 0,
    BossKillStat? MostKilledBoss = null,
    BossWipeStat? MostWipedBoss = null,
    List<BossAttemptStat>? MostAttemptedBosses = null,
    ClassPlayStat? FavoriteBaseClass = null,
    ClassPlayStat? FavoriteSubclass = null,
    TopDpsPerformance? TopDpsPerformance = null,
    PlayerDeathStat? MostDeathsPlayer = null,
    List<PlayerDamageStat>? TopDamagePlayers = null,
    List<PlayerBreakbarStat>? TopBreakbarPlayers = null,
    long TotalDamageTaken = 0,
    List<PlayerDamageTakenStat>? TopDamageTakenPlayers = null,
    int TotalResurrects = 0,
    PlayerResurrectStat? ClutchSavesPlayer = null,
    PlayerDiversityStat? MostDiversePlayer = null,
    EncounterSnapshot? FirstEncounter = null,
    EncounterSnapshot? LastEncounter = null,
    LongestFightStat? LongestFight = null,
    List<ClassPlayStat>? TopBaseClasses = null,
    List<ClassPlayStat>? TopSubclasses = null,
    List<string>? FunFacts = null,
    List<FunStatAchievement>? FunStatsAchievements = null,
    int RaidNights = 0,
    List<RecapRaidDay>? RaidCalendar = null,
    RecapRaidNight? BiggestNight = null,
    RecapMonthStat? BusiestMonth = null,
    List<RecapFirstKill>? FirstKills = null,
    RecapYearComparison? PreviousYear = null,
    List<RecapAward>? Awards = null,
    ProgYearRecap? Prog = null,
    RecapToots? Toots = null
);

public record BossKillStat(string BossName, bool IsCM, int Kills);
public record BossWipeStat(string BossName, bool IsCM, int Wipes);
public record ClassPlayStat(string Profession, int Count);
public record TopDpsPerformance(string AccountName, string BossName, bool IsCM, int Dps, string Profession, DateTimeOffset EncounterTime);
public record PlayerDeathStat(string AccountName, int Deaths);
public record EncounterSnapshot(string BossName, bool IsCM, bool Success, DateTimeOffset EncounterTime);
public record LongestFightStat(string BossName, bool IsCM, double DurationSeconds);
public record FunStatAchievement(
    string Title,
    string? Description,
    string MechanicName,
    bool IsPositive,
    string WinnerAccountName,
    int Count
);
public record PlayerDamageStat(string AccountName, long Damage);
public record PlayerBreakbarStat(string AccountName, decimal BreakbarDamage);
public record PlayerDamageTakenStat(string AccountName, long DamageTaken);
public record BossAttemptStat(string BossName, bool IsCM, int Attempts, int Clears);
public record PlayerResurrectStat(string AccountName, int Resurrects);
public record PlayerDiversityStat(string AccountName, int UniqueSpecs, List<string> Specs);
