using LinqToDB.Mapping;

namespace GW2RaidStats.Infrastructure.Database.Entities;

[Table("recap_fun_stats")]
public class RecapFunStatEntity
{
    [Column("id"), PrimaryKey]
    public Guid Id { get; set; }

    [Column("mechanic_name"), NotNull]
    public string MechanicName { get; set; } = null!;

    [Column("display_title"), NotNull]
    public string DisplayTitle { get; set; } = null!;

    [Column("description")]
    public string? Description { get; set; }

    [Column("is_positive"), NotNull]
    public bool IsPositive { get; set; }

    [Column("display_order"), NotNull]
    public int DisplayOrder { get; set; }

    [Column("is_enabled"), NotNull]
    public bool IsEnabled { get; set; } = true;

    /// <summary>First recap year this stat appears in (null = no lower limit).</summary>
    [Column("from_year")]
    public int? FromYear { get; set; }

    /// <summary>Last recap year this stat appears in (null = no upper limit).</summary>
    [Column("to_year")]
    public int? ToYear { get; set; }

    /// <summary>Only count the mechanic on this boss (null = any boss).</summary>
    [Column("trigger_id")]
    public int? TriggerId { get; set; }

    /// <summary>Emoji for the award card (null = default).</summary>
    [Column("emoji")]
    public string? Emoji { get; set; }

    /// <summary>Hand-picked winner for awards the logs can't measure (skips the mechanic count).</summary>
    [Column("manual_winner")]
    public string? ManualWinner { get; set; }

    /// <summary>Value shown for a hand-picked winner (null = "∞").</summary>
    [Column("manual_value")]
    public string? ManualValue { get; set; }

    [Column("created_at"), NotNull]
    public DateTimeOffset CreatedAt { get; set; }

    [Column("updated_at"), NotNull]
    public DateTimeOffset UpdatedAt { get; set; }
}
