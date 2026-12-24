namespace Game.Levels;

using Godot;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Script điều khiển riêng cho Day 2.
/// Dữ liệu 8 NPC và ngày game được nạp từ res://Levels/Day2/day_config.json.
/// Override các hook bên dưới khi muốn thêm sự kiện / luật riêng cho Day 2.
/// </summary>
public partial class Day2Level : BaseDayLevel
{
    public Day2Level()
    {
        _configJsonPath = "res://Levels/Day2/day_config.json";
        _fallbackDayNumber = 2;
        _fallbackGameDate = "2130-01-02";
    }

    public override void OnDayStart(GameManager gameManager)
    {
        MountDailyWallUI(gameManager, showCountryCodesStrip: false, highAlertTheme: false);
        UpdateQueueCounter(0, GetNpcFolders().Length);
        GD.Print("[Day2Level]: Bắt đầu ca trực Day 2.");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        base.OnBeforeNpcEnter(gameManager, npcIndex, folderPath);
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        // Day 2 sử dụng bộ luật đối chiếu chuẩn của GameManager (bao gồm Diplomatic Auth).
        // Có thể thêm luật riêng cho Day 2 tại đây (ví dụ: cấm quốc gia, sự kiện đặc biệt...).
    }
}
