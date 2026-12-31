namespace Game.Levels;

using Godot;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Game.Core;
using Game.Entities;

/// <summary>
/// Lớp nền mở rộng riêng cho các màn cuối game (Day 12, Day 13, Day 14) trên nhánh Truong-dev.
/// Kế thừa BaseDayLevel và hoàn toàn độc lập để tránh xung đột với BaseDayLevel của nhánh khác.
/// Cung cấp: Bảng chỉ thị tường động, đồng hồ đếm ngược, mất điện + đèn pin theo chuột,
/// phong bì hối lộ, mật thư kháng chiến, tráo mặt NPC, màn hình Game Over / Ending, và bộ kiểm tra luật sâu.
/// </summary>
public abstract partial class LateGameDayLevel : BaseDayLevel
{
    private const string FontPath = "res://Assets/Fonts/Font2.ttf";
    private const string TitleFontPath = "res://Assets/Fonts/fonts.ttf";
    private const string MainMenuScene = "res://Scenes/UI/MainMenu.tscn";
    private const string GameplayScene = "res://Scenes/Gameplay.tscn";

    private static readonly Color LatePaperBg = new(0.906f, 0.851f, 0.725f, 0.98f);
    private static readonly Color LatePaperInnerBg = new(0.929f, 0.882f, 0.773f, 1.0f);
    private static readonly Color LateBorderDark = new(0.24f, 0.18f, 0.13f, 1.0f);
    private static readonly Color LateBorderInner = new(0.58f, 0.49f, 0.36f, 1.0f);
    private static readonly Color LateInkDark = new(0.149f, 0.102f, 0.071f, 1.0f);
    private static readonly Color LateInkMuted = new(0.38f, 0.29f, 0.21f, 1.0f);
    private static readonly Color LateAlertCrimson = new(0.64f, 0.14f, 0.14f, 1.0f);
    private static readonly Color LateAlertAmber = new(0.68f, 0.41f, 0.09f, 1.0f);

    /// <summary>Trạng thái chia sẻ để DiscrepancyInspector nhận biết lỗi động của màn hiện tại.</summary>
    public static bool CurrentNpcHasFaceMismatch { get; protected set; }
    public static bool CurrentNpcHasSpeciesMismatch { get; protected set; }
    public static bool CurrentNpcHasClonedId { get; protected set; }
    public static string CurrentNpcClonedIdSource { get; protected set; } = "";
    public static HashSet<string> ActiveBannedTrains { get; } = new(StringComparer.OrdinalIgnoreCase);
    public static HashSet<string> ActiveRevokedAsylumCodes { get; } = new(StringComparer.OrdinalIgnoreCase);

