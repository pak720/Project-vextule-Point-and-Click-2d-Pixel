namespace Game.Levels;

using Godot;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 5 — Super Hard (State of Emergency / High-Alert Lockdown).
/// 14 NPC (nhịp cực nhanh 1.2s, tốc độ đi 1.25s), đồng hồ 3 phút 30 giây (210s),
/// 0 cảnh cáo miễn phí (phạt ngay -10 CR), lương +8 CR.
///
/// ĐẶC BIỆT: Cho lọt BẤT KỲ đối tượng truy nã nào (Kaelen Frost / Morgath Vex) -> GAME OVER NGAY LẬP TỨC!
///
/// Luật chồng tầng cực khó:
/// 1. Toàn bộ luật đối chiếu ID (định dạng + trùng khớp + tiền tố quốc gia), quốc gia hợp lệ, vé tàu (ECO cho dân thường) & mọi hạn dùng >= 2130-01-05.
/// 2. DANH SÁCH TRUY NÃ (Wanted List): Kaelen Frost & Morgath Vex — APPROVE = GAME OVER NGAY LẬP TỨC!
/// 3. ĐÌNH CHỈ MÃ TỊ NẠN: REBEL-041-BOOT bị vô hiệu hóa hôm nay (ghi đè Sổ Luật cũ).
/// 4. CÁCH LY KUSESTAN: Công dân Kusestan bắt buộc có Đơn tị nạn hoặc Giấy ngoại giao (cấm vận Khanate ngày 4 đã dỡ bỏ).
/// 5. KIỂM TRA SÂU: Mã con dấu ngoại giao (MOFA-XXX-NN) phải khớp quốc gia & Mã vân tay tị nạn (FP_HUMAN/ELF/ORC/BEAST_) phải khớp chủng tộc.
/// </summary>
public partial class Day5Level : BaseDayLevel
{
    public Day5Level()
    {
        _configJsonPath = "res://Levels/Day5/day_config.json";
        _fallbackDayNumber = 5;
        _fallbackGameDate = "2130-01-05";
        _fallbackNextNpcDelay = 1.2f;
    }

    public override void OnDayStart(GameManager gameManager)
    {
        MountDailyWallUI(gameManager, showCountryCodesStrip: true, highAlertTheme: true);
        UpdateQueueCounter(0, GetNpcFolders().Length);
        GD.Print("[Day5Level]: BÁO ĐỘNG ĐỎ! Bắt đầu ca trực Day 5 (Super Hard Lockdown - 03:30 timer, 0 warnings, Wanted = GAME OVER).");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        UpdateQueueCounter(npcIndex + 1, GetNpcFolders().Length);
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        // 1. Bộ luật nền tảng khắt khe (Day 3 + Day 4)
        ValidateRecognizedNation(gameManager, discrepancies);
        ValidateMandatoryTrainTicket(gameManager, discrepancies);
        ValidateTicketTravelDateNotExpired(gameManager, discrepancies);
        ValidateAllDocumentIds(gameManager, discrepancies, requireCountryPrefix: true);
        ValidateSecondaryDocumentExpiries(gameManager, discrepancies);
        ValidateFirstClassRequiresDiplomat(gameManager, discrepancies);

        // 2. Luật khẩn cấp riêng của Day 5 (Lockdown)
        ValidateWantedFugitives(gameManager, discrepancies);
        ValidateRevokedAsylumCodes(gameManager, discrepancies, "REBEL-041-BOOT");
        ValidateCountryRequiresSupportingDoc(
            gameManager,
            discrepancies,
            restrictedCountry: "Kusestan",
            allowAsylum: true,
            allowDiplomat: true
        );
        ValidateDiplomatSealCode(gameManager, discrepancies);
        ValidateAsylumFingerprintSpecies(gameManager, discrepancies);
    }

    public override void OnNpcProcessed(GameManager gameManager, int npcIndex, bool playerApproved, bool wasCorrect)
    {
        if (!playerApproved || gameManager?.CurrentPassport == null)
            return;

        string npcName = gameManager.CurrentPassport.Name ?? "";
        if (IsWantedFugitive(npcName))
        {
            GD.PrintErr($"[Day5Level]: CẢNH BÁO ĐỎ — Người chơi vừa đóng dấu APPROVE cho tội phạm truy nã '{npcName}'! Kích hoạt GAME OVER!");
            gameManager.TriggerImmediateGameOver(
                title: "GAME OVER — SECURITY BREACH",
                reason: $"You admitted WANTED FUGITIVE '{npcName.ToUpperInvariant()}' through Kusestan Border Control.\nAn emergency arrest warrant has been issued and your inspector license has been revoked.",
                offenderName: npcName
            );
        }
    }
}
