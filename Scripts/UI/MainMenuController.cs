namespace Game.UI;

using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;
using Game.Core;
using Game.Levels;

public partial class MainMenuController : Control
{
    private const string BodyFontPath = "res://Assets/Fonts/Font2.ttf";
    private const string TitleFontPath = "res://Assets/Fonts/fonts.ttf";

    // Bảng màu thống nhất phong cách Vexatule (đồng bộ với ShiftClock & Briefing)
    private static readonly Color DarkPanelBg = new(0.10f, 0.09f, 0.08f, 0.96f);
    private static readonly Color DarkCardBg = new(0.15f, 0.13f, 0.11f, 0.98f);
    private static readonly Color DarkCardHoverBg = new(0.21f, 0.18f, 0.14f, 0.98f);
    private static readonly Color BrassBorder = new(0.62f, 0.49f, 0.28f, 1.0f);
    private static readonly Color BrassHighlight = new(0.86f, 0.72f, 0.42f, 1.0f);
    private static readonly Color CreamText = new(0.94f, 0.89f, 0.76f, 1.0f);
    private static readonly Color MutedText = new(0.66f, 0.60f, 0.49f, 1.0f);
    private static readonly Color CrimsonAlert = new(0.88f, 0.30f, 0.25f, 1.0f);
    private static readonly Color AmberBadge = new(0.92f, 0.70f, 0.28f, 1.0f);
    private static readonly Color GreenBadge = new(0.42f, 0.78f, 0.46f, 1.0f);

    private Button _newGameButton;
    private Button _continueButton;
    private Button _selectLevelButton;
    private Button _settingButton;

    private FontFile _bodyFont;
    private FontFile _titleFont;

    // Overlays
    private Control _selectLevelOverlay;
    private HBoxContainer _chapterTabRow;
    private VBoxContainer _levelCardsContainer;
    private Label _chapterSubtitleLabel;
    private int _selectedChapter = 1;
    private readonly Dictionary<int, Button> _chapterTabButtons = new();
    private readonly Dictionary<int, DayConfigData> _configCache = new();

    private Control _settingsOverlay;
    private SettingsOverlay _fullSettingsOverlay;
    private Label _volumeValueLabel;
    private Button _fullscreenToggleBtn;
    private Label _saveStatusLabel;

    // Đường dẫn chuyển tiếp scene
    [Export] private string _introScenePath = "res://Scenes/UI/IntroStory.tscn";
    [Export] private string _dayTransitionScenePath = "res://Scenes/UI/DayTransition.tscn";

    [ExportGroup("Công cụ Test (Dev Skip Day)")]
    [Export] private bool _enableDevDaySkip = true;
    [Export] private int _devMaxDay = 15;

    [ExportGroup("Select Level (Người chơi)")]
    [Export] private bool _lockUnplayedLevelsForPlayers = true;
    [Export] private int _maxScanDay = 30;