    protected static readonly Dictionary<string, string> RecognizedNationPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Kuseropia Repubationtopia"] = "KUP",
        ["Kusestan"] = "KUS",
        ["Eldoria"] = "ELD",
        ["Khanate"] = "KHA",
        ["Othrys"] = "OTH",
        ["Sylvaria"] = "SYL"
    };

    protected static readonly HashSet<string> StandardAsylumCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ALPHA-992-SEC",
        "SACRED-771-VEX",
        "REBEL-041-BOOT",
        "BIO-442-QUAR",
        "CYBER-009-RAW",
        "SHIELD-553-SAFE"
    };

    private static readonly Regex StrictDocIdRegex = new(@"^[A-Z]{3}-\d{4}-[A-Z]$", RegexOptions.Compiled);
    private static readonly Regex SealCodeRegex = new(@"^MOFA-([A-Z]{3})-\d{2}$", RegexOptions.Compiled);

    protected Font _font;
    protected Font _titleFont;
    protected CanvasLayer _hudLayer;
    protected PanelContainer _wallBoard;
    protected Label _headerLabel;
    protected Label _timerLabel;
    protected Label _queueLabel;
    protected VBoxContainer _directivesBox;
    protected PanelContainer _wantedCard;
    protected TextureRect _wantedPhoto;
    protected Label _wantedCaption;
    protected Label _bulletinBanner;

    private readonly List<string> _currentWallDirectives = new();
    private string _wallSubtitle = "M.O.I. DIRECTIVE";
    private bool _wallHighAlert = false;

    protected override PanelContainer ActiveDirectiveBulletin => _wallBoard;
    protected override string GetZoomBulletinHeader() => $"{DayTitle} — {_wallSubtitle}";
    protected override IReadOnlyList<string> GetZoomDirectiveLines() => _currentWallDirectives;
    protected override bool IsZoomHighAlert() => _wallHighAlert;
    protected override (Texture2D Photo, string Caption)? GetExtraWantedPhotoForZoom()
    {
        if (_wantedPhoto != null && GodotObject.IsInstanceValid(_wantedPhoto) && _wantedPhoto.Texture != null)
        {
            return (_wantedPhoto.Texture, _wantedCaption?.Text ?? "ALIAS TARGET");
        }
        return null;
    }

    // Blackout / Flashlight
    private CanvasLayer _blackoutLayer;
    private ColorRect _blackoutRect;
    private ShaderMaterial _blackoutMat;
    private bool _blackoutActive;
    private double _blackoutCooldown;
    private float _blackoutIntervalMin = 0f;
    private float _blackoutIntervalMax = 0f;
    private float _blackoutDuration = 5.5f;

    // Bribe & Secret Note
    private PanelContainer _bribeCard;
    private Label _bribeLabel;
    private PanelContainer _noteCard;
    private Label _noteBody;
    private bool _noteExpanded = true;

    // Timer & End state
    protected ShiftClock _shiftClock;
    protected double _shiftTimeRemaining;
    protected bool _enforceTimer;
    protected bool _shiftEnded;
    protected int _dayMistakeCount;
    protected int _maxAllowedMistakes = -1; // -1 = không giới hạn Game Over theo lỗi thường

    // Red Alert pulse (Day 14 finale)
    private ColorRect _redAlertOverlay;
    private bool _redAlertActive;
    private double _alertPulseTime;

    public override void _ExitTree()
    {
        var tree = GetTree();
        if (tree != null) tree.Paused = false;
        ResetSharedStaticState();
    }

    protected static void ResetSharedStaticState()
    {
        CurrentNpcHasFaceMismatch = false;
        CurrentNpcHasSpeciesMismatch = false;
        CurrentNpcHasClonedId = false;
        CurrentNpcClonedIdSource = "";
        ActiveBannedTrains.Clear();
        ActiveRevokedAsylumCodes.Clear();
    }

    protected void ResetPerNpcDynamicFlags()
    {
        CurrentNpcHasFaceMismatch = false;
        CurrentNpcHasSpeciesMismatch = false;
        CurrentNpcHasClonedId = false;
        CurrentNpcClonedIdSource = "";
    }

    // =========================================================================
    // DỰNG UI TƯỜNG, BẢNG NGÀY, ĐỒNG HỒ, MẤT ĐIỆN, PHONG BÌ & MẬT THƯ
    // =========================================================================

    protected void InitializeLateGameHud(
        GameManager gm,
        string subtitle,
        float shiftDurationSeconds,
        bool enforceTimer,
        string[] initialDirectives,
        bool highAlert = false,
        string wantedPhotoPath = null,
        string wantedCaption = null)
    {
        ResetSharedStaticState();
        _font = ResourceLoader.Exists(FontPath) ? GD.Load<Font>(FontPath) : ThemeDB.FallbackFont;
        _titleFont = ResourceLoader.Exists(TitleFontPath) ? GD.Load<Font>(TitleFontPath) : _font;
        _shiftClock = gm?.GetNodeOrNull<ShiftClock>("ShiftClock");
        _shiftTimeRemaining = (_shiftClock != null && GodotObject.IsInstanceValid(_shiftClock))
            ? _shiftClock.DisplayedRemainingSeconds
            : shiftDurationSeconds;
        _enforceTimer = enforceTimer;
        _shiftEnded = false;
        _dayMistakeCount = 0;
        _wallSubtitle = string.IsNullOrWhiteSpace(subtitle) ? "M.O.I. DIRECTIVE" : subtitle;
        _wallHighAlert = highAlert;

        _hudLayer = new CanvasLayer { Layer = 15 };
        AddChild(_hudLayer);

        // 1. Bảng lật số ngày hiện tại (đồng bộ chuẩn split-flap Day 9–11)
        MountDynamicDateBoard(gm, CurrentGameDate);

        // 2. Bảng chỉ thị gắn tường đồng bộ 100% đồ họa giấy parchment chuẩn Day 9–11
        Color frameBorder = highAlert ? LateAlertCrimson : LateBorderDark;
        Color badgeColor = highAlert ? LateAlertCrimson : LateAlertAmber;

        _wallBoard = new PanelContainer
        {
            Name = "DailyDirectiveBulletin",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new Vector2(496f, 108f),
            Size = new Vector2(624f, 246f)
        };
        var outerStyle = new StyleBoxFlat
        {
            BgColor = LatePaperBg,
            BorderColor = frameBorder,
            BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3,
            ShadowColor = new Color(0.04f, 0.03f, 0.02f, 0.45f),
            ShadowSize = 5,
            ShadowOffset = new Vector2(3f, 4f),
            ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 5, ContentMarginBottom = 5
        };
        _wallBoard.AddThemeStyleboxOverride("panel", outerStyle);
        _hudLayer.AddChild(_wallBoard);

        var inner = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        inner.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = LatePaperInnerBg,
            BorderColor = highAlert ? new Color(0.64f, 0.24f, 0.22f, 0.8f) : LateBorderInner,
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6
        });
        _wallBoard.AddChild(inner);

        var rootHBox = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        rootHBox.AddThemeConstantOverride("separation", 10);
        inner.AddChild(rootHBox);

        var leftCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        leftCol.AddThemeConstantOverride("separation", 4);
        rootHBox.AddChild(leftCol);

        // Header row: Day Title | Queue | Timer (đồng bộ typography chuẩn Day 9–11)
        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 8);
        _headerLabel = new Label
        {
            Text = $"{DayTitle} — {subtitle}",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        if (_titleFont != null) _headerLabel.AddThemeFontOverride("font", _titleFont);
        _headerLabel.AddThemeFontSizeOverride("font_size", 15);
        _headerLabel.AddThemeColorOverride("font_color", highAlert ? LateAlertCrimson : LateInkDark);
        headerRow.AddChild(_headerLabel);

        _queueLabel = MakePixelLabel($"ENTRANTS: 0/{GetNpcFolders().Length}", 12, LateInkMuted);
        headerRow.AddChild(_queueLabel);

        var sep = MakePixelLabel("|", 12, LateBorderInner);
        headerRow.AddChild(sep);

        _timerLabel = MakePixelLabel(FormatClock(_shiftTimeRemaining), 12, badgeColor);
        headerRow.AddChild(_timerLabel);
        leftCol.AddChild(headerRow);

        leftCol.AddChild(new ColorRect
        {
            Color = highAlert ? LateAlertCrimson : LateBorderDark,
            CustomMinimumSize = new Vector2(0f, 2f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        _directivesBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _directivesBox.AddThemeConstantOverride("separation", 4);
        _directivesBox.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        leftCol.AddChild(_directivesBox);
        UpdateWallDirectives(initialDirectives);

        // Gợi ý bấm để phóng to bảng luật (bỏ dòng ID PREFIXES theo yêu cầu)
        var zoomHint = MakePixelLabel("[CLICK TO ZOOM]", 10, LateInkMuted);
        zoomHint.HorizontalAlignment = HorizontalAlignment.Right;
        zoomHint.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        leftCol.AddChild(zoomHint);

        // Thẻ Truy nã kèm ảnh (dùng cho Day 14 Alias Fugitive — đồng bộ viền đỏ & nền giấy parchment)
        if (!string.IsNullOrEmpty(wantedPhotoPath))
        {
            _wantedCard = new PanelContainer
            {
                CustomMinimumSize = new Vector2(118, 0),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _wantedCard.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.55f, 0.12f, 0.12f, 0.96f),
                BorderColor = LateAlertCrimson,
                BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
                ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 4, ContentMarginBottom = 4
            });
            var wCol = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            wCol.AddThemeConstantOverride("separation", 3);
            var wTitle = MakePixelLabel("WANTED", 12, new Color(1f, 0.92f, 0.80f));
            wTitle.HorizontalAlignment = HorizontalAlignment.Center;
            wCol.AddChild(wTitle);

            _wantedPhoto = new TextureRect
            {
                Texture = ResourceLoader.Exists(wantedPhotoPath) ? GD.Load<Texture2D>(wantedPhotoPath) : null,
                CustomMinimumSize = new Vector2(78, 86),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                TextureFilter = TextureFilterEnum.Nearest,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            wCol.AddChild(_wantedPhoto);

            _wantedCaption = MakePixelLabel(wantedCaption ?? "ALIAS TARGET", 10, new Color(1f, 0.92f, 0.82f));
            _wantedCaption.HorizontalAlignment = HorizontalAlignment.Center;
            _wantedCaption.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            wCol.AddChild(_wantedCaption);

            _wantedCard.AddChild(wCol);
            rootHBox.AddChild(_wantedCard);
        }

        // 3. Banner thông báo khẩn (ẩn mặc định, đặt ngay dưới bảng parchment chuẩn)
        _bulletinBanner = MakePixelLabel("", 14, new Color(1f, 0.92f, 0.75f), outlineSize: 2);
        _bulletinBanner.HorizontalAlignment = HorizontalAlignment.Center;
        _bulletinBanner.VerticalAlignment = VerticalAlignment.Center;
        _bulletinBanner.Position = new Vector2(496f, 358f);
        _bulletinBanner.Size = new Vector2(624f, 30f);
        _bulletinBanner.Visible = false;
        _hudLayer.AddChild(_bulletinBanner);

        // 4. Lớp nhấp nháy Red Alert (Day 14 finale)
        _redAlertOverlay = new ColorRect
        {
            Color = new Color(0.85f, 0.10f, 0.08f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false
        };
        _redAlertOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _hudLayer.AddChild(_redAlertOverlay);

        // 5. Lớp mất điện + đèn pin theo con trỏ chuột (CanvasLayer 35 - dưới DiscrepancyInspector 40)
        BuildBlackoutLayer();
    }

    private void BuildDateOverlay()
    {
        var datePanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new Vector2(582, 34),
            Size = new Vector2(296, 66)
        };
        datePanel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.11f, 0.11f, 0.12f, 0.98f),
            BorderColor = new Color(0.32f, 0.30f, 0.28f),
            BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3
        });
        var lbl = MakePixelLabel(CurrentGameDate, 30, new Color(0.94f, 0.92f, 0.86f));
        lbl.HorizontalAlignment = HorizontalAlignment.Center;
        lbl.VerticalAlignment = VerticalAlignment.Center;
        datePanel.AddChild(lbl);
        _hudLayer.AddChild(datePanel);
    }

    private void BuildBlackoutLayer()
    {
        _blackoutLayer = new CanvasLayer { Layer = 35 };
        AddChild(_blackoutLayer);

        var shader = new Shader
        {
            Code = @"
shader_type canvas_item;
uniform vec2 mouse_pos = vec2(704.0, 475.0);
uniform vec2 screen_size = vec2(1408.0, 950.0);
uniform float radius = 155.0;
uniform float darkness = 0.94;
void fragment() {
    vec2 px = UV * screen_size;
    float d = distance(px, mouse_pos);
    float mask = smoothstep(radius * 0.55, radius, d);
    COLOR = vec4(0.02, 0.015, 0.015, mask * darkness);
}
"
        };
        _blackoutMat = new ShaderMaterial { Shader = shader };
        _blackoutRect = new ColorRect
        {
            Material = _blackoutMat,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false
        };
        _blackoutRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _blackoutLayer.AddChild(_blackoutRect);
    }

    protected void UpdateWallDirectives(IEnumerable<string> lines)
    {
        _currentWallDirectives.Clear();
        if (lines != null)
            _currentWallDirectives.AddRange(lines);

        if (_directivesBox == null) return;
        foreach (Node child in _directivesBox.GetChildren())
            child.QueueFree();

        int fontSize = _currentWallDirectives.Count >= 5 ? 11 : 12;
        foreach (string line in _currentWallDirectives)
        {
            bool isAlert = line.StartsWith("[!]") || line.Contains("EMERGENCY") || line.Contains("WANTED") || line.Contains("AMENDMENT");
            var l = MakePixelLabel($"• {line}", fontSize, isAlert ? LateAlertCrimson : LateInkDark);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _directivesBox.AddChild(l);
        }
    }

    protected void UpdateQueueLabel(int current1Based)
    {
        if (_queueLabel != null)
            _queueLabel.Text = $"ENTRANTS: {current1Based}/{GetNpcFolders().Length}";
    }

    protected void ShowEmergencyBulletin(string text, Color? color = null, float duration = 5.0f)
    {
        if (_bulletinBanner == null) return;
        _bulletinBanner.Text = text;
        _bulletinBanner.AddThemeColorOverride("font_color", color ?? new Color(1f, 0.42f, 0.35f));
        _bulletinBanner.Visible = true;
        _bulletinBanner.Modulate = Colors.White;

        var tw = CreateTween();
        for (int i = 0; i < 4; i++)
        {
            tw.TweenProperty(_bulletinBanner, "modulate:a", 0.3f, 0.14f);
            tw.TweenProperty(_bulletinBanner, "modulate:a", 1.0f, 0.14f);
        }
        tw.TweenInterval(duration);
        tw.TweenProperty(_bulletinBanner, "modulate:a", 0f, 0.4f);
        tw.TweenCallback(Callable.From(() => _bulletinBanner.Visible = false));
    }

    // =========================================================================
    // BLACKOUT / FLASHLIGHT & RED ALERT
    // =========================================================================

    protected void EnablePeriodicBlackouts(float minInterval, float maxInterval, float duration)
    {
        _blackoutIntervalMin = minInterval;
        _blackoutIntervalMax = maxInterval;
        _blackoutDuration = duration;
        _blackoutCooldown = minInterval * 0.7f;
    }

    protected void TriggerBlackout(float duration)
    {
        if (_blackoutActive || _shiftEnded || _blackoutRect == null) return;
        _blackoutActive = true;
        _blackoutRect.Visible = true;
        _blackoutMat.SetShaderParameter("darkness", 0.94f);
        ShowEmergencyBulletin("[!] POWER OUTAGE — USE MOUSE FLASHLIGHT TO INSPECT", new Color(1f, 0.76f, 0.36f), duration);

        var tw = CreateTween();
        // Chập chờn trước khi tắt hẳn
        tw.TweenMethod(Callable.From<float>(v => _blackoutMat.SetShaderParameter("darkness", v)), 0.0f, 0.94f, 0.10f);
        tw.TweenMethod(Callable.From<float>(v => _blackoutMat.SetShaderParameter("darkness", v)), 0.94f, 0.25f, 0.08f);
        tw.TweenMethod(Callable.From<float>(v => _blackoutMat.SetShaderParameter("darkness", v)), 0.25f, 0.94f, 0.12f);
        tw.TweenInterval(duration);
        // Bật điện lại
        tw.TweenMethod(Callable.From<float>(v => _blackoutMat.SetShaderParameter("darkness", v)), 0.94f, 0.0f, 0.25f);
        tw.TweenCallback(Callable.From(() =>
        {
            _blackoutRect.Visible = false;
            _blackoutActive = false;
        }));
    }

    protected void SetRedAlertMode(bool active)
    {
        _redAlertActive = active;
        if (_redAlertOverlay != null) _redAlertOverlay.Visible = active;
    }

    // =========================================================================
    // PHONG BÌ HỐI LỘ (DAY 13) & MẬT THƯ KHÁNG CHIẾN (DAY 14)
    // =========================================================================

    protected void ShowBribeOffer(int amount, string plea)
    {
        HideBribeOffer();
        _bribeCard = new PanelContainer
        {
            Position = new Vector2(18, 742),
            Size = new Vector2(410, 88),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bribeCard.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.32f, 0.23f, 0.14f, 0.96f),
            BorderColor = new Color(0.88f, 0.68f, 0.28f),
            BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6
        });
        _bribeLabel = MakePixelLabel($"[BRIBE ENVELOPE: +{amount} CR]\n\"{plea}\"\n(APPROVE = take bribe & risk Corruption | DENY = refuse)", 12, new Color(0.98f, 0.90f, 0.68f));
        _bribeLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _bribeCard.AddChild(_bribeLabel);
        _hudLayer.AddChild(_bribeCard);
    }

    protected void HideBribeOffer()
    {
        if (_bribeCard != null && GodotObject.IsInstanceValid(_bribeCard))
        {
            _bribeCard.QueueFree();
            _bribeCard = null;
        }
    }

    protected void ShowSecretResistanceNote(string title, string body)
    {
        if (_noteCard != null && GodotObject.IsInstanceValid(_noteCard))
            _noteCard.QueueFree();

        _noteExpanded = true;
        _noteCard = new PanelContainer
        {
            Position = new Vector2(18, 690),
            Size = new Vector2(414, 155)
        };
        _noteCard.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.20f, 0.17f, 0.13f, 0.96f),
            BorderColor = new Color(0.75f, 0.64f, 0.42f),
            BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6
        });

        var col = new VBoxContainer();
        var topRow = new HBoxContainer();
        var titleLbl = MakePixelLabel(title, 13, new Color(0.95f, 0.78f, 0.42f));
        titleLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        topRow.AddChild(titleLbl);

        var toggleBtn = new Button { Text = "HIDE", CustomMinimumSize = new Vector2(54, 22) };
        toggleBtn.AddThemeFontOverride("font", _font);
        toggleBtn.AddThemeFontSizeOverride("font_size", 11);
        toggleBtn.Pressed += () =>
        {
            _noteExpanded = !_noteExpanded;
            _noteBody.Visible = _noteExpanded;
            toggleBtn.Text = _noteExpanded ? "HIDE" : "READ";
            _noteCard.Size = _noteExpanded ? new Vector2(414, 155) : new Vector2(414, 38);
            _noteCard.Position = _noteExpanded ? new Vector2(18, 690) : new Vector2(18, 806);
        };
        topRow.AddChild(toggleBtn);
        col.AddChild(topRow);

        _noteBody = MakePixelLabel(body, 11, new Color(0.93f, 0.90f, 0.82f));
        _noteBody.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_noteBody);

        _noteCard.AddChild(col);
        _hudLayer.AddChild(_noteCard);
    }

    // =========================================================================
    // _PROCESS: ĐỒNG HỒ, ĐÈN PIN, RED ALERT
    // =========================================================================

    public override void _Process(double delta)
    {
        if (_shiftEnded || IsBriefingActive) return;

        // Cập nhật tọa độ đèn pin theo chuột
        if (_blackoutActive && _blackoutMat != null)
        {
            Vector2 vpSize = GetViewportRect().Size;
            _blackoutMat.SetShaderParameter("screen_size", vpSize);
            _blackoutMat.SetShaderParameter("mouse_pos", GetViewport().GetMousePosition());
        }

        // Lịch mất điện định kỳ (Day 13)
        if (_blackoutIntervalMax > 0f && !_blackoutActive)
        {
            _blackoutCooldown -= delta;
            if (_blackoutCooldown <= 0)
            {
                TriggerBlackout(_blackoutDuration);
                _blackoutCooldown = GD.RandRange(_blackoutIntervalMin, _blackoutIntervalMax);
            }
        }

        // Nhấp nháy báo động đỏ (Day 14 finale)
        if (_redAlertActive && _redAlertOverlay != null)
        {
            _alertPulseTime += delta * 4.5;
            float a = (float)((Math.Sin(_alertPulseTime) * 0.5 + 0.5) * 0.14);
            _redAlertOverlay.Color = new Color(0.85f, 0.08f, 0.06f, a);
        }

        // Đồng hồ đếm ngược ca trực (đồng bộ trực tiếp với ShiftClock treo tường)
        if (_enforceTimer)
        {
            bool hasClock = _shiftClock != null && GodotObject.IsInstanceValid(_shiftClock);
            if (hasClock)
            {
                _shiftTimeRemaining = _shiftClock.DisplayedRemainingSeconds;
            }
            else if (_shiftTimeRemaining > 0)
            {
                _shiftTimeRemaining = Math.Max(0, _shiftTimeRemaining - delta);
            }

            if (_timerLabel != null)
            {
                _timerLabel.Text = FormatClock(_shiftTimeRemaining);
                bool warning = _shiftTimeRemaining <= ClockWarningSeconds;
                bool blink = ((int)(Time.GetTicksMsec() / 250)) % 2 == 0;
                _timerLabel.AddThemeColorOverride("font_color",
                    warning ? (blink ? LateAlertCrimson : LateAlertAmber)
                            : new Color(0.165f, 0.416f, 0.212f));
            }

            if (_shiftTimeRemaining <= 0.01 && (!hasClock || !_shiftClock.IsRunning))
            {
                TriggerEndgameOverlay(
                    "GAME OVER — SHIFT EXPIRED",
                    "LOCKDOWN BELL RANG BEFORE QUEUE CLEARED",
                    "You failed to process the border queue within the allotted emergency shift.\nBorder Command has reassigned your post.",
                    isVictory: false
                );
            }
        }
    }

    // =========================================================================
    // GAME OVER & ENDING OVERLAY (TỰ CHỨA TRÊN NHÁNH TRUONG-DEV)
    // =========================================================================

    protected void TriggerEndgameOverlay(string title, string subtitle, string body, bool isVictory)
    {
        if (_shiftEnded) return;
        _shiftEnded = true;
        if (_blackoutRect != null) _blackoutRect.Visible = false;
        SetRedAlertMode(false);

        var layer = new CanvasLayer { Layer = 120, ProcessMode = ProcessModeEnum.Always };
        AddChild(layer);
        GetTree().Paused = true;

        var bg = new ColorRect
        {
            Color = new Color(0.05f, 0.03f, 0.03f, 0.88f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(bg);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(680, 360)
        };
        panel.SetAnchorsPreset(Control.LayoutPreset.Center);
        panel.OffsetLeft = -340; panel.OffsetRight = 340;
        panel.OffsetTop = -190; panel.OffsetBottom = 190;
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = isVictory ? new Color(0.13f, 0.15f, 0.13f) : new Color(0.18f, 0.08f, 0.08f),
            BorderColor = isVictory ? new Color(0.74f, 0.64f, 0.38f) : new Color(0.86f, 0.26f, 0.22f),
            BorderWidthLeft = 4, BorderWidthRight = 4, BorderWidthTop = 4, BorderWidthBottom = 4,
            ContentMarginLeft = 28, ContentMarginRight = 28, ContentMarginTop = 24, ContentMarginBottom = 24
        });
        layer.AddChild(panel);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 14);
        panel.AddChild(col);

        var tLbl = MakePixelLabel(title, 28, isVictory ? new Color(0.95f, 0.86f, 0.56f) : new Color(1f, 0.34f, 0.28f), useTitleFont: true);
        tLbl.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(tLbl);

        var sLbl = MakePixelLabel(subtitle, 16, new Color(0.92f, 0.88f, 0.78f));
        sLbl.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(sLbl);

        var bLbl = MakePixelLabel(body, 15, new Color(0.84f, 0.80f, 0.72f));
        bLbl.HorizontalAlignment = HorizontalAlignment.Center;
        bLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        bLbl.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        col.AddChild(bLbl);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 20);

        var retryBtn = new Button { Text = $"RETRY DAY {DayNumber}", CustomMinimumSize = new Vector2(180, 44) };
        retryBtn.AddThemeFontOverride("font", _font);
        retryBtn.AddThemeFontSizeOverride("font_size", 16);
        retryBtn.Pressed += () =>
        {
            GetTree().Paused = false;
            DayManager.SetCurrentDay(DayNumber);
            GetTree().ChangeSceneToFile(GameplayScene);
        };
        btnRow.AddChild(retryBtn);

        var menuBtn = new Button { Text = "MAIN MENU", CustomMinimumSize = new Vector2(160, 44) };
        menuBtn.AddThemeFontOverride("font", _font);
        menuBtn.AddThemeFontSizeOverride("font_size", 16);
        menuBtn.Pressed += () =>
        {
            GetTree().Paused = false;
            GetTree().ChangeSceneToFile(MainMenuScene);
        };
        btnRow.AddChild(menuBtn);

        col.AddChild(btnRow);
    }

    // =========================================================================
    // CÁC HÀM ĐỐI CHIẾU & TRÁO MẶT CHO DAY 12, 13, 14
    // =========================================================================

    protected void OverrideNpcBoothVisual(GameManager gm, string fullSpriteResPath)
    {
        if (gm == null || string.IsNullOrEmpty(fullSpriteResPath) || !ResourceLoader.Exists(fullSpriteResPath))
            return;

        var booth = gm.GetNodeOrNull<NPCBooth>("TEST3");
        if (booth != null)
        {
            booth.SetCharacterTexture(GD.Load<Texture2D>(fullSpriteResPath));
            CurrentNpcHasFaceMismatch = true;
            GD.Print($"[LateGameDayLevel]: Tráo mặt NPC hiển thị tại quầy -> '{fullSpriteResPath}' (khác ảnh Hộ chiếu!).");
        }
    }

    protected static void AddUnique(List<string> list, string msg)
    {
        if (!string.IsNullOrWhiteSpace(msg) && !list.Contains(msg))
            list.Add(msg);
    }

    protected static void ValidateRecognizedNation(GameManager gm, List<string> discrepancies)
    {
        string country = gm.CurrentPassport?.IssuingCountry?.Trim() ?? "";
        if (string.IsNullOrEmpty(country) || !RecognizedNationPrefixes.ContainsKey(country))
            AddUnique(discrepancies, $"Quốc gia '{country}' không nằm trong 6 quốc gia được công nhận.");
    }

    protected static void ValidateMandatoryTrainTicket(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentTicket == null)
            AddUnique(discrepancies, "Thiếu Vé tàu (train_ticket.json) bắt buộc.");
    }

    protected static void ValidateTicketTravelDate(GameManager gm, List<string> discrepancies, bool exactTodayOnly)
    {
        if (gm.CurrentTicket == null) return;
        if (DateTime.TryParse(gm.CurrentTicket.TravelDate, out var travel) &&
            DateTime.TryParse(gm.CurrentGameDate, out var today))
        {
            if (exactTodayOnly)
            {
                if (travel.Date != today.Date)
                    AddUnique(discrepancies, $"Vé tàu phải đúng ngày hôm nay ({today:yyyy-MM-dd}), nhưng vé ghi {travel:yyyy-MM-dd}.");
            }
            else if (travel.Date < today.Date)
            {
                AddUnique(discrepancies, $"Vé tàu đã quá ngày di chuyển ({travel:yyyy-MM-dd} < {today:yyyy-MM-dd}).");
            }
        }
    }

    protected static void ValidateAllDocumentIds(GameManager gm, List<string> discrepancies, bool requireCountryPrefix)
    {
        string passId = gm.CurrentPassport?.DocumentId?.Trim() ?? "";
        if (!StrictDocIdRegex.IsMatch(passId))
        {
            AddUnique(discrepancies, $"Document ID Hộ chiếu '{passId}' sai chuẩn XXX-NNNN-X.");
        }
        else if (requireCountryPrefix && gm.CurrentPassport?.IssuingCountry != null &&
                 RecognizedNationPrefixes.TryGetValue(gm.CurrentPassport.IssuingCountry.Trim(), out string expectedPrefix))
        {
            if (!passId.StartsWith(expectedPrefix + "-", StringComparison.OrdinalIgnoreCase))
                AddUnique(discrepancies, $"Tiền tố Document ID '{passId}' không khớp quốc gia '{gm.CurrentPassport.IssuingCountry}' (phải là {expectedPrefix}-).");
        }

        void CheckDocId(string docLabel, string otherId)
        {
            if (string.IsNullOrEmpty(otherId)) return;
            if (!string.Equals(passId, otherId.Trim(), StringComparison.OrdinalIgnoreCase))
                AddUnique(discrepancies, $"Lệch Document ID: {docLabel} ghi '{otherId}' nhưng Hộ chiếu ghi '{passId}'.");
        }

        CheckDocId("Vé tàu", gm.CurrentTicket?.DocumentId);
        CheckDocId("Đơn tị nạn", gm.CurrentAsylumPaper?.document_id);
        CheckDocId("Thẻ ngoại giao", gm.CurrentDiplomatAuth?.DocumentId);
    }

    protected static void ValidateSecondaryExpiriesAndChronology(GameManager gm, List<string> discrepancies, bool checkIssueDate)
    {
        if (!DateTime.TryParse(gm.CurrentGameDate, out var today)) return;

        void CheckDates(string docName, string issueStr, string expiryStr)
        {
            bool hasIssue = DateTime.TryParse(issueStr, out var issue);
            bool hasExpiry = DateTime.TryParse(expiryStr, out var expiry);
            if (hasExpiry && expiry.Date < today.Date)
                AddUnique(discrepancies, $"{docName} đã hết hạn ({expiry:yyyy-MM-dd} < {today:yyyy-MM-dd}).");
            if (checkIssueDate && hasIssue)
            {
                if (issue.Date > today.Date)
                    AddUnique(discrepancies, $"{docName} có ngày cấp ở tương lai ({issue:yyyy-MM-dd} > {today:yyyy-MM-dd}).");
                if (hasExpiry && issue.Date > expiry.Date)
                    AddUnique(discrepancies, $"{docName} có ngày cấp ({issue:yyyy-MM-dd}) sau ngày hết hạn ({expiry:yyyy-MM-dd}).");
            }
        }

        if (gm.CurrentAsylumPaper != null)
            CheckDates("Đơn tị nạn", gm.CurrentAsylumPaper.issue_date, gm.CurrentAsylumPaper.expiry_date);
        if (gm.CurrentDiplomatAuth != null)
            CheckDates("Thẻ ngoại giao", gm.CurrentDiplomatAuth.IssueDate, gm.CurrentDiplomatAuth.ExpiryDate);
    }

    protected static void ValidateDiplomatMinimumAge(GameManager gm, List<string> discrepancies, int minAge = 25)
    {
        if (gm.CurrentDiplomatAuth == null || gm.CurrentPassport == null) return;
        if (DateTime.TryParse(gm.CurrentPassport.BirthDate, out var dob) &&
            DateTime.TryParse(gm.CurrentGameDate, out var today))
        {
            int age = today.Year - dob.Year;
            if (dob.Date > today.AddYears(-age)) age--;
            if (age < minAge)
                AddUnique(discrepancies, $"Tuổi không hợp lệ cho chức vụ Ngoại giao: {age} tuổi (tối thiểu {minAge} tuổi).");
        }
    }

    protected static void ValidateBannedTrains(GameManager gm, List<string> discrepancies)
    {
        string trainId = gm.CurrentTicket?.TrainId?.Trim() ?? "";
        if (!string.IsNullOrEmpty(trainId) && ActiveBannedTrains.Contains(trainId))
            AddUnique(discrepancies, $"Chuyến tàu '{trainId}' đang bị phong tỏa cấm nhập cảnh.");
    }

    protected static void ValidateFirstClassRule(GameManager gm, List<string> discrepancies, bool banEvenForDiplomats)
    {
        if (gm.CurrentTicket == null) return;
        if (!string.Equals(gm.CurrentTicket.TicketClass?.Trim(), "FIRST", StringComparison.OrdinalIgnoreCase))
            return;

        if (banEvenForDiplomats)
        {
            AddUnique(discrepancies, "Lệnh khẩn cấp: Cấm toàn bộ vé hạng FIRST (kể cả Ngoại giao).");
        }
        else if (gm.CurrentDiplomatAuth == null)
        {
            AddUnique(discrepancies, "Hành khách thường không được phép đi vé hạng FIRST.");
        }
    }

    protected static void ValidateCountryEmbargo(GameManager gm, List<string> discrepancies, string country, bool allowDiplomat, bool allowAsylum)
    {
        string npcCountry = gm.CurrentPassport?.IssuingCountry?.Trim() ?? "";
        if (!string.Equals(npcCountry, country, StringComparison.OrdinalIgnoreCase)) return;

        bool exempt = (allowDiplomat && gm.CurrentDiplomatAuth != null) ||
                      (allowAsylum && gm.CurrentAsylumPaper != null);
        if (!exempt)
            AddUnique(discrepancies, $"Lệnh cấm vận: Công dân '{country}' bị từ chối nhập cảnh hôm nay.");
    }

    protected static void ValidateDiplomatSealAndImmunity(GameManager gm, List<string> discrepancies, bool requireFullImmunity = false)
    {
        if (gm.CurrentDiplomatAuth == null || gm.CurrentPassport == null) return;

        string seal = gm.CurrentDiplomatAuth.OfficialSealCode?.Trim().ToUpperInvariant() ?? "";
        var match = SealCodeRegex.Match(seal);
        if (!match.Success)
        {
            AddUnique(discrepancies, $"Mã con dấu ngoại giao '{seal}' sai định dạng MOFA-XXX-NN.");
        }
        else if (RecognizedNationPrefixes.TryGetValue(gm.CurrentPassport.IssuingCountry?.Trim() ?? "", out string prefix))
        {
            if (!string.Equals(match.Groups[1].Value, prefix, StringComparison.OrdinalIgnoreCase))
                AddUnique(discrepancies, $"Mã con dấu ngoại giao '{seal}' không khớp quốc gia '{gm.CurrentPassport.IssuingCountry}' ({prefix}).");
        }

        if (requireFullImmunity && !string.Equals(gm.CurrentDiplomatAuth.Immunity?.Trim(), "Full", StringComparison.OrdinalIgnoreCase))
            AddUnique(discrepancies, $"Thẻ ngoại giao thiếu quyền miễn trừ toàn phần (Immunity='{gm.CurrentDiplomatAuth.Immunity}').");
    }

    protected static void ValidateAsylumDeepCheck(GameManager gm, List<string> discrepancies)
    {
        if (gm.CurrentAsylumPaper == null || gm.CurrentPassport == null) return;

        string code = gm.CurrentAsylumPaper.approval_code?.Trim() ?? "";
        if (ActiveRevokedAsylumCodes.Contains(code))
            AddUnique(discrepancies, $"Mã phê duyệt tị nạn '{code}' đã bị ĐÌNH CHỈ hôm nay.");
        else if (!StandardAsylumCodes.Contains(code))
            AddUnique(discrepancies, $"Mã phê duyệt tị nạn '{code}' không tồn tại trong danh mục hợp pháp.");

        string fp = gm.CurrentAsylumPaper.fingerprint_id?.Trim().ToUpperInvariant() ?? "";
        string sp = gm.CurrentPassport.Species?.Trim().ToLowerInvariant() ?? "";
        string expectedFp = sp switch
        {
            "human" => "FP_HUMAN_",
            "elf" => "FP_ELF_",
            "orc" => "FP_ORC_",
            "beastman" => "FP_BEAST_",
            _ => ""
        };
        if (!string.IsNullOrEmpty(expectedFp) && !fp.StartsWith(expectedFp, StringComparison.OrdinalIgnoreCase))
            AddUnique(discrepancies, $"Mã vân tay tị nạn '{fp}' không khớp chủng tộc '{gm.CurrentPassport.Species}' trên Hộ chiếu.");
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    protected Label MakePixelLabel(string text, int size, Color color, int outlineSize = 0, bool useTitleFont = false)
    {
        var l = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        Font targetFont = useTitleFont ? (_titleFont ?? _font ?? ThemeDB.FallbackFont) : (_font ?? ThemeDB.FallbackFont);
        l.AddThemeFontOverride("font", targetFont);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        if (outlineSize > 0)
        {
            l.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.04f, 0.04f));
            l.AddThemeConstantOverride("outline_size", outlineSize);
        }
        return l;
    }

    protected static string FormatClock(double seconds)
    {
        int total = Math.Max(0, (int)Math.Ceiling(seconds));
        return $"{total / 60:00}:{total % 60:00}";
    }
}
