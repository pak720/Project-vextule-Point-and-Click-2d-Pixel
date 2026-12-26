namespace Game.Levels;

using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;
using Game.Core;
using Game.Entities;
using Game.UI;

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
    public int ChapterNumber => (Config != null && Config.ChapterNumber > 0) ? Config.ChapterNumber : ((Math.Max(1, DayNumber) - 1) / DayManager.StagesPerChapter) + 1;
    public int StageInChapter => (Config != null && Config.StageInChapter > 0) ? Config.StageInChapter : ((Math.Max(1, DayNumber) - 1) % DayManager.StagesPerChapter) + 1;
    public string ChapterTitle => !string.IsNullOrWhiteSpace(Config?.ChapterTitle) ? Config.ChapterTitle : DayManager.GetChapterTitle(ChapterNumber);
    public string DayTitle => !string.IsNullOrWhiteSpace(Config?.DayTitle) ? Config.DayTitle : $"DAY {DayNumber}";
    public string ThemeTitle => Config?.ThemeTitle ?? "";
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
    public string[] SuspendedTrains => Config?.SuspendedTrains ?? Array.Empty<string>();
    public int MidShiftAlertNpcIndex => Config?.MidShiftAlertNpcIndex ?? -1;
    public string MidShiftAlertText => Config?.MidShiftAlertText ?? "";
    public string MidShiftSuspendedTrain => Config?.MidShiftSuspendedTrain ?? "";
    public string[] ImpostorFolders => Config?.ImpostorFolders ?? Array.Empty<string>();
    public string[] StolenDocumentIds => Config?.StolenDocumentIds ?? Array.Empty<string>();
    public int MinDayNetCredits => Config?.MinDayNetCredits ?? int.MinValue;

    protected string CurrentNpcFolderPath { get; private set; } = "";
    public bool IsBriefingActive { get; private set; } = false;

    /// <summary>
    /// Cho biết ngày hiện tại có dùng giao diện Báo Động Đỏ (High Alert) trong Intro Briefing hay không.
    /// </summary>
    protected virtual bool IsHighAlertDay =>
        DayNumber == 5 || DayNumber == 10 || DayNumber == 11 || DayNumber >= 14 || (WantedNames != null && WantedNames.Length > 0);

    private Label _queueProgressLabel;
    private PanelContainer _directiveOuter;
    private VBoxContainer _directiveVBox;
    private PanelContainer _midShiftAlertPanel;
    private string _activeMidShiftAlertText = "";
    private CanvasLayer _directiveZoomLayer;
    private bool _isDirectiveZoomed = false;
    private bool _isBulletinHovered = false;
    private int _totalNpcCount = 0;

    protected virtual PanelContainer ActiveDirectiveBulletin => _directiveOuter;
    protected virtual string GetZoomBulletinHeader() => $"{DayTitle} — M.O.I. DIRECTIVE";
    protected virtual IReadOnlyList<string> GetZoomDirectiveLines() => DirectiveLines;
    protected virtual bool IsZoomHighAlert() => IsHighAlertDay;
    protected virtual (Texture2D Photo, string Caption)? GetExtraWantedPhotoForZoom() => null;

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
    /// Nếu trả về true, GameManager sẽ tạm dừng đồng hồ và NPC #1 để hiện màn Briefing đầu ca.
    /// Đồng bộ mặc định = true cho toàn bộ các ngày theo chuẩn Day 9–11.
    /// </summary>
    public virtual bool ShouldPauseForBriefing() => true;

    /// <summary>
    /// Hiển thị màn hình Briefing tiếng Anh theo trình tự:
    /// 1) Hiện DAY X + Date -> 2) Hiện THEME + Badge -> 3) Bung thẻ Briefing (Description + Rules)
    /// + Nếu màn có Wanted (như Day 5 / Day 11), trình chiếu ảnh chân dung Wanted đập vào & nhấn nhá đỏ!
    /// </summary>
    public void ShowPreShiftBriefing(GameManager gameManager, Action onStartShift)
    {
        IsBriefingActive = true;
        GD.Print($"[{GetType().Name}]: Hiển thị màn Intro Briefing đầu ca ({DayTitle} - {ThemeTitle}).");
        FontFile bodyFont = GD.Load<FontFile>("res://Assets/Fonts/Font2.ttf");
        FontFile titleFont = GD.Load<FontFile>("res://Assets/Fonts/fonts.ttf") ?? bodyFont;
        bool isHighAlert = IsHighAlertDay;
        Color outerBorder = isHighAlert ? AlertCrimson : BorderDark;

        var layer = new CanvasLayer
        {
            Name = "PreShiftBriefingLayer",
            Layer = 90
        };

        var dimBg = new ColorRect
        {
            Color = new Color(0.03f, 0.025f, 0.025f, 0.94f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        dimBg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(dimBg);

        // =====================================================================
        // GIAI ĐOẠN 1 & 2: INTRO CENTER (DAY X -> DATE -> THEME)
        // =====================================================================
        var introCenter = new CenterContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        introCenter.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(introCenter);

        var introVBox = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        introVBox.AddThemeConstantOverride("separation", 10);
        introCenter.AddChild(introVBox);

        var introDayLbl = new Label
        {
            Text = DayTitle,
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(1, 1, 1, 0),
            PivotOffset = new Vector2(260.0f, 32.0f),
            Scale = new Vector2(0.86f, 0.86f),
            CustomMinimumSize = new Vector2(520.0f, 0.0f)
        };
        if (titleFont != null) introDayLbl.AddThemeFontOverride("font", titleFont);
        introDayLbl.AddThemeFontSizeOverride("font_size", 46);
        introDayLbl.AddThemeColorOverride("font_color", isHighAlert ? new Color(0.95f, 0.28f, 0.24f, 1.0f) : new Color(0.96f, 0.90f, 0.76f, 1.0f));
        introVBox.AddChild(introDayLbl);

        var introDateLbl = new Label
        {
            Text = CurrentGameDate,
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(1, 1, 1, 0)
        };
        if (bodyFont != null) introDateLbl.AddThemeFontOverride("font", bodyFont);
        introDateLbl.AddThemeFontSizeOverride("font_size", 20);
        introDateLbl.AddThemeColorOverride("font_color", new Color(0.80f, 0.74f, 0.62f, 1.0f));
        introVBox.AddChild(introDateLbl);

        var introLine = new ColorRect
        {
            Color = isHighAlert ? AlertCrimson : new Color(0.75f, 0.62f, 0.42f, 1.0f),
            CustomMinimumSize = new Vector2(520.0f, 3.0f),
            PivotOffset = new Vector2(260.0f, 1.5f),
            Scale = new Vector2(0.0f, 1.0f),
            Modulate = new Color(1, 1, 1, 0)
        };
        introVBox.AddChild(introLine);

        string themeDisplay = !string.IsNullOrWhiteSpace(ThemeTitle)
            ? $"THEME: {ThemeTitle.ToUpperInvariant()}"
            : (!string.IsNullOrWhiteSpace(DifficultyLabel) ? $"DIRECTIVE [{DifficultyLabel.ToUpperInvariant()}]" : "BORDER CONTROL SHIFT");

        var introThemeLbl = new Label
        {
            Text = themeDisplay,
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(1, 1, 1, 0)
        };
        if (titleFont != null) introThemeLbl.AddThemeFontOverride("font", titleFont);
        introThemeLbl.AddThemeFontSizeOverride("font_size", 22);
        introThemeLbl.AddThemeColorOverride("font_color", new Color(0.98f, 0.84f, 0.44f, 1.0f));
        introVBox.AddChild(introThemeLbl);

        // =====================================================================
        // GIAI ĐOẠN 3 & 4: BRIEFING CARD + WANTED MUGSHOT SHOWCASE
        // =====================================================================
        var center = new CenterContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(center);

        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(790.0f, 0.0f),
            Visible = false,
            Modulate = new Color(1, 1, 1, 0),
            Scale = new Vector2(0.90f, 0.90f)
        };
        var cardStyle = new StyleBoxFlat
        {
            BgColor = PaperBg,
            BorderColor = outerBorder,
            BorderWidthLeft = 4,
            BorderWidthTop = 4,
            BorderWidthRight = 4,
            BorderWidthBottom = 4,
            ShadowColor = new Color(0.0f, 0.0f, 0.0f, 0.72f),
            ShadowSize = 14,
            ShadowOffset = new Vector2(0.0f, 6.0f),
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 10,
            ContentMarginBottom = 10
        };
        card.AddThemeStyleboxOverride("panel", cardStyle);
        center.AddChild(card);

        var inner = new PanelContainer();
        var innerStyle = new StyleBoxFlat
        {
            BgColor = PaperInnerBg,
            BorderColor = isHighAlert ? new Color(0.64f, 0.24f, 0.22f, 0.85f) : BorderInner,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            ContentMarginLeft = 22,
            ContentMarginRight = 22,
            ContentMarginTop = 16,
            ContentMarginBottom = 16
        };
        inner.AddThemeStyleboxOverride("panel", innerStyle);
        card.AddChild(inner);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        inner.AddChild(vbox);

        // Header: DAY X + Date + Badge
        var topRow = new HBoxContainer();
        vbox.AddChild(topRow);

        var dayTitleLbl = new Label
        {
            Text = $"{DayTitle}  //  {CurrentGameDate}",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        if (titleFont != null) dayTitleLbl.AddThemeFontOverride("font", titleFont);
        dayTitleLbl.AddThemeFontSizeOverride("font_size", 22);
        dayTitleLbl.AddThemeColorOverride("font_color", isHighAlert ? AlertCrimson : InkDark);
        topRow.AddChild(dayTitleLbl);

        if (!string.IsNullOrWhiteSpace(DifficultyLabel))
        {
            var diffBadge = new Label
            {
                Text = $"[{DifficultyLabel.ToUpperInvariant()}]",
                VerticalAlignment = VerticalAlignment.Center
            };
            if (bodyFont != null) diffBadge.AddThemeFontOverride("font", bodyFont);
            diffBadge.AddThemeFontSizeOverride("font_size", 14);
            diffBadge.AddThemeColorOverride("font_color", isHighAlert ? AlertCrimson : AlertAmber);
            topRow.AddChild(diffBadge);
        }

        if (!string.IsNullOrWhiteSpace(ThemeTitle))
        {
            var themeLbl = new Label
            {
                Text = $"THEME: {ThemeTitle.ToUpperInvariant()}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            if (bodyFont != null) themeLbl.AddThemeFontOverride("font", bodyFont);
            themeLbl.AddThemeFontSizeOverride("font_size", 15);
            themeLbl.AddThemeColorOverride("font_color", AlertCrimson);
            vbox.AddChild(themeLbl);
        }

        vbox.AddChild(new ColorRect
        {
            Color = isHighAlert ? AlertCrimson : BorderDark,
            CustomMinimumSize = new Vector2(0.0f, 2.0f)
        });

        // Mission Description
        var revealItems = new List<Control>();
        string descText = Config?.Description ?? "";
        if (!string.IsNullOrWhiteSpace(descText))
        {
            var descLbl = new Label
            {
                Text = descText,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Modulate = new Color(1, 1, 1, 0)
            };
            if (bodyFont != null) descLbl.AddThemeFontOverride("font", bodyFont);
            descLbl.AddThemeFontSizeOverride("font_size", 13);
            descLbl.AddThemeColorOverride("font_color", InkDark);
            vbox.AddChild(descLbl);
            revealItems.Add(descLbl);
        }

        // WANTED DOSSIER SECTION (Nếu màn có tội phạm truy nã như Day 11 -> hiện ảnh mặt + nhấn nhá đỏ!)
        var wantedMugshotCards = new List<PanelContainer>();
        PanelContainer wantedDossierBox = null;
        if (WantedNames != null && WantedNames.Length > 0)
        {
            wantedDossierBox = new PanelContainer { Modulate = new Color(1, 1, 1, 0) };
            var dossierStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.24f, 0.05f, 0.05f, 0.96f),
                BorderColor = new Color(0.92f, 0.24f, 0.22f, 1.0f),
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                ContentMarginLeft = 12,
                ContentMarginRight = 12,
                ContentMarginTop = 8,
                ContentMarginBottom = 8
            };
            wantedDossierBox.AddThemeStyleboxOverride("panel", dossierStyle);

            var dVBox = new VBoxContainer();
            dVBox.AddThemeConstantOverride("separation", 6);
            wantedDossierBox.AddChild(dVBox);

            var dHeader = new Label
            {
                Text = "HIGH-ALERT WANTED DOSSIER — ADMIT = IMMEDIATE GAME OVER!",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            if (bodyFont != null) dHeader.AddThemeFontOverride("font", bodyFont);
            dHeader.AddThemeFontSizeOverride("font_size", 13);
            dHeader.AddThemeColorOverride("font_color", new Color(1.0f, 0.88f, 0.72f, 1.0f));
            dVBox.AddChild(dHeader);

            var mugRow = new HBoxContainer
            {
                Alignment = BoxContainer.AlignmentMode.Center
            };
            mugRow.AddThemeConstantOverride("separation", 18);
            dVBox.AddChild(mugRow);

            foreach (string wantedName in WantedNames)
            {
                var mugCard = new PanelContainer
                {
                    CustomMinimumSize = new Vector2(210.0f, 84.0f),
                    Modulate = new Color(1, 1, 1, 0),
                    Scale = new Vector2(1.28f, 1.28f),
                    PivotOffset = new Vector2(105.0f, 42.0f)
                };
                var mugStyle = new StyleBoxFlat
                {
                    BgColor = new Color(0.91f, 0.85f, 0.72f, 1.0f),
                    BorderColor = AlertCrimson,
                    BorderWidthLeft = 2,
                    BorderWidthTop = 2,
                    BorderWidthRight = 2,
                    BorderWidthBottom = 2,
                    ContentMarginLeft = 6,
                    ContentMarginRight = 8,
                    ContentMarginTop = 5,
                    ContentMarginBottom = 5
                };
                mugCard.AddThemeStyleboxOverride("panel", mugStyle);

                var mHBox = new HBoxContainer();
                mHBox.AddThemeConstantOverride("separation", 8);
                mugCard.AddChild(mHBox);

                Texture2D avatarTex = ResolveAvatarTextureForWanted(wantedName);
                var texRect = new TextureRect
                {
                    Texture = avatarTex,
                    CustomMinimumSize = new Vector2(54.0f, 72.0f),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest
                };
                mHBox.AddChild(texRect);

                var infoVBox = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
                infoVBox.AddThemeConstantOverride("separation", 3);
                mHBox.AddChild(infoVBox);

                var wTag = new Label { Text = "[WANTED]" };
                if (bodyFont != null) wTag.AddThemeFontOverride("font", bodyFont);
                wTag.AddThemeFontSizeOverride("font_size", 11);
                wTag.AddThemeColorOverride("font_color", AlertCrimson);
                infoVBox.AddChild(wTag);

                var wName = new Label { Text = wantedName.ToUpperInvariant() };
                if (titleFont != null) wName.AddThemeFontOverride("font", titleFont);
                wName.AddThemeFontSizeOverride("font_size", 13);
                wName.AddThemeColorOverride("font_color", InkDark);
                infoVBox.AddChild(wName);

                var wAct = new Label { Text = "DENY ON SIGHT" };
                if (bodyFont != null) wAct.AddThemeFontOverride("font", bodyFont);
                wAct.AddThemeFontSizeOverride("font_size", 10);
                wAct.AddThemeColorOverride("font_color", InkMuted);
                infoVBox.AddChild(wAct);

                mugRow.AddChild(mugCard);
                wantedMugshotCards.Add(mugCard);
            }

            if (StolenDocumentIds != null && StolenDocumentIds.Length > 0)
            {
                var stolenLbl = new Label
                {
                    Text = $"STOLEN PASSPORT ID (ADMIT = GAME OVER): {string.Join("  |  ", StolenDocumentIds)}",
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                if (bodyFont != null) stolenLbl.AddThemeFontOverride("font", bodyFont);
                stolenLbl.AddThemeFontSizeOverride("font_size", 12);
                stolenLbl.AddThemeColorOverride("font_color", new Color(1.0f, 0.78f, 0.45f, 1.0f));
                dVBox.AddChild(stolenLbl);
            }

            vbox.AddChild(wantedDossierBox);
            revealItems.Add(wantedDossierBox);
        }

        // Directives & Rules Box
        if (DirectiveLines != null && DirectiveLines.Length > 0)
        {
            var rulesBox = new PanelContainer { Modulate = new Color(1, 1, 1, 0) };
            var rulesStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.86f, 0.80f, 0.67f, 1.0f),
                BorderColor = BorderInner,
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                ContentMarginLeft = 12,
                ContentMarginRight = 12,
                ContentMarginTop = 8,
                ContentMarginBottom = 8
            };
            rulesBox.AddThemeStyleboxOverride("panel", rulesStyle);

            var rulesVBox = new VBoxContainer();
            rulesVBox.AddThemeConstantOverride("separation", 4);
            rulesBox.AddChild(rulesVBox);

            var rulesHeader = new Label { Text = "SHIFT DIRECTIVES & RULES:" };
            if (bodyFont != null) rulesHeader.AddThemeFontOverride("font", bodyFont);
            rulesHeader.AddThemeFontSizeOverride("font_size", 12);
            rulesHeader.AddThemeColorOverride("font_color", InkMuted);
            rulesVBox.AddChild(rulesHeader);

            foreach (string line in DirectiveLines)
            {
                var lineLbl = new Label
                {
                    Text = $"• {line}",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                if (bodyFont != null) lineLbl.AddThemeFontOverride("font", bodyFont);
                lineLbl.AddThemeFontSizeOverride("font_size", 12);
                lineLbl.AddThemeColorOverride("font_color", InkDark);
                rulesVBox.AddChild(lineLbl);
            }

            vbox.AddChild(rulesBox);
            revealItems.Add(rulesBox);
        }

        // Shift Summary Strip
        int totalNpcs = GetNpcFolders().Length;
        int mins = (int)(ShiftDurationSeconds / 60.0f);
        int secs = (int)(ShiftDurationSeconds % 60.0f);
        string timerText = EnforceTimeLimit ? $"{mins:00}:{secs:00}" : "UNTIMED";
        var statsLbl = new Label
        {
            Text = $"ENTRANTS: {totalNpcs}   |   TIMER: {timerText}   |   PAY: +{CreditsPerNpc} CR   |   WARNINGS: {FreeWarningCount}   |   PENALTY: -{PenaltyPerMistake} CR",
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(1, 1, 1, 0)
        };
        if (bodyFont != null) statsLbl.AddThemeFontOverride("font", bodyFont);
        statsLbl.AddThemeFontSizeOverride("font_size", 12);
        statsLbl.AddThemeColorOverride("font_color", InkMuted);
        vbox.AddChild(statsLbl);
        revealItems.Add(statsLbl);

        // Start Shift Button
        var btnContainer = new CenterContainer { Modulate = new Color(1, 1, 1, 0) };
        vbox.AddChild(btnContainer);
        revealItems.Add(btnContainer);

        var startBtn = new Button
        {
            Text = "START SHIFT",
            CustomMinimumSize = new Vector2(220.0f, 42.0f)
        };
        if (titleFont != null) startBtn.AddThemeFontOverride("font", titleFont);
        startBtn.AddThemeFontSizeOverride("font_size", 16);
        btnContainer.AddChild(startBtn);

        AddChild(layer);

        // =====================================================================
        // CHUỖI ANIMATION: DAY -> DATE -> THEME -> BUNG CARD -> WANTED SLAM!
        // =====================================================================
        Tween seq = CreateTween();
        seq.SetParallel(false);

        // Step 1: Hiện DAY X
        seq.TweenProperty(introDayLbl, "modulate:a", 1.0f, 0.35f)
           .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        seq.Parallel().TweenProperty(introDayLbl, "scale", Vector2.One, 0.35f)
           .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);

        // Hiện Date ngay dưới
        seq.TweenProperty(introDateLbl, "modulate:a", 1.0f, 0.25f);

        // Step 2: Gạch ngang chạy ra + hiện THEME
        seq.TweenProperty(introLine, "modulate:a", 1.0f, 0.05f);
        seq.Parallel().TweenProperty(introLine, "scale:x", 1.0f, 0.32f)
           .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        seq.TweenProperty(introThemeLbl, "modulate:a", 1.0f, 0.35f)
           .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        seq.TweenInterval(0.75f);

        // Ẩn màn chữ Intro để bung tờ Công văn Briefing
        seq.TweenProperty(introCenter, "modulate:a", 0.0f, 0.25f);
        seq.TweenCallback(Callable.From(() =>
        {
            introCenter.Visible = false;
            card.Visible = true;
            card.PivotOffset = card.Size * 0.5f;
        }));

        // Step 3: Bung Card Briefing
        seq.TweenProperty(card, "modulate:a", 1.0f, 0.28f);
        seq.Parallel().TweenProperty(card, "scale", Vector2.One, 0.32f)
           .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);

        // Step 4: Hiện từng mục tuần tự + nếu có Wanted thì đập từng ảnh Mugshot vào & nhấn nhá!
        foreach (Control item in revealItems)
        {
            seq.TweenProperty(item, "modulate:a", 1.0f, 0.16f);

            if (item == wantedDossierBox && wantedMugshotCards.Count > 0)
            {
                foreach (PanelContainer mug in wantedMugshotCards)
                {
                    seq.TweenProperty(mug, "modulate:a", 1.0f, 0.12f);
                    seq.Parallel().TweenProperty(mug, "scale", Vector2.One, 0.24f)
                       .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
                }

                // Rung nhẹ khung Truy Nã + nhấp nháy nhấn mạnh liên tục
                seq.TweenCallback(Callable.From(() =>
                {
                    if (!GodotObject.IsInstanceValid(wantedDossierBox))
                        return;

                    Tween pulse = wantedDossierBox.CreateTween();
                    pulse.SetLoops();
                    pulse.TweenProperty(wantedDossierBox, "modulate", new Color(1.12f, 0.86f, 0.86f, 1.0f), 0.75f)
                         .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
                    pulse.TweenProperty(wantedDossierBox, "modulate", Colors.White, 0.75f)
                         .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
                }));
            }
        }

        bool started = false;
        startBtn.Pressed += () =>
        {
            if (started)
                return;
            started = true;
            startBtn.Disabled = true;
            if (seq.IsValid()) seq.Kill();

            Tween exitTween = CreateTween();
            exitTween.SetParallel(true);
            exitTween.TweenProperty(card, "modulate:a", 0.0f, 0.22f);
            exitTween.TweenProperty(dimBg, "color:a", 0.0f, 0.22f);
            exitTween.Finished += () =>
            {
                IsBriefingActive = false;
                if (GodotObject.IsInstanceValid(layer))
                {
                    layer.QueueFree();
                }
                onStartShift?.Invoke();
            };
        };
    }

    private Texture2D ResolveAvatarTextureForWanted(string wantedName)
    {
        if (string.IsNullOrWhiteSpace(wantedName))
            return null;

        foreach (string folder in GetNpcFolders())
        {
            string passportPath = folder.PathJoin("passport.json");
            if (!FileAccess.FileExists(passportPath))
                continue;

            try
            {
                using var f = FileAccess.Open(passportPath, FileAccess.ModeFlags.Read);
                using JsonDocument doc = JsonDocument.Parse(f.GetAsText());
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("name", out JsonElement nameProp) &&
                    string.Equals(nameProp.GetString()?.Trim(), wantedName.Trim(), StringComparison.OrdinalIgnoreCase) &&
                    root.TryGetProperty("avatar_file", out JsonElement avProp))
                {
                    string avPath = avProp.GetString();
                    if (!string.IsNullOrEmpty(avPath) && ResourceLoader.Exists(avPath))
                    {
                        return GD.Load<Texture2D>(avPath);
                    }
                }
            }
            catch
            {
                // Ignore malformed folder
            }
        }

        return null;
    }

    /// <summary>
    /// Chạy sau khi nạp hồ sơ JSON của NPC thứ npcIndex và trước khi đối chiếu chéo.
    /// </summary>
    public virtual void OnBeforeNpcEnter(GameManager gameManager, int npcIndex, string folderPath)
    {
        CurrentNpcFolderPath = folderPath ?? "";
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

    protected void MountDynamicDateBoard(GameManager gameManager, string dateText)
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

        // --- Nhãn gợi ý bấm để phóng to (bỏ dòng ID PREFIXES theo yêu cầu) ---
        var zoomHintLabel = new Label
        {
            Text = "[CLICK TO ZOOM]",
            HorizontalAlignment = HorizontalAlignment.Right,
            SizeFlagsVertical = Control.SizeFlags.ShrinkEnd,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        if (bodyFont != null) zoomHintLabel.AddThemeFontOverride("font", bodyFont);
        zoomHintLabel.AddThemeFontSizeOverride("font_size", 10);
        zoomHintLabel.AddThemeColorOverride("font_color", InkMuted);
        vbox.AddChild(zoomHintLabel);

        AddChild(outer);
        _directiveOuter = outer;
        _directiveVBox = vbox;
    }

    public override void _Input(InputEvent @event)
    {
        if (!_isDirectiveZoomed)
            return;

        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            CloseDirectiveZoomOverlay();
            GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Right)
        {
            CloseDirectiveZoomOverlay();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_isDirectiveZoomed || IsBriefingActive || DiscrepancyInspector.IsInspectModeActive)
            return;

        PanelContainer bulletin = ActiveDirectiveBulletin;
        if (bulletin == null || !GodotObject.IsInstanceValid(bulletin) || !bulletin.IsVisibleInTree())
            return;

        if (@event is InputEventMouseMotion)
        {
            bool hovering = Document2D.CurrentDraggedDocument == null
                            && GetViewport().GuiGetHoveredControl() == null
                            && bulletin.GetGlobalRect().HasPoint(GetViewport().GetMousePosition())
                            && !IsInteractiveDocumentAtPosition(GetGlobalMousePosition());

            if (hovering != _isBulletinHovered)
            {
                _isBulletinHovered = hovering;
                bulletin.Modulate = hovering ? new Color(1.06f, 1.04f, 0.98f, 1.0f) : Colors.White;
            }
            return;
        }

        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            if (Document2D.CurrentDraggedDocument != null || GetViewport().GuiGetHoveredControl() != null)
                return;

            Vector2 screenMouse = GetViewport().GetMousePosition();
            if (!bulletin.GetGlobalRect().HasPoint(screenMouse))
                return;

            if (IsInteractiveDocumentAtPosition(GetGlobalMousePosition()))
                return;

            OpenDirectiveZoomOverlay();
            GetViewport().SetInputAsHandled();
        }
    }

    private bool IsInteractiveDocumentAtPosition(Vector2 worldPos)
    {
        var world = GetWorld2D();
        if (world == null)
            return false;

        var query = new PhysicsPointQueryParameters2D
        {
            Position = worldPos,
            CollideWithAreas = true,
            CollideWithBodies = false
        };

        var hits = world.DirectSpaceState.IntersectPoint(query, 8);
        foreach (var hit in hits)
        {
            if (hit.TryGetValue("collider", out Variant colVar) && colVar.AsGodotObject() is Area2D area)
            {
                if (!area.IsVisibleInTree())
                    continue;
                if (area.Name == "BoothTableArea")
                    continue;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Phóng to Bảng Chỉ Thị Ngày (Day Rule) ra giữa màn hình với cỡ chữ lớn để người chơi đọc rõ ràng.
    /// </summary>
    public void OpenDirectiveZoomOverlay()
    {
        var lines = new List<(string text, bool isAlert)>();
        IReadOnlyList<string> rawLines = GetZoomDirectiveLines();
        if (rawLines != null)
        {
            foreach (string line in rawLines)
            {
                bool isAlert = line.StartsWith("[!]") || line.Contains("EMERGENCY") || line.Contains("WANTED") || line.Contains("AMENDMENT") || line.Contains("REVOKED");
                lines.Add((line, isAlert));
            }
        }

        OpenDirectiveZoomModal(
            headerTitle: GetZoomBulletinHeader(),
            lines: lines,
            highAlertTheme: IsZoomHighAlert(),
            includeWantedNames: true,
            extraWantedPhoto: GetExtraWantedPhotoForZoom()
        );
    }

    /// <summary>
    /// Cho phép các panel luật riêng (như BulletinPanel của Day 6 & Day 8) dùng chung cửa sổ phóng to luật ngày.
    /// </summary>
    public void OpenCustomDirectiveZoomOverlay(string headerTitle, IEnumerable<(string text, bool isNew)> rules)
    {
        var lines = new List<(string text, bool isAlert)>();
        if (rules != null)
        {
            foreach (var (text, isNew) in rules)
            {
                lines.Add(((isNew ? "[NEW] " : "") + text, isNew));
            }
        }

        OpenDirectiveZoomModal(
            headerTitle: string.IsNullOrWhiteSpace(headerTitle) ? $"{DayTitle} — BORDER DIRECTIVES" : headerTitle,
            lines: lines,
            highAlertTheme: IsHighAlertDay,
            includeWantedNames: false,
            extraWantedPhoto: null
        );
    }

    private void OpenDirectiveZoomModal(
        string headerTitle,
        List<(string text, bool isAlert)> lines,
        bool highAlertTheme,
        bool includeWantedNames,
        (Texture2D Photo, string Caption)? extraWantedPhoto)
    {
        if (_isDirectiveZoomed)
            return;

        _isDirectiveZoomed = true;
        _isBulletinHovered = false;
        PanelContainer wallBulletin = ActiveDirectiveBulletin;
        if (wallBulletin != null && GodotObject.IsInstanceValid(wallBulletin))
        {
            wallBulletin.Modulate = Colors.White;
        }

        FontFile bodyFont = GD.Load<FontFile>("res://Assets/Fonts/Font2.ttf");
        FontFile titleFont = GD.Load<FontFile>("res://Assets/Fonts/fonts.ttf") ?? bodyFont;
        Color frameBorder = highAlertTheme ? AlertCrimson : BorderDark;
        Color badgeColor = highAlertTheme ? AlertCrimson : (EnforceTimeLimit ? AlertAmber : InkMuted);

        var layer = new CanvasLayer
        {
            Name = "DirectiveZoomOverlayLayer",
            Layer = 95
        };

        var dimBg = new ColorRect
        {
            Color = new Color(0.03f, 0.025f, 0.02f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        dimBg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        dimBg.GuiInput += (InputEvent ev) =>
        {
            if (ev is InputEventMouseButton mb && mb.Pressed && (mb.ButtonIndex == MouseButton.Left || mb.ButtonIndex == MouseButton.Right))
            {
                CloseDirectiveZoomOverlay();
            }
        };
        layer.AddChild(dimBg);

        var center = new CenterContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(center);

        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(900.0f, 0.0f),
            Modulate = new Color(1, 1, 1, 0),
            Scale = new Vector2(0.88f, 0.88f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        card.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = PaperBg,
            BorderColor = frameBorder,
            BorderWidthLeft = 5,
            BorderWidthTop = 5,
            BorderWidthRight = 5,
            BorderWidthBottom = 5,
            ShadowColor = new Color(0.0f, 0.0f, 0.0f, 0.72f),
            ShadowSize = 18,
            ShadowOffset = new Vector2(0.0f, 8.0f),
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 10,
            ContentMarginBottom = 10
        });
        center.AddChild(card);

        var inner = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Pass };
        inner.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = PaperInnerBg,
            BorderColor = highAlertTheme ? new Color(0.64f, 0.24f, 0.22f, 0.88f) : BorderInner,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            ContentMarginLeft = 26,
            ContentMarginRight = 26,
            ContentMarginTop = 20,
            ContentMarginBottom = 18
        });
        card.AddChild(inner);

        var rootVBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
        rootVBox.AddThemeConstantOverride("separation", 12);
        inner.AddChild(rootVBox);

        // --- Header Row ---
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 12);
        rootVBox.AddChild(headerRow);

        var titleLbl = new Label
        {
            Text = headerTitle,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (titleFont != null) titleLbl.AddThemeFontOverride("font", titleFont);
        titleLbl.AddThemeFontSizeOverride("font_size", 26);
        titleLbl.AddThemeColorOverride("font_color", highAlertTheme ? AlertCrimson : InkDark);
        headerRow.AddChild(titleLbl);

        if (!string.IsNullOrWhiteSpace(DifficultyLabel))
        {
            var badgeLbl = new Label
            {
                Text = $"[{DifficultyLabel.ToUpperInvariant()}]",
                VerticalAlignment = VerticalAlignment.Center
            };
            if (bodyFont != null) badgeLbl.AddThemeFontOverride("font", bodyFont);
            badgeLbl.AddThemeFontSizeOverride("font_size", 16);
            badgeLbl.AddThemeColorOverride("font_color", badgeColor);
            headerRow.AddChild(badgeLbl);
        }

        var closeBtn = new Button
        {
            Text = "CLOSE [ESC]",
            CustomMinimumSize = new Vector2(130.0f, 36.0f),
            FocusMode = Control.FocusModeEnum.None
        };
        if (bodyFont != null) closeBtn.AddThemeFontOverride("font", bodyFont);
        closeBtn.AddThemeFontSizeOverride("font_size", 14);
        closeBtn.Pressed += CloseDirectiveZoomOverlay;
        headerRow.AddChild(closeBtn);

        if (!string.IsNullOrWhiteSpace(ThemeTitle))
        {
            var themeLbl = new Label
            {
                Text = $"THEME: {ThemeTitle.ToUpperInvariant()}   //   DATE: {CurrentGameDate}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            if (bodyFont != null) themeLbl.AddThemeFontOverride("font", bodyFont);
            themeLbl.AddThemeFontSizeOverride("font_size", 16);
            themeLbl.AddThemeColorOverride("font_color", highAlertTheme ? AlertCrimson : InkMuted);
            rootVBox.AddChild(themeLbl);
        }

        rootVBox.AddChild(new ColorRect
        {
            Color = highAlertTheme ? AlertCrimson : BorderDark,
            CustomMinimumSize = new Vector2(0.0f, 3.0f)
        });

        // --- Mid-Shift Alert Banner (nếu đã kích hoạt giữa ca) ---
        if (!string.IsNullOrWhiteSpace(_activeMidShiftAlertText))
        {
            var midAlertBox = new PanelContainer();
            midAlertBox.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = AlertCrimson,
                BorderColor = new Color(0.98f, 0.85f, 0.55f, 1.0f),
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                ContentMarginLeft = 14,
                ContentMarginRight = 14,
                ContentMarginTop = 8,
                ContentMarginBottom = 8
            });
            var midLbl = new Label
            {
                Text = _activeMidShiftAlertText,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            if (bodyFont != null) midLbl.AddThemeFontOverride("font", bodyFont);
            midLbl.AddThemeFontSizeOverride("font_size", 17);
            midLbl.AddThemeColorOverride("font_color", new Color(0.99f, 0.95f, 0.86f, 1.0f));
            midAlertBox.AddChild(midLbl);
            rootVBox.AddChild(midAlertBox);
        }

        // --- Wanted Fugitive Banner (+ ảnh Mugshot rõ nét nếu có) ---
        if (includeWantedNames && WantedNames != null && WantedNames.Length > 0)
        {
            var wantedPanel = new PanelContainer();
            wantedPanel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = WantedBg,
                BorderColor = new Color(0.95f, 0.35f, 0.30f, 1.0f),
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                ContentMarginLeft = 14,
                ContentMarginRight = 14,
                ContentMarginTop = 8,
                ContentMarginBottom = 8
            });
            var wantedVBox = new VBoxContainer();
            wantedVBox.AddThemeConstantOverride("separation", 8);
            wantedPanel.AddChild(wantedVBox);

            var wantedLabel = new Label
            {
                Text = "WANTED (APPROVE = GAME OVER!): " + string.Join("  |  ", WantedNames).ToUpperInvariant(),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            if (bodyFont != null) wantedLabel.AddThemeFontOverride("font", bodyFont);
            wantedLabel.AddThemeFontSizeOverride("font_size", 18);
            wantedLabel.AddThemeColorOverride("font_color", new Color(0.99f, 0.95f, 0.86f, 1.0f));
            wantedVBox.AddChild(wantedLabel);

            var mugRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            mugRow.AddThemeConstantOverride("separation", 18);
            bool anyPhoto = false;
            foreach (string wName in WantedNames)
            {
                Texture2D avTex = ResolveAvatarTextureForWanted(wName);
                if (avTex == null) continue;
                anyPhoto = true;

                var mugCard = new PanelContainer();
                mugCard.AddThemeStyleboxOverride("panel", new StyleBoxFlat
                {
                    BgColor = PaperBg,
                    BorderColor = AlertCrimson,
                    BorderWidthLeft = 2,
                    BorderWidthTop = 2,
                    BorderWidthRight = 2,
                    BorderWidthBottom = 2,
                    ContentMarginLeft = 6,
                    ContentMarginRight = 10,
                    ContentMarginTop = 5,
                    ContentMarginBottom = 5
                });
                var mh = new HBoxContainer();
                mh.AddThemeConstantOverride("separation", 10);
                mh.AddChild(new TextureRect
                {
                    Texture = avTex,
                    CustomMinimumSize = new Vector2(64.0f, 82.0f),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                    TextureFilter = TextureFilterEnum.Nearest
                });
                var nameLbl = new Label
                {
                    Text = wName.ToUpperInvariant(),
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (titleFont != null) nameLbl.AddThemeFontOverride("font", titleFont);
                nameLbl.AddThemeFontSizeOverride("font_size", 16);
                nameLbl.AddThemeColorOverride("font_color", InkDark);
                mh.AddChild(nameLbl);
                mugCard.AddChild(mh);
                mugRow.AddChild(mugCard);
            }
            if (anyPhoto)
            {
                wantedVBox.AddChild(mugRow);
            }

            rootVBox.AddChild(wantedPanel);
        }

        // --- Body Row: Rule List (+ optional Alias Wanted Photo for Day 14/15) ---
        var bodyRow = new HBoxContainer();
        bodyRow.AddThemeConstantOverride("separation", 18);
        rootVBox.AddChild(bodyRow);

        var rulesVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rulesVBox.AddThemeConstantOverride("separation", 10);
        bodyRow.AddChild(rulesVBox);

        foreach (var (text, isAlert) in lines)
        {
            var bullet = new Label
            {
                Text = $"• {text}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            if (bodyFont != null) bullet.AddThemeFontOverride("font", bodyFont);
            bullet.AddThemeFontSizeOverride("font_size", 18);
            bullet.AddThemeColorOverride("font_color", isAlert ? AlertCrimson : InkDark);
            rulesVBox.AddChild(bullet);
        }

        if (extraWantedPhoto.HasValue && extraWantedPhoto.Value.Photo != null)
        {
            var photoBox = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
            photoBox.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = WantedBg,
                BorderColor = AlertCrimson,
                BorderWidthLeft = 3,
                BorderWidthTop = 3,
                BorderWidthRight = 3,
                BorderWidthBottom = 3,
                ContentMarginLeft = 10,
                ContentMarginRight = 10,
                ContentMarginTop = 8,
                ContentMarginBottom = 8
            });
            var pCol = new VBoxContainer();
            pCol.AddThemeConstantOverride("separation", 6);

            var pwTitle = new Label { Text = "WANTED", HorizontalAlignment = HorizontalAlignment.Center };
            if (titleFont != null) pwTitle.AddThemeFontOverride("font", titleFont);
            pwTitle.AddThemeFontSizeOverride("font_size", 16);
            pwTitle.AddThemeColorOverride("font_color", new Color(1.0f, 0.92f, 0.80f, 1.0f));
            pCol.AddChild(pwTitle);

            pCol.AddChild(new TextureRect
            {
                Texture = extraWantedPhoto.Value.Photo,
                CustomMinimumSize = new Vector2(126.0f, 144.0f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                TextureFilter = TextureFilterEnum.Nearest
            });

            var pwCap = new Label
            {
                Text = extraWantedPhoto.Value.Caption ?? "ALIAS TARGET",
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            if (bodyFont != null) pwCap.AddThemeFontOverride("font", bodyFont);
            pwCap.AddThemeFontSizeOverride("font_size", 13);
            pwCap.AddThemeColorOverride("font_color", new Color(1.0f, 0.92f, 0.82f, 1.0f));
            pCol.AddChild(pwCap);

            photoBox.AddChild(pCol);
            bodyRow.AddChild(photoBox);
        }

        // --- Footer: Shift Info + Close Hint ---
        rootVBox.AddChild(new ColorRect
        {
            Color = BorderInner,
            CustomMinimumSize = new Vector2(0.0f, 2.0f)
        });

        int mins = (int)(ShiftDurationSeconds / 60.0f);
        int secs = (int)(ShiftDurationSeconds % 60.0f);
        string timerText = EnforceTimeLimit ? $"{mins:00}:{secs:00}" : "UNTIMED";
        var footerRow = new HBoxContainer();
        rootVBox.AddChild(footerRow);

        var statsLbl = new Label
        {
            Text = $"DATE: {CurrentGameDate}  |  TIMER: {timerText}  |  PAY: +{CreditsPerNpc} CR  |  WARNINGS: {FreeWarningCount}  |  FINE: -{PenaltyPerMistake} CR",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        if (bodyFont != null) statsLbl.AddThemeFontOverride("font", bodyFont);
        statsLbl.AddThemeFontSizeOverride("font_size", 13);
        statsLbl.AddThemeColorOverride("font_color", InkMuted);
        footerRow.AddChild(statsLbl);

        var hintLbl = new Label
        {
            Text = "Click outside or press ESC to close",
            HorizontalAlignment = HorizontalAlignment.Right
        };
        if (bodyFont != null) hintLbl.AddThemeFontOverride("font", bodyFont);
        hintLbl.AddThemeFontSizeOverride("font_size", 12);
        hintLbl.AddThemeColorOverride("font_color", InkMuted);
        footerRow.AddChild(hintLbl);

        AddChild(layer);
        _directiveZoomLayer = layer;

        // Đặt pivot sau layout để scale bung mượt từ đúng tâm thẻ
        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(card))
            {
                card.PivotOffset = card.Size * 0.5f;
            }
        }).CallDeferred();

        Tween openTween = CreateTween();
        openTween.SetParallel(true);
        openTween.TweenProperty(dimBg, "color:a", 0.78f, 0.16f)
                 .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        openTween.TweenProperty(card, "modulate:a", 1.0f, 0.16f)
                 .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        openTween.TweenProperty(card, "scale", Vector2.One, 0.20f)
                 .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    public void CloseDirectiveZoomOverlay()
    {
        if (!_isDirectiveZoomed)
            return;

        _isDirectiveZoomed = false;
        if (_directiveZoomLayer != null && GodotObject.IsInstanceValid(_directiveZoomLayer))
        {
            _directiveZoomLayer.QueueFree();
        }
        _directiveZoomLayer = null;
    }

    /// <summary>
    /// Chèn biểu ngữ cảnh báo khẩn giữa ca (Mid-Shift Alert) vào Bảng Chỉ Thị tường
    /// kèm hiệu ứng Tween rung + chớp đỏ (dùng cho biến cố giữa ca Day 10+).
    /// </summary>
    protected void ShowMidShiftAlertBanner(string alertText)
    {
        if (string.IsNullOrWhiteSpace(alertText) || _directiveVBox == null || !GodotObject.IsInstanceValid(_directiveVBox))
            return;

        _activeMidShiftAlertText = alertText.Trim();

        if (_midShiftAlertPanel != null && GodotObject.IsInstanceValid(_midShiftAlertPanel))
        {
            _midShiftAlertPanel.QueueFree();
            _midShiftAlertPanel = null;
        }

        FontFile bodyFont = GD.Load<FontFile>("res://Assets/Fonts/Font2.ttf");

        var alertPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var alertStyle = new StyleBoxFlat
        {
            BgColor = AlertCrimson,
            BorderColor = new Color(0.98f, 0.85f, 0.55f, 1.0f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 3,
            ContentMarginBottom = 3
        };
        alertPanel.AddThemeStyleboxOverride("panel", alertStyle);

        var alertLabel = new Label
        {
            Text = alertText.Trim(),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        if (bodyFont != null) alertLabel.AddThemeFontOverride("font", bodyFont);
        alertLabel.AddThemeFontSizeOverride("font_size", 11);
        alertLabel.AddThemeColorOverride("font_color", new Color(0.99f, 0.95f, 0.86f, 1.0f));
        alertPanel.AddChild(alertLabel);

        _directiveVBox.AddChild(alertPanel);
        _directiveVBox.MoveChild(alertPanel, Math.Min(2, _directiveVBox.GetChildCount() - 1));
        _midShiftAlertPanel = alertPanel;

        // Hiệu ứng Tween: Pop-in + rung bảng chỉ thị + nhấp nháy báo động đỏ
        if (_directiveOuter != null && GodotObject.IsInstanceValid(_directiveOuter))
        {
            Vector2 basePos = _directiveOuter.Position;
            Tween shakeTween = CreateTween();
            shakeTween.SetParallel(false);
            shakeTween.TweenProperty(_directiveOuter, "position", basePos + new Vector2(-7.0f, 0.0f), 0.05f);
            shakeTween.TweenProperty(_directiveOuter, "position", basePos + new Vector2(7.0f, 0.0f), 0.05f);
            shakeTween.TweenProperty(_directiveOuter, "position", basePos + new Vector2(-5.0f, 0.0f), 0.05f);
            shakeTween.TweenProperty(_directiveOuter, "position", basePos + new Vector2(5.0f, 0.0f), 0.05f);
            shakeTween.TweenProperty(_directiveOuter, "position", basePos, 0.06f);
        }

        Tween flashTween = CreateTween();
        flashTween.SetLoops(3);
        flashTween.TweenProperty(alertPanel, "modulate", new Color(1.25f, 0.72f, 0.72f, 1.0f), 0.16f);
        flashTween.TweenProperty(alertPanel, "modulate", Colors.White, 0.16f);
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

    // =========================================================================
    // BỘ HÀM KIỂM TRA LUẬT NÂNG CAO CHO DAY 9, DAY 10, DAY 11
    // =========================================================================

    /// <summary>
    /// Kiểm tra ngày đi trên Vé tàu phải TRÙNG CHÍNH XÁC với ngày hiện tại trong game (Day 9+).
    /// </summary>
    protected static void ValidateTicketExactTravelDate(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentTicket == null || string.IsNullOrWhiteSpace(gm.CurrentTicket.TravelDate))
            return;

        if (DateTime.TryParse(gm.CurrentTicket.TravelDate, out DateTime travelDate) &&
            DateTime.TryParse(gm.CurrentGameDate, out DateTime gameDate))
        {
            if (travelDate.Date != gameDate.Date)
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Vé tàu sai ngày khởi hành ({gm.CurrentTicket.TravelDate} phải đúng ngày {gm.CurrentGameDate})."
                );
            }
        }
    }

    /// <summary>
    /// Kiểm tra khớp Hạng vé (First/ECO) với Số ghế (A-xx dành cho First; B-xx/C-xx dành cho ECO).
    /// </summary>
    protected static void ValidateTicketSeatClassConsistency(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentTicket == null)
            return;

        string ticketClass = (gm.CurrentTicket.TicketClass ?? "").Trim();
        string seat = (gm.CurrentTicket.SeatNumber ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(seat))
            return;

        bool isFirstSeat = seat.StartsWith("A-", StringComparison.OrdinalIgnoreCase);
        bool isEcoSeat = seat.StartsWith("B-", StringComparison.OrdinalIgnoreCase) ||
                         seat.StartsWith("C-", StringComparison.OrdinalIgnoreCase);

        if (ticketClass.Equals("First", StringComparison.OrdinalIgnoreCase) && !isFirstSeat)
        {
            AddUniqueDiscrepancy(
                discrepancies,
                $"Vé hạng FIRST nhưng ghi số ghế '{seat}' (hạng FIRST phải ngồi ghế dãy A-xx)."
            );
        }
        else if (ticketClass.Equals("ECO", StringComparison.OrdinalIgnoreCase) && !isEcoSeat)
        {
            AddUniqueDiscrepancy(
                discrepancies,
                $"Vé hạng ECO nhưng ghi số ghế '{seat}' (hạng ECO chỉ được ngồi ghế dãy B-xx / C-xx)."
            );
        }
    }

    /// <summary>
    /// Chặn các tuyến tàu đang bị phong tỏa / đình chỉ trong ngày (ví dụ TRANS-04 hoặc EXPRESS-25).
    /// </summary>
    protected static void ValidateSuspendedTrains(
        GameManager gm,
        List<string> discrepancies,
        IEnumerable<string> suspendedTrains)
    {
        if (gm.CurrentTicket == null || suspendedTrains == null)
            return;

        string trainId = (gm.CurrentTicket.TrainId ?? "").Trim();
        if (string.IsNullOrEmpty(trainId))
            return;

        foreach (string suspended in suspendedTrains)
        {
            if (!string.IsNullOrWhiteSpace(suspended) &&
                trainId.Contains(suspended.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Tuyến tàu '{trainId}' đang bị ĐÌNH CHỈ / PHONG TỎA theo chỉ thị hôm nay."
                );
                return;
            }
        }
    }

    /// <summary>
    /// Kiểm tra logic ngày cấp (issue_date <= gameDate và < expiry_date) và tuổi tối thiểu (mặc định 18 tuổi).
    /// </summary>
    protected static void ValidateDocumentChronologyAndMinAge(
        GameManager gm,
        List<string> discrepancies,
        int minAgeYears = 18,
        bool allowSupportingDocExceptionForMinor = true)
    {
        if (!DateTime.TryParse(gm.CurrentGameDate, out DateTime gameDate))
            return;

        // 1. Kiểm tra độ tuổi từ ngày sinh trên Hộ chiếu
        if (gm.CurrentPassport != null &&
            DateTime.TryParse(gm.CurrentPassport.BirthDate, out DateTime birthDate))
        {
            if (birthDate.Date > gameDate.Date)
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Ngày sinh trên Hộ chiếu không hợp lệ ({gm.CurrentPassport.BirthDate} > {gm.CurrentGameDate})."
                );
            }
            else if (minAgeYears > 0)
            {
                int age = gameDate.Year - birthDate.Year;
                if (birthDate.Date > gameDate.Date.AddYears(-age))
                    age--;

                bool hasException = allowSupportingDocExceptionForMinor &&
                                    (gm.CurrentAsylumPaper != null || gm.CurrentDiplomatAuth != null);
                if (age < minAgeYears && !hasException)
                {
                    AddUniqueDiscrepancy(
                        discrepancies,
                        $"Công dân chưa đủ {minAgeYears} tuổi ({age} tuổi, sinh {gm.CurrentPassport.BirthDate}) và không có giấy bảo hộ/ngoại giao/tị nạn."
                    );
                }
            }
        }

        // 2. Kiểm tra ngày cấp Đơn tị nạn
        if (gm.CurrentAsylumPaper != null &&
            DateTime.TryParse(gm.CurrentAsylumPaper.issue_date, out DateTime asylumIssue))
        {
            if (asylumIssue.Date > gameDate.Date)
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Ngày cấp Đơn tị nạn ở tương lai ({gm.CurrentAsylumPaper.issue_date} > {gm.CurrentGameDate})."
                );
            }
            if (DateTime.TryParse(gm.CurrentAsylumPaper.expiry_date, out DateTime asylumExp) &&
                asylumIssue.Date >= asylumExp.Date)
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Ngày cấp Đơn tị nạn ({gm.CurrentAsylumPaper.issue_date}) không hợp lệ so với ngày hết hạn ({gm.CurrentAsylumPaper.expiry_date})."
                );
            }
        }

        // 3. Kiểm tra ngày cấp Giấy ngoại giao
        if (gm.CurrentDiplomatAuth != null &&
            DateTime.TryParse(gm.CurrentDiplomatAuth.IssueDate, out DateTime dipIssue))
        {
            if (dipIssue.Date > gameDate.Date)
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Ngày cấp Giấy ngoại giao ở tương lai ({gm.CurrentDiplomatAuth.IssueDate} > {gm.CurrentGameDate})."
                );
            }
            if (DateTime.TryParse(gm.CurrentDiplomatAuth.ExpiryDate, out DateTime dipExp) &&
                dipIssue.Date >= dipExp.Date)
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Ngày cấp Giấy ngoại giao ({gm.CurrentDiplomatAuth.IssueDate}) không hợp lệ so với ngày hết hạn ({gm.CurrentDiplomatAuth.ExpiryDate})."
                );
            }
        }
    }

    /// <summary>
    /// Xác định xem NPC có đặc quyền ngoại giao đầy đủ hay không (FULL IMMUNITY + cấp High Envoy / Ambassador / Envoy / Consul).
    /// </summary>
    protected static bool HasFullDiplomaticPrivilege(GameManager gm)
    {
        if (gm.CurrentDiplomatAuth == null)
            return false;

        string immunity = (gm.CurrentDiplomatAuth.Immunity ?? "").Trim();
        string rank = (gm.CurrentDiplomatAuth.MissionRank ?? "").Trim();

        bool hasFullImmunity =
            immunity.Contains("FULL", StringComparison.OrdinalIgnoreCase) &&
            !immunity.Contains("LIMITED", StringComparison.OrdinalIgnoreCase) &&
            !immunity.Contains("NONE", StringComparison.OrdinalIgnoreCase);

        bool isRestrictedLowRank =
            rank.Contains("Observer", StringComparison.OrdinalIgnoreCase) ||
            rank.Contains("Attaché", StringComparison.OrdinalIgnoreCase) ||
            rank.Contains("Attache", StringComparison.OrdinalIgnoreCase) ||
            rank.Contains("Clerk", StringComparison.OrdinalIgnoreCase);

        return hasFullImmunity && !isRestrictedLowRank;
    }

    /// <summary>
    /// Kiểm tra đặc quyền Ngoại giao (Day 10+): Chỉ FULL IMMUNITY (không phải Observer/Attaché) mới được đi vé FIRST hoặc qua lệnh cấm vận.
    /// </summary>
    protected static void ValidateDiplomatImmunityPrivileges(
        GameManager gm,
        List<string> discrepancies,
        string embargoedCountry = null)
    {
        bool hasFullPrivilege = HasFullDiplomaticPrivilege(gm);

        if (gm.CurrentTicket != null)
        {
            string ticketClass = (gm.CurrentTicket.TicketClass ?? "").Trim();
            if (ticketClass.Equals("First", StringComparison.OrdinalIgnoreCase) && !hasFullPrivilege)
            {
                string detail = gm.CurrentDiplomatAuth == null
                    ? "Vé tàu hạng FIRST yêu cầu Giấy ngoại giao có FULL IMMUNITY."
                    : $"Giấy ngoại giao cấp '{gm.CurrentDiplomatAuth.MissionRank}' ({gm.CurrentDiplomatAuth.Immunity}) không đủ đặc quyền đi vé hạng FIRST.";
                AddUniqueDiscrepancy(discrepancies, detail);
            }
        }

        if (!string.IsNullOrWhiteSpace(embargoedCountry) && gm.CurrentPassport != null)
        {
            string country = gm.CurrentPassport.IssuingCountry ?? "";
            if (country.Contains(embargoedCountry, StringComparison.OrdinalIgnoreCase) && !hasFullPrivilege)
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Lệnh cấm vận '{embargoedCountry}': Bắt buộc có Giấy ngoại giao FULL IMMUNITY (cấp cao)."
                );
            }
        }
    }

    /// <summary>
    /// Sàng lọc lý do tị nạn được chấp nhận và chặn công dân các nước hòa bình nộp đơn xin tị nạn (Day 10+).
    /// </summary>
    protected static void ValidateAsylumReasonsAndPeacefulNations(
        GameManager gm,
        List<string> discrepancies,
        string[] allowedReasons,
        string[] peacefulNations)
    {
        if (gm.CurrentAsylumPaper == null)
            return;

        string reason = (gm.CurrentAsylumPaper.reason_for_asylum ?? "").Trim();
        if (allowedReasons != null && allowedReasons.Length > 0)
        {
            bool matched = false;
            foreach (string allowed in allowedReasons)
            {
                if (!string.IsNullOrWhiteSpace(allowed) &&
                    reason.Equals(allowed.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    matched = true;
                    break;
                }
            }

            if (!matched)
            {
                AddUniqueDiscrepancy(
                    discrepancies,
                    $"Lý do xin tị nạn '{reason}' không thuộc diện được tiếp nhận theo chỉ thị hôm nay."
                );
            }
        }

        if (gm.CurrentPassport != null && peacefulNations != null && peacefulNations.Length > 0)
        {
            string country = gm.CurrentPassport.IssuingCountry ?? "";
            foreach (string nation in peacefulNations)
            {
                if (!string.IsNullOrWhiteSpace(nation) &&
                    country.Contains(nation.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    AddUniqueDiscrepancy(
                        discrepancies,
                        $"Quốc gia '{country}' thuộc diện hòa bình — không chấp nhận Đơn xin tị nạn từ công dân nước này."
                    );
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Kiểm tra xem thư mục NPC hiện tại có được đánh dấu là kẻ mạo danh ảnh mặt (Impostor Face) hay không.
    /// </summary>
    protected bool IsImpostorFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || ImpostorFolders == null || ImpostorFolders.Length == 0)
            return false;

        string normalized = folderPath.Trim().Replace("\\", "/");
        foreach (string impostor in ImpostorFolders)
        {
            if (string.IsNullOrWhiteSpace(impostor))
                continue;

            string normImpostor = impostor.Trim().Replace("\\", "/");
            if (normalized.Equals(normImpostor, StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("/" + normImpostor, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    protected void ValidateImpostorFaceMismatch(GameManager gm, List<string> discrepancies, string folderPath)
    {
        if (IsImpostorFolder(folderPath))
        {
            AddUniqueDiscrepancy(
                discrepancies,
                "MẠO DANH NHÂN THÂN: Ảnh chân dung trên Hộ chiếu KHÔNG KHỚP với khuôn mặt người đứng trước quầy!"
            );
        }
    }

    /// <summary>
    /// Kiểm tra ký tự cuối cùng của Document ID (XXX-NNNN-X) phải khớp chữ cái đầu của Tên (First Name) trên Hộ chiếu (Day 11).
    /// </summary>
    protected static void ValidateDocumentIdLastCharMatchesFirstName(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentPassport == null)
            return;

        string passId = (gm.CurrentPassport.DocumentId ?? "").Trim().ToUpperInvariant();
        string name = (gm.CurrentPassport.Name ?? "").Trim().ToUpperInvariant();

        if (!DocIdFormatRegex.IsMatch(passId) || string.IsNullOrEmpty(name))
            return;

        char expectedInitial = name[0];
        char actualLastChar = passId[passId.Length - 1];
        if (actualLastChar != expectedInitial)
        {
            AddUniqueDiscrepancy(
                discrepancies,
                $"Sai ký tự kiểm chứng cuối Document ID '{passId}' (phải kết thúc bằng '{expectedInitial}' theo tên '{gm.CurrentPassport.Name}')."
            );
        }
    }

    /// <summary>
    /// Kiểm tra Document ID có nằm trong danh sách hộ chiếu bị đánh cắp (StolenDocumentIds) hay không.
    /// </summary>
    protected bool IsStolenDocumentId(string documentId)
    {
        if (string.IsNullOrWhiteSpace(documentId) || StolenDocumentIds == null || StolenDocumentIds.Length == 0)
            return false;

        string trimmed = documentId.Trim();
        foreach (string stolen in StolenDocumentIds)
        {
            if (string.Equals(trimmed, stolen?.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    protected void ValidateStolenDocumentIds(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentPassport == null)
            return;

        string passId = (gm.CurrentPassport.DocumentId ?? "").Trim();
        if (IsStolenDocumentId(passId))
        {
            AddUniqueDiscrepancy(
                discrepancies,
                $"HỘ CHIẾU ĐÁNH CẮP: Mã '{passId}' nằm trong danh sách hộ chiếu bị báo mất cắp khẩn cấp!"
            );
        }
    }
}
