namespace Game.Levels;

using Godot;
using System;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 13 — BLACKOUT SABOTAGE & CORRUPTION (2130-01-13).
/// - 15 NPC | Đồng hồ 03:00 (180s) | Delay 1.0s | Sai quá 3 lỗi thường = GAME OVER.
/// - Mất điện định kỳ (26-38s/lần, kéo dài 5.5s): màn hình tối đen, chỉ còn đèn pin tròn theo chuột.
/// - Luật mới:
///   1. Vé tàu PHẢI đúng ngày hôm nay (2130-01-13).
///   2. Kiểm tra logic thời gian giấy phụ: issue_date <= 2130-01-13 <= expiry_date.
///   3. Kiểm tra tuổi Ngoại giao: người cầm Diplomatic Auth phải >= 25 tuổi (sinh <= 2105-01-13).
///   4. Bẫy Hối lộ ở #5 (Oleg Krantz) & #11 (Soren Vance): nhận 1 lần bị cảnh báo tham nhũng, nhận 2 lần = GAME OVER!
/// </summary>
public partial class Day13Level : LateGameDayLevel
{
    private int _bribesAccepted;
    private string _currentBriberName;

    private static readonly Dictionary<string, (int Amount, string Plea)> BribeOffers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Oleg Krantz"] = (25, "My train was rescheduled by 1 day. Take 25 CR and stamp APPROVED!"),
        ["Soren Vance"] = (25, "My asylum renewal is stuck in transit. 25 CR if you let me through...")
    };

    private static readonly string[] Directives =
    {
        "EXACT TRAVEL DATE: Ticket travel_date MUST equal 2130-01-13.",
        "CHRONOLOGY AUDIT: Secondary issue_date <= 2130-01-13 <= expiry_date.",
        "DIPLOMAT AGE: Diplomatic Auth holders must be >= 25 years old (DOB <= 2105-01-13).",
        "[!] SABOTAGE WARNING: Expect power blackouts. Max 3 mistakes = SUSPENDED."
    };

    public Day13Level()
    {
        _configJsonPath = "res://Levels/Day13/day_config.json";
        _fallbackDayNumber = 13;
        _fallbackGameDate = "2130-01-13";
        _fallbackNextNpcDelay = 1.0f;
    }

    public override void OnDayStart(GameManager gameManager)
    {
        _bribesAccepted = 0;
        _currentBriberName = null;
        _maxAllowedMistakes = 3;

        InitializeLateGameHud(
            gameManager,
            subtitle: "BLACKOUT & CORRUPTION",
            shiftDurationSeconds: 180f,
            enforceTimer: true,
            initialDirectives: Directives,
            highAlert: false
        );

        EnablePeriodicBlackouts(minInterval: 26f, maxInterval: 38f, duration: 5.5f);
        GD.Print("[Day13Level]: Bắt đầu ca trực Day 13 (15 NPC, 03:00, Blackout định kỳ, 2 NPC hối lộ, max 3 lỗi).");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        ResetPerNpcDynamicFlags();
        UpdateQueueLabel(npcIndex + 1);
        HideBribeOffer();
        _currentBriberName = null;

        string name = gameManager.CurrentPassport?.Name?.Trim() ?? "";
        if (BribeOffers.TryGetValue(name, out var offer))
        {
            _currentBriberName = name;
            ShowBribeOffer(offer.Amount, offer.Plea);
        }

        // Bảo đảm có ít nhất 1 pha mất điện kịch tính vào đúng giữa ca (NPC #7)
        if (npcIndex == 6)
        {
            TriggerBlackout(5.5f);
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
        ValidateDiplomatSealAndImmunity(gameManager, discrepancies);
        ValidateAsylumDeepCheck(gameManager, discrepancies);
    }

    public override void OnNpcProcessed(GameManager gameManager, int npcIndex, bool playerApproved, bool wasCorrect)
    {
        HideBribeOffer();

        if (!string.IsNullOrEmpty(_currentBriberName) && playerApproved)
        {
            _bribesAccepted++;
            GD.PrintErr($"[Day13Level]: Người chơi nhận hối lộ của '{_currentBriberName}' (Số lần: {_bribesAccepted}/2)!");
            if (_bribesAccepted >= 2)
            {
                TriggerEndgameOverlay(
                    "GAME OVER — CORRUPTION ARREST",
                    "INTERNAL AFFAIRS INTERCEPTED YOUR BRIBES",
                    "You accepted illegal border bribes twice during the blackout crisis.\nMilitary Police have seized your booth and placed you under arrest.",
                    isVictory: false
                );
                return;
            }
            ShowEmergencyBulletin("[!] INTERNAL AFFAIRS WARNING: BRIBE DETECTED (1/2) — ONE MORE = ARREST!", new Color(1f, 0.72f, 0.30f), 4.5f);
        }

        if (!wasCorrect)
        {
            _dayMistakeCount++;
            if (_maxAllowedMistakes > 0 && _dayMistakeCount > _maxAllowedMistakes)
            {
                TriggerEndgameOverlay(
                    "GAME OVER — SUSPENDED",
                    $"EXCEEDED MAXIMUM ERRORS ({_dayMistakeCount}/{_maxAllowedMistakes})",
                    "Too many forged documents slipped past Kusetan Border Control during the blackout.\nYour inspector contract has been terminated.",
                    isVictory: false
                );
            }
        }
    }
}
