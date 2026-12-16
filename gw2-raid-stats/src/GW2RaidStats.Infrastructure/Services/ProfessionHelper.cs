namespace GW2RaidStats.Infrastructure.Services;

/// <summary>
/// Maps elite specializations to their base profession. Shared by the guild and
/// player recaps so newly released specs only need adding in one place.
/// </summary>
public static class ProfessionHelper
{
    private static readonly Dictionary<string, string> SpecToBaseClass = new(StringComparer.OrdinalIgnoreCase)
    {
        // Mesmer
        { "Chronomancer", "Mesmer" }, { "Mirage", "Mesmer" }, { "Virtuoso", "Mesmer" }, { "Troubadour", "Mesmer" },
        // Guardian
        { "Dragonhunter", "Guardian" }, { "Firebrand", "Guardian" }, { "Willbender", "Guardian" }, { "Luminary", "Guardian" },
        // Warrior
        { "Berserker", "Warrior" }, { "Spellbreaker", "Warrior" }, { "Bladesworn", "Warrior" }, { "Paragon", "Warrior" },
        // Revenant
        { "Herald", "Revenant" }, { "Renegade", "Revenant" }, { "Vindicator", "Revenant" }, { "Conduit", "Revenant" },
        // Ranger
        { "Druid", "Ranger" }, { "Soulbeast", "Ranger" }, { "Untamed", "Ranger" }, { "Galeshot", "Ranger" },
        // Thief
        { "Daredevil", "Thief" }, { "Deadeye", "Thief" }, { "Specter", "Thief" }, { "Antiquary", "Thief" },
        // Engineer
        { "Scrapper", "Engineer" }, { "Holosmith", "Engineer" }, { "Mechanist", "Engineer" }, { "Amalgam", "Engineer" },
        // Necromancer
        { "Reaper", "Necromancer" }, { "Scourge", "Necromancer" }, { "Harbinger", "Necromancer" }, { "Ritualist", "Necromancer" },
        // Elementalist
        { "Tempest", "Elementalist" }, { "Weaver", "Elementalist" }, { "Catalyst", "Elementalist" }, { "Evoker", "Elementalist" },
    };

    /// <summary>Base profession for a spec; core professions and unknown names are returned unchanged.</summary>
    public static string GetBaseClass(string profession) =>
        SpecToBaseClass.TryGetValue(profession, out var baseClass) ? baseClass : profession;
}
