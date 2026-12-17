namespace Game.Levels;

using Godot;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 11 — Extreme (Final Counter-Intelligence Lockdown).
/// 15 NPC (nhịp cực nhanh 1.15s, đi 1.2s), đồng hồ 03:30 (210s), 0 cảnh cáo miễn phí, +10 CR / -12 CR.
///
/// Luật cao trào:
/// 1. TRUY NÃ KÉP (APPROVE = GAME OVER NGAY): Malakor Vance, Vexia Thorne (2 nhân vật Wanted mới) HOẶC Hộ chiếu đánh cắp KRP-4012-Z.
/// 2. CHECKSUM DOCUMENT ID: Ký tự cuối của XXX-NNNN-X phải trùng chữ cái đầu của Tên (First Name).
/// 3. CẤM VẬN OTHRYS: Từ chối công dân Othrys trừ khi có Giấy ngoại giao FULL IMMUNITY cấp cao.
/// 4. ĐÌNH CHỈ MÃ TỊ NẠN: CYBER-009-RAW bị vô hiệu hóa hôm nay.
/// 5. CHỈ TIÊU KPI CUỐI CA (OnDayEnd): Lợi nhuận ròng trong ngày (NetDayCredits) dưới +40 CR -> GAME OVER!
/// </summary>
public partial class Day11Level : BaseDayLevel
{
    public Day11Level()
    {
        _configJsonPath = "res://Levels/Day11/day_config.json";
        _fallbackDayNumber = 11;
        _fallbackGameDate = "2130-01-11";
        _fallbackNextNpcDelay = 1.15f;
    }

    public override bool ShouldPauseForBriefing() => true;

    public override void OnDayStart(GameManager gameManager)
    {
        MountDailyWallUI(gameManager, showCountryCodesStrip: true, highAlertTheme: true);
        UpdateQueueCounter(0, GetNpcFolders().Length);

        Sprite2D wantedPoster = GetNodeOrNull<Sprite2D>("WantedPosterSprite");
        if (wantedPoster != null)
        {
            wantedPoster.TextureFilter = TextureFilterEnum.Nearest;
            // Hiệu ứng nhịp thở cảnh báo nhẹ trên áp phích truy nã đỏ
            Tween pulse = CreateTween();
            pulse.SetLoops();
            pulse.TweenProperty(wantedPoster, "modulate", new Color(1.08f, 0.90f, 0.90f, 1.0f), 0.9f)
                 .SetTrans(Tween.TransitionType.Sine)
                 .SetEase(Tween.EaseType.InOut);
            pulse.TweenProperty(wantedPoster, "modulate", Colors.White, 0.9f)
                 .SetTrans(Tween.TransitionType.Sine)
                 .SetEase(Tween.EaseType.InOut);
        }

        GD.Print("[Day11Level]: BÁO ĐỘNG TỐI CAO! Bắt đầu ca trực Day 11 (Extreme Lockdown - KPI >= +40 CR, Wanted/Stolen ID = GAME OVER).");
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
        ValidateAllDocumentIds(gameManager, discrepancies, requireCountryPrefix: true);
        ValidateDocumentIdLastCharMatchesFirstName(gameManager, discrepancies);
        ValidateSecondaryDocumentExpiries(gameManager, discrepancies);
        ValidateDocumentChronologyAndMinAge(gameManager, discrepancies, minAgeYears: 18, allowSupportingDocExceptionForMinor: true);
        ValidateDiplomatSealCode(gameManager, discrepancies);
        ValidateAsylumFingerprintSpecies(gameManager, discrepancies);

        // Luật khẩn cấp Day 11
        ValidateWantedFugitives(gameManager, discrepancies);
        ValidateStolenDocumentIds(gameManager, discrepancies);
        ValidateRevokedAsylumCodes(gameManager, discrepancies, "CYBER-009-RAW");
        ValidateDiplomatImmunityPrivileges(gameManager, discrepancies, embargoedCountry: "Othrys");
    }

    public override void OnNpcProcessed(GameManager gameManager, int npcIndex, bool playerApproved, bool wasCorrect)
    {
        if (!playerApproved || gameManager?.CurrentPassport == null)
            return;

        string npcName = gameManager.CurrentPassport.Name ?? "";
        string docId = gameManager.CurrentPassport.DocumentId ?? "";

        if (IsWantedFugitive(npcName))
        {
            GD.PrintErr($"[Day11Level]: BÁO ĐỘNG ĐỎ — Cho lọt đối tượng truy nã '{npcName}'! Kích hoạt GAME OVER!");
            gameManager.TriggerImmediateGameOver(
                title: "GAME OVER — SECURITY BREACH",
                reason: $"You admitted WANTED FUGITIVE '{npcName.ToUpperInvariant()}' during Final Lockdown.\nSecurity forces have detained you for treason.",
                offenderName: npcName
            );
            return;
        }

        if (IsStolenDocumentId(docId))
        {
            GD.PrintErr($"[Day11Level]: BÁO ĐỘNG ĐỎ — Cho lọt hộ chiếu đánh cắp '{docId}' ({npcName})! Kích hoạt GAME OVER!");
            gameManager.TriggerImmediateGameOver(
                title: "GAME OVER — STOLEN CREDENTIALS",
                reason: $"You admitted an infiltrator using STOLEN PASSPORT ID '{docId.ToUpperInvariant()}' ({npcName}).\nYour border clearance has been permanently revoked.",
                offenderName: $"{npcName} [{docId}]"
            );
        }
    }

    public override void OnDayEnd(GameManager gameManager)
    {
        if (MinDayNetCredits != int.MinValue && DayManager.NetDayCredits < MinDayNetCredits)
        {
            GD.PrintErr($"[Day11Level]: KHÔNG ĐẠT CHỈ TIÊU KPI! NetDayCredits = {DayManager.NetDayCredits} CR < {MinDayNetCredits} CR -> GAME OVER!");
            gameManager.TriggerImmediateGameOver(
                title: "FIRED — FAILED PERFORMANCE QUOTA",
                reason: $"Your Day 11 net shift earnings ({DayManager.NetDayCredits} CR) fell below the Ministry minimum quota ({MinDayNetCredits} CR).\nThe Ministry of Immigration has terminated your contract.",
                offenderName: ""
            );
        }
    }
}
