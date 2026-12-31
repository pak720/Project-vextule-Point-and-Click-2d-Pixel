namespace Game.UI;

using Godot;
using System;
using Game.Core;

/// <summary>
/// Vintage parchment Settings modal overlay (CanvasLayer 100, ProcessMode.Always).
/// Works both from MainMenu (SETTING button) and mid-shift in Gameplay (ESC key, auto-pausing).
/// Tabs: DISPLAY | AUDIO | SYSTEM & CONTROLS.
/// </summary>
public partial class SettingsOverlay : CanvasLayer
{
    public event Action Closed;

    private const string BodyFontPath = "res://Assets/Fonts/Font2.ttf";
    private const string TitleFontPath = "res://Assets/Fonts/fonts.ttf";
    private const string MainMenuScene = "res://Scenes/UI/MainMenu.tscn";

    private static readonly Color PaperBg = new(0.906f, 0.851f, 0.725f, 0.99f);
    private static readonly Color PaperInnerBg = new(0.935f, 0.890f, 0.785f, 1.0f);
    private static readonly Color BorderDark = new(0.24f, 0.18f, 0.13f, 1.0f);
    private static readonly Color BorderInner = new(0.58f, 0.49f, 0.36f, 1.0f);
    private static readonly Color InkDark = new(0.149f, 0.102f, 0.071f, 1.0f);
    private static readonly Color InkMuted = new(0.38f, 0.29f, 0.21f, 1.0f);
    private static readonly Color AlertCrimson = new(0.64f, 0.14f, 0.14f, 1.0f);
    private static readonly Color ApproveGreen = new(0.165f, 0.416f, 0.212f, 1.0f);

    private readonly bool _inGameMode;
    private Font _bodyFont;
    private Font _titleFont;

    private Control _root;
    private Label _titleLabel;
    private Button _tabDisplayBtn;
    private Button _tabAudioBtn;
    private Button _tabSystemBtn;
    private VBoxContainer _displayTab;
    private VBoxContainer _audioTab;
    private VBoxContainer _systemTab;

    // Display controls
    private Label _lblWindowMode, _lblResolution, _lblVsync, _lblFpsCap, _lblVisualFx;
    private OptionButton _windowModeOpt;
    private OptionButton _resolutionOpt;
    private CheckButton _vsyncToggle;
    private OptionButton _fpsCapOpt;
    private CheckButton _visualFxToggle;

    // Audio controls
    private Label _lblMaster, _lblMasterVal, _lblMusic, _lblMusicVal, _lblSfx, _lblSfxVal;
    private HSlider _masterSlider, _musicSlider, _sfxSlider;
    private CheckBox _muteCheck;

    // System & Controls
    private Label _lblLanguage, _lblResetTitle, _lblControlsTitle, _lblControlsBody, _resetStatusLabel;
    private OptionButton _languageOpt;
    private Button _resetProgressBtn;
    private HBoxContainer _confirmResetRow;
    private Label _confirmResetLbl;
    private Button _confirmYesBtn, _confirmNoBtn;

    // Footer
    private Button _defaultsBtn;
    private Button _mainMenuBtn;
    private Button _closeBtn;

    private int _activeTabIndex = 0;
    private bool _syncingUi = false;

