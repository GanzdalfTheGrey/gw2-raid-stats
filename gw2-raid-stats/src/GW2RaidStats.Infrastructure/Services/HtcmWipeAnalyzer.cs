namespace GW2RaidStats.Infrastructure.Services;

/// <summary>
/// What started the wipe in an HTCM pull. Explicit values because the enum is sent to
/// the client as a number.
/// </summary>
public enum HtcmWipeCategory
{
    /// <summary>One player went down to a named mechanic (Jaws, bees, red pool...).</summary>
    PlayerMechanic = 0,
    /// <summary>One player died with no mechanic logged: a /gg or a fall off the edge.</summary>
    InstantDeath = 1,
    /// <summary>A failed green downed the squad. The log can't say who missed it.</summary>
    FailedGreen = 2,
    /// <summary>Several players went down at once to something other than a green.</summary>
    SquadWide = 3,
}

/// <summary>
/// The wipe cause for one pull. Players holds who is blamed: usually one, several when
/// they share a spread overlap, none for failed greens and squad-wide wipes. Mechanic is
/// the mechanic's display name when one was logged.
/// </summary>
public record HtcmWipeCause(HtcmWipeCategory Category, List<string> Players, string? Mechanic, TimeSpan Time);

/// <summary>One row of the wipe breakdown: a player and/or mechanic and how many pulls it ended.</summary>
public record HtcmWipeCount(string? AccountName, string? Mechanic, int Count);

/// <summary>
/// Session totals per wipe category. FailedGreens and SquadWide never name a player, so
/// they don't count against anyone.
/// </summary>
public record HtcmWipeBreakdown(
    List<HtcmWipeCount> PlayerMechanics,
    List<HtcmWipeCount> InstantDeaths,
    int FailedGreens,
    List<HtcmWipeCount> SquadWide)
{
    public bool IsEmpty =>
        PlayerMechanics.Count == 0 && InstantDeaths.Count == 0 && FailedGreens == 0 && SquadWide.Count == 0;
}

/// <summary>A mechanic event as the analyzer needs it. AccountName is null for environment events (greens).</summary>
public record HtcmWipeEvent(string? AccountName, string MechanicName, string? MechanicFullName, int TimeMs);

/// <summary>
/// Works out what started the wipe in an HTCM pull from EI's mechanic events.
///
/// The wipe starts at the first fatal incident: a down that ended in death (the player
/// never got up or was ressed), or a death with no downstate. Incidents are timed from
/// the down, not the death, so a /gg after a mass down never takes the blame, and a down
/// that got rezzed never counts.
/// </summary>
public static class HtcmWipeAnalyzer
{
    public const string Downed = "Downed";
    public const string Dead = "Dead";
    private const string GotUp = "Got up";
    private const string Res = "Res";
    public const string FailedGreen = "F.Green";
    private const string SpreadHit = "Spread.H";
    private const string SpreadBait = "Spread.B";

    // A failed green lands within a few ms of the squad going down.
    private const int GreenWindowMs = 500;
    // A mass down hits everyone in the same server tick; real logs show 0–12ms spread.
    private const int SquadWindowMs = 250;
    private const int SquadMinPlayers = 3;
    // Targeted Expulsion marks the baiters about 5s before it lands.
    private const int SpreadBaitLookbackMs = 8000;
    // A mechanic counts as the cause if it hit the player shortly before they went down.
    private const int HitLookbackMs = 2000;
    private const int HitLookaheadMs = 50;

    // Mechanics that aren't damage that could down someone: status changes, CC, baits,
    // debuffs and achievement tracking.
    private static readonly HashSet<string> NotACause = new(StringComparer.Ordinal)
    {
        Downed, Dead, GotUp, Res, "DC", "Resp", "S.Green", FailedGreen,
        "Lckt", "Knck.Pll", "Knck.Dwn", "Lnch",
        "Red.B", "Spread.B", "Void.D", "Debilitated", "Infirmity",
        "Orb Push", "NopeRopes.Achiv.L",
    };

    /// <summary>High-volume mechanics that can never be a cause, skipped when loading events.</summary>
    public static readonly string[] SkippedOnLoad = { "Orb Push", "NopeRopes.Achiv.L", "Debilitated", "Infirmity" };

