namespace Game.Levels;

using System.Collections.Generic;
using Game.Core;
using Game.Levels.Day6To8;

/// <summary>
/// Day 6: Physical Inspection — introduces the Booth Weight Scale and Interactive Suitcase X-Ray.
/// </summary>
public partial class Day6Level : Day6to8LevelBase
{
    private static readonly string[] ContrabandList =
    {
        "Mana Crystal",
        "Unregistered Drone",
        "Flintlock Pistol",
        "Spore Jar"
    };

    public Day6Level()
    {
        _configJsonPath = "res://Levels/Day6/day_config.json";
        _fallbackDayNumber = 6;
        _fallbackGameDate = "2130-01-06";
        _fallbackNextNpcDelay = 2.6f;
    }

    protected override bool UseWeightScale => true;
    protected override bool UseXRay => true;
    protected override string[] BannedItems => ContrabandList;

    protected override IEnumerable<(string text, bool isNew)> GetBulletinRules()
    {
        yield return ("Chapter 1 Core Rules active: Recognized nations, mandatory ticket, matching Document IDs, ECO-only for civilians.", false);
        yield return ("Asylum Paper and Diplomatic Auth must not be expired (>= 2130-01-06).", false);
        yield return ("Watch the BOOTH SCALE: heavy readings warn of hidden weight (not always illegal!).", true);
        yield return ("Use the interactive X-RAY lens to scan suitcases. Deny: Mana Crystal, Unregistered Drone, Flintlock Pistol, Spore Jar.", true);
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        base.OnValidateNpc(gameManager, discrepancies);
    }
}
