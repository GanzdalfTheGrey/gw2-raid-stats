using GW2RaidStats.Infrastructure.Database.Entities;

namespace GW2RaidStats.Infrastructure.Services;

/// <summary>
/// One guild member's stats for one encounter, flattened for the in-memory recap calculations.
/// </summary>
public record RecapPlayerRow(
    string AccountName,
    Guid EncounterId,
    string Profession,
    int Dps,
    long Damage,
    int Deaths,
    int Downs,
    long DamageTaken,
    int Resurrects,
    int CondiCleanse,
    int BoonStrips,
    int Healing,
    decimal BreakbarDamage,
    decimal? StackDistance,
    string? Role,
    bool Success,
    DateTimeOffset EncounterTime,
    int? SquadGroup = null,
    decimal ResurrectSeconds = 0,
    long DownDurationMs = 0,
    int TriggerId = 0,
    bool IsCM = false,
    int DurationMs = 0,
    long DeathDurationMs = 0,
    string? Job = null);

/// <summary>
/// A mechanic that shows a player was doing a job in a fight rather than just dealing damage:
/// <paramref name="MinCount"/> or more of <paramref name="Mechanic"/> on that boss.
/// </summary>
public record JobRule(int TriggerId, string Mechanic, int MinCount, string Job);

/// <summary>
/// Pure, in-memory calculations for the "year as a story" and awards sections of the
/// yearly recap. Kept separate from <see cref="RecapService"/> so the DB access and the
/// storytelling logic can be read independently.
/// </summary>
public static class RecapStoryBuilder
{
    // ----- Year as a story -----

    public static List<RecapRaidDay> BuildCalendar(IReadOnlyList<EncounterEntity> encounters) =>
        encounters
            .GroupBy(e => HtcmProgService.GetSessionDate(e.EncounterTime))
            .OrderBy(g => g.Key)
            .Select(g => new RecapRaidDay(g.Key, g.Count(), g.Count(e => e.Success)))
            .ToList();

    public static RecapRaidNight? BuildBiggestNight(IReadOnlyList<EncounterEntity> encounters, IReadOnlyList<RecapPlayerRow> rows)
    {
        var night = encounters
            .GroupBy(e => HtcmProgService.GetSessionDate(e.EncounterTime))
            .OrderByDescending(g => g.Count(e => e.Success))
            .ThenByDescending(g => g.Count())
            .FirstOrDefault();
        if (night == null) return null;

        var ids = night.Select(e => e.Id).ToHashSet();
        var start = night.Min(e => e.EncounterTime);
        var end = night.Max(e => e.EncounterTime.AddMilliseconds(e.DurationMs));

        return new RecapRaidNight(
            night.Key,
            night.Count(e => e.Success),
            night.Count(e => !e.Success),
            (end - start).TotalHours,
            rows.Where(r => ids.Contains(r.EncounterId)).Select(r => r.AccountName).Distinct().Count(),
            night.Where(e => e.Success).OrderBy(e => e.EncounterTime).Select(e => BossLabel(e.BossName, e.IsCM, e.IsLegendaryCM)).Distinct().ToList());
    }

    public static RecapMonthStat? BuildBusiestMonth(IReadOnlyList<EncounterEntity> encounters) =>
        encounters
            .GroupBy(e => HtcmProgService.GetSessionDate(e.EncounterTime).Month)
            .Select(g => new RecapMonthStat(g.Key, g.Count(), g.Count(e => e.Success)))
            .OrderByDescending(m => m.Encounters)
            .FirstOrDefault();

    /// <summary>
    /// The first kill of each boss/mode this year, with how many wipes it took to get there and
    /// whether the guild had ever killed it before this year.
    /// </summary>
    public static List<RecapFirstKill> BuildFirstKills(
        IReadOnlyList<EncounterEntity> encounters,
        HashSet<(int TriggerId, bool IsCM, bool IsLegendaryCM)> killedBeforeYear)
    {
        return encounters
            .GroupBy(e => (e.TriggerId, e.IsCM, e.IsLegendaryCM))
            .Where(g => g.Any(e => e.Success))
            .Select(g =>
            {
                var ordered = g.OrderBy(e => e.EncounterTime).ToList();
                var firstKill = ordered.First(e => e.Success);
                var wipesBefore = ordered.TakeWhile(e => !e.Success).Count();
                return new RecapFirstKill(
                    BossLabel(firstKill.BossName, g.Key.IsCM, g.Key.IsLegendaryCM),
                    g.Key.IsCM,
                    HtcmProgService.GetSessionDate(firstKill.EncounterTime),
                    wipesBefore,
                    !killedBeforeYear.Contains(g.Key));
            })
            .OrderBy(f => f.Date)
            .ToList();
    }

