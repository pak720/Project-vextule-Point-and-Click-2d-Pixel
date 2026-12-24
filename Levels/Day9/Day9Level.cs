namespace Game.Levels;

using Godot;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 9 (Chapter 2-4) — Diplomatic Crisis & Identity Spoofing (2130-01-09).
/// Re-ordered from legacy Day 10: FULL IMMUNITY diplomat ranks, strict asylum reason filter,
/// face-swapped impostors, and the mid-shift EXPRESS-25 hijacking alert (which carries over into Chapter 3 Day 12!).
/// </summary>
public partial class Day9Level : BaseDayLevel
{
    private static readonly string[] AllowedAsylumReasons = { "Political Persecution", "War Refugee" };
    private static readonly string[] PeacefulNations = { "Eldoria", "Sylvaria" };

    private bool _midShiftAlertActive = false;

    public Day9Level()
    {
        _configJsonPath = "res://Levels/Day9/day_config.json";
        _fallbackDayNumber = 9;
        _fallbackGameDate = "2130-01-09";
        _fallbackNextNpcDelay = 1.35f;
    }

    public override bool ShouldPauseForBriefing() => true;

    public override void OnDayStart(GameManager gameManager)
    {
        _midShiftAlertActive = false;
        MountDailyWallUI(gameManager, showCountryCodesStrip: true, highAlertTheme: false);
        UpdateQueueCounter(0, GetNpcFolders().Length);
        GD.Print("[Day9Level]: Started Chapter 2-4 (Day 9: Diplomatic Crisis & Impostors - 2130-01-09).");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        base.OnBeforeNpcEnter(gameManager, npcIndex, folderPath);

        if (!_midShiftAlertActive && MidShiftAlertNpcIndex >= 0 && npcIndex >= MidShiftAlertNpcIndex)
        {
            _midShiftAlertActive = true;
            ShowMidShiftAlertBanner(MidShiftAlertText);
            GD.Print($"[Day9Level]: MID-SHIFT ALERT at NPC #{npcIndex + 1} -> Suspending '{MidShiftSuspendedTrain}'!");
        }
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        ValidateRecognizedNation(gameManager, discrepancies);
        ValidateMandatoryTrainTicket(gameManager, discrepancies);
        ValidateTicketExactTravelDate(gameManager, discrepancies);
        ValidateTicketSeatClassConsistency(gameManager, discrepancies);
        ValidateAllDocumentIds(gameManager, discrepancies, requireCountryPrefix: true);
        ValidateSecondaryDocumentExpiries(gameManager, discrepancies);
        ValidateDocumentChronologyAndMinAge(gameManager, discrepancies, minAgeYears: 18, allowSupportingDocExceptionForMinor: true);
        ValidateDiplomatSealCode(gameManager, discrepancies);
        ValidateAsylumFingerprintSpecies(gameManager, discrepancies);

        ValidateDiplomatImmunityPrivileges(gameManager, discrepancies, embargoedCountry: "Khanate");
        ValidateAsylumReasonsAndPeacefulNations(gameManager, discrepancies, AllowedAsylumReasons, PeacefulNations);
        ValidateImpostorFaceMismatch(gameManager, discrepancies, CurrentNpcFolderPath);

        var activeSuspended = new List<string>(SuspendedTrains);
        if (_midShiftAlertActive && !string.IsNullOrWhiteSpace(MidShiftSuspendedTrain))
        {
            activeSuspended.Add(MidShiftSuspendedTrain);
        }
        ValidateSuspendedTrains(gameManager, discrepancies, activeSuspended);
    }
}
