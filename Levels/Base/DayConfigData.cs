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

    [JsonPropertyName("chapter_number")]
    public int ChapterNumber { get; set; } = 0;

    [JsonPropertyName("stage_in_chapter")]
    public int StageInChapter { get; set; } = 0;

    [JsonPropertyName("chapter_title")]
    public string ChapterTitle { get; set; } = "";

    [JsonPropertyName("day_title")]
    public string DayTitle { get; set; } = "DAY 1";

    [JsonPropertyName("theme_title")]
    public string ThemeTitle { get; set; } = "";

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

    [JsonPropertyName("suspended_trains")]
    public string[] SuspendedTrains { get; set; } = Array.Empty<string>();

    [JsonPropertyName("mid_shift_alert_npc_index")]
    public int MidShiftAlertNpcIndex { get; set; } = -1;

    [JsonPropertyName("mid_shift_alert_text")]
    public string MidShiftAlertText { get; set; } = "";

    [JsonPropertyName("mid_shift_suspended_train")]
    public string MidShiftSuspendedTrain { get; set; } = "";

    [JsonPropertyName("impostor_folders")]
    public string[] ImpostorFolders { get; set; } = Array.Empty<string>();

    [JsonPropertyName("stolen_document_ids")]
    public string[] StolenDocumentIds { get; set; } = Array.Empty<string>();

    [JsonPropertyName("min_day_net_credits")]
    public int MinDayNetCredits { get; set; } = int.MinValue;

    [JsonPropertyName("npc_folders")]
    public string[] NpcFolders { get; set; } = Array.Empty<string>();
}