    public static HtcmWipeCause? Analyze(IReadOnlyList<HtcmWipeEvent> events)
    {
        // Downed sorts before Dead at the same ms so a down-and-kill in one tick reads as a fatal down.
        var statuses = events
            .Where(e => e.AccountName != null && e.MechanicName is Downed or Dead or GotUp or Res)
            .OrderBy(e => e.TimeMs)
            .ThenBy(e => e.MechanicName == Downed ? 0 : 1)
            .ToList();

        var openDowns = new Dictionary<string, int>();
        (string Account, int TimeMs)? first = null;
        foreach (var e in statuses)
        {
            var account = e.AccountName!;
            switch (e.MechanicName)
            {
                case Downed:
                    openDowns[account] = e.TimeMs;
                    break;
                case GotUp or Res:
                    openDowns.Remove(account);
                    break;
                case Dead:
                    var start = openDowns.Remove(account, out var downMs) ? downMs : e.TimeMs;
                    if (first == null || start < first.Value.TimeMs) first = (account, start);
                    break;
            }
        }

        if (first is not { } wipe) return null;
        var time = TimeSpan.FromMilliseconds(wipe.TimeMs);

        if (events.Any(e => e.MechanicName == FailedGreen && Math.Abs(e.TimeMs - wipe.TimeMs) <= GreenWindowMs))
        {
            return new HtcmWipeCause(HtcmWipeCategory.FailedGreen, new List<string>(), null, time);
        }

        var downedTogether = statuses
            .Where(e => e.MechanicName == Downed && Math.Abs(e.TimeMs - wipe.TimeMs) <= SquadWindowMs)
            .Select(e => e.AccountName!)
            .ToHashSet();
        if (downedTogether.Count >= SquadMinPlayers)
        {
            if (SpreadOverlap(events, wipe.TimeMs) is { } overlap) return overlap with { Time = time };

            // Name the mechanic that hit the most of them, if any did.
            var squadMechanic = downedTogether
                .Select(a => LastHit(events, a, wipe.TimeMs))
                .Where(m => m != null)
                .GroupBy(m => m)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .FirstOrDefault();
            return new HtcmWipeCause(HtcmWipeCategory.SquadWide, new List<string>(), squadMechanic, time);
        }

        var mechanic = LastHit(events, wipe.Account, wipe.TimeMs);
        return mechanic != null
            ? new HtcmWipeCause(HtcmWipeCategory.PlayerMechanic, new List<string> { wipe.Account }, mechanic, time)
            : new HtcmWipeCause(HtcmWipeCategory.InstantDeath, new List<string> { wipe.Account }, null, time);
    }

    /// <summary>
    /// A mass down to Targeted Expulsion is someone standing in a spread they shouldn't be
    /// in. Blame the players it hit who weren't baiting a spread themselves; if every
    /// player hit was a baiter, they overlapped each other and share the blame.
    /// </summary>
    private static HtcmWipeCause? SpreadOverlap(IReadOnlyList<HtcmWipeEvent> events, int timeMs)
    {
        var hits = events
            .Where(e => e.MechanicName == SpreadHit && e.AccountName != null
                        && Math.Abs(e.TimeMs - timeMs) <= SquadWindowMs)
            .ToList();
        if (hits.Count == 0) return null;

        var hitPlayers = hits.Select(e => e.AccountName!).ToHashSet();
        var baiters = events
            .Where(e => e.MechanicName == SpreadBait && e.AccountName != null
                        && e.TimeMs >= timeMs - SpreadBaitLookbackMs && e.TimeMs <= timeMs)
            .Select(e => e.AccountName!)
            .ToHashSet();

        var blamed = hitPlayers.Where(a => !baiters.Contains(a)).ToList();
        if (blamed.Count == 0) blamed = hitPlayers.ToList();
        blamed.Sort(StringComparer.Ordinal);

        return new HtcmWipeCause(HtcmWipeCategory.PlayerMechanic, blamed, DisplayName(hits[0]), TimeSpan.Zero);
    }

    public static HtcmWipeBreakdown Summarize(IEnumerable<HtcmWipeCause?> causes)
    {
        var list = causes.Where(c => c != null).Select(c => c!).ToList();

        // A shared overlap counts once for each player blamed.
        List<HtcmWipeCount> Count(HtcmWipeCategory category, Func<HtcmWipeCause, string?, (string?, string?)> key) => list
            .Where(c => c.Category == category)
            .SelectMany(c => c.Players.Count > 0
                ? c.Players.Select(p => key(c, p))
                : new[] { key(c, null) })
            .GroupBy(k => k)
            .Select(g => new HtcmWipeCount(g.Key.Item1, g.Key.Item2, g.Count()))
            .OrderByDescending(r => r.Count)
            .ThenBy(r => r.AccountName)
            .ThenBy(r => r.Mechanic)
            .ToList();

        return new HtcmWipeBreakdown(
            PlayerMechanics: Count(HtcmWipeCategory.PlayerMechanic, (c, p) => (p, c.Mechanic)),
            InstantDeaths: Count(HtcmWipeCategory.InstantDeath, (c, p) => (p, null)),
            FailedGreens: list.Count(c => c.Category == HtcmWipeCategory.FailedGreen),
            SquadWide: Count(HtcmWipeCategory.SquadWide, (c, _) => (null, c.Mechanic)));
    }

    // The latest damaging mechanic that hit the player just before the given time, by display name.
    private static string? LastHit(IReadOnlyList<HtcmWipeEvent> events, string account, int timeMs) => events
        .Where(e => e.AccountName == account
                    && e.TimeMs >= timeMs - HitLookbackMs && e.TimeMs <= timeMs + HitLookaheadMs
                    && !NotACause.Contains(e.MechanicName))
        .OrderByDescending(e => e.TimeMs)
        .ThenBy(e => e.MechanicName, StringComparer.Ordinal)
        .Select(e => DisplayName(e))
        .FirstOrDefault();

    private static string DisplayName(HtcmWipeEvent e) =>
        string.IsNullOrWhiteSpace(e.MechanicFullName) ? e.MechanicName : e.MechanicFullName!;
}
