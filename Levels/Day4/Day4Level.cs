namespace Game.Levels;

using Godot;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 4 — Medium Hard (Khanate Embargo, ECO-Class Restriction & Tight 03:30 Timed Shift).
/// 12 NPC (nhịp nhanh 1.6s, tốc độ đi 1.45s), đồng hồ ca trực 3 phút 30 giây, chỉ 1 cảnh cáo miễn phí, phạt -8 CR.
/// Luật bổ sung rõ rệt so với Day 3:
/// 1. Lệnh cấm vận KHANATE: Từ chối công dân Khanate trừ khi có Giấy ủy quyền ngoại giao hợp lệ.
/// 2. HẠNG VÉ ECO CHO CÔNG DÂN THƯỜNG: Vé tàu hạng FIRST không kèm Giấy ngoại giao -> TỪ CHỐI.
/// 3. Kiểm tra hạn sử dụng của giấy tờ phụ (Asylum Paper & Diplomatic Auth >= 2130-01-04).
/// 4. Kiểm tra tiền tố 3 chữ cái của Document ID phải khớp quốc gia cấp hộ chiếu (KRP/SYL/KUS/KHA/ELD/OTH).
/// </summary>
public partial class Day4Level : BaseDayLevel
{
    public Day4Level()
    {
        _configJsonPath = "res://Levels/Day4/day_config.json";
        _fallbackDayNumber = 4;
        _fallbackGameDate = "2130-01-04";
        _fallbackNextNpcDelay = 1.6f;
    }

    public override void OnDayStart(GameManager gameManager)
    {
        MountDailyWallUI(gameManager, showCountryCodesStrip: true, highAlertTheme: false);
        UpdateQueueCounter(0, GetNpcFolders().Length);
        GD.Print("[Day4Level]: Bắt đầu ca trực Day 4 (Medium Hard - Khanate Embargo + ECO Class Only + 03:30 timer, 12 NPC).");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        UpdateQueueCounter(npcIndex + 1, GetNpcFolders().Length);
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        // Luật nền từ Day 3 + siết thêm tiền tố quốc gia trong Document ID
        ValidateRecognizedNation(gameManager, discrepancies);
        ValidateMandatoryTrainTicket(gameManager, discrepancies);
        ValidateTicketTravelDateNotExpired(gameManager, discrepancies);
        ValidateAllDocumentIds(gameManager, discrepancies, requireCountryPrefix: true);

        // Luật mới tạo bước nhảy độ khó của Day 4 (Medium Hard)
        ValidateSecondaryDocumentExpiries(gameManager, discrepancies);
        ValidateCountryEmbargo(gameManager, discrepancies, embargoedCountry: "Khanate", allowDiplomatException: true);
        ValidateFirstClassRequiresDiplomat(gameManager, discrepancies);
    }
}
