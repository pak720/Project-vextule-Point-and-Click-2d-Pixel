namespace Game.Levels;

using Godot;
using System;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 12 — SHIFTING RULES & STOLEN IDENTITIES (2130-01-12).
/// - 14 NPC | Đồng hồ 03:15 (195s) | Delay 1.1s.
/// - Đổi luật giữa ca sau NPC #6 (Mid-Shift Amendment):
///   + Nửa đầu (#1-#6): Cấm tàu EXPRESS-25; Ngoại giao được đi hạng FIRST.
///   + Nửa sau (#7-#14): Mở lại EXPRESS-25; Cấm TOÀN BỘ hạng FIRST kể cả Ngoại giao; Truy nã DMITRI VEX (Approve = GAME OVER).
/// - Tráo mặt NPC ở #5 (Orin Kestrel) và #12 (Mina Ashford) — soi bằng nút ! (Avatar <-> NPC).
/// - Trùng Document ID nhân bản: #11 (Garrick Vane) dùng lại ID 'KUS-4410-M' của #2 (Tomas Kral).
/// </summary>
public partial class Day12Level : LateGameDayLevel
{
    private bool _amendmentActive;
    private readonly Dictionary<string, string> _seenDocumentIds = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> FaceSwapOverrides = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Orin Kestrel"] = "res://Assets/Sprites/Characters/ragnar_bloodtusk.png",
        ["Mina Ashford"] = "res://Assets/Sprites/Characters/elena_vasquez.png"
    };

    private static readonly string[] Phase1Directives =
    {
        "STRICT ID AUDIT: Match XXX-NNNN-X + Country Prefix across ALL papers.",
        "TRAIN LOCKDOWN: DENY any passenger on train EXPRESS-25.",
        "CLASS RULE: FIRST class allowed ONLY with valid Diplomatic Auth.",
        "IDENTITY WATCH: Check NPC face vs Passport Photo & watch for CLONED IDs."
    };

    private static readonly string[] Phase2Directives =
    {
        "[!] MID-SHIFT AMENDMENT: EXPRESS-25 REOPENED (now allowed).",
        "[!] ALL FIRST-CLASS TICKETS BANNED (even for Diplomats!).",
        "[!] WANTED FUGITIVE: DMITRI VEX — APPROVE = IMMEDIATE GAME OVER!",
        "IDENTITY WATCH: Check NPC face vs Photo & reject CLONED Document IDs."
    };

    public Day12Level()
    {
        _configJsonPath = "res://Levels/Day12/day_config.json";
        _fallbackDayNumber = 12;
        _fallbackGameDate = "2130-01-12";
        _fallbackNextNpcDelay = 1.1f;
    }

    public override void OnDayStart(GameManager gameManager)
    {
        _amendmentActive = false;
        _seenDocumentIds.Clear();
        InitializeLateGameHud(
            gameManager,
            subtitle: "SHIFTING RULES",
            shiftDurationSeconds: 195f,
            enforceTimer: true,
            initialDirectives: Phase1Directives,
            highAlert: false
        );
        ActiveBannedTrains.Add("EXPRESS-25");
        GD.Print("[Day12Level]: Bắt đầu ca trực Day 12 (14 NPC, 03:15, Mid-Shift Amendment sau NPC #6).");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        ResetPerNpcDynamicFlags();
        UpdateQueueLabel(npcIndex + 1);

        // Kích hoạt ĐỔI LUẬT GIỮA CA ngay trước NPC #7 (index 6)
        if (npcIndex == 6 && !_amendmentActive)
        {
            _amendmentActive = true;
            ActiveBannedTrains.Remove("EXPRESS-25");
            UpdateWallDirectives(Phase2Directives);
            ShowEmergencyBulletin("[!] EMERGENCY AMENDMENT: EXPRESS-25 OPEN | ALL FIRST BANNED | WANTED: DMITRI VEX", new Color(1f, 0.36f, 0.30f), 6.5f);
            GD.Print("[Day12Level]: ĐỔI LUẬT GIỮA CA! EXPRESS-25 mở lại, cấm toàn bộ FIRST, truy nã DMITRI VEX.");
        }

        string name = gameManager.CurrentPassport?.Name?.Trim() ?? "";
        if (FaceSwapOverrides.TryGetValue(name, out string fakeBoothSprite))
        {
            OverrideNpcBoothVisual(gameManager, fakeBoothSprite);
        }

        // Kiểm tra trùng ID đã đi qua trước đó trong ca
        string docId = gameManager.CurrentPassport?.DocumentId?.Trim() ?? "";
        if (!string.IsNullOrEmpty(docId) && _seenDocumentIds.TryGetValue(docId, out string firstHolder)
            && !string.Equals(firstHolder, name, StringComparison.OrdinalIgnoreCase))
        {
            CurrentNpcHasClonedId = true;
            CurrentNpcClonedIdSource = firstHolder;
        }
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        ValidateRecognizedNation(gameManager, discrepancies);
        ValidateMandatoryTrainTicket(gameManager, discrepancies);
        ValidateTicketTravelDate(gameManager, discrepancies, exactTodayOnly: false);
        ValidateAllDocumentIds(gameManager, discrepancies, requireCountryPrefix: true);
        ValidateSecondaryExpiriesAndChronology(gameManager, discrepancies, checkIssueDate: false);
        ValidateBannedTrains(gameManager, discrepancies);
        ValidateFirstClassRule(gameManager, discrepancies, banEvenForDiplomats: _amendmentActive);
        ValidateDiplomatSealAndImmunity(gameManager, discrepancies);
        ValidateAsylumDeepCheck(gameManager, discrepancies);

        if (CurrentNpcHasFaceMismatch)
            AddUnique(discrepancies, "Mạo danh nhân dạng: Khuôn mặt NPC tại quầy KHÔNG khớp ảnh trên Hộ chiếu.");

        if (CurrentNpcHasClonedId)
            AddUnique(discrepancies, $"Hộ chiếu nhân bản: Document ID '{gameManager.CurrentPassport?.DocumentId}' đã được '{CurrentNpcClonedIdSource}' sử dụng trước đó trong ca!");

        string name = gameManager.CurrentPassport?.Name?.Trim() ?? "";
        if (_amendmentActive && string.Equals(name, "Dmitri Vex", StringComparison.OrdinalIgnoreCase))
            AddUnique(discrepancies, "TỘI PHẠM TRUY NÃ KHẨN CẤP: Dmitri Vex!");
    }

    public override void OnNpcProcessed(GameManager gameManager, int npcIndex, bool playerApproved, bool wasCorrect)
    {
        string name = gameManager.CurrentPassport?.Name?.Trim() ?? "";
        string docId = gameManager.CurrentPassport?.DocumentId?.Trim() ?? "";

        if (!string.IsNullOrEmpty(docId) && !_seenDocumentIds.ContainsKey(docId))
            _seenDocumentIds[docId] = name;

        if (_amendmentActive && playerApproved && string.Equals(name, "Dmitri Vex", StringComparison.OrdinalIgnoreCase))
        {
            TriggerEndgameOverlay(
                "GAME OVER — SECURITY BREACH",
                "WANTED FUGITIVE 'DMITRI VEX' ADMITTED",
                "You stamped APPROVED on emergency fugitive Dmitri Vex after the mid-shift amendment.\nBorder Security has revoked your clearance immediately.",
                isVictory: false
            );
        }
    }
}
