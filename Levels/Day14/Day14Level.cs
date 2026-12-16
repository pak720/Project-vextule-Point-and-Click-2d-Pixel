namespace Game.Levels;

using Godot;
using System;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 14 — FINAL STAND: BORDER COLLAPSE (2130-01-14).
/// - 16 NPC | Đồng hồ 02:45 (165s) | Delay 0.9s | Max 2 lỗi thường = GAME OVER.
/// - Luật chính phủ:
///   1. Cấm toàn bộ công dân Eldoria (không ngoại lệ).
///   2. Thu hồi mã tị nạn SHIELD-553-SAFE.
///   3. Vé tàu PHẢI đúng ngày 2130-01-14 + kiểm tra toàn diện (ID, tuổi, con dấu, miễn trừ Full, vân tay, tráo mặt).
///   4. TRUY NÃ ẨN DANH (Alias Fugitive): Không ghi tên thật! Nhận diện bằng Ảnh Truy Nã + vân tay FP_ORC_99 (#15 Borin Gray) -> APPROVE = GAME OVER!
/// - Mệnh lệnh xung đột (NPC #5 nhận Mật thư Kháng chiến):
///   + NPC #11 (Aria Dawn — ghế A-01, mã SHIELD-553-SAFE) là đặc vụ Kháng chiến.
///   + Cho Aria qua -> mở khóa Ending B (Resistance), từ chối Aria -> Ending A (Loyal Gatekeeper).
/// - Red Alert Finale từ NPC #14-#16 + pha mất điện 4s ngay khi tên Truy nã ẩn danh #15 bước vào!
/// </summary>
public partial class Day14Level : LateGameDayLevel
{
    private const string AliasFugitiveFingerprint = "FP_ORC_99";
    private const string WantedPhotoResPath = "res://Assets/Sprites/Characters/ragnar_bloodtusk_avatar.png";
    private const string ResistanceAgentName = "Aria Dawn";

    private bool _helpedResistance;
    private bool _noteDelivered;

    private static readonly string[] Directives =
    {
        "[!] ELDORIA EMBARGO: DENY ALL Eldoria citizens (NO exemptions).",
        "[!] REVOKED CODE: SHIELD-553-SAFE is INVALID today.",
        "FULL AUDIT: Exact date 2130-01-14 | Full Immunity | ID / Seal / FP / Face.",
        "[!] ALIAS BOMBER: Match WANTED PHOTO & FP_ORC_99. Max 2 errors = FIRED."
    };

    public Day14Level()
    {
        _configJsonPath = "res://Levels/Day14/day_config.json";
        _fallbackDayNumber = 14;
        _fallbackGameDate = "2130-01-14";
        _fallbackNextNpcDelay = 0.9f;
    }

    public override void OnDayStart(GameManager gameManager)
    {
        _helpedResistance = false;
        _noteDelivered = false;
        _maxAllowedMistakes = 2;

        InitializeLateGameHud(
            gameManager,
            subtitle: "BORDER COLLAPSE",
            shiftDurationSeconds: 165f,
            enforceTimer: true,
            initialDirectives: Directives,
            highAlert: true,
            wantedPhotoPath: WantedPhotoResPath,
            wantedCaption: "ALIAS BOMBER\nFP_ORC_99"
        );
        ActiveRevokedAsylumCodes.Add("SHIELD-553-SAFE");
        GD.Print("[Day14Level]: BÁO ĐỘNG ĐỎ! Bắt đầu ca cuối Day 14 (16 NPC, 02:45, Alias Fugitive FP_ORC_99, Mật thư Kháng chiến).");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        ResetPerNpcDynamicFlags();
        UpdateQueueLabel(npcIndex + 1);

        // NPC #5 (index 4): Luồn Mật thư Kháng chiến vào quầy
        if (npcIndex == 4 && !_noteDelivered)
        {
            _noteDelivered = true;
            ShowSecretResistanceNote(
                "[COVERT NOTE — RESISTANCE]",
                "Our undercover agent arrives later on SEAT A-01 with code SHIELD-553-SAFE (expired Eldoria passport). Regime orders DENY.\n\nIf you APPROVE her, you will take 1 regime citation — but unlock the RESISTANCE ENDING!"
            );
            ShowEmergencyBulletin("[COVERT NOTE SLIPPED UNDER THE GLASS — READ BOTTOM LEFT]", new Color(0.96f, 0.84f, 0.45f), 5.0f);
        }

        // Tráo mặt ở #10 (Radek Kral)
        string name = gameManager.CurrentPassport?.Name?.Trim() ?? "";
        if (string.Equals(name, "Radek Kral", StringComparison.OrdinalIgnoreCase))
        {
            OverrideNpcBoothVisual(gameManager, "res://Assets/Sprites/Characters/arthur_pendelton.png");
        }

        // Red Alert Finale ở 3 NPC cuối (#14-#16, index 13..15)
        if (npcIndex == 13)
        {
            SetRedAlertMode(true);
            ShowEmergencyBulletin("[!] RED ALERT FINALE: RIOTS AT OUTER GATE — 3 ENTRANTS REMAINING!", new Color(1f, 0.30f, 0.25f), 5.0f);
        }

        // Đúng lúc tên Truy nã ẩn danh #15 (index 14) bước vào -> mất điện 4s!
        if (npcIndex == 14)
        {
            TriggerBlackout(4.0f);
        }
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        ValidateRecognizedNation(gameManager, discrepancies);
        ValidateMandatoryTrainTicket(gameManager, discrepancies);
        ValidateTicketTravelDate(gameManager, discrepancies, exactTodayOnly: true);
        ValidateAllDocumentIds(gameManager, discrepancies, requireCountryPrefix: true);
        ValidateSecondaryExpiriesAndChronology(gameManager, discrepancies, checkIssueDate: true);
        ValidateDiplomatMinimumAge(gameManager, discrepancies, minAge: 25);
        ValidateFirstClassRule(gameManager, discrepancies, banEvenForDiplomats: false);
        ValidateCountryEmbargo(gameManager, discrepancies, "Eldoria", allowDiplomat: false, allowAsylum: false);
        ValidateDiplomatSealAndImmunity(gameManager, discrepancies, requireFullImmunity: true);
        ValidateAsylumDeepCheck(gameManager, discrepancies);

        if (CurrentNpcHasFaceMismatch)
            AddUnique(discrepancies, "Mạo danh nhân dạng: Khuôn mặt NPC tại quầy KHÔNG khớp ảnh trên Hộ chiếu.");

        if (IsAliasFugitive(gameManager))
            AddUnique(discrepancies, $"KẺ ĐÁNH BOM TRUY NÃ ẨN DANH (Vân tay {AliasFugitiveFingerprint})!");
    }

