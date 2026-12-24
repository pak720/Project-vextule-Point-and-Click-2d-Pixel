namespace Game.Levels;

using System.Collections.Generic;
using Game.Core;
using Game.Levels.Day6To8;

/// <summary>
/// Day 8 (Chapter 2-3) — Intel & Espionage (2130-01-08).
/// Combines Chapter 1 Core Rules, Weight Scale & Suitcase X-Ray, Exact Ticket Date,
/// Wanted / BOLO Corkboard, and Cultural Shibboleth Spy Quiz.
/// </summary>
public partial class Day8Level : Day6to8LevelBase
{
    private static readonly string[] ContrabandList =
    {
        "Mana Crystal",
        "Unregistered Drone",
        "Flintlock Pistol",
        "Spore Jar"
    };

    public Day8Level()
    {
        _configJsonPath = "res://Levels/Day8/day_config.json";
        _fallbackDayNumber = 8;
        _fallbackGameDate = "2130-01-08";
        _fallbackNextNpcDelay = 2.2f;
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
        yield return ("Core document audits + Booth Scale & Suitcase X-Ray remain active.", false);
        yield return ("Train ticket travel date must be TODAY (2130-01-08).", false);
        yield return ("Check the BOLO corkboard: deny fugitives or stolen IDs even if their papers look valid.", true);
        yield return ("Use QUIZ: ask a homeland question and compare against the Nations Gazetteer to catch spies.", true);
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        base.OnValidateNpc(gameManager, discrepancies);
    }
}