    // ----- Awards -----

    private const string PureDps = "pure_dps";

    /// <summary>
    /// Builds the awards ceremony. Each award names a winner and a runner-up; an award is
    /// skipped when nobody qualifies. Rate-based awards require a minimum number of fights
    /// so someone who joined twice can't win "Unkillable".
    /// </summary>
    public static List<RecapAward> BuildAwards(IReadOnlyList<RecapPlayerRow> rows, int totalEncounters)
    {
        var awards = new List<RecapAward>();
        if (rows.Count == 0) return awards;

        var minFights = Math.Max(15, totalEncounters / 10);
        var players = rows.GroupBy(r => r.AccountName).ToList();
        var regulars = players.Where(g => g.Count() >= minFights).ToList();

        // Most awards leave HTCM out: it has its own chapter, and its long fights would swamp the
        // weekly wing clears. Some also leave out kills where the player was on a job.
        var raidRows = rows.Where(r => r.TriggerId != HtcmProgService.HtcmTriggerId).ToList();
        var raidMin = Math.Max(15, raidRows.Select(r => r.EncounterId).Distinct().Count() / 10);
        var raidPlayers = raidRows.GroupBy(r => r.AccountName).ToList();
        var raidRegulars = raidPlayers.Where(g => g.Count() >= raidMin).ToList();
        var offJobPlayers = raidRows.Where(r => r.Job == null).GroupBy(r => r.AccountName).ToList();
        var offJobRegulars = offJobPlayers.Where(g => g.Count() >= raidMin).ToList();

        void Add(string title, string emoji, string flavor, bool positive,
            IEnumerable<(string Name, double Score, string Value)> ranked)
        {
            var top = ranked.Where(x => x.Score > 0).OrderByDescending(x => x.Score).Take(2).ToList();
            if (top.Count == 0) return;
            awards.Add(new RecapAward(
                title, emoji, flavor, positive,
                top[0].Name, top[0].Value,
                top.Count > 1 ? top[1].Name : null,
                top.Count > 1 ? top[1].Value : null));
        }

        // Ride or Die: most raid nights attended
        var totalNights = rows.Select(r => HtcmProgService.GetSessionDate(r.EncounterTime)).Distinct().Count();
        Add("Ride or Die", "🫡", "Never missed a raid night (well, almost)", true,
            players.Select(g =>
            {
                var nights = g.Select(r => HtcmProgService.GetSessionDate(r.EncounterTime)).Distinct().Count();
                return (g.Key, (double)nights, $"{nights} of {totalNights} raid nights");
            }));

        // Lead Pumper: who hits hardest compared with everyone else on the same boss. Pure-DPS
        // kills only, leaving out HTCM (it has its own chapter) and kills where the player was on a
        // job. DPS counts only the time they were up (not dead or downed), and each kill is
        // compared with the guild's median on that boss, so the bosses someone played don't matter.
        static double ActiveDps(RecapPlayerRow r) =>
            r.Damage * 1000.0 / Math.Max(r.DurationMs - r.DeathDurationMs - r.DownDurationMs, r.DurationMs * 0.25);
        var pumpKills = raidRows
            .Where(r => r.Success && r.Role == PureDps && r.Job == null && r.DurationMs > 0)
            .ToList();
        var bossMedian = pumpKills
            .GroupBy(r => (r.TriggerId, r.IsCM))
            .Where(g => g.Count() >= 5)
            .ToDictionary(g => g.Key, g => Median(g.Select(ActiveDps).ToList()));
        Add("Lead Pumper", "💥", "Hit the hardest compared with everyone else on the same boss", true,
            pumpKills
                .Where(r => bossMedian.ContainsKey((r.TriggerId, r.IsCM)))
                .GroupBy(r => r.AccountName)
                .Where(g => g.Count() >= raidMin)
                .Select(g =>
                {
                    var vsBoss = g.Average(r => ActiveDps(r) / bossMedian[(r.TriggerId, r.IsCM)]) - 1;
                    return (g.Key, vsBoss, $"{vsBoss * 100:+0.0;-0.0}% vs the guild's usual DPS on each boss");
                }));

        // Most Improved: DPS on kills, second half of the year vs the first half
        Add("Most Improved", "📈", "Biggest DPS gain from the first half of the year to the second", true,
            rows.Where(r => r.Success && r.Role == PureDps)
                .GroupBy(r => r.AccountName)
                .Select(g =>
                {
                    var h1 = g.Where(r => HtcmProgService.GetSessionDate(r.EncounterTime).Month <= 6).ToList();
                    var h2 = g.Where(r => HtcmProgService.GetSessionDate(r.EncounterTime).Month > 6).ToList();
                    if (h1.Count < 10 || h2.Count < 10) return (g.Key, 0.0, "");
                    var before = h1.Average(r => r.Dps);
                    var after = h2.Average(r => r.Dps);
                    var gain = before > 0 ? (after - before) / before * 100 : 0;
                    return (g.Key, gain, $"+{gain:F0}% ({before:N0} → {after:N0} DPS)");
                }));

        // Guardian Angel: most time spent reviving (no HTCM)
        Add("Guardian Angel", "😇", "Spent the most time picking people up off the floor", true,
            raidPlayers.Select(g =>
            {
                var seconds = (double)g.Sum(r => r.ResurrectSeconds);
                return (g.Key, seconds, $"{FormatDuration(seconds)} reviving");
            }));

        // Floor Inspector: most time spent downed (no HTCM)
        Add("Floor Inspector", "🧎", "Spent the most time inspecting the floor of every raid wing", false,
            raidPlayers.Select(g =>
            {
                var seconds = g.Sum(r => r.DownDurationMs) / 1000.0;
                return (g.Key, seconds, $"{FormatDuration(seconds)} downed");
            }));

        // Unkillable: fewest deaths per fight (no HTCM)
        Add("Unkillable", "🪨", "Fewest deaths per fight", true,
            raidRegulars.Select(g =>
            {
                var deaths = g.Sum(r => r.Deaths);
                var fights = g.Count();
                // Score: higher is better. Zero deaths beats everything.
                var score = deaths == 0 ? fights * 1000.0 : (double)fights / deaths;
                var value = deaths == 0
                    ? $"0 deaths in {fights:N0} fights"
                    : $"1 death every {(double)fights / deaths:F1} fights";
                return (g.Key, score, value);
            }));

        // Glass Cannon: among the top half of DPS players, took the most damage per fight (no HTCM)
        var dpsKillsByPlayer = raidRows
            .Where(r => r.Success && r.Role == PureDps)
            .GroupBy(r => r.AccountName)
            .Where(g => g.Count() >= raidMin)
            .ToList();
        var topHalfDps = dpsKillsByPlayer
            .OrderByDescending(g => g.Average(r => r.Dps))
            .Take(Math.Max(1, (dpsKillsByPlayer.Count + 1) / 2))
            .Select(g => g.Key)
            .ToHashSet();
        Add("Glass Cannon", "🍷", "Hits like a truck, folds like a lawn chair", false,
            raidRegulars.Where(g => topHalfDps.Contains(g.Key)).Select(g =>
            {
                var avg = g.Average(r => (double)r.DamageTaken);
                return (g.Key, avg, $"{FormatLarge(avg)} damage taken per fight");
            }));

        // Night Owl: most fights started after midnight (guild time)
        Add("Night Owl", "🦉", "Most pulls after midnight", true,
            players.Select(g =>
            {
                var late = g.Count(r => TimeZoneInfo.ConvertTime(r.EncounterTime, HtcmProgService.SessionTimeZone).Hour < 5);
                return (g.Key, (double)late, $"{late:N0} pulls after midnight");
            }));

        // Shapeshifter: most different specs
        Add("Shapeshifter", "🎭", "Played the most different specializations", true,
            players.Select(g =>
            {
                var specs = g.Select(r => r.Profession).Distinct().Count();
                return (g.Key, (double)specs, $"{specs} different specs");
            }));

        // One-Trick Pony: highest share of fights on a single spec
        Add("One-Trick Pony", "🐴", "Why play anything else?", true,
            regulars.Select(g =>
            {
                var fav = g.GroupBy(r => r.Profession).OrderByDescending(s => s.Count()).First();
                var pct = (double)fav.Count() / g.Count() * 100;
                return (g.Key, pct, $"{pct:F0}% of fights on {fav.Key}");
            }));

        // Jack of All Trades: the most kills spent on a job (pylon, kiting, tank, cannons…)
        Add("Jack of All Trades", "🧰", "Pylon, kiter, tank, cannons: whatever the squad needed, they did it", true,
            players.Select(g =>
            {
                var onJob = g.Where(r => r.Success && r.Job != null).ToList();
                var kinds = onJob.Select(r => r.Job).Distinct().Count();
                return (g.Key, onJob.Count + kinds / 100.0,
                    $"{onJob.Count} fights on a job, {kinds} different {(kinds == 1 ? "job" : "jobs")}");
            }));

        // Cleanse Machine: most condition cleanses per fight (no HTCM)
        Add("Cleanse Machine", "🧼", "Scrubbed away the most conditions", true,
            raidRegulars.Select(g =>
            {
                var perFight = g.Average(r => (double)r.CondiCleanse);
                return (g.Key, perFight, $"{perFight:N1} conditions cleansed per fight");
            }));

        // Boon Thief: most boon strips (no HTCM)
        Add("Boon Thief", "🦝", "Stole the most boons from bosses", true,
            raidPlayers.Select(g =>
            {
                var strips = g.Sum(r => r.BoonStrips);
                return (g.Key, (double)strips, $"{strips:N0} boons stripped");
            }));

        // Breakbar Bully: most breakbar damage (no HTCM, not while on a job)
        Add("Breakbar Bully", "🔨", "Smashed the most defiance bars", true,
            offJobPlayers.Select(g =>
            {
                var cc = g.Sum(r => r.BreakbarDamage);
                return (g.Key, (double)cc, $"{FormatLarge((double)cc)} breakbar damage");
            }));

        // Healbot: most healing
        Add("Healbot", "💚", "Kept the squad alive", true,
            players.Select(g =>
            {
                var healing = g.Sum(r => (long)r.Healing);
                return (g.Key, (double)healing, $"{FormatLarge(healing)} healing");
            }));

        // Social Distancer: furthest average distance from the squad (no HTCM, not while on a job)
        Add("Social Distancer", "📏", "Respected everyone's personal space. Too much.", false,
            offJobRegulars.Select(g =>
            {
                var withDistance = g.Where(r => r.StackDistance.HasValue).ToList();
                if (withDistance.Count < raidMin) return (g.Key, 0.0, "");
                var avg = withDistance.Average(r => (double)r.StackDistance!.Value);
                return (g.Key, avg, $"{avg:N0} units from the stack on average");
            }));

        // Best Duo: the pair that shared the most fights
        var duo = BuildBestDuo(rows);
        if (duo != null)
        {
            awards.Add(duo);
        }

        return awards;
    }

