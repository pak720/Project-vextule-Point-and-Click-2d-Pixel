namespace Game.Levels;

using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;
using Game.Core;

/// <summary>
/// Lớp nền (Base) cho từng ngày chơi (Day1Level, Day2Level, ...).
/// Mỗi ngày sở hữu thư mục riêng trong res://Levels/Day{N}/ gồm:
/// - day_config.json: dữ liệu NPC, ngày game, thời gian chờ...
/// - Day{N}Level.cs: logic & luật kiểm tra riêng của ngày đó (override các hook bên dưới)
/// - Day{N}Level.tscn: scene node riêng để gắn prop/UI/Inspector riêng cho ngày đó nếu cần.
/// </summary>
public partial class BaseDayLevel : Node2D
{
    [ExportGroup("Cấu hình Đường dẫn Dữ liệu Ngày")]
    [Export(PropertyHint.File, "*.json")]
    protected string _configJsonPath = "";

    [ExportGroup("Giá trị dự phòng (khi không có file JSON)")]
    [Export] protected int _fallbackDayNumber = 1;
    [Export] protected string _fallbackGameDate = "2130-01-01";
    [Export] protected float _fallbackNextNpcDelay = 3.0f;

    public DayConfigData Config { get; private set; }

    public int DayNumber => Config?.DayNumber ?? _fallbackDayNumber;
    public string DayTitle => !string.IsNullOrWhiteSpace(Config?.DayTitle) ? Config.DayTitle : $"DAY {DayNumber}";
    public string CurrentGameDate => !string.IsNullOrWhiteSpace(Config?.GameDate) ? Config.GameDate : _fallbackGameDate;
    public float NextNpcDelaySeconds => (Config != null && Config.NextNpcDelay > 0.0f) ? Config.NextNpcDelay : _fallbackNextNpcDelay;

    /// <summary>
    /// Nạp day_config.json của màn chơi. Được gọi bởi LevelRegistry ngay sau khi khởi tạo.
    /// </summary>
    public void LoadConfig()
    {
        if (string.IsNullOrWhiteSpace(_configJsonPath))
        {
            Config = CreateFallbackConfig();
            return;
        }

        if (!FileAccess.FileExists(_configJsonPath))
        {
            GD.PrintErr($"[{GetType().Name}]: Không tìm thấy file cấu hình '{_configJsonPath}', dùng cấu hình mặc định.");
            Config = CreateFallbackConfig();
            return;
        }

        try
        {
            using var file = FileAccess.Open(_configJsonPath, FileAccess.ModeFlags.Read);
            string jsonText = file.GetAsText();
            Config = JsonSerializer.Deserialize<DayConfigData>(jsonText) ?? CreateFallbackConfig();
            GD.Print($"[{GetType().Name}]: Đã nạp cấu hình '{_configJsonPath}' ({Config.NpcFolders?.Length ?? 0} NPC, ngày {CurrentGameDate}).");
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[{GetType().Name}]: Lỗi khi đọc '{_configJsonPath}': {ex.Message}");
            Config = CreateFallbackConfig();
        }
    }

    public virtual string[] GetNpcFolders()
    {
        return Config?.NpcFolders ?? Array.Empty<string>();
    }

    protected virtual DayConfigData CreateFallbackConfig()
    {
        return new DayConfigData
        {
            DayNumber = _fallbackDayNumber,
            DayTitle = $"DAY {_fallbackDayNumber}",
            GameDate = _fallbackGameDate,
            NextNpcDelay = _fallbackNextNpcDelay,
            NpcFolders = Array.Empty<string>()
        };
    }

    // =========================================================================
    // CÁC HOOK ĐỂ TỪNG NGÀY OVERRIDE THÊM CHỨC NĂNG / LUẬT RIÊNG
    // =========================================================================

    /// <summary>
    /// Chạy 1 lần ngay khi ngày chơi bắt đầu (sau khi GameManager khởi tạo xong).
    /// </summary>
    public virtual void OnDayStart(GameManager gameManager) { }

    /// <summary>
    /// Chạy sau khi nạp hồ sơ JSON của NPC thứ npcIndex và trước khi đối chiếu chéo.
    /// </summary>
    public virtual void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath) { }

    /// <summary>
    /// Hook kiểm tra luật riêng của từng ngày (ví dụ: cấm quốc gia, yêu cầu giấy tờ bổ sung).
    /// Thêm lý do lỗi vào danh sách discrepancies nếu NPC vi phạm luật riêng của ngày này.
    /// </summary>
    public virtual void OnValidateNpc(GameManager gameManager, List<string> discrepancies) { }

    /// <summary>
    /// Chạy khi người chơi trả giấy tờ và hoàn tất xử lý 1 NPC.
    /// </summary>
    public virtual void OnNpcProcessed(GameManager gameManager, int npcIndex, bool playerApproved, bool wasCorrect) { }

    /// <summary>
    /// Chạy khi hết NPC trong ngày, ngay trước khi chuyển sang màn hình DayResult.
    /// </summary>
    public virtual void OnDayEnd(GameManager gameManager) { }
}
