namespace Game.Levels;

using System;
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

    [JsonPropertyName("difficulty_label")]
    public string DifficultyLabel { get; set; } = "";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    [JsonPropertyName("game_date")]
    public string GameDate { get; set; } = "2130-01-01";

    [JsonPropertyName("next_npc_delay")]
    public float NextNpcDelay { get; set; } = 3.0f;

    [JsonPropertyName("npc_walk_duration")]
    public float NpcWalkDuration { get; set; } = 1.8f;

    [JsonPropertyName("npc_exit_duration")]
    public float NpcExitDuration { get; set; } = 1.8f;

    [JsonPropertyName("shift_duration_seconds")]
    public float ShiftDurationSeconds { get; set; } = 300.0f;

    [JsonPropertyName("enforce_time_limit")]
    public bool EnforceTimeLimit { get; set; } = false;

    [JsonPropertyName("clock_warning_seconds")]
    public float ClockWarningSeconds { get; set; } = 45.0f;

    [JsonPropertyName("credits_per_npc")]
    public int CreditsPerNpc { get; set; } = 5;

    [JsonPropertyName("free_warning_count")]
    public int FreeWarningCount { get; set; } = 2;

    [JsonPropertyName("penalty_per_mistake")]
    public int PenaltyPerMistake { get; set; } = 5;

    [JsonPropertyName("directive_lines")]
    public string[] DirectiveLines { get; set; } = Array.Empty<string>();

    [JsonPropertyName("wanted_names")]
    public string[] WantedNames { get; set; } = Array.Empty<string>();

    [JsonPropertyName("npc_folders")]
    public string[] NpcFolders { get; set; } = Array.Empty<string>();
}