    /// <summary>
    /// The boon pair: the quickness and alacrity players who covered the same subgroup together
    /// in the most fights (either way round).
    /// </summary>
    private static RecapAward? BuildBestDuo(IReadOnlyList<RecapPlayerRow> rows)
    {
        static bool GivesQuick(string? role) => role != null && role.EndsWith("_quick", StringComparison.Ordinal);
        static bool GivesAlac(string? role) => role != null && role.EndsWith("_alac", StringComparison.Ordinal);

        var pairCounts = new Dictionary<(string, string), int>();
        foreach (var subgroup in rows
                     .Where(r => r.SquadGroup.HasValue && (GivesQuick(r.Role) || GivesAlac(r.Role)))
                     .GroupBy(r => (r.EncounterId, r.SquadGroup)))
        {
            var pairs = new HashSet<(string, string)>();
            foreach (var quick in subgroup.Where(r => GivesQuick(r.Role)))
            {
                foreach (var alac in subgroup.Where(r => GivesAlac(r.Role) && r.AccountName != quick.AccountName))
                {
                    pairs.Add(string.CompareOrdinal(quick.AccountName, alac.AccountName) < 0
                        ? (quick.AccountName, alac.AccountName)
                        : (alac.AccountName, quick.AccountName));
                }
            }
            foreach (var key in pairs)
            {
                pairCounts[key] = pairCounts.GetValueOrDefault(key) + 1;
            }
        }

        var top = pairCounts.OrderByDescending(p => p.Value).Take(2).ToList();
        if (top.Count == 0) return null;

        static string Pair((string A, string B) p) => $"{p.A} & {p.B}";
        return new RecapAward(
            "Best Duo", "🤝", "The squad's favourite boon pair: quickness and alacrity for the same subgroup. Basically married.", true,
            Pair(top[0].Key), $"{top[0].Value:N0} fights together",
            top.Count > 1 ? Pair(top[1].Key) : null,
            top.Count > 1 ? $"{top[1].Value:N0} fights together" : null);
    }

