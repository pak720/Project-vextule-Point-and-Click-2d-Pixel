namespace Game.Levels;

using System.Text.Json.Serialization;

/// <summary>
/// Dữ liệu cấu hình chuẩn cho từng ngày chơi (đọc từ Levels/DayX/day_config.json).
/// </summary>
public class DayConfigData
{
    [JsonPropertyName("day_number")]
    public int DayNumber { get; set; } = 1;

    [JsonPropertyName("day_title")]
    public string DayTitle { get; set; } = "DAY 1";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    [JsonPropertyName("game_date")]
    public string GameDate { get; set; } = "2130-01-01";

    [JsonPropertyName("next_npc_delay")]
    public float NextNpcDelay { get; set; } = 3.0f;

    [JsonPropertyName("npc_folders")]
    public string[] NpcFolders { get; set; } = System.Array.Empty<string>();
}
