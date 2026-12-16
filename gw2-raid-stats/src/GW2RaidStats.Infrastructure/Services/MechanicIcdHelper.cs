namespace GW2RaidStats.Infrastructure.Services;

/// <summary>
/// Helper for grouping multi-hit mechanics by Internal Cooldown (ICD).
/// Events within the ICD window are counted as a single occurrence.
/// </summary>
public static class MechanicIcdHelper
{
    /// <summary>
    /// Known ICD values for multi-hit mechanics (in milliseconds).
    /// Mechanics not in this list are counted as individual hits.
    /// </summary>
    /// <remarks>
    /// These values are based on Elite Insights internal mechanic definitions.
    /// Add new mechanics here as needed.
    /// </remarks>
    public static readonly Dictionary<string, int> KnownIcds = new(StringComparer.OrdinalIgnoreCase)
    {
        // Dhuum CM
        ["Echo PU"] = 500,           // Ender's Echo Pick Up - multi-hit grab
        ["Snatch"] = 500,            // Dhuum snatch - can hit multiple times

        // Deimos
        ["Tear"] = 300,              // Tear Instability

        // Soulless Horror
        ["yourAGolem"] = 500,        // Golem - can hit multiple times

        // Harvest Temple CM
        // EI emits one "Orb Push" event per channel tick (~350ms apart while a player
        // is pushing), so raw counts measure time-on-orb rather than pushes. A 1s ICD
        // collapses a continuous push into one occurrence; observed gaps between
        // genuinely separate pushes are >1s.
        ["Orb Push"] = 1000,

        // Mordremoth's shockwave double-hits: observed duplicate events land 74-80ms
        // apart, while consecutive waves of the same cast are 1.8s+ apart. A 1s ICD
        // collapses the double-hit into one occurrence per wave crossed.
        ["ShckWv.H"] = 1000,

        // Pulsing AoEs: EI logs one event per pulse (~520ms) for as long as a player
        // stands (or lies downed) in them, so one bad moment can count 20-70 times.
        // A 1s ICD counts each continuous stretch once.
        ["Dip"] = 1000,               // Dhuum: Lesser Death Mark
        ["Refl.Jump Shards"] = 1000,  // Matthias: reflected jump shards
        ["EnvGaze.Strip"] = 1000,     // Temple of Febe: Envious Gaze boon removal

        // Add more mechanics as needed...
        // Format: ["MechanicShortName"] = IcdInMilliseconds,
    };

    /// <summary>
    /// Gets the ICD for a mechanic, or 0 if not a known multi-hit mechanic.
    /// </summary>
    public static int GetIcd(string mechanicName)
    {
        return KnownIcds.TryGetValue(mechanicName, out var icd) ? icd : 0;
    }

    /// <summary>
    /// Counts mechanic events with ICD grouping using a sliding window.
    /// Events within ICD of the previous event are part of the same occurrence.
    /// Only when there's a gap > ICD does a new occurrence start.
    /// </summary>
    /// <param name="eventTimesMs">List of event times in milliseconds</param>
    /// <param name="icdMs">Internal cooldown in milliseconds</param>
    /// <returns>Number of distinct occurrences</returns>
    public static int CountWithIcd(List<int> eventTimesMs, int icdMs)
    {
        if (eventTimesMs.Count == 0) return 0;
        if (icdMs <= 0) return eventTimesMs.Count;

        // Sort to ensure proper ordering
        eventTimesMs.Sort();

        int count = 1;
        int previousEventTime = eventTimesMs[0];

        for (int i = 1; i < eventTimesMs.Count; i++)
        {
            if (eventTimesMs[i] - previousEventTime > icdMs)
            {
                // Gap is larger than ICD, this is a new occurrence
                count++;
            }
            // Always update to compare next event against this one (sliding window)
            previousEventTime = eventTimesMs[i];
        }

        return count;
    }

    /// <summary>
    /// Groups mechanic events by player and counts with ICD grouping.
    /// </summary>
    /// <param name="events">List of (PlayerId, EventTimeMs) tuples</param>
    /// <param name="mechanicName">Name of the mechanic to look up ICD</param>
    /// <returns>Dictionary of PlayerId to count</returns>
    public static Dictionary<Guid, int> CountByPlayerWithIcd(
        IEnumerable<(Guid PlayerId, int EventTimeMs)> events,
        string mechanicName)
    {
        var icd = GetIcd(mechanicName);

        // Group by player
        var byPlayer = events
            .GroupBy(e => e.PlayerId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e => e.EventTimeMs).ToList()
            );

        // Count with ICD grouping
        var result = new Dictionary<Guid, int>();
        foreach (var (playerId, times) in byPlayer)
        {
            result[playerId] = CountWithIcd(times, icd);
        }

        return result;
    }
}
