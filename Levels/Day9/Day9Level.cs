namespace Game.Levels;

using Godot;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 9 — Hard (Rail Schedule & Chronology Audit).
/// 12 NPC (nhịp nhanh 1.5s, đi 1.4s), đồng hồ 03:30 (210s), 1 cảnh cáo miễn phí, +7 CR / -8 CR.
///
/// Luật nổi bật:
/// 1. Vé tàu phải ĐÚNG CHÍNH XÁC ngày 2130-01-09 (sai trước/sau đều từ chối).
/// 2. Hạng vé khớp dãy ghế: First = A-xx, ECO = B-xx / C-xx.
/// 3. Đình chỉ tuyến tàu TRANS-04.
/// 4. Kiểm tra ngày cấp giấy tờ phụ (issue_date <= 2130-01-09) và độ tuổi tối thiểu 18 (trừ có Đơn tị nạn / Ngoại giao).
/// 5. Duy trì kiểm tra 6 quốc gia công nhận, Document ID + tiền tố quốc gia, hạn giấy tờ phụ và hạng First cho Ngoại giao.
/// </summary>
public partial class Day9Level : BaseDayLevel
{
    public Day9Level()
    {
        _configJsonPath = "res://Levels/Day9/day_config.json";
        _fallbackDayNumber = 9;
        _fallbackGameDate = "2130-01-09";
        _fallbackNextNpcDelay = 1.5f;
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

        GD.Print("[Day9Level]: Bắt đầu ca trực Day 9 (Schedule & Chronology Audit - 12 NPC, 03:30 timer).");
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
