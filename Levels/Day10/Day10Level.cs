namespace Game.Levels;

using System.Collections.Generic;
using Game.Core;
using Game.Levels.Day6To8;

/// <summary>
/// Day 10 (Chapter 2-5 Boss) — Underground Network Finale: Live Shortwave Radio & Moral Dilemmas (2130-01-10).
/// Combines all Chapter 2 physical & intel tools (Scale, X-Ray, BOLO, Spy Quiz, Exact Ticket Date)
/// with live Shortwave Radio mid-shift bans and Moral Dilemmas / Bribes.
/// </summary>
public partial class Day10Level : Day6to8LevelBase
{
    private static readonly string[] ContrabandList =
    {
        "Mana Crystal",
        "Unregistered Drone",
        "Flintlock Pistol",
        "Spore Jar"
    };

    public Day10Level()
    {
        _configJsonPath = "res://Levels/Day10/day_config.json";
        _fallbackDayNumber = 10;
        _fallbackGameDate = "2130-01-10";
        _fallbackNextNpcDelay = 1.8f;
    }

    protected override bool UseWeightScale => true;
    protected override bool UseXRay => true;
    protected override bool UseBoloBoard => true;
    protected override bool UseSpyQuiz => true;
    protected override bool UseRadio => true;
    protected override bool UseDilemmas => true;
    protected override bool CheckTicketDate => true;
    protected override string[] BannedItems => ContrabandList;

    protected override IEnumerable<BoloEntry> GetBoloEntries()
    {
        yield return new BoloEntry
        {
            Title = "Wanted Rebel Courier",
            Clue = "DENY any Human from Kuseropia Repubationtopia born in 2092.",
            MatchSpecies = "human",
            MatchCountry = "Kuseropia Repubationtopia",
            MatchBirthYear = "2092"
        };
    }

    protected override IEnumerable<RadioBroadcast> GetRadioBroadcasts()
    {
        yield return new RadioBroadcast
        {
            TriggerNpcIndex = 3,
            Headline = "TRAIN EXPRESS-14 COMPROMISED",
            Detail = "Effective immediately: DENY all passengers arriving on train EXPRESS-14.",
            BanTrainId = "EXPRESS-14",
            TriggerPowerFlicker = true
        };
        yield return new RadioBroadcast
        {
            TriggerNpcIndex = 8,
            Headline = "KUSESTAN BORDER ZONE LOCKDOWN",
            Detail = "Effective immediately: DENY all entrants with Kusestan passports.",
            BanCountry = "Kusestan",
            TriggerPowerFlicker = true
        };
    }

    protected override IEnumerable<(string text, bool isNew)> GetBulletinRules()
    {
        yield return ("Chapter 2 Finale: Scale, X-Ray, BOLO, Spy Quiz, Core IDs & Exact Ticket Date (2130-01-10) are ALL active.", false);
        yield return ("Watch the RADIO tab: urgent mid-shift broadcasts will add new bans while you work!", true);
        yield return ("Booth EVENT encounters: bribes and pleas for mercy test your integrity vs. protocol.", true);
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        base.OnValidateNpc(gameManager, discrepancies);
    }
}
