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
    /// A recap year runs from midnight Jan 1 to midnight Jan 1 in the guild's time zone, so a
    /// New Year's Eve raid night (which runs past midnight UTC) stays in the year it belongs to.
    /// </summary>
    private static (DateTimeOffset Start, DateTimeOffset End) GetYearBounds(int year)
    {
        static DateTimeOffset LocalMidnight(int y)
        {
            var local = new DateTime(y, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
            return new DateTimeOffset(local, HtcmProgService.SessionTimeZone.GetUtcOffset(local));
        }

        return (LocalMidnight(year), LocalMidnight(year + 1));
    }

    public async Task<YearlyRecap> GetYearlyRecapAsync(int year, CancellationToken ct = default)
    {
        var (yearStart, yearEnd) = GetYearBounds(year);

        // Get included players and check boss filter setting
        var includedAccounts = await _includedPlayerService.GetIncludedAccountNamesAsync(ct);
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
        var rows = playerEncounters
            .Select(pe => new RecapPlayerRow(
                pe.AccountName, pe.EncounterId, pe.Profession, pe.Dps, pe.Damage, pe.Deaths, pe.Downs,
                pe.DamageTaken, pe.Resurrects, pe.CondiCleanse, pe.BoonStrips, pe.Healing,
                pe.BreakbarDamage ?? 0, pe.StackDistance, pe.Role, pe.Success, pe.EncounterTime))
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
        var htcm = await GetHtcmYearRecapAsync(yearStart, yearEnd, includedAccounts, ct);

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
            Htcm: htcm
        );
    }

    private async Task<(List<FunStatAchievement> Achievements, List<RecapAward> Awards)> GetFunStatsAchievementsAsync(
        int year,
        HashSet<string> includedAccounts,
        CancellationToken ct)
    {
        var achievements = new List<FunStatAchievement>();
        var awards = new List<RecapAward>();

        // Get enabled fun stats
        var enabledStats = await _funStatsService.GetEnabledAsync(ct);

        foreach (var stat in enabledStats)
        {
            // Get top player for this mechanic
            var leaderboard = await _funStatsService.GetMechanicLeaderboardAsync(
                stat.MechanicName,
                year,
                includedAccounts,
                limit: 2,
                ct);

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
                awards.Add(new RecapAward(
                    stat.DisplayTitle,
                    stat.IsPositive ? "🏆" : "🤡",
                    stat.Description ?? stat.MechanicName,
                    stat.IsPositive,
                    winner.AccountName,
                    $"{winner.Count:N0} × {stat.MechanicName}",
                    runnerUp?.AccountName,
                    runnerUp != null ? $"{runnerUp.Count:N0} × {stat.MechanicName}" : null));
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

    // HTCM milestones in fight order. Giants uses the per-giant phase name so pulls parsed
    // by older EI versions ("Void Giant 1") still count.
    private static readonly (string Label, string Phase)[] HtcmMilestones =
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
    };

    /// <summary>
    /// The guild's Harvest Temple CM journey for the year. Null when there were no HTCM pulls.
    /// HTCM is always included here, even when it is on the ignored bosses list.
    /// </summary>
    private async Task<HtcmYearRecap?> GetHtcmYearRecapAsync(
        DateTimeOffset yearStart,
        DateTimeOffset yearEnd,
        HashSet<string> includedAccounts,
        CancellationToken ct)
    {
        var allPulls = await _db.Encounters
            .Where(e => e.TriggerId == HtcmProgService.HtcmTriggerId && e.IsCM
                        && e.DurationMs >= HtcmProgService.MinDurationMs
                        && e.EncounterTime < yearEnd)
            .Select(e => new { e.Id, e.EncounterTime, e.DurationMs, e.Success, e.FurthestPhase, e.BossHealthPercentRemaining })
            .ToListAsync(ct);

        var pulls = allPulls
            .Where(e => e.EncounterTime >= yearStart)
            .OrderBy(e => e.EncounterTime)
            .Select(e => new
            {
                e.Id, e.EncounterTime, e.DurationMs, e.Success, e.BossHealthPercentRemaining,
                Phase = e.FurthestPhase ?? "Unknown",
                PhaseIndex = e.Success ? 1000 : HtcmProgService.GetCanonicalPhaseIndex(e.FurthestPhase),
                Night = HtcmProgService.GetSessionDate(e.EncounterTime)
            })
            .ToList();

        if (pulls.Count == 0) return null;

        var bestBeforeYear = allPulls
            .Where(e => e.EncounterTime < yearStart)
            .Select(e => e.Success ? 1000 : HtcmProgService.GetCanonicalPhaseIndex(e.FurthestPhase))
            .DefaultIfEmpty(0)
            .Max();

        // First time each milestone was reached this year
        var milestones = new List<HtcmMilestone>();
        foreach (var (label, phase) in HtcmMilestones)
        {
            var threshold = HtcmProgService.GetCanonicalPhaseIndex(phase);
            var index = pulls.FindIndex(p => p.PhaseIndex >= threshold);
            if (index < 0) break;
            milestones.Add(new HtcmMilestone(label, pulls[index].Night, index + 1, bestBeforeYear < threshold));
        }
        var killIndex = pulls.FindIndex(p => p.Success);
        if (killIndex >= 0)
        {
            milestones.Add(new HtcmMilestone("KILL", pulls[killIndex].Night, killIndex + 1, bestBeforeYear < 1000));
        }

        var best = pulls
            .OrderByDescending(p => p.PhaseIndex)
            .ThenBy(p => p.BossHealthPercentRemaining ?? 100)
            .First();

        var nightlyBest = pulls
            .GroupBy(p => p.Night)
            .Select(g =>
            {
                var top = g.OrderByDescending(p => p.PhaseIndex).First();
                return new HtcmNightBest(g.Key, g.Count(), top.PhaseIndex, top.Success ? "Kill" : top.Phase);
            })
            .ToList();

        // Who was there
        var pullIds = pulls.Select(p => p.Id).ToList();
        var nightById = pulls.ToDictionary(p => p.Id, p => p.Night);
        var participants = (await _db.PlayerEncounters
                .Where(pe => pullIds.Contains(pe.EncounterId))
                .InnerJoin(_db.Players, (pe, p) => pe.PlayerId == p.Id, (pe, p) => new { pe.EncounterId, p.AccountName })
                .ToListAsync(ct))
            .Where(x => includedAccounts.Contains(x.AccountName))
            .ToList();

        var topAttendees = participants
            .GroupBy(x => x.AccountName)
            .Select(g => new HtcmAttendee(g.Key, g.Select(x => nightById[x.EncounterId]).Distinct().Count(), g.Count()))
            .OrderByDescending(a => a.Nights)
            .ThenByDescending(a => a.Pulls)
            .Take(5)
            .ToList();

        // Mechanic hall of shame: the squad's most common failures and who led each one
        var shameMechanics = HtcmProgService.TrackedMechanics.Where(m => m != "Debilitated").ToList();
        var mechanicEvents = (await _db.MechanicEvents
                .Where(m => pullIds.Contains(m.EncounterId) && m.PlayerId != null && shameMechanics.Contains(m.MechanicName))
                .InnerJoin(_db.Players, (m, p) => m.PlayerId == p.Id,
                    (m, p) => new { m.MechanicName, m.MechanicFullName, p.AccountName })
                .ToListAsync(ct))
            .Where(x => includedAccounts.Contains(x.AccountName))
            .ToList();

        var mechanicShame = mechanicEvents
            .GroupBy(x => x.MechanicName)
            .Select(g =>
            {
                var top = g.GroupBy(x => x.AccountName).OrderByDescending(p => p.Count()).First();
                var name = g.Select(x => x.MechanicFullName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? g.Key;
                return new HtcmMechanicShame(name, g.Count(), top.Key, top.Count());
            })
            .OrderByDescending(m => m.SquadTotal)
            .Take(3)
            .ToList();

        return new HtcmYearRecap(
            TotalPulls: pulls.Count,
            Nights: nightlyBest.Count,
            Hours: pulls.Sum(p => (long)p.DurationMs) / 3600000.0,
            Killed: killIndex >= 0,
            FirstKillDate: killIndex >= 0 ? pulls[killIndex].Night : null,
            BestPhase: best.Success ? "Kill" : best.Phase,
            BestBossHpRemaining: best.BossHealthPercentRemaining ?? 100,
            BestPullDate: best.Night,
            Milestones: milestones,
            NightlyBest: nightlyBest,
            TopAttendees: topAttendees,
            MechanicShame: mechanicShame);
    }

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
    HtcmYearRecap? Htcm = null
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
