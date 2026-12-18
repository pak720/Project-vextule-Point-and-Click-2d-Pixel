namespace Game.Levels;

using System.Collections.Generic;
using Game.Core;
using Game.Levels.Day6To8;

/// <summary>
/// Day 7: Intel & Espionage — adds the Wanted / BOLO Corkboard, Cultural Shibboleth Spy Quiz,
/// and same-day train ticket date verification.
/// </summary>
public partial class Day7Level : Day6to8LevelBase
{
    private static readonly string[] ContrabandList =
    {
        "Mana Crystal",
        "Unregistered Drone",
        "Flintlock Pistol",
        "Spore Jar"
    };

    public Day7Level()
    {
        _configJsonPath = "res://Levels/Day7/day_config.json";
        _fallbackDayNumber = 7;
        _fallbackGameDate = "2134-11-07";
        _fallbackNextNpcDelay = 2.5f;
    }

    protected override bool UseWeightScale => true;
    protected override bool UseXRay => true;
    protected override bool UseBoloBoard => true;
    protected override bool UseSpyQuiz => true;
    protected override bool CheckTicketDate => true;
    protected override string[] BannedItems => ContrabandList;

    protected override IEnumerable<BoloEntry> GetBoloEntries()
    {
        yield return new BoloEntry
        {
            Title = "Stolen Passport Batch #74",
            Clue = "DENY any passport whose ID starts with 'SYL-74'.",
            MatchIdPrefix = "SYL-74"
        };
        yield return new BoloEntry
        {
            Title = "Fugitive: Sylvarian Elf (Born 2085)",
            Clue = "DENY any Elf from Sylvaria born in 2085 — wanted for border smuggling.",
            MatchSpecies = "elf",
            MatchCountry = "Sylvaria",
            MatchBirthYear = "2085"
        };
    }

    protected override IEnumerable<(string text, bool isNew)> GetBulletinRules()
    {
        yield return ("Standard document checks + Booth Scale & Interactive Suitcase X-Ray remain active.", false);
        yield return ("Train ticket travel date must be TODAY (2134-11-07).", true);
        yield return ("Check the BOLO corkboard: deny fugitives or stolen IDs even if their papers look valid.", true);
        yield return ("Use QUIZ: ask a homeland question and compare against the Nations Gazetteer to catch spies.", true);
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        base.OnValidateNpc(gameManager, discrepancies);
    }
}