    public override void _Ready()
    {
        SettingsManager.EnsureLoaded();
        DayManager.EnsureProgressLoaded();

        _bodyFont = GD.Load<FontFile>(BodyFontPath);
        _titleFont = GD.Load<FontFile>(TitleFontPath) ?? _bodyFont;

        // 1. Kết nối 4 nút chính trên Main Menu
        _newGameButton = GetNode<Button>("VBoxContainer/NewGameButton");
        _continueButton = GetNode<Button>("VBoxContainer/ContinueButton");
        _selectLevelButton = GetNode<Button>("VBoxContainer/SelectLevelButton");
        _settingButton = GetNode<Button>("VBoxContainer/SettingButton");

        StyleMainMenuButton(_newGameButton);
        StyleMainMenuButton(_continueButton);
        StyleMainMenuButton(_selectLevelButton);
        StyleMainMenuButton(_settingButton);

        RefreshContinueButtonState();

        // 2. Đăng ký sự kiện click
        _newGameButton.Pressed += OnNewGamePressed;
        _continueButton.Pressed += OnContinuePressed;
        _selectLevelButton.Pressed += OnSelectLevelPressed;
        _settingButton.Pressed += OnSettingButtonPressed;

        if (_enableDevDaySkip)
        {
            BuildDevDaySelectBar();
        }

        GD.Print("[Hệ thống UI]: Màn hình Main Menu (New Game / Continue / Select Level / Settings) đã khởi tạo thành công!");
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
            return;

        if (keyEvent.Keycode == Key.Escape)
        {
            if (_selectLevelOverlay != null && _selectLevelOverlay.Visible)
            {
                _selectLevelOverlay.Visible = false;
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_settingsOverlay != null && _settingsOverlay.Visible)
            {
                _settingsOverlay.Visible = false;
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (!_enableDevDaySkip)
            return;

        int targetDay = keyEvent.Keycode switch
        {
            Key.F1 => 1,
            Key.F2 => 2,
            Key.F3 => 3,
            Key.F4 => 4,
            Key.F5 => 5,
            Key.F6 => 6,
            Key.F7 => 7,
            Key.F8 => 8,
            Key.F9 => 9,
            Key.F10 => 10,
            Key.F11 => 11,
            Key.F12 => 12,
            _ => 0
        };

        if (targetDay > 0 && ResourceLoader.Exists(LevelRegistry.GetLevelScenePath(targetDay)))
        {
            JumpDirectlyToDay(targetDay);
            GetViewport().SetInputAsHandled();
        }
    }

    // =========================================================================
    // MAIN MENU ACTIONS
    // =========================================================================

    private void RefreshContinueButtonState()
    {
        if (_continueButton == null || !GodotObject.IsInstanceValid(_continueButton))
            return;

        DayManager.EnsureProgressLoaded();
        if (DayManager.HasSavedProgress)
        {
            int savedDay = DayManager.SavedDay;
            int savedCh = ((savedDay - 1) / DayManager.StagesPerChapter) + 1;
            int savedStage = ((savedDay - 1) % DayManager.StagesPerChapter) + 1;
            _continueButton.Disabled = false;
            _continueButton.Text = $"CONTINUE  (CH.{savedCh}-{savedStage} / DAY {savedDay})";
        }
        else
        {
            _continueButton.Disabled = true;
            _continueButton.Text = "CONTINUE";
        }
    }

    private void OnNewGamePressed()
    {
        GD.Print("[Hệ thống UI]: Người chơi bấm NEW GAME -> Chuyển tiếp sang IntroStory...");
        DayManager.ResetGame();

        Error error = GetTree().ChangeSceneToFile(_introScenePath);
        if (error != Error.Ok)
        {
            GD.PrintErr($"[Hệ thống UI]: Không thể tải màn hình Intro! Mã lỗi: {error}");
        }
    }

    private void OnContinuePressed()
    {
        if (!DayManager.LoadSavedProgressForContinue())
        {
            RefreshContinueButtonState();
            return;
        }

        GD.Print($"[Hệ thống UI]: Người chơi bấm CONTINUE -> Tiếp tục Day {DayManager.CurrentDay}...");
        Error error = GetTree().ChangeSceneToFile(_dayTransitionScenePath);
        if (error != Error.Ok)
        {
            GD.PrintErr($"[Hệ thống UI]: Không thể tiếp tục Day {DayManager.CurrentDay}! Mã lỗi: {error}");
        }
    }

    private void OnSelectLevelPressed()
    {
        EnsureSelectLevelOverlay();
        _selectLevelOverlay.Visible = true;
        SelectChapter(_selectedChapter);
    }

    private void OnSettingButtonPressed()
    {
        if (_fullSettingsOverlay != null && GodotObject.IsInstanceValid(_fullSettingsOverlay))
            return;

        _fullSettingsOverlay = new SettingsOverlay(inGameMode: false);
        _fullSettingsOverlay.Closed += () =>
        {
            _fullSettingsOverlay = null;
            RefreshContinueButtonState();
        };
        AddChild(_fullSettingsOverlay);
    }

    private void BuildDevDaySelectBar()
    {
        FontFile font = _bodyFont ?? GD.Load<FontFile>(BodyFontPath);

        var panel = new PanelContainer
        {
            Name = "DevDaySelectBar",
            AnchorLeft = 1.0f,
            AnchorTop = 1.0f,
            AnchorRight = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = -440.0f,
            OffsetTop = -64.0f,
            OffsetRight = -16.0f,
            OffsetBottom = -16.0f,
            GrowHorizontal = GrowDirection.Begin,
            GrowVertical = GrowDirection.Begin
        };

        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.11f, 0.09f, 0.08f, 0.90f),
            BorderColor = new Color(0.62f, 0.49f, 0.28f, 0.95f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 6,
            ContentMarginBottom = 6
        };
        panel.AddThemeStyleboxOverride("panel", panelStyle);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 4);
        panel.AddChild(vbox);

        var header = new Label
        {
            Text = "CHAPTER SELECT (DEV SKIP)",
            VerticalAlignment = VerticalAlignment.Center
        };
        if (font != null) header.AddThemeFontOverride("font", font);
        header.AddThemeFontSizeOverride("font_size", 12);
        header.AddThemeColorOverride("font_color", new Color(0.92f, 0.82f, 0.56f, 1.0f));
        vbox.AddChild(header);

        int[] availableDays = LevelRegistry.GetAvailableDays(_devMaxDay);
        var daySet = new HashSet<int>(availableDays);

        for (int ch = 1; ch <= DayManager.TotalChapters; ch++)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 5);
            vbox.AddChild(row);