    /// <summary>Mechanics that show a player was doing a job (non-HTCM bosses).</summary>
    public static readonly IReadOnlyList<JobRule> JobRules =
    [
        new(22000, "Orb caught", 3, "pylon"),           // Qadim the Peerless
        new(19450, "Mess Fix", 3, "messenger kiter"),   // Dhuum
        new(27124, "Fixated", 1, "tank"),               // Guardian's Glade
        new(19767, "Immob.Golem", 1, "golem"),          // Soulless Horror
        new(15375, "Launched", 1, "cannons"),           // Sabetha
        new(17172, "Dispel (SAK)", 1, "dispeller"),     // Mursaat Overseer
        new(16123, "Slub", 1, "mushroom"),              // Slothasor
        new(43974, "Shield.Cst", 1, "shield"),          // Conjured Amalgamate
        new(15429, "Orb Debuff", 1, "orbs"),            // Gorseval
        new(16115, "Refl.Shards", 1, "reflector"),      // Matthias
    ];

    private static double Median(List<double> values)
    {
        values.Sort();
        var mid = values.Count / 2;
        return values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2;
    }

    // ----- Toots -----

    /// <summary>
    /// Counts the year's "toots": leaderboard records, the way the Discord bot announces them.
    /// For each boss and raid night, the night's best in each category (DPS, Boon DPS, Healer
    /// DPS) toots when it beats the guild's best ever on that boss, or, failing that, the best
    /// since the balance patch the night falls in. A boss's first ever kill sets the bar
    /// without tooting.
    /// </summary>
    /// <param name="kills">Every guild kill up to the end of the year (earlier years set the bar).</param>
    /// <param name="patchStarts">Session dates the leaderboard patches start on.</param>
    public static RecapToots? BuildToots(
        IReadOnlyList<RecapKillRow> kills, DateTime firstNight, DateTime lastNight, IReadOnlyList<DateTime> patchStarts)
    {
        var categories = new (string Name, Func<RecapKillRow, bool> Counts)[]
        {
            ("DPS", _ => true),
            ("Boon DPS", k => k.IsBoonSupport),
            ("Healer DPS", k => k.IsBoonSupport && k.HasHealingGear),
        };
        var patches = patchStarts.OrderBy(d => d).ToList();
        DateTime? PatchOf(DateTime night) => patches.LastOrDefault(p => p <= night) is var p && p != default ? p : null;

        var counts = categories.ToDictionary(c => c.Name, _ => 0);
        var byPlayer = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);

