namespace Game.Levels;

using Godot;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 10 — Very Hard (Diplomatic Crisis, Impostor Face Check & Mid-Shift Flash Alert).
/// 14 NPC (nhịp 1.35s, đi 1.3s), đồng hồ 03:30 (210s), 1 cảnh cáo miễn phí, +8 CR / -10 CR.
///
/// Luật nổi bật:
/// 1. Phân cấp Miễn trừ Ngoại giao: Chỉ FULL IMMUNITY (không phải Observer/Attache) mới được đi FIRST hoặc qua lệnh cấm vận Khanate.
/// 2. Sàng lọc Tị nạn: Chỉ chấp nhận 'Political Persecution' / 'War Refugee', và chặn đơn tị nạn từ nước hòa bình (Eldoria, Sylvaria).
/// 3. Bẫy Mạo danh ảnh mặt (2 NPC): Ảnh chân dung trên Hộ chiếu khác hoàn toàn khuôn mặt người đứng trước quầy.
/// 4. LỆNH KHẨN GIỮA CA (từ NPC #6 / npcIndex == 5): Bảng chỉ thị rung + bật cảnh báo đỏ đình chỉ tuyến EXPRESS-25 ngay trong ca!
/// </summary>
public partial class Day10Level : BaseDayLevel
{
    private static readonly string[] AllowedAsylumReasons = { "Political Persecution", "War Refugee" };
    private static readonly string[] PeacefulNations = { "Eldoria", "Sylvaria" };

    private bool _midShiftAlertActive = false;

    public Day10Level()
    {
        _configJsonPath = "res://Levels/Day10/day_config.json";
        _fallbackDayNumber = 10;
        _fallbackGameDate = "2130-01-10";
        _fallbackNextNpcDelay = 1.35f;
    }

    public override bool ShouldPauseForBriefing() => true;

    public override void OnDayStart(GameManager gameManager)
    {
        _midShiftAlertActive = false;
        MountDailyWallUI(gameManager, showCountryCodesStrip: true, highAlertTheme: false);
        UpdateQueueCounter(0, GetNpcFolders().Length);
        GD.Print("[Day10Level]: Bắt đầu ca trực Day 10 (Diplomatic Crisis - 14 NPC, Mid-Shift Alert tại NPC #6).");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        base.OnBeforeNpcEnter(gameManager, npcIndex, folderPath);

        if (!_midShiftAlertActive && MidShiftAlertNpcIndex >= 0 && npcIndex >= MidShiftAlertNpcIndex)
        {
            _midShiftAlertActive = true;
            ShowMidShiftAlertBanner(MidShiftAlertText);
            GD.Print($"[Day10Level]: KÍCH HOẠT LỆNH KHẨN GIỮA CA tại NPC #{npcIndex + 1} -> Đình chỉ tuyến '{MidShiftSuspendedTrain}'!");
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

        // Luật chuyên sâu Day 10
        ValidateDiplomatImmunityPrivileges(gameManager, discrepancies, embargoedCountry: "Khanate");
        ValidateAsylumReasonsAndPeacefulNations(gameManager, discrepancies, AllowedAsylumReasons, PeacefulNations);
        ValidateImpostorFaceMismatch(gameManager, discrepancies, CurrentNpcFolderPath);

        // Chặn tuyến tàu bị đình chỉ ban đầu + tuyến tàu phát sinh sau Lệnh Khẩn giữa ca
        var activeSuspended = new List<string>(SuspendedTrains);
        if (_midShiftAlertActive && !string.IsNullOrWhiteSpace(MidShiftSuspendedTrain))
        {
            activeSuspended.Add(MidShiftSuspendedTrain);
        }
        ValidateSuspendedTrains(gameManager, discrepancies, activeSuspended);
    }
}