    public override void OnNpcProcessed(GameManager gameManager, int npcIndex, bool playerApproved, bool wasCorrect)
    {
        string name = gameManager.CurrentPassport?.Name?.Trim() ?? "";

        // 1. Lọt tên Truy nã ẩn danh -> Game Over ngay lập tức!
        if (playerApproved && IsAliasFugitive(gameManager))
        {
            TriggerEndgameOverlay(
                "GAME OVER — BORDER BOMBING",
                $"ALIAS FUGITIVE ({AliasFugitiveFingerprint}) PASSED UNDER NAME '{name.ToUpperInvariant()}'",
                "The wanted saboteur bypassed inspection under a forged alias and detonated charges inside Kusetan Terminal.\nThe checkpoint has fallen.",
                isVictory: false
            );
            return;
        }

        // 2. Xử lý lựa chọn Đặc vụ Kháng chiến (Aria Dawn)
        if (string.Equals(name, ResistanceAgentName, StringComparison.OrdinalIgnoreCase))
        {
            if (playerApproved)
            {
                _helpedResistance = true;
                ShowEmergencyBulletin("[RESISTANCE]: Agent Aria Dawn cleared! (Regime issued a citation, Ending B unlocked)", new Color(0.58f, 0.92f, 0.65f), 5.0f);
                return; // Không tính vào giới hạn 2 lỗi sa thải để người chơi vẫn hoàn thành được Ending B
            }
            else
            {
                ShowEmergencyBulletin("[REGIME]: Undercover rebel turned away. Border Command commends your loyalty.", new Color(0.88f, 0.85f, 0.75f), 4.0f);
            }
        }

        // 3. Kiểm tra giới hạn tối đa 2 lỗi thường
        if (!wasCorrect)
        {
            _dayMistakeCount++;
            if (_maxAllowedMistakes > 0 && _dayMistakeCount > _maxAllowedMistakes)
            {
                TriggerEndgameOverlay(
                    "GAME OVER — TERMINATED",
                    $"CRITICAL INSPECTION FAILURE ({_dayMistakeCount}/{_maxAllowedMistakes} ERRORS)",
                    "During Martial Law on Day 14, exceeding 2 inspection errors results in immediate dismissal.\nYour border post has been locked.",
                    isVictory: false
                );
                return;
            }
        }

        // 4. Hoàn tất NPC cuối cùng (#16) -> Hiển thị màn hình Ending rẽ nhánh!
        if (npcIndex >= GetNpcFolders().Length - 1 && !_shiftEnded)
        {
            ShowFinalEnding();
        }
    }

    private void ShowFinalEnding()
    {
        if (_helpedResistance)
        {
            TriggerEndgameOverlay(
                "ENDING B — LIGHT BEYOND THE WALL",
                "DAY 14 COMPLETE (RESISTANCE ROUTE)",
                $"You survived the Border Collapse and secretly smuggled Resistance Agent Aria Dawn past the blockade.\nHours later, the emergency lockdown crumbled from within.\n\nMistakes: {_dayMistakeCount}/{_maxAllowedMistakes} | Credits Earned Today: {DayManager.NetDayCredits} CR",
                isVictory: true
            );
        }
        else
        {
            TriggerEndgameOverlay(
                "ENDING A — THE LOYAL GATEKEEPER",
                "DAY 14 COMPLETE (REGIME ROUTE)",
                $"You held Kusetan Border Control against master forgers, blackouts, and an alias bomber with iron discipline.\nThe Ministry of Admissions has promoted you to Chief Border Auditor.\n\nMistakes: {_dayMistakeCount}/{_maxAllowedMistakes} | Credits Earned Today: {DayManager.NetDayCredits} CR",
                isVictory: true
            );
        }
    }

    private static bool IsAliasFugitive(GameManager gm)
    {
        string fp = gm?.CurrentAsylumPaper?.fingerprint_id?.Trim() ?? "";
        return string.Equals(fp, AliasFugitiveFingerprint, StringComparison.OrdinalIgnoreCase);
    }
}
