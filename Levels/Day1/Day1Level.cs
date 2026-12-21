namespace Game.Levels;

using Godot;
using System.Collections.Generic;
using Game.Core;

/// <summary>
/// Script điều khiển riêng cho Day 1.
/// Dữ liệu NPC và ngày game được nạp từ res://Levels/Day1/day_config.json.
/// Override các hook bên dưới khi muốn thêm sự kiện / luật riêng cho Day 1.
/// </summary>
public partial class Day1Level : BaseDayLevel
{
    public Day1Level()
    {
        _configJsonPath = "res://Levels/Day1/day_config.json";
        _fallbackDayNumber = 1;
    }

    public override void OnDayStart(GameManager gameManager)
    {
        MountDailyWallUI(gameManager, showCountryCodesStrip: false, highAlertTheme: false);
        UpdateQueueCounter(0, GetNpcFolders().Length);
        GD.Print("[Day1Level]: Bắt đầu ca trực Day 1.");
    }

    public override void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        base.OnBeforeNpcEnter(gameManager, npcIndex, folderPath);
    }

    public override void OnValidateNpc(GameManager gameManager, List<string> discrepancies)
    {
        // Day 1 sử dụng bộ luật đối chiếu chuẩn của GameManager.
        // Có thể thêm luật riêng cho Day 1 tại đây.
    }
}