        foreach (var boss in kills.GroupBy(k => (k.TriggerId, k.IsCM)))
        {
            var nights = boss.GroupBy(k => k.Night).OrderBy(g => g.Key).ToList();
            foreach (var (name, countsFor) in categories)
            {
                int? best = null;
                var patchBest = new Dictionary<DateTime, int>();
                foreach (var night in nights)
                {
                    var top = night.Where(countsFor).MaxBy(k => k.Dps);
                    if (top == null) continue;

                    var inYear = night.Key >= firstNight && night.Key <= lastNight;
                    var patch = PatchOf(night.Key);
                    var tooted = false;
                    if (best == null || top.Dps > best)
                    {
                        tooted = best != null;
                        best = top.Dps;
                    }
                    else if (patch.HasValue && (!patchBest.TryGetValue(patch.Value, out var pb) || top.Dps > pb))
                    {
                        tooted = true;
                    }
                    if (patch.HasValue)
                    {
                        patchBest[patch.Value] = Math.Max(patchBest.GetValueOrDefault(patch.Value), top.Dps);
                    }

                    if (tooted && inYear)
                    {
                        counts[name]++;
                        if (!byPlayer.TryGetValue(top.AccountName, out var mine))
                        {
                            byPlayer[top.AccountName] = mine = categories.ToDictionary(c => c.Name, _ => 0);
                        }
                        mine[name]++;
                    }
                }
            }
        }

        var total = counts.Values.Sum();
        if (total == 0) return null;

