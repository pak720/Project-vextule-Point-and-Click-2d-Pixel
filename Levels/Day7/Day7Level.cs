namespace Game.Levels;

using Godot;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 7 (Chapter 2-2) — Rail Schedule & Chronology Audit (2130-01-07).
/// Re-ordered from legacy Day 9 to bridge Physical Inspection (Day 6) and Espionage/BOLO (Day 8),
/// introducing exact same-day train ticket verification for the rest of the campaign.
/// </summary>
public partial class Day7Level : BaseDayLevel
{
    public Day7Level()
    {
        _configJsonPath = "res://Levels/Day7/day_config.json";
        _fallbackDayNumber = 7;
        _fallbackGameDate = "2130-01-07";
        _fallbackNextNpcDelay = 1.6f;
    }

    public override bool ShouldPauseForBriefing() => true;

    public override void OnDayStart(GameManager gameManager)
    {
        MountDailyWallUI(gameManager, showCountryCodesStrip: true, highAlertTheme: false);
        UpdateQueueCounter(0, GetNpcFolders().Length);

        Sprite2D noticeSprite = GetNodeOrNull<Sprite2D>("TrainNoticePoster");
        if (noticeSprite != null)
        {
            noticeSprite.TextureFilter = TextureFilterEnum.Nearest;
            noticeSprite.Modulate = new Color(1, 1, 1, 0);
            Tween fade = CreateTween();
            fade.TweenProperty(noticeSprite, "modulate:a", 1.0f, 0.35f)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.Out);
        }

        GD.Print("[Day7Level]: Started Chapter 2-2 (Day 7: Rail Schedule & Chronology Audit - 2130-01-07).");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        base.OnBeforeNpcEnter(gameManager, npcIndex, folderPath);
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        ValidateRecognizedNation(gameManager, discrepancies);
        ValidateMandatoryTrainTicket(gameManager, discrepancies);
        ValidateTicketExactTravelDate(gameManager, discrepancies);
        ValidateTicketSeatClassConsistency(gameManager, discrepancies);
        ValidateSuspendedTrains(gameManager, discrepancies, SuspendedTrains);
        ValidateAllDocumentIds(gameManager, discrepancies, requireCountryPrefix: true);
        ValidateSecondaryDocumentExpiries(gameManager, discrepancies);
        ValidateFirstClassRequiresDiplomat(gameManager, discrepancies);
        ValidateDocumentChronologyAndMinAge(
            gameManager,
            discrepancies,
            minAgeYears: 18,
            allowSupportingDocExceptionForMinor: true
        );
    }
}