            var chLabel = new Label
            {
                Text = $"CH {ch}:",
                CustomMinimumSize = new Vector2(44.0f, 26.0f),
                VerticalAlignment = VerticalAlignment.Center
            };
            if (font != null) chLabel.AddThemeFontOverride("font", font);
            chLabel.AddThemeFontSizeOverride("font_size", 11);
            chLabel.AddThemeColorOverride("font_color", new Color(0.84f, 0.74f, 0.52f, 1.0f));
            row.AddChild(chLabel);

            int startDay = (ch - 1) * DayManager.StagesPerChapter + 1;
            int endDay = ch * DayManager.StagesPerChapter;
            for (int day = startDay; day <= endDay; day++)
            {
                if (!daySet.Contains(day)) continue;
                int capturedDay = day;
                int stageInCh = day - startDay + 1;
                var btn = new Button
                {
                    Text = $"{ch}-{stageInCh} (D{day})",
                    CustomMinimumSize = new Vector2(68.0f, 26.0f)
                };
                if (font != null) btn.AddThemeFontOverride("font", font);
                btn.AddThemeFontSizeOverride("font_size", 11);
                btn.Pressed += () => JumpDirectlyToDay(capturedDay);
                row.AddChild(btn);
            }
        }

        AddChild(panel);
    }

    private void JumpDirectlyToDay(int targetDay)
    {
        GD.Print($"[Hệ thống UI]: Chọn màn chơi Day {targetDay}...");
        DayManager.ResetGame();
        DayManager.JumpToDay(targetDay);

        Error error = GetTree().ChangeSceneToFile(_dayTransitionScenePath);
        if (error != Error.Ok)
        {
            GD.PrintErr($"[Hệ thống UI]: Không thể nhảy sang Day {targetDay} ('{_dayTransitionScenePath}')! Mã lỗi: {error}");
        }
    }

    // =========================================================================
    // GIAO DIỆN CHỌN CHAPTER & LEVEL (SELECT LEVEL OVERLAY)
    // =========================================================================

    private void EnsureSelectLevelOverlay()
    {
        if (_selectLevelOverlay != null && GodotObject.IsInstanceValid(_selectLevelOverlay))
            return;

        _selectLevelOverlay = new Control
        {
            Name = "SelectLevelOverlay",
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop
        };
        _selectLevelOverlay.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_selectLevelOverlay);

        // Nền tối che Main Menu
        var dimBg = new ColorRect
        {
            Color = new Color(0.03f, 0.025f, 0.02f, 0.88f),
            MouseFilter = MouseFilterEnum.Stop
        };
        dimBg.SetAnchorsPreset(LayoutPreset.FullRect);
        _selectLevelOverlay.AddChild(dimBg);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        _selectLevelOverlay.AddChild(center);

        var mainFrame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(1020.0f, 720.0f)
        };
        mainFrame.AddThemeStyleboxOverride("panel", MakeBoxStyle(DarkPanelBg, BrassBorder, 3, 20, 18));
        center.AddChild(mainFrame);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 14);
        mainFrame.AddChild(rootVBox);

        // Header Row
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 12);
        rootVBox.AddChild(headerRow);

        var titleLbl = MakeLabel("SELECT CHAPTER & LEVEL", 24, BrassHighlight, useTitleFont: true);
        titleLbl.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(titleLbl);

        var closeBtn = new Button
        {
            Text = "CLOSE [ESC]",
            CustomMinimumSize = new Vector2(130.0f, 36.0f)
        };
        StyleSecondaryButton(closeBtn, 13);
        closeBtn.Pressed += () => _selectLevelOverlay.Visible = false;
        headerRow.AddChild(closeBtn);

        rootVBox.AddChild(new ColorRect
        {
            Color = BrassBorder,
            CustomMinimumSize = new Vector2(0.0f, 2.0f)
        });

        // Chapter Tabs Row
        _chapterTabRow = new HBoxContainer();
        _chapterTabRow.AddThemeConstantOverride("separation", 10);
        rootVBox.AddChild(_chapterTabRow);

        int[] availableDays = LevelRegistry.GetAvailableDays(_maxScanDay);
        int maxDayFound = availableDays.Length > 0 ? availableDays[^1] : 1;
        int totalChapters = Math.Max(DayManager.TotalChapters, ((maxDayFound - 1) / DayManager.StagesPerChapter) + 1);

        _chapterTabButtons.Clear();
        for (int ch = 1; ch <= totalChapters; ch++)
        {
            int capturedCh = ch;
            int startDay = (ch - 1) * DayManager.StagesPerChapter + 1;
            int endDay = ch * DayManager.StagesPerChapter;
            string chTitle = DayManager.GetChapterTitle(ch);

            var tabBtn = new Button
            {
                Text = $"CHAPTER {ch}: {chTitle}\n(DAY {startDay} – {endDay})",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0.0f, 56.0f)
            };
            StyleChapterTabButton(tabBtn, isSelected: ch == _selectedChapter);
            tabBtn.Pressed += () => SelectChapter(capturedCh);
            _chapterTabRow.AddChild(tabBtn);
            _chapterTabButtons[ch] = tabBtn;
        }

        // Subtitle cho Chapter đang chọn
        _chapterSubtitleLabel = MakeLabel("", 14, MutedText);
        rootVBox.AddChild(_chapterSubtitleLabel);

        // Danh sách các màn trong Chapter (ScrollContainer)
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        rootVBox.AddChild(scroll);

        _levelCardsContainer = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _levelCardsContainer.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_levelCardsContainer);
    }

    private void SelectChapter(int chapterNumber)
    {
        _selectedChapter = Math.Max(1, chapterNumber);

        foreach (var kv in _chapterTabButtons)
        {
            StyleChapterTabButton(kv.Value, isSelected: kv.Key == _selectedChapter);
        }

        if (_levelCardsContainer == null)
            return;

        foreach (Node child in _levelCardsContainer.GetChildren())
        {
            child.QueueFree();
        }

        int startDay = (_selectedChapter - 1) * DayManager.StagesPerChapter + 1;
        int endDay = _selectedChapter * DayManager.StagesPerChapter;
        string chapterTitle = DayManager.GetChapterTitle(_selectedChapter);

        if (_chapterSubtitleLabel != null)
        {
            _chapterSubtitleLabel.Text = $"CHAPTER {_selectedChapter} — {chapterTitle}   |   STAGES {_selectedChapter}-1 TO {_selectedChapter}-{DayManager.StagesPerChapter}";
        }

        int foundCount = 0;
        for (int day = startDay; day <= endDay; day++)
        {
            if (!ResourceLoader.Exists(LevelRegistry.GetLevelScenePath(day)))
                continue;

            foundCount++;
            int stageInCh = day - startDay + 1;
            DayConfigData cfg = LoadDayConfigCached(day);
            _levelCardsContainer.AddChild(BuildLevelCard(day, _selectedChapter, stageInCh, cfg));
        }

        if (foundCount == 0)
        {
            var emptyLbl = MakeLabel("No levels available in this chapter yet.", 16, MutedText);
            emptyLbl.HorizontalAlignment = HorizontalAlignment.Center;
            _levelCardsContainer.AddChild(emptyLbl);
        }
    }

    private PanelContainer BuildLevelCard(int day, int chapter, int stageInChapter, DayConfigData cfg)
    {
        bool isBoss = stageInChapter == DayManager.StagesPerChapter;
        bool isLocked = _lockUnplayedLevelsForPlayers && day > DayManager.HighestUnlockedDay;
        bool isSavedCurrent = DayManager.HasSavedProgress && DayManager.SavedDay == day;
        string diffLabel = cfg?.DifficultyLabel ?? "STANDARD";
        bool isHighAlert = isBoss || diffLabel.Contains("EXTREME", StringComparison.OrdinalIgnoreCase) || diffLabel.Contains("FINAL", StringComparison.OrdinalIgnoreCase);

        Color borderCol = isLocked
            ? new Color(0.30f, 0.27f, 0.23f, 0.85f)
            : (isSavedCurrent ? GreenBadge : (isHighAlert ? CrimsonAlert : BrassBorder));

        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Modulate = isLocked ? new Color(0.72f, 0.70f, 0.66f, 0.85f) : Colors.White
        };
        card.AddThemeStyleboxOverride("panel", MakeBoxStyle(DarkCardBg, borderCol, 2, 14, 10));

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 14);
        card.AddChild(hbox);

        // Cột trái: Thông tin màn chơi
        var infoCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        infoCol.AddThemeConstantOverride("separation", 4);
        hbox.AddChild(infoCol);

        // Dòng 1: Mã màn + Theme + Badge độ khó + Badge Saved/Locked
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 10);
        infoCol.AddChild(topRow);

        string themeTitle = !string.IsNullOrWhiteSpace(cfg?.ThemeTitle) ? cfg.ThemeTitle : $"Day {day} Shift";
        var stageLbl = MakeLabel($"{chapter}-{stageInChapter}  //  DAY {day}", 16, isLocked ? MutedText : BrassHighlight, useTitleFont: true);
        topRow.AddChild(stageLbl);

        var themeLbl = MakeLabel($"—  {themeTitle}", 15, isLocked ? MutedText : CreamText);
        themeLbl.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        topRow.AddChild(themeLbl);

        if (isLocked)
        {
            var lockedLbl = MakeLabel("[LOCKED]", 12, MutedText);
            topRow.AddChild(lockedLbl);
        }
        else if (isSavedCurrent)
        {
            var savedLbl = MakeLabel("[SAVED]", 12, GreenBadge);
            topRow.AddChild(savedLbl);
        }

        Color diffColor = isLocked ? MutedText : (isHighAlert ? CrimsonAlert : AmberBadge);
        var diffLbl = MakeLabel($"[{diffLabel.ToUpperInvariant()}]", 12, diffColor);
        topRow.AddChild(diffLbl);

        // Dòng 2: Thông số màn (Ngày, NPC, Timer, Lương)
        int npcCount = cfg?.NpcFolders?.Length ?? 0;
        int durSec = Mathf.RoundToInt(cfg != null && cfg.ShiftDurationSeconds > 0 ? cfg.ShiftDurationSeconds : 300f);
        string timerStr = $"{durSec / 60:00}:{durSec % 60:00}";
        string gameDate = !string.IsNullOrWhiteSpace(cfg?.GameDate) ? cfg.GameDate : $"2130-01-{day:00}";
        int pay = cfg != null && cfg.CreditsPerNpc > 0 ? cfg.CreditsPerNpc : DayManager.CreditsPerProcessedNpc;

        var metaLbl = MakeLabel(
            $"DATE: {gameDate}   |   ENTRANTS: {npcCount}   |   TIME LIMIT: {timerStr}   |   PAY: +{pay} CR",
            12,
            MutedText
        );
        infoCol.AddChild(metaLbl);

        // Dòng 3: Mô tả ngắn
        if (!string.IsNullOrWhiteSpace(cfg?.Description))
        {
            var descLbl = MakeLabel(cfg.Description, 12, new Color(0.82f, 0.78f, 0.68f, 1.0f));
            descLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            infoCol.AddChild(descLbl);
        }

        // Cột phải: Nút PLAY / LOCKED
        int capturedDay = day;
        var playBtn = new Button
        {
            Text = isLocked ? "LOCKED" : "PLAY",
            Disabled = isLocked,
            CustomMinimumSize = new Vector2(110.0f, 44.0f),
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        StyleSecondaryButton(playBtn, 15, isAccent: !isLocked && isHighAlert);
        if (!isLocked)
        {
            playBtn.Pressed += () => JumpDirectlyToDay(capturedDay);
        }
        hbox.AddChild(playBtn);

        return card;
    }

    private DayConfigData LoadDayConfigCached(int day)
    {
        if (_configCache.TryGetValue(day, out DayConfigData cached))
            return cached;

        string jsonPath = $"res://Levels/Day{day}/day_config.json";
        if (!FileAccess.FileExists(jsonPath))
            return null;

        try
        {
            using var file = FileAccess.Open(jsonPath, FileAccess.ModeFlags.Read);
            DayConfigData cfg = JsonSerializer.Deserialize<DayConfigData>(file.GetAsText());
            _configCache[day] = cfg;
            return cfg;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[MainMenuController]: Lỗi đọc '{jsonPath}': {ex.Message}");
            return null;
        }
    }

    // =========================================================================
    // GIAO DIỆN CÀI ĐẶT (SETTINGS OVERLAY)
    // =========================================================================

    private void EnsureSettingsOverlay()
    {
        if (_settingsOverlay != null && GodotObject.IsInstanceValid(_settingsOverlay))
            return;

        _settingsOverlay = new Control
        {
            Name = "SettingsOverlay",
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop
        };
        _settingsOverlay.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_settingsOverlay);

        var dimBg = new ColorRect
        {
            Color = new Color(0.03f, 0.025f, 0.02f, 0.86f),
            MouseFilter = MouseFilterEnum.Stop
        };
        dimBg.SetAnchorsPreset(LayoutPreset.FullRect);
        _settingsOverlay.AddChild(dimBg);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        _settingsOverlay.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(560.0f, 0.0f)
        };
        panel.AddThemeStyleboxOverride("panel", MakeBoxStyle(DarkPanelBg, BrassBorder, 3, 24, 20));
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 16);
        panel.AddChild(vbox);

        // Header
        var headerRow = new HBoxContainer();
        vbox.AddChild(headerRow);

        var titleLbl = MakeLabel("SETTINGS", 22, BrassHighlight, useTitleFont: true);
        titleLbl.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        headerRow.AddChild(titleLbl);

        var closeBtn = new Button
        {
            Text = "CLOSE [ESC]",
            CustomMinimumSize = new Vector2(120.0f, 34.0f)
        };
        StyleSecondaryButton(closeBtn, 12);
        closeBtn.Pressed += () => _settingsOverlay.Visible = false;
        headerRow.AddChild(closeBtn);

        vbox.AddChild(new ColorRect
        {
            Color = BrassBorder,
            CustomMinimumSize = new Vector2(0.0f, 2.0f)
        });

        // 1. Master Volume
        var volRow = new HBoxContainer();
        volRow.AddThemeConstantOverride("separation", 12);
        vbox.AddChild(volRow);

        var volLbl = MakeLabel("MASTER VOLUME", 14, CreamText);
        volLbl.CustomMinimumSize = new Vector2(170.0f, 0.0f);
        volRow.AddChild(volLbl);

        int masterBus = AudioServer.GetBusIndex("Master");
        float initialLinear = masterBus >= 0 ? Mathf.DbToLinear(AudioServer.GetBusVolumeDb(masterBus)) : 1.0f;

        var volSlider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.05,
            Value = Mathf.Clamp(initialLinear, 0.0f, 1.0f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        volRow.AddChild(volSlider);

        _volumeValueLabel = MakeLabel($"{Mathf.RoundToInt((float)volSlider.Value * 100)}%", 14, BrassHighlight);
        _volumeValueLabel.CustomMinimumSize = new Vector2(48.0f, 0.0f);
        _volumeValueLabel.HorizontalAlignment = HorizontalAlignment.Right;
        volRow.AddChild(_volumeValueLabel);

        volSlider.ValueChanged += val =>
        {
            float lin = (float)val;
            if (masterBus >= 0)
            {
                AudioServer.SetBusMute(masterBus, lin <= 0.001f);
                AudioServer.SetBusVolumeDb(masterBus, lin <= 0.001f ? -80.0f : Mathf.LinearToDb(lin));
            }
            if (_volumeValueLabel != null)
            {
                _volumeValueLabel.Text = $"{Mathf.RoundToInt(lin * 100)}%";
            }
        };

        // 2. Display Mode (Windowed / Fullscreen)
        var screenRow = new HBoxContainer();
        screenRow.AddThemeConstantOverride("separation", 12);
        vbox.AddChild(screenRow);

        var screenLbl = MakeLabel("DISPLAY MODE", 14, CreamText);
        screenLbl.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        screenRow.AddChild(screenLbl);

        _fullscreenToggleBtn = new Button
        {
            CustomMinimumSize = new Vector2(180.0f, 36.0f)
        };
        StyleSecondaryButton(_fullscreenToggleBtn, 13);
        _fullscreenToggleBtn.Pressed += () =>
        {
            var mode = DisplayServer.WindowGetMode();
            bool isFs = mode == DisplayServer.WindowMode.Fullscreen || mode == DisplayServer.WindowMode.ExclusiveFullscreen;
            DisplayServer.WindowSetMode(isFs ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
            RefreshSettingsValues();
        };
        screenRow.AddChild(_fullscreenToggleBtn);

        // 3. Saved Progress
        var saveRow = new HBoxContainer();
        saveRow.AddThemeConstantOverride("separation", 12);
        vbox.AddChild(saveRow);

        _saveStatusLabel = MakeLabel("", 13, MutedText);
        _saveStatusLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        saveRow.AddChild(_saveStatusLabel);

        var clearSaveBtn = new Button
        {
            Text = "RESET SAVE",
            CustomMinimumSize = new Vector2(140.0f, 36.0f)
        };
        StyleSecondaryButton(clearSaveBtn, 13, isAccent: true);
        clearSaveBtn.Pressed += () =>
        {
            DayManager.ClearSavedProgress();
            RefreshContinueButtonState();
            RefreshSettingsValues();
        };
        saveRow.AddChild(clearSaveBtn);
    }

    private void RefreshSettingsValues()
    {
        if (_fullscreenToggleBtn != null && GodotObject.IsInstanceValid(_fullscreenToggleBtn))
        {
            var mode = DisplayServer.WindowGetMode();
            bool isFs = mode == DisplayServer.WindowMode.Fullscreen || mode == DisplayServer.WindowMode.ExclusiveFullscreen;
            _fullscreenToggleBtn.Text = isFs ? "FULLSCREEN" : "WINDOWED";
        }

        if (_saveStatusLabel != null && GodotObject.IsInstanceValid(_saveStatusLabel))
        {
            DayManager.EnsureProgressLoaded();
            _saveStatusLabel.Text = DayManager.HasSavedProgress
                ? $"SAVED: DAY {DayManager.SavedDay} ({DayManager.SavedTotalCredits} CR)"
                : "SAVED: NONE";
        }
    }

    // =========================================================================
    // HELPERS TẠO STYLE ĐỒNG BỘ
    // =========================================================================

    private Label MakeLabel(string text, int fontSize, Color color, bool useTitleFont = false)
    {
        var lbl = new Label { Text = text };
        FontFile f = useTitleFont ? _titleFont : _bodyFont;
        if (f != null) lbl.AddThemeFontOverride("font", f);
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", color);
        return lbl;
    }

    private static StyleBoxFlat MakeBoxStyle(Color bg, Color border, int borderWidth, int padX, int padY)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = 2,
            CornerRadiusTopRight = 2,
            CornerRadiusBottomLeft = 2,
            CornerRadiusBottomRight = 2,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY
        };
    }

    private void StyleMainMenuButton(Button btn)
    {
        if (btn == null) return;
        if (_titleFont != null) btn.AddThemeFontOverride("font", _titleFont);
        btn.AddThemeFontSizeOverride("font_size", 18);
        btn.AddThemeColorOverride("font_color", CreamText);
        btn.AddThemeColorOverride("font_hover_color", BrassHighlight);
        btn.AddThemeColorOverride("font_pressed_color", Colors.White);
        btn.AddThemeColorOverride("font_disabled_color", new Color(0.45f, 0.42f, 0.36f, 0.7f));

        btn.AddThemeStyleboxOverride("normal", MakeBoxStyle(DarkPanelBg, BrassBorder, 2, 16, 10));
        btn.AddThemeStyleboxOverride("hover", MakeBoxStyle(DarkCardHoverBg, BrassHighlight, 2, 16, 10));
        btn.AddThemeStyleboxOverride("pressed", MakeBoxStyle(new Color(0.24f, 0.20f, 0.14f, 1.0f), BrassHighlight, 2, 16, 10));
        btn.AddThemeStyleboxOverride("disabled", MakeBoxStyle(new Color(0.09f, 0.08f, 0.08f, 0.72f), new Color(0.32f, 0.28f, 0.22f, 0.6f), 2, 16, 10));
        btn.AddThemeStyleboxOverride("focus", MakeBoxStyle(DarkCardHoverBg, BrassHighlight, 2, 16, 10));
    }

    private void StyleSecondaryButton(Button btn, int fontSize, bool isAccent = false)
    {
        if (btn == null) return;
        if (_bodyFont != null) btn.AddThemeFontOverride("font", _bodyFont);
        btn.AddThemeFontSizeOverride("font_size", fontSize);
        Color border = isAccent ? CrimsonAlert : BrassBorder;
        Color hoverBorder = isAccent ? new Color(1.0f, 0.42f, 0.36f, 1.0f) : BrassHighlight;
        Color bg = isAccent ? new Color(0.26f, 0.08f, 0.08f, 0.96f) : DarkCardBg;
        Color hoverBg = isAccent ? new Color(0.36f, 0.11f, 0.10f, 0.98f) : DarkCardHoverBg;

        btn.AddThemeColorOverride("font_color", CreamText);
        btn.AddThemeColorOverride("font_hover_color", Colors.White);
        btn.AddThemeStyleboxOverride("normal", MakeBoxStyle(bg, border, 2, 12, 6));
        btn.AddThemeStyleboxOverride("hover", MakeBoxStyle(hoverBg, hoverBorder, 2, 12, 6));
        btn.AddThemeStyleboxOverride("pressed", MakeBoxStyle(hoverBg, hoverBorder, 2, 12, 6));
    }

    private void StyleChapterTabButton(Button btn, bool isSelected)
    {
        if (btn == null) return;
        if (_bodyFont != null) btn.AddThemeFontOverride("font", _bodyFont);
        btn.AddThemeFontSizeOverride("font_size", 13);

        Color bg = isSelected ? new Color(0.26f, 0.21f, 0.14f, 0.98f) : DarkCardBg;
        Color border = isSelected ? BrassHighlight : new Color(0.36f, 0.30f, 0.22f, 0.95f);
        Color textCol = isSelected ? BrassHighlight : MutedText;

        btn.AddThemeColorOverride("font_color", textCol);
        btn.AddThemeColorOverride("font_hover_color", CreamText);
        btn.AddThemeStyleboxOverride("normal", MakeBoxStyle(bg, border, isSelected ? 3 : 2, 10, 8));
        btn.AddThemeStyleboxOverride("hover", MakeBoxStyle(DarkCardHoverBg, BrassHighlight, 2, 10, 8));
        btn.AddThemeStyleboxOverride("pressed", MakeBoxStyle(bg, BrassHighlight, 3, 10, 8));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (GodotObject.IsInstanceValid(_newGameButton)) _newGameButton.Pressed -= OnNewGamePressed;
            if (GodotObject.IsInstanceValid(_continueButton)) _continueButton.Pressed -= OnContinuePressed;
            if (GodotObject.IsInstanceValid(_selectLevelButton)) _selectLevelButton.Pressed -= OnSelectLevelPressed;
            if (GodotObject.IsInstanceValid(_settingButton)) _settingButton.Pressed -= OnSettingButtonPressed;
        }

        base.Dispose(disposing);
    }
}
