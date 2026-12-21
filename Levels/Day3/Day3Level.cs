namespace Game.Levels;

using Godot;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Day 3 — Slightly Harder (Elevated Border Audit).
/// 10 NPC đa dạng (tốc độ vào quầy nhanh hơn nhẹ: 2.5s).
/// Luật bổ sung:
/// 1. Bắt buộc có Vé tàu và ngày đi không quá hạn.
/// 2. Quốc gia cấp hộ chiếu phải thuộc 6 quốc gia được công nhận.
/// 3. Đối chiếu định dạng & trùng khớp Document ID (XXX-NNNN-X) trên mọi giấy tờ.
/// </summary>
public partial class Day3Level : BaseDayLevel
{
    public Day3Level()
    {
        _configJsonPath = "res://Levels/Day3/day_config.json";
        _fallbackDayNumber = 3;
        _fallbackGameDate = "2130-01-03";
        _fallbackNextNpcDelay = 2.5f;
    }

    public override void OnDayStart(GameManager gameManager)
    {
        base.OnDayStart(gameManager);
        UpdateQueueCounter(0, GetNpcFolders().Length);
        GD.Print("[Day3Level]: Bắt đầu ca trực Day 3 (Elevated Audit - 10 NPC).");
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        ValidateRecognizedNation(gameManager, discrepancies);
        ValidateMandatoryTrainTicket(gameManager, discrepancies);
        ValidateTicketTravelDateNotExpired(gameManager, discrepancies);
        ValidateAllDocumentIds(gameManager, discrepancies, requireCountryPrefix: false);
    }
}
