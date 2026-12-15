namespace Game.Levels;

using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;
using Game.Core;

/// <summary>
/// Lớp nền (Base) cho từng ngày chơi (Day1Level, Day2Level, Day3Level, Day4Level, Day5Level...).
/// Mỗi ngày sở hữu thư mục riêng trong res://Levels/Day{N}/ gồm:
/// - day_config.json: dữ liệu NPC, ngày game, thời gian chờ, giới hạn giờ, chỉ thị ngày...
/// - Day{N}Level.cs: logic & luật kiểm tra riêng của ngày đó (override các hook bên dưới)
/// - Day{N}Level.tscn: scene node riêng để gắn prop/UI/Inspector riêng cho ngày đó nếu cần.
/// </summary>
public partial class BaseDayLevel : Node2D
{
    private static readonly Regex DocIdFormatRegex = new(@"^[A-Z]{3}-\d{4}-[A-Z]$", RegexOptions.Compiled);
    private static readonly Regex DiplomatSealRegex = new(@"^MOFA-([A-Z]{3})-\d{2}$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    protected static readonly Dictionary<string, string> RecognizedCountryPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Kuseropia Repubationtopia"] = "KRP",
        ["Sylvaria"] = "SYL",
        ["Kusestan"] = "KUS",
        ["Khanate"] = "KHA",
        ["Eldoria"] = "ELD",
        ["Othrys"] = "OTH"
    };

    private static readonly Color PaperBg = new(0.906f, 0.851f, 0.725f, 0.98f);
    private static readonly Color PaperInnerBg = new(0.929f, 0.882f, 0.773f, 1.0f);
    private static readonly Color BorderDark = new(0.24f, 0.18f, 0.13f, 1.0f);
    private static readonly Color BorderInner = new(0.58f, 0.49f, 0.36f, 1.0f);
    private static readonly Color InkDark = new(0.149f, 0.102f, 0.071f, 1.0f);
    private static readonly Color InkMuted = new(0.38f, 0.29f, 0.21f, 1.0f);
    private static readonly Color AlertCrimson = new(0.64f, 0.14f, 0.14f, 1.0f);
    private static readonly Color AlertAmber = new(0.68f, 0.41f, 0.09f, 1.0f);
    private static readonly Color WantedBg = new(0.55f, 0.12f, 0.12f, 1.0f);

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
    public string DifficultyLabel => Config?.DifficultyLabel ?? "";
    public string CurrentGameDate => !string.IsNullOrWhiteSpace(Config?.GameDate) ? Config.GameDate : _fallbackGameDate;
    public float NextNpcDelaySeconds => (Config != null && Config.NextNpcDelay > 0.0f) ? Config.NextNpcDelay : _fallbackNextNpcDelay;
    public float NpcWalkDurationSeconds => (Config != null && Config.NpcWalkDuration > 0.0f) ? Config.NpcWalkDuration : 1.8f;
    public float NpcExitDurationSeconds => (Config != null && Config.NpcExitDuration > 0.0f) ? Config.NpcExitDuration : 1.8f;
    public float ShiftDurationSeconds => (Config != null && Config.ShiftDurationSeconds > 0.0f) ? Config.ShiftDurationSeconds : 300.0f;
    public bool EnforceTimeLimit => Config?.EnforceTimeLimit ?? false;
    public float ClockWarningSeconds => (Config != null && Config.ClockWarningSeconds > 0.0f) ? Config.ClockWarningSeconds : 45.0f;
    public int CreditsPerNpc => (Config != null && Config.CreditsPerNpc > 0) ? Config.CreditsPerNpc : DayManager.CreditsPerProcessedNpc;
    public int FreeWarningCount => (Config != null && Config.FreeWarningCount >= 0) ? Config.FreeWarningCount : DayManager.FreeWarningCount;
    public int PenaltyPerMistake => (Config != null && Config.PenaltyPerMistake >= 0) ? Config.PenaltyPerMistake : DayManager.PenaltyPerExtraMistake;
    public string[] DirectiveLines => Config?.DirectiveLines ?? Array.Empty<string>();
    public string[] WantedNames => Config?.WantedNames ?? Array.Empty<string>();

    private Label _queueProgressLabel;
    private int _totalNpcCount = 0;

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
    /// Mặc định tự động cập nhật bảng ngày trên tường và dán bảng Chỉ thị Ngày (nếu có).
    /// </summary>
    public virtual void OnDayStart(GameManager gameManager)
    {
        _totalNpcCount = GetNpcFolders().Length;
        MountDailyWallUI(gameManager);
    }

    /// <summary>
    /// Chạy sau khi nạp hồ sơ JSON của NPC thứ npcIndex và trước khi đối chiếu chéo.
    /// </summary>
    public virtual void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        UpdateQueueCounter(npcIndex + 1, _totalNpcCount);
    }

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
    /// Chạy khi hết NPC trong ngày hoặc hết giờ, ngay trước khi chuyển sang màn hình DayResult.
    /// </summary>
    public virtual void OnDayEnd(GameManager gameManager) { }

    // =========================================================================
    // UI TƯỜNG TRẠM BIÊN GIỚI (BẢNG NGÀY ĐỘNG & BẢNG CHỈ THỊ HẰNG NGÀY)
    // =========================================================================

    /// <summary>
    /// Hiển thị ngày hiện tại lên bảng lật số trên tường (khi khác 2130-01-01)
    /// và dán Bảng Chỉ Thị Ngày (Daily Directive) trên mảng tường bê tông bên trái ShiftClock.
    /// </summary>
    protected void MountDailyWallUI(GameManager gameManager, bool showCountryCodesStrip = false, bool highAlertTheme = false)
    {
        if (gameManager == null)
            return;

        _totalNpcCount = GetNpcFolders().Length;

        if (!string.Equals(CurrentGameDate, "2130-01-01", StringComparison.OrdinalIgnoreCase))
        {
            MountDynamicDateBoard(gameManager, CurrentGameDate);
        }

        if ((DirectiveLines != null && DirectiveLines.Length > 0) || (WantedNames != null && WantedNames.Length > 0))
        {
            MountDirectiveBulletin(showCountryCodesStrip, highAlertTheme);
        }
    }

    private void MountDynamicDateBoard(GameManager gameManager, string dateText)
    {
        if (GetNodeOrNull<Control>("DynamicDateBoard") != null)
            return;

        // Ẩn ảnh ngày tĩnh 2130-01-01 cũ để thay bằng bảng lật số đúng ngày của màn chơi
        Sprite2D staticDateSprite = gameManager.GetNodeOrNull<Sprite2D>("DocumentDeskArea/Sprite2D");
        if (staticDateSprite != null)
        {
            staticDateSprite.Visible = false;
        }

        FontFile monoFont = GD.Load<FontFile>("res://Assets/Fonts/Font2.ttf");

        var board = new PanelContainer
        {
            Name = "DynamicDateBoard",
            Position = new Vector2(585.0f, 39.0f),
            Size = new Vector2(290.0f, 56.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        var boardStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.11f, 0.11f, 0.10f, 1.0f),
            BorderColor = new Color(0.24f, 0.22f, 0.20f, 1.0f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            ContentMarginLeft = 4,
            ContentMarginRight = 4,
            ContentMarginTop = 4,
            ContentMarginBottom = 4
        };
        board.AddThemeStyleboxOverride("panel", boardStyle);

        var row = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        row.AddThemeConstantOverride("separation", 3);
        board.AddChild(row);

        string display = string.IsNullOrWhiteSpace(dateText) ? "2130-01-01" : dateText.Trim();
        foreach (char ch in display)
        {
            var tile = new PanelContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };

            var tileStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.06f, 0.06f, 0.06f, 1.0f),
                BorderColor = new Color(0.25f, 0.24f, 0.22f, 1.0f),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 2,
                CornerRadiusTopRight = 2,
                CornerRadiusBottomLeft = 2,
                CornerRadiusBottomRight = 2
            };
            tile.AddThemeStyleboxOverride("panel", tileStyle);

            var lbl = new Label
            {
                Text = ch.ToString(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            if (monoFont != null)
            {
                lbl.AddThemeFontOverride("font", monoFont);
            }
            lbl.AddThemeFontSizeOverride("font_size", 24);
            lbl.AddThemeColorOverride("font_color", new Color(0.95f, 0.94f, 0.90f, 1.0f));
            tile.AddChild(lbl);

            // Đường cắt ngang mô phỏng bảng lật số cơ học (split-flap)
            var splitLine = new ColorRect
            {
                Color = new Color(0.02f, 0.02f, 0.02f, 0.75f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                CustomMinimumSize = new Vector2(0.0f, 2.0f),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            };
            tile.AddChild(splitLine);

            row.AddChild(tile);
        }

        AddChild(board);
    }

    private void MountDirectiveBulletin(bool showCountryCodesStrip, bool highAlertTheme)
    {
        if (GetNodeOrNull<Control>("DailyDirectiveBulletin") != null)
            return;

        FontFile bodyFont = GD.Load<FontFile>("res://Assets/Fonts/Font2.ttf");
        FontFile titleFont = GD.Load<FontFile>("res://Assets/Fonts/fonts.ttf") ?? bodyFont;

        Color frameBorder = highAlertTheme ? AlertCrimson : BorderDark;
        Color badgeColor = highAlertTheme ? AlertCrimson : (EnforceTimeLimit ? AlertAmber : InkMuted);

        var outer = new PanelContainer
        {
            Name = "DailyDirectiveBulletin",
            Position = new Vector2(496.0f, 108.0f),
            Size = new Vector2(624.0f, 246.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        var outerStyle = new StyleBoxFlat
        {
            BgColor = PaperBg,
            BorderColor = frameBorder,
            BorderWidthLeft = 3,
            BorderWidthTop = 3,
            BorderWidthRight = 3,
            BorderWidthBottom = 3,
            ShadowColor = new Color(0.04f, 0.03f, 0.02f, 0.45f),
            ShadowSize = 5,
            ShadowOffset = new Vector2(3.0f, 4.0f),
            ContentMarginLeft = 6,
            ContentMarginRight = 6,
            ContentMarginTop = 5,
            ContentMarginBottom = 5
        };
        outer.AddThemeStyleboxOverride("panel", outerStyle);

        var inner = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        var innerStyle = new StyleBoxFlat
        {
            BgColor = PaperInnerBg,
            BorderColor = highAlertTheme ? new Color(0.64f, 0.24f, 0.22f, 0.8f) : BorderInner,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 6,
            ContentMarginBottom = 6
        };
        inner.AddThemeStyleboxOverride("panel", innerStyle);
        outer.AddChild(inner);

        var vbox = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        vbox.AddThemeConstantOverride("separation", 4);
        inner.AddChild(vbox);

        // --- Header Row ---
        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(headerRow);

        var headerLabel = new Label
        {
            Text = $"{DayTitle} — M.O.I. DIRECTIVE",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        if (titleFont != null) headerLabel.AddThemeFontOverride("font", titleFont);
        headerLabel.AddThemeFontSizeOverride("font_size", 15);
        headerLabel.AddThemeColorOverride("font_color", highAlertTheme ? AlertCrimson : InkDark);
        headerRow.AddChild(headerLabel);

        if (!string.IsNullOrWhiteSpace(DifficultyLabel))
        {
            var badge = new Label
            {
                Text = $"[{DifficultyLabel.ToUpperInvariant()}]",
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            if (bodyFont != null) badge.AddThemeFontOverride("font", bodyFont);
            badge.AddThemeFontSizeOverride("font_size", 12);
            badge.AddThemeColorOverride("font_color", badgeColor);
            headerRow.AddChild(badge);
        }

        _queueProgressLabel = new Label
        {
            Text = _totalNpcCount > 0 ? $"ENTRANTS: 0/{_totalNpcCount}" : "",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        if (bodyFont != null) _queueProgressLabel.AddThemeFontOverride("font", bodyFont);
        _queueProgressLabel.AddThemeFontSizeOverride("font_size", 12);
        _queueProgressLabel.AddThemeColorOverride("font_color", InkMuted);
        headerRow.AddChild(_queueProgressLabel);

        // Divider line
        var divider = new ColorRect
        {
            Color = highAlertTheme ? AlertCrimson : BorderDark,
            CustomMinimumSize = new Vector2(0.0f, 2.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        vbox.AddChild(divider);

        // --- Optional Wanted Fugitive Strip (Day 5) ---
        if (WantedNames != null && WantedNames.Length > 0)
        {
            var wantedPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            var wantedStyle = new StyleBoxFlat
            {
                BgColor = WantedBg,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 3,
                ContentMarginBottom = 3
            };
            wantedPanel.AddThemeStyleboxOverride("panel", wantedStyle);

            var wantedLabel = new Label
            {
                Text = "WANTED (APPROVE = GAME OVER!): " + string.Join("  |  ", WantedNames).ToUpperInvariant(),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            if (bodyFont != null) wantedLabel.AddThemeFontOverride("font", bodyFont);
            wantedLabel.AddThemeFontSizeOverride("font_size", 12);
            wantedLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.94f, 0.85f, 1.0f));
            wantedPanel.AddChild(wantedLabel);
            vbox.AddChild(wantedPanel);
        }

        // --- Directive Bullet Lines ---
        if (DirectiveLines != null)
        {
            int fontSize = DirectiveLines.Length >= 5 ? 11 : 12;
            foreach (string line in DirectiveLines)
            {
                var bullet = new Label
                {
                    Text = $"• {line}",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                if (bodyFont != null) bullet.AddThemeFontOverride("font", bodyFont);
                bullet.AddThemeFontSizeOverride("font_size", fontSize);
                bullet.AddThemeColorOverride("font_color", InkDark);
                vbox.AddChild(bullet);
            }
        }

        // --- Compact Country Prefix Reference Strip (Day 4 & Day 5) ---
        if (showCountryCodesStrip)
        {
            var refBox = new PanelContainer
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
                SizeFlagsVertical = Control.SizeFlags.ShrinkEnd
            };
            var refStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.84f, 0.77f, 0.63f, 0.95f),
                BorderColor = BorderInner,
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                ContentMarginLeft = 6,
                ContentMarginRight = 6,
                ContentMarginTop = 2,
                ContentMarginBottom = 2
            };
            refBox.AddThemeStyleboxOverride("panel", refStyle);

            var refLabel = new Label
            {
                Text = "ID PREFIXES: KRP=Kuseropia | SYL=Sylvaria | KUS=Kusestan | KHA=Khanate | ELD=Eldoria | OTH=Othrys",
                HorizontalAlignment = HorizontalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            if (bodyFont != null) refLabel.AddThemeFontOverride("font", bodyFont);
            refLabel.AddThemeFontSizeOverride("font_size", 10);
            refLabel.AddThemeColorOverride("font_color", InkMuted);
            refBox.AddChild(refLabel);
            vbox.AddChild(refBox);
        }

        AddChild(outer);
    }

    protected void UpdateQueueCounter(int currentNumber, int totalCount)
    {
        if (_queueProgressLabel != null && GodotObject.IsInstanceValid(_queueProgressLabel) && totalCount > 0)
        {
            _queueProgressLabel.Text = $"ENTRANT: {currentNumber}/{totalCount}";
        }
    }

    // =========================================================================
    // BỘ HÀM KIỂM TRA LUẬT BIÊN GIỚI DÙNG CHUNG CHO DAY 3, DAY 4, DAY 5
    // =========================================================================

    protected static void AddUniqueDiscrepancy(List<string> discrepancies, string message)
    {
        if (!string.IsNullOrWhiteSpace(message) && !discrepancies.Contains(message))
        {
            discrepancies.Add(message);
        }
    }

    protected static bool TryGetExpectedCountryPrefix(string issuingCountry, out string expectedPrefix)
    {
        expectedPrefix = null;
        if (string.IsNullOrWhiteSpace(issuingCountry))
            return false;

        string trimmed = issuingCountry.Trim();
        if (RecognizedCountryPrefixes.TryGetValue(trimmed, out expectedPrefix))
            return true;

        foreach (var kvp in RecognizedCountryPrefixes)
        {
            if (trimmed.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
            {
                expectedPrefix = kvp.Value;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Kiểm tra quốc gia cấp hộ chiếu nằm trong danh sách 6 quốc gia được công nhận.
    /// </summary>
    protected static void ValidateRecognizedNation(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentPassport == null)
            return;

        if (!TryGetExpectedCountryPrefix(gm.CurrentPassport.IssuingCountry, out _))
        {
            AddUniqueDiscrepancy(
                discrepancies,
                $"Quốc gia '{gm.CurrentPassport.IssuingCountry}' không nằm trong danh sách 6 quốc gia được công nhận."
            );
        }
    }

    /// <summary>
    /// Bắt buộc mọi người nhập cảnh đều phải xuất trình Vé tàu (Train Ticket).
    /// </summary>
    protected static void ValidateMandatoryTrainTicket(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentPassport != null && gm.CurrentTicket == null)
        {
            AddUniqueDiscrepancy(discrepancies, "Thiếu Vé tàu nhập cảnh (Train Ticket) bắt buộc.");
        }
    }

    /// <summary>
    /// Kiểm tra ngày đi trên Vé tàu không được ở quá khứ so với ngày hiện tại trong game.
    /// </summary>
    protected static void ValidateTicketTravelDateNotExpired(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentTicket == null || string.IsNullOrWhiteSpace(gm.CurrentTicket.TravelDate))
            return;

        if (DateTime.TryParse(gm.CurrentTicket.TravelDate, out DateTime travelDate) &&
            DateTime.TryParse(gm.CurrentGameDate, out DateTime gameDate))
        {
            if (travelDate.Date < gameDate.Date)
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Vé tàu đã quá ngày di chuyển ({gm.CurrentTicket.TravelDate} < {gm.CurrentGameDate})."
                );
            }
        }
    }

    /// <summary>
    /// Kiểm tra định dạng Document ID (XXX-NNNN-X), đối chiếu trùng khớp trên mọi giấy tờ,
    /// và (tùy chọn) kiểm tra tiền tố 3 chữ cái khớp với quốc gia cấp hộ chiếu.
    /// </summary>
    protected static void ValidateAllDocumentIds(GameManager gm, List<string> discrepancies, bool requireCountryPrefix)
    {
        if (gm.CurrentPassport == null)
            return;

        string passId = (gm.CurrentPassport.DocumentId ?? "").Trim().ToUpperInvariant();
        if (!DocIdFormatRegex.IsMatch(passId))
        {
            AddUniqueDiscrepancy(
                discrepancies,
                $"Sai định dạng Document ID trên Hộ chiếu ('{passId}', chuẩn phải là XXX-NNNN-X)."
            );
        }
        else if (requireCountryPrefix && TryGetExpectedCountryPrefix(gm.CurrentPassport.IssuingCountry, out string expectedPrefix))
        {
            string actualPrefix = passId.Substring(0, 3);
            if (!string.Equals(actualPrefix, expectedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Tiền tố mã hộ chiếu '{actualPrefix}' không khớp với quốc gia '{gm.CurrentPassport.IssuingCountry}' (phải là '{expectedPrefix}')."
                );
            }
        }

        if (gm.CurrentTicket != null)
        {
            string ticketId = (gm.CurrentTicket.DocumentId ?? "").Trim().ToUpperInvariant();
            if (!string.Equals(passId, ticketId, StringComparison.OrdinalIgnoreCase))
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Lệch Document ID trên Vé tàu ('{ticketId}' khác Hộ chiếu '{passId}')."
                );
            }
        }

        if (gm.CurrentAsylumPaper != null)
        {
            string asylumId = (gm.CurrentAsylumPaper.document_id ?? "").Trim().ToUpperInvariant();
            if (!string.Equals(passId, asylumId, StringComparison.OrdinalIgnoreCase))
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Lệch Document ID trên Đơn tị nạn ('{asylumId}' khác Hộ chiếu '{passId}')."
                );
            }
        }

        if (gm.CurrentDiplomatAuth != null)
        {
            string dipId = (gm.CurrentDiplomatAuth.DocumentId ?? "").Trim().ToUpperInvariant();
            if (!string.Equals(passId, dipId, StringComparison.OrdinalIgnoreCase))
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Lệch Document ID trên Giấy ngoại giao ('{dipId}' khác Hộ chiếu '{passId}')."
                );
            }
        }
    }

    /// <summary>
    /// Kiểm tra hạn sử dụng của Đơn tị nạn và Giấy ủy quyền ngoại giao (>= ngày hiện tại).
    /// </summary>
    protected static void ValidateSecondaryDocumentExpiries(GameManager gm, List<string> discrepancies)
    {
        if (!DateTime.TryParse(gm.CurrentGameDate, out DateTime gameDate))
            return;

        if (gm.CurrentAsylumPaper != null &&
            DateTime.TryParse(gm.CurrentAsylumPaper.expiry_date, out DateTime asylumExp) &&
            asylumExp.Date < gameDate.Date)
        {
            AddUniqueDiscrepancy(
                discrepancies,
                $"Đơn xin tị nạn đã hết hạn ({gm.CurrentAsylumPaper.expiry_date} < {gm.CurrentGameDate})."
            );
        }

        if (gm.CurrentDiplomatAuth != null &&
            DateTime.TryParse(gm.CurrentDiplomatAuth.ExpiryDate, out DateTime dipExp) &&
            dipExp.Date < gameDate.Date)
        {
            AddUniqueDiscrepancy(
                discrepancies,
                $"Giấy ủy quyền ngoại giao đã hết hạn ({gm.CurrentDiplomatAuth.ExpiryDate} < {gm.CurrentGameDate})."
            );
        }
    }

    /// <summary>
    /// Lệnh cấm vận quốc gia (ví dụ Day 4 cấm Khanate, ngoại trừ trường hợp có Giấy ngoại giao hợp lệ).
    /// </summary>
    protected static void ValidateCountryEmbargo(
        GameManager gm,
        List<string> discrepancies,
        string embargoedCountry,
        bool allowDiplomatException)
    {
        if (gm.CurrentPassport == null || string.IsNullOrWhiteSpace(embargoedCountry))
            return;

        string country = gm.CurrentPassport.IssuingCountry ?? "";
        if (!country.Contains(embargoedCountry, StringComparison.OrdinalIgnoreCase))
            return;

        if (allowDiplomatException && gm.CurrentDiplomatAuth != null)
            return;

        string msg = allowDiplomatException
            ? $"Lệnh cấm vận '{embargoedCountry}': Từ chối nhập cảnh vì không có Giấy ủy quyền ngoại giao."
            : $"Lệnh cấm vận '{embargoedCountry}': Cấm toàn bộ công dân quốc gia này nhập cảnh hôm nay.";
        AddUniqueDiscrepancy(discrepancies, msg);
    }

    /// <summary>
    /// Quy định hạn chế theo quốc gia: yêu cầu phải có Đơn tị nạn hoặc Giấy ngoại giao (Day 5 Kusestan).
    /// </summary>
    protected static void ValidateCountryRequiresSupportingDoc(
        GameManager gm,
        List<string> discrepancies,
        string restrictedCountry,
        bool allowAsylum,
        bool allowDiplomat)
    {
        if (gm.CurrentPassport == null || string.IsNullOrWhiteSpace(restrictedCountry))
            return;

        string country = gm.CurrentPassport.IssuingCountry ?? "";
        if (!country.Contains(restrictedCountry, StringComparison.OrdinalIgnoreCase))
            return;

        bool hasRequired =
            (allowAsylum && gm.CurrentAsylumPaper != null) ||
            (allowDiplomat && gm.CurrentDiplomatAuth != null);

        if (!hasRequired)
        {
            AddUniqueDiscrepancy(
                discrepancies,
                $"Công dân '{restrictedCountry}' bắt buộc phải có Đơn tị nạn hoặc Giấy ngoại giao hợp lệ hôm nay."
            );
        }
    }

    /// <summary>
    /// Kiểm tra xem tên NPC có nằm trong danh sách tội phạm truy nã (WantedNames) của ngày hiện tại hay không.
    /// </summary>
    protected bool IsWantedFugitive(string npcName)
    {
        if (string.IsNullOrWhiteSpace(npcName) || WantedNames == null || WantedNames.Length == 0)
            return false;

        string trimmed = npcName.Trim();
        foreach (string wanted in WantedNames)
        {
            if (string.Equals(trimmed, wanted?.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Quy định hạng vé tàu: Công dân thường chỉ được đi hạng ECO; hạng FIRST chỉ dành cho người có Giấy ngoại giao.
    /// </summary>
    protected static void ValidateFirstClassRequiresDiplomat(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentTicket == null)
            return;

        string ticketClass = (gm.CurrentTicket.TicketClass ?? "").Trim();
        if (ticketClass.Equals("First", StringComparison.OrdinalIgnoreCase) && gm.CurrentDiplomatAuth == null)
        {
            AddUniqueDiscrepancy(
                discrepancies,
                "Vé tàu hạng FIRST chỉ dành cho nhà ngoại giao (công dân thường chỉ được đi hạng ECO)."
            );
        }
    }

    /// <summary>
    /// Kiểm tra danh sách truy nã (Wanted List) trong ngày — phát hiện là phải từ chối ngay.
    /// </summary>
    protected void ValidateWantedFugitives(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentPassport == null)
            return;

        string name = (gm.CurrentPassport.Name ?? "").Trim();
        if (IsWantedFugitive(name))
        {
            AddUniqueDiscrepancy(discrepancies, $"ĐỐI TƯỢNG TRUY NÃ: '{name}' nằm trong danh sách cấm nhập cảnh khẩn cấp!");
        }
    }

    /// <summary>
    /// Thu hồi tạm thời một hoặc nhiều mã phê duyệt tị nạn trong ngày (ghi đè Sổ Luật cũ).
    /// </summary>
    protected static void ValidateRevokedAsylumCodes(GameManager gm, List<string> discrepancies, params string[] revokedCodes)
    {
        if (gm.CurrentAsylumPaper == null || revokedCodes == null || revokedCodes.Length == 0)
            return;

        string code = (gm.CurrentAsylumPaper.approval_code ?? "").Trim();
        foreach (string revoked in revokedCodes)
        {
            if (string.Equals(code, revoked?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                AddUniqueDiscrepancy(discrepancies, $"Mã phê duyệt tị nạn '{code}' đã bị ĐÌNH CHỈ theo chỉ thị hôm nay.");
                return;
            }
        }
    }

    /// <summary>
    /// Kiểm tra mã con dấu ngoại giao (Official Seal Code: MOFA-{COUNTRY_PREFIX}-NN) khớp với quốc gia cấp hộ chiếu.
    /// </summary>
    protected static void ValidateDiplomatSealCode(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentPassport == null || gm.CurrentDiplomatAuth == null)
            return;

        string seal = (gm.CurrentDiplomatAuth.OfficialSealCode ?? "").Trim();
        Match match = DiplomatSealRegex.Match(seal);
        if (!match.Success)
        {
            AddUniqueDiscrepancy(discrepancies, $"Mã con dấu ngoại giao '{seal}' sai định dạng (chuẩn MOFA-XXX-NN).");
            return;
        }

        if (TryGetExpectedCountryPrefix(gm.CurrentPassport.IssuingCountry, out string expectedPrefix))
        {
            string sealCountryPrefix = match.Groups[1].Value;
            if (!string.Equals(sealCountryPrefix, expectedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Mã con dấu ngoại giao '{seal}' không khớp quốc gia '{gm.CurrentPassport.IssuingCountry}' (phải chứa '{expectedPrefix}')."
                );
            }
        }
    }

    /// <summary>
    /// Kiểm tra mã vân tay trên Đơn tị nạn (FP_HUMAN_ / FP_ELF_ / FP_ORC_ / FP_BEAST_) khớp với chủng tộc trên Hộ chiếu.
    /// </summary>
    protected static void ValidateAsylumFingerprintSpecies(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentPassport == null || gm.CurrentAsylumPaper == null)
            return;

        string species = (gm.CurrentPassport.Species ?? "").Trim().ToLowerInvariant();
        string fp = (gm.CurrentAsylumPaper.fingerprint_id ?? "").Trim().ToUpperInvariant();

        string expectedFpPrefix = species switch
        {
            "human" => "FP_HUMAN_",
            "elf" => "FP_ELF_",
            "orc" => "FP_ORC_",
            "beastman" => "FP_BEAST_",
            _ => ""
        };

        if (!string.IsNullOrEmpty(expectedFpPrefix) && !fp.StartsWith(expectedFpPrefix, StringComparison.OrdinalIgnoreCase))
        {
            AddUniqueDiscrepancy(
                discrepancies,
                $"Mã vân tay Đơn tị nạn '{fp}' không khớp chủng tộc '{gm.CurrentPassport.Species}' trên Hộ chiếu."
            );
        }
    }
}