    public SettingsOverlay(bool inGameMode = false)
    {
        _inGameMode = inGameMode;
        Layer = 100;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        SettingsManager.EnsureLoaded();
        _bodyFont = ResourceLoader.Exists(BodyFontPath) ? GD.Load<Font>(BodyFontPath) : ThemeDB.FallbackFont;
        _titleFont = ResourceLoader.Exists(TitleFontPath) ? GD.Load<Font>(TitleFontPath) : _bodyFont;

        BuildUi();
        SyncControlsFromManager();
        ApplyLocalizedText();
        SelectTab(0);

        if (_inGameMode)
            GetTree().Paused = true;
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            CloseAndSave();
            GetViewport().SetInputAsHandled();
        }
    }

    public void CloseAndSave()
    {
        SettingsManager.Save();
        if (_inGameMode && GetTree() != null)
            GetTree().Paused = false;
        Closed?.Invoke();
        QueueFree();
    }

    // =========================================================================
    // UI CONSTRUCTION
    // =========================================================================

    private void BuildUi()
    {
        _root = new Control
        {
            Name = "SettingsOverlayRoot",
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        var dim = new ColorRect
        {
            Color = new Color(0.04f, 0.03f, 0.03f, 0.72f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(dim);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);

        var outer = new PanelContainer
        {
            CustomMinimumSize = new Vector2(760f, 560f)
        };
        outer.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = PaperBg,
            BorderColor = BorderDark,
            BorderWidthLeft = 4, BorderWidthRight = 4, BorderWidthTop = 4, BorderWidthBottom = 4,
            ShadowColor = new Color(0f, 0f, 0f, 0.55f),
            ShadowSize = 10,
            ShadowOffset = new Vector2(4, 6),
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 10, ContentMarginBottom = 10
        });
        center.AddChild(outer);

        var inner = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        inner.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = PaperInnerBg,
            BorderColor = BorderInner,
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            ContentMarginLeft = 20, ContentMarginRight = 20, ContentMarginTop = 16, ContentMarginBottom = 16
        });
        outer.AddChild(inner);

        var mainVBox = new VBoxContainer();
        mainVBox.AddThemeConstantOverride("separation", 12);
        inner.AddChild(mainVBox);

        // Header
        _titleLabel = MakeLabel("SETTINGS", _titleFont, 24, InkDark);
        _titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        mainVBox.AddChild(_titleLabel);

        mainVBox.AddChild(new ColorRect { Color = BorderDark, CustomMinimumSize = new Vector2(0, 2) });

        // Tab Bar
        var tabBar = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        tabBar.AddThemeConstantOverride("separation", 10);
        mainVBox.AddChild(tabBar);

        _tabDisplayBtn = MakeTabButton("DISPLAY", 0);
        _tabAudioBtn = MakeTabButton("AUDIO", 1);
        _tabSystemBtn = MakeTabButton("SYSTEM & CONTROLS", 2);
        tabBar.AddChild(_tabDisplayBtn);
        tabBar.AddChild(_tabAudioBtn);
        tabBar.AddChild(_tabSystemBtn);

        mainVBox.AddChild(new ColorRect { Color = BorderInner, CustomMinimumSize = new Vector2(0, 1) });

        // Content container
        var contentHost = new Control
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        mainVBox.AddChild(contentHost);

        BuildDisplayTab(contentHost);
        BuildAudioTab(contentHost);
        BuildSystemTab(contentHost);

        mainVBox.AddChild(new ColorRect { Color = BorderDark, CustomMinimumSize = new Vector2(0, 2) });

        // Footer row
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 12);
        mainVBox.AddChild(footer);

        _defaultsBtn = MakeFooterButton("DEFAULTS", 140f, () =>
        {
            SettingsManager.ResetToDefaults();
            SyncControlsFromManager();
            ApplyLocalizedText();
        });
        footer.AddChild(_defaultsBtn);

        if (_inGameMode)
        {
            _mainMenuBtn = MakeFooterButton("MAIN MENU", 150f, () =>
            {
                SettingsManager.Save();
                GetTree().Paused = false;
                GetTree().ChangeSceneToFile(MainMenuScene);
            });
            footer.AddChild(_mainMenuBtn);
        }

        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        footer.AddChild(spacer);

        _closeBtn = MakeFooterButton("APPLY & CLOSE", 190f, CloseAndSave);
        footer.AddChild(_closeBtn);
    }

    private void BuildDisplayTab(Control host)
    {
        _displayTab = new VBoxContainer();
        _displayTab.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _displayTab.AddThemeConstantOverride("separation", 14);
        host.AddChild(_displayTab);

        // 1. Window Mode
        _windowModeOpt = new OptionButton { CustomMinimumSize = new Vector2(260f, 34f) };
        StyleInputControl(_windowModeOpt);
        _windowModeOpt.ItemSelected += idx =>
        {
            if (_syncingUi) return;
            SettingsManager.WindowMode = (int)idx;
            SettingsManager.ApplyAll();
            UpdateResolutionInteractable();
        };
        _displayTab.AddChild(MakeSettingRow(out _lblWindowMode, "Window Mode", _windowModeOpt));

        // 2. Resolution
        _resolutionOpt = new OptionButton { CustomMinimumSize = new Vector2(260f, 34f) };
        StyleInputControl(_resolutionOpt);
        foreach (var r in SettingsManager.Resolutions)
            _resolutionOpt.AddItem(r.Label);
        _resolutionOpt.ItemSelected += idx =>
        {
            if (_syncingUi) return;
            SettingsManager.ResolutionIndex = (int)idx;
            SettingsManager.ApplyAll();
        };
        _displayTab.AddChild(MakeSettingRow(out _lblResolution, "Resolution (Windowed)", _resolutionOpt));

        // 3. V-Sync
        _vsyncToggle = new CheckButton { CustomMinimumSize = new Vector2(120f, 34f) };
        StyleInputControl(_vsyncToggle);
        _vsyncToggle.Toggled += on =>
        {
            if (_syncingUi) return;
            SettingsManager.VSyncEnabled = on;
            SettingsManager.ApplyAll();
        };
        _displayTab.AddChild(MakeSettingRow(out _lblVsync, "V-Sync", _vsyncToggle));

        // 4. FPS Cap
        _fpsCapOpt = new OptionButton { CustomMinimumSize = new Vector2(260f, 34f) };
        StyleInputControl(_fpsCapOpt);
        foreach (var f in SettingsManager.FpsCaps)
            _fpsCapOpt.AddItem(f.Label);
        _fpsCapOpt.ItemSelected += idx =>
        {
            if (_syncingUi) return;
            SettingsManager.FpsCapIndex = (int)idx;
            SettingsManager.ApplyAll();
        };
        _displayTab.AddChild(MakeSettingRow(out _lblFpsCap, "FPS Cap", _fpsCapOpt));

        // 5. Drop Shadow / Visual FX
        _visualFxToggle = new CheckButton { CustomMinimumSize = new Vector2(120f, 34f) };
        StyleInputControl(_visualFxToggle);
        _visualFxToggle.Toggled += on =>
        {
            if (_syncingUi) return;
            SettingsManager.VisualFxEnabled = on;
            SettingsManager.ApplyAll();
        };
        _displayTab.AddChild(MakeSettingRow(out _lblVisualFx, "Drop Shadow & Visual FX", _visualFxToggle));
    }

    private void BuildAudioTab(Control host)
    {
        _audioTab = new VBoxContainer();
        _audioTab.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _audioTab.AddThemeConstantOverride("separation", 18);
        host.AddChild(_audioTab);

        // Master Volume + Mute
        var masterRight = new HBoxContainer();
        masterRight.AddThemeConstantOverride("separation", 10);

        _masterSlider = new HSlider { MinValue = 0, MaxValue = 100, Step = 1, CustomMinimumSize = new Vector2(220f, 28f) };
        _masterSlider.ValueChanged += val =>
        {
            if (_syncingUi) return;
            SettingsManager.MasterVolume = (float)val;
            if (_lblMasterVal != null) _lblMasterVal.Text = $"{(int)val}%";
            SettingsManager.ApplyAudio();
        };
        masterRight.AddChild(_masterSlider);

        _lblMasterVal = MakeLabel("85%", _bodyFont, 14, InkDark);
        _lblMasterVal.CustomMinimumSize = new Vector2(46f, 0);
        masterRight.AddChild(_lblMasterVal);

        _muteCheck = new CheckBox { Text = "Mute" };
        StyleInputControl(_muteCheck);
        _muteCheck.Toggled += muted =>
        {
            if (_syncingUi) return;
            SettingsManager.MasterMuted = muted;
            SettingsManager.ApplyAudio();
        };
        masterRight.AddChild(_muteCheck);
        _audioTab.AddChild(MakeSettingRow(out _lblMaster, "Master Volume", masterRight));

        // Music Volume
        var musicRight = new HBoxContainer();
        musicRight.AddThemeConstantOverride("separation", 10);
        _musicSlider = new HSlider { MinValue = 0, MaxValue = 100, Step = 1, CustomMinimumSize = new Vector2(220f, 28f) };
        _musicSlider.ValueChanged += val =>
        {
            if (_syncingUi) return;
            SettingsManager.MusicVolume = (float)val;
            if (_lblMusicVal != null) _lblMusicVal.Text = $"{(int)val}%";
            SettingsManager.ApplyAudio();
        };
        musicRight.AddChild(_musicSlider);
        _lblMusicVal = MakeLabel("75%", _bodyFont, 14, InkDark);
        _lblMusicVal.CustomMinimumSize = new Vector2(46f, 0);
        musicRight.AddChild(_lblMusicVal);
        _audioTab.AddChild(MakeSettingRow(out _lblMusic, "Music Volume", musicRight));

        // SFX Volume
        var sfxRight = new HBoxContainer();
        sfxRight.AddThemeConstantOverride("separation", 10);
        _sfxSlider = new HSlider { MinValue = 0, MaxValue = 100, Step = 1, CustomMinimumSize = new Vector2(220f, 28f) };
        _sfxSlider.ValueChanged += val =>
        {
            if (_syncingUi) return;
            SettingsManager.SfxVolume = (float)val;
            if (_lblSfxVal != null) _lblSfxVal.Text = $"{(int)val}%";
            SettingsManager.ApplyAudio();
        };
        sfxRight.AddChild(_sfxSlider);
        _lblSfxVal = MakeLabel("90%", _bodyFont, 14, InkDark);
        _lblSfxVal.CustomMinimumSize = new Vector2(46f, 0);
        sfxRight.AddChild(_lblSfxVal);
        _audioTab.AddChild(MakeSettingRow(out _lblSfx, "SFX Volume", sfxRight));
    }

    private void BuildSystemTab(Control host)
    {
        _systemTab = new VBoxContainer();
        _systemTab.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _systemTab.AddThemeConstantOverride("separation", 12);
        host.AddChild(_systemTab);

        // Language
        _languageOpt = new OptionButton { CustomMinimumSize = new Vector2(240f, 34f) };
        StyleInputControl(_languageOpt);
        _languageOpt.AddItem("Tiếng Việt");
        _languageOpt.AddItem("English");
        _languageOpt.ItemSelected += idx =>
        {
            if (_syncingUi) return;
            SettingsManager.Language = idx == 0 ? "vi" : "en";
            SettingsManager.ApplyAll();
            ApplyLocalizedText();
        };
        _systemTab.AddChild(MakeSettingRow(out _lblLanguage, "Language", _languageOpt));

        // Reset Progress + inline confirmation
        _resetProgressBtn = new Button { Text = "RESET PROGRESS", CustomMinimumSize = new Vector2(200f, 34f) };
        _resetProgressBtn.AddThemeFontOverride("font", _bodyFont);
        _resetProgressBtn.AddThemeFontSizeOverride("font_size", 13);
        _resetProgressBtn.AddThemeColorOverride("font_color", new Color(1.0f, 0.90f, 0.88f));
        _resetProgressBtn.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = AlertCrimson,
            BorderColor = BorderDark,
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4
        });
        _resetProgressBtn.Pressed += () =>
        {
            _confirmResetRow.Visible = true;
            _resetStatusLabel.Visible = false;
        };
        _systemTab.AddChild(MakeSettingRow(out _lblResetTitle, "Reset Progress / Clear Save", _resetProgressBtn));

        _confirmResetRow = new HBoxContainer { Visible = false };
        _confirmResetRow.AddThemeConstantOverride("separation", 10);
        _confirmResetLbl = MakeLabel("Clear all Chapter/Day progress & Credits?", _bodyFont, 13, AlertCrimson);
        _confirmResetLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _confirmResetRow.AddChild(_confirmResetLbl);

        _confirmYesBtn = MakeFooterButton("YES, CLEAR", 120f, () =>
        {
            SettingsManager.ResetGameProgress();
            _confirmResetRow.Visible = false;
            _resetStatusLabel.Visible = true;
        });
        _confirmNoBtn = MakeFooterButton("CANCEL", 96f, () => _confirmResetRow.Visible = false);
        _confirmResetRow.AddChild(_confirmYesBtn);
        _confirmResetRow.AddChild(_confirmNoBtn);
        _systemTab.AddChild(_confirmResetRow);

        _resetStatusLabel = MakeLabel("Progress reset to Chapter 1 - Day 1 (0 CR).", _bodyFont, 12, ApproveGreen);
        _resetStatusLabel.Visible = false;
        _systemTab.AddChild(_resetStatusLabel);

        // Controls / Keybinds Reference Box
        var ctrlBox = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        ctrlBox.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.86f, 0.80f, 0.67f, 0.95f),
            BorderColor = BorderInner,
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 10, ContentMarginBottom = 10
        });
        _systemTab.AddChild(ctrlBox);

        var ctrlCol = new VBoxContainer();
        ctrlCol.AddThemeConstantOverride("separation", 6);
        ctrlBox.AddChild(ctrlCol);

        _lblControlsTitle = MakeLabel("CONTROLS & KEYBINDS", _titleFont, 14, InkDark);
        ctrlCol.AddChild(_lblControlsTitle);

        _lblControlsBody = MakeLabel("", _bodyFont, 13, InkDark);
        _lblControlsBody.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        ctrlCol.AddChild(_lblControlsBody);
    }

    // =========================================================================
    // SYNC & LOCALIZATION
    // =========================================================================

    private void SyncControlsFromManager()
    {
        _syncingUi = true;

        _windowModeOpt.Clear();
        bool vi = SettingsManager.IsVietnamese;
        _windowModeOpt.AddItem(vi ? "Cửa sổ (Windowed)" : "Windowed");
        _windowModeOpt.AddItem(vi ? "Toàn màn hình không viền (Borderless)" : "Borderless Fullscreen");
        _windowModeOpt.AddItem(vi ? "Toàn màn hình (Fullscreen)" : "Fullscreen");
        _windowModeOpt.Selected = SettingsManager.WindowMode;

        _resolutionOpt.Selected = SettingsManager.ResolutionIndex;
        _vsyncToggle.ButtonPressed = SettingsManager.VSyncEnabled;
        _fpsCapOpt.Selected = SettingsManager.FpsCapIndex;
        _visualFxToggle.ButtonPressed = SettingsManager.VisualFxEnabled;

        _masterSlider.Value = SettingsManager.MasterVolume;
        _lblMasterVal.Text = $"{(int)SettingsManager.MasterVolume}%";
        _muteCheck.ButtonPressed = SettingsManager.MasterMuted;

        _musicSlider.Value = SettingsManager.MusicVolume;
        _lblMusicVal.Text = $"{(int)SettingsManager.MusicVolume}%";

        _sfxSlider.Value = SettingsManager.SfxVolume;
        _lblSfxVal.Text = $"{(int)SettingsManager.SfxVolume}%";

        _languageOpt.Selected = SettingsManager.IsVietnamese ? 0 : 1;

        UpdateResolutionInteractable();
        _syncingUi = false;
    }

    private void UpdateResolutionInteractable()
    {
        if (_resolutionOpt != null)
            _resolutionOpt.Disabled = SettingsManager.WindowMode != 0;
    }

    private void ApplyLocalizedText()
    {
        bool vi = SettingsManager.IsVietnamese;

        _titleLabel.Text = vi ? "CÀI ĐẶT HỆ THỐNG" : "SYSTEM SETTINGS";
        _tabDisplayBtn.Text = vi ? "HIỂN THỊ" : "DISPLAY";
        _tabAudioBtn.Text = vi ? "ÂM THANH" : "AUDIO";
        _tabSystemBtn.Text = vi ? "HỆ THỐNG & PHÍM TẮT" : "SYSTEM & CONTROLS";

        _lblWindowMode.Text = vi ? "Chế độ màn hình" : "Window Mode";
        _lblResolution.Text = vi ? "Độ phân giải (Cửa sổ)" : "Resolution (Windowed)";
        _lblVsync.Text = vi ? "Đồng bộ dọc (V-Sync)" : "V-Sync";
        _lblFpsCap.Text = vi ? "Giới hạn FPS" : "FPS Cap";
        _lblVisualFx.Text = vi ? "Đổ bóng & Hiệu ứng CRT" : "Drop Shadow & Visual FX";

        _lblMaster.Text = vi ? "Âm lượng tổng (Master)" : "Master Volume";
        _muteCheck.Text = vi ? "Tắt tiếng" : "Mute";
        _lblMusic.Text = vi ? "Nhạc nền (Music)" : "Music Volume";
        _lblSfx.Text = vi ? "Hiệu ứng (SFX)" : "SFX Volume";

        _lblLanguage.Text = vi ? "Ngôn ngữ (Language)" : "Language";
        _lblResetTitle.Text = vi ? "Xóa tiến độ & dữ liệu lưu" : "Reset Progress / Clear Save";
        _resetProgressBtn.Text = vi ? "XÓA TIẾN ĐỘ" : "RESET PROGRESS";
        _confirmResetLbl.Text = vi ? "Xác nhận xóa toàn bộ Chapter/Day & Credits?" : "Clear all Chapter/Day progress & Credits?";
        _confirmYesBtn.Text = vi ? "ĐỒNG Ý XÓA" : "YES, CLEAR";
        _confirmNoBtn.Text = vi ? "HỦY" : "CANCEL";
        _resetStatusLabel.Text = vi ? "Đã đưa tiến độ về Chapter 1 - Day 1 (0 CR)." : "Progress reset to Chapter 1 - Day 1 (0 CR).";

        _lblControlsTitle.Text = vi ? "PHÍM TẮT & ĐIỀU KHIỂN" : "CONTROLS & KEYBINDS";
        _lblControlsBody.Text = vi
            ? "• ESC: Mở/đóng Cài đặt (Pause) hoặc thoát Trạm X-Ray\n• TAB: Đóng nhanh Trạm X-Ray quay về bàn chính\n• SPACE: Tạm dừng / Chạy băng chuyền X-Ray\n• 1 / 2 / 3: Đổi bộ lọc X-Ray (Chuẩn / Kim loại / Hữu cơ)\n• CUỘN CHUỘT: Lật trang Sổ Luật (RuleBook)\n• CHUỘT PHẢI: Đóng nhanh Sổ Luật / Hủy soi Discrepancy"
            : "• ESC: Open/Close Settings (Pause) or Exit X-Ray Station\n• TAB: Return from X-Ray Station to Booth\n• SPACE: Pause / Resume X-Ray Conveyor Belt\n• 1 / 2 / 3: Switch X-Ray Filter (Standard / Metal / Organic)\n• MOUSE WHEEL: Flip RuleBook pages\n• RIGHT CLICK: Close RuleBook / Cancel Discrepancy Inspect";

        _defaultsBtn.Text = vi ? "MẶC ĐỊNH" : "DEFAULTS";
        if (_mainMenuBtn != null) _mainMenuBtn.Text = vi ? "MENU CHÍNH" : "MAIN MENU";
        _closeBtn.Text = vi ? "LƯU & ĐÓNG" : "APPLY & CLOSE";

        // Refresh window mode labels
        _syncingUi = true;
        int prevMode = _windowModeOpt.Selected;
        _windowModeOpt.Clear();
        _windowModeOpt.AddItem(vi ? "Cửa sổ (Windowed)" : "Windowed");
        _windowModeOpt.AddItem(vi ? "Toàn màn hình không viền (Borderless)" : "Borderless Fullscreen");
        _windowModeOpt.AddItem(vi ? "Toàn màn hình (Fullscreen)" : "Fullscreen");
        _windowModeOpt.Selected = Math.Max(0, prevMode);
        _syncingUi = false;
    }

    private void SelectTab(int index)
    {
        _activeTabIndex = index;
        _displayTab.Visible = index == 0;
        _audioTab.Visible = index == 1;
        _systemTab.Visible = index == 2;

        StyleTabButton(_tabDisplayBtn, index == 0);
        StyleTabButton(_tabAudioBtn, index == 1);
        StyleTabButton(_tabSystemBtn, index == 2);
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private HBoxContainer MakeSettingRow(out Label keyLabel, string title, Control rightControl)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);

        keyLabel = MakeLabel(title, _bodyFont, 15, InkDark);
        keyLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        keyLabel.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(keyLabel);

        row.AddChild(rightControl);
        return row;
    }

    private Button MakeTabButton(string text, int tabIndex)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(180f, 36f)
        };
        btn.AddThemeFontOverride("font", _titleFont);
        btn.AddThemeFontSizeOverride("font_size", 13);
        btn.Pressed += () => SelectTab(tabIndex);
        return btn;
    }

    private void StyleTabButton(Button btn, bool active)
    {
        var style = new StyleBoxFlat
        {
            BgColor = active ? BorderDark : new Color(0.84f, 0.78f, 0.65f),
            BorderColor = BorderDark,
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 5, ContentMarginBottom = 5
        };
        btn.AddThemeStyleboxOverride("normal", style);
        btn.AddThemeStyleboxOverride("hover", style);
        btn.AddThemeColorOverride("font_color", active ? new Color(0.96f, 0.90f, 0.76f) : InkDark);
    }

    private Button MakeFooterButton(string text, float minWidth, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(minWidth, 38f)
        };
        btn.AddThemeFontOverride("font", _titleFont);
        btn.AddThemeFontSizeOverride("font_size", 13);
        btn.AddThemeColorOverride("font_color", new Color(0.96f, 0.91f, 0.78f));
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.24f, 0.19f, 0.14f),
            BorderColor = BorderDark,
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 6, ContentMarginBottom = 6
        };
        btn.AddThemeStyleboxOverride("normal", style);
        btn.Pressed += onClick;
        return btn;
    }

    private void StyleInputControl(Control ctrl)
    {
        ctrl.AddThemeFontOverride("font", _bodyFont);
        ctrl.AddThemeFontSizeOverride("font_size", 13);
        ctrl.AddThemeColorOverride("font_color", InkDark);
    }

    private static Label MakeLabel(string text, Font font, int size, Color color)
    {
        var l = new Label { Text = text };
        if (font != null) l.AddThemeFontOverride("font", font);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }
}