        var tooters = byPlayer
            .Select(p => new RecapTooter(p.Key, p.Value.Values.Sum(), p.Value["DPS"], p.Value["Boon DPS"], p.Value["Healer DPS"]))
            .OrderByDescending(t => t.Total)
            .Take(5)
            .ToList();
        return new RecapToots(total, counts["DPS"], counts["Boon DPS"], counts["Healer DPS"], tooters);
    }

    // ----- Helpers -----

    public static string BossLabel(string bossName, bool isCM, bool isLegendaryCM) =>
        isLegendaryCM ? $"{bossName} (LCM)" : isCM ? $"{bossName} (CM)" : bossName;

    public static string FormatDuration(double seconds) => seconds switch
    {
        >= 3600 => $"{seconds / 3600:F1} hours",
        >= 120 => $"{seconds / 60:F0} minutes",
        _ => $"{seconds:F0} seconds"
    };

    public static string FormatLarge(double value) => value switch
    {
        >= 1_000_000_000 => $"{value / 1_000_000_000:F2}B",
        >= 1_000_000 => $"{value / 1_000_000:F1}M",
        >= 1_000 => $"{value / 1_000:F1}K",
        _ => value.ToString("N0")
    };
}

/// <summary>One player's numbers in one kill, for counting toots.</summary>
public record RecapKillRow(int TriggerId, bool IsCM, DateTime Night, string AccountName, int Dps,
    bool IsBoonSupport, bool HasHealingGear);

public record RecapToots(int Total, int Dps, int BoonDps, int HealerDps, List<RecapTooter> TopTooters);

public record RecapTooter(string AccountName, int Total, int Dps, int BoonDps, int HealerDps);

public record RecapRaidDay(DateTime Date, int Encounters, int Kills);

public record RecapRaidNight(DateTime Date, int Kills, int Wipes, double Hours, int Raiders, List<string> BossesKilled);

public record RecapMonthStat(int Month, int Encounters, int Kills);

public record RecapFirstKill(string BossName, bool IsCM, DateTime Date, int WipesBefore, bool IsFirstEver);

public record RecapYearComparison(
    int Year,
    int TotalEncounters,
    int TotalKills,
    double HoursRaided,
    int RaidNights,
    int TotalDeaths,
    int UniqueRaiders);

public record RecapAward(
    string Title,
    string Emoji,
    string Flavor,
    bool IsPositive,
    string Winner,
    string Value,
    string? RunnerUp,
    string? RunnerUpValue);

/// <summary>The guild's journey on the year's progression CM (HTCM, Godsquall Decima, ...).</summary>
public record ProgYearRecap(
    string Key,
    string BossName,
    string ChapterTitle,
    string ChapterSubtitle,
    string Theme,
    string KillLine,
    string ShameLead,
    int TotalPulls,
    int Nights,
    double Hours,
    bool Killed,
    DateTime? FirstKillDate,
    string? BestPhase,
    decimal BestBossHpRemaining,
    DateTime BestPullDate,
    List<ProgMilestone> Milestones,
    List<ProgNightBest> NightlyBest,
    List<ProgChartGuide> ChartGuides,
    List<ProgAttendee> TopAttendees,
    List<ProgMechanicShame> MechanicShame,
    bool ShameIsDeaths = false,
    List<ProgDeathTally>? DeathTally = null,
    string? DeathTallyLead = null,
    List<ProgFill>? Fills = null);

/// <summary>A themed death count on the progression boss, with who died to it most.</summary>
public record ProgDeathTally(string Emoji, string Label, int Deaths, string? TopVictim, int TopVictimCount);

public record ProgMilestone(string Name, DateTime Date, int PullNumber, bool IsFirstEver);

/// <summary>Best pull of one night. ProgressPct is 0-100, where 100 is a kill.</summary>
public record ProgNightBest(DateTime Date, int Pulls, double ProgressPct, string Label);

public record ProgChartGuide(string Label, double ProgressPct);

public record ProgAttendee(string AccountName, int Nights, int Pulls);

/// <summary>
/// Someone outside the recap who filled a spot in the prog squad. BestBossHpRemaining is the
/// lowest the boss got on a pull they were in (0 for a kill).
/// </summary>
public record ProgFill(string AccountName, string Profession, int Nights, int Pulls, decimal BestBossHpRemaining);

/// <summary>
/// A squad wipe (IsSquadWipe) kills everyone at once: SquadTotal is the number of wipes and
/// TopOffender is null. Otherwise SquadTotal is deaths (or hits).
/// </summary>
public record ProgMechanicShame(string MechanicName, int SquadTotal, string? TopOffender, int TopOffenderCount, bool IsSquadWipe = false);
