namespace Game.Core;

using Godot;
using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
using Game.Entities;
using Game.Levels;

public partial class GameManager : Node2D
{
    public static GameManager Instance { get; private set; }
    public BaseDayLevel ActiveLevel { get; private set; }

    [ExportGroup("Cấu hình Dự phòng (Khi không nạp được Levels/DayX)")]
    [Export(PropertyHint.Dir)]
    private string[] _npcFolders = new string[] 
    {
        "res://Data/Characters/Arthur Pendelton 1",
        "res://Data/Characters/Aleksei Volkov 3",
        "res://Data/Characters/Elena Vasquez 2",
        "res://Data/Characters/Lila Moonwhisper 6",
        "res://Data/Characters/Seraphina Swiftpaw 10"
    };
    
    [ExportGroup("Ngày hiện tại trong Game (Để kiểm tra hạn giấy tờ)")]
    [Export] private string _currentGameDate = "2130-01-01";
    public string CurrentGameDate => _currentGameDate;
    
    [ExportGroup("Tham chiếu Thực thể trong Scene")]
    [Export] private Sprite2D _npcVisual;                  // Node TEST3 (hiển thị NPC đứng quầy)
    [Export] private Document2D _passportDocument;         // Node Document2D (Hộ chiếu trên bàn)
    [Export] private TrainTicket2D _trainTicketDocument;   // Node TrainTicket2D (Vé tàu trên bàn)
    [Export] private AsylumPaper2D _asylumPaperDocument;   // Node AsylumPaper2D (Đơn tị nạn trên bàn)
    [Export] private DiplomaticAuth2D _diplomaticAuthDocument; // Node DiplomaticAuth2D (Giấy ngoại giao trên bàn)
    [Export] private NPCBooth _npcBoothController;         // Node điều khiển NPC đi vào / rời quầy
    [Export] private CitationPrinter _citationPrinter;     // Máy in biên bản vi phạm (Citation Printer)
    [Export] private ShiftClock _shiftClock;               // Đồng hồ ca trực treo tường
    
    // Dữ liệu JSON của NPC hiện tại
    public PassportJsonData CurrentPassport { get; private set; }
    public TrainTicketJsonData CurrentTicket { get; private set; }
    public AsylumPaperJsonData CurrentAsylumPaper { get; private set; }
    public DiplomatAuthJsonData CurrentDiplomatAuth { get; private set; }
    public Dictionary<string, JsonElement> LoadedDocuments { get; private set; } = new();
    
    // Kết quả sau khi chạy đối chiếu chéo
    public bool IsCurrentNPCValid { get; private set; } = true;
    public List<string> DiscrepancyErrors { get; private set; } = new();
    
    // Lưu trạng thái con dấu người chơi đã đóng lên hộ chiếu (null = chưa đóng dấu, true = Approved, false = Denied)
    public bool? PlayerStampDecision { get; private set; } = null;
    
    [ExportGroup("Chuyển Scene Kết thúc Ngày")]
    [Export] private string _dayResultScenePath = "res://Scenes/UI/DayResult.tscn";
    [Export] private string _gameOverScenePath = "res://Scenes/UI/GameOver.tscn";
    [Export] private string _dayTransitionScenePath = "res://Scenes/UI/DayTransition.tscn";
    [Export] private float _endOfDayFadeDuration = 0.7f;

    [ExportGroup("Công cụ Test (Dev Skip Day / NPC)")]
    [Export] private bool _enableDevTools = true;
    [Export] private int _devMaxDay = 5;

    // Biến quản lý luồng NPC
    private Queue<string> _characterFoldersQueue = new Queue<string>();
    private Timer _nextNpcTimer;
    private int _currentNpcIndex = -1;
    private bool _hasReturnedCurrentNpc = false;
    private bool _isDayEnding = false;
    private Control _devToolsPanel;
    private Game.UI.SettingsOverlay _pauseSettingsOverlay;

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            if (_pauseSettingsOverlay != null && GodotObject.IsInstanceValid(_pauseSettingsOverlay))
                return;
            if (Game.UI.DiscrepancyInspector.IsInspectModeActive)
                return;

            _pauseSettingsOverlay = new Game.UI.SettingsOverlay(inGameMode: true);
            _pauseSettingsOverlay.Closed += () => _pauseSettingsOverlay = null;
            AddChild(_pauseSettingsOverlay);
            GetViewport().SetInputAsHandled();
        }
    }
    
    public override void _Ready()
    {
        SettingsManager.EnsureLoaded();
        // 1. Tự động tìm kiếm các Node nếu chưa kéo thả trên Inspector
        if (_npcVisual == null) 
            _npcVisual = GetNodeOrNull<Sprite2D>("TEST3");
        
        if (_npcBoothController == null) 
            _npcBoothController = GetNodeOrNull<NPCBooth>("TEST3");
        
        if (_passportDocument == null) 
            _passportDocument = GetNodeOrNull<Document2D>("DocumentDeskArea/Document2D");
            
        if (_trainTicketDocument == null)
            _trainTicketDocument = GetNodeOrNull<TrainTicket2D>("DocumentDeskArea/TrainTicket2D");
            
        if (_asylumPaperDocument == null)
            _asylumPaperDocument = GetNodeOrNull<AsylumPaper2D>("DocumentDeskArea/AsylumPaper2D");

        if (_diplomaticAuthDocument == null)
            _diplomaticAuthDocument = GetNodeOrNull<DiplomaticAuth2D>("DocumentDeskArea/DiplomaticAuth2D");

        if (_citationPrinter == null)
            _citationPrinter = GetNodeOrNull<CitationPrinter>("CitationPrinter");

        if (_shiftClock == null)
            _shiftClock = GetNodeOrNull<ShiftClock>("ShiftClock");
            
        // 2. Nạp cấu hình & script riêng của ngày hiện tại từ res://Levels/Day{N}/
        ActiveLevel = LevelRegistry.LoadLevelForDay(DayManager.CurrentDay);
        if (ActiveLevel != null)
        {
            AddChild(ActiveLevel);

            // Đặt ActiveLevel ngay sau DeskBackground để Bảng Chỉ Thị / Bảng Ngày nằm trên tường nhưng dưới giấy tờ
            Node deskBg = GetNodeOrNull<Node>("DeskBackground");
            if (deskBg != null)
            {
                MoveChild(ActiveLevel, deskBg.GetIndex() + 1);
            }

            _currentGameDate = ActiveLevel.CurrentGameDate;
        }

        // 3. Khởi tạo Timer chờ trước khi gọi người tiếp theo
        _nextNpcTimer = new Timer();
        _nextNpcTimer.WaitTime = ActiveLevel?.NextNpcDelaySeconds ?? 3.0f;
        _nextNpcTimer.OneShot = true;
        _nextNpcTimer.Timeout += OnNextNpcTimerTimeout;
        AddChild(_nextNpcTimer);

        // 4. Khởi tạo bộ đếm điểm & tín dụng cho ngày hiện tại (áp dụng luật thưởng/phạt riêng của ngày)
        if (ActiveLevel != null)
        {
            DayManager.StartCurrentDay(
                ActiveLevel.CreditsPerNpc,
                ActiveLevel.FreeWarningCount,
                ActiveLevel.PenaltyPerMistake
            );
        }
        else
        {
            DayManager.StartCurrentDay();
        }

        // 4b. Cấu hình đồng hồ ca trực (Day 1–3 chạy showcase; Day 4–5 kích hoạt giới hạn thời gian)
        if (_shiftClock != null && ActiveLevel != null)
        {
            _shiftClock.ConfigureForShift(
                ActiveLevel.ShiftDurationSeconds,
                ActiveLevel.EnforceTimeLimit,
                ActiveLevel.ClockWarningSeconds
            );

            if (ActiveLevel.EnforceTimeLimit)
            {
                _shiftClock.RotationCompleted += OnShiftTimeExpired;
            }
        }

        // 4c. Tùy chỉnh tốc độ đi vào / rời quầy của NPC theo nhịp độ ngày chơi
        if (_npcBoothController != null && ActiveLevel != null)
        {
            _npcBoothController.SetWalkTiming(ActiveLevel.NpcWalkDurationSeconds, ActiveLevel.NpcExitDurationSeconds);
        }

        // 5. Nạp danh sách NPC từ Level của ngày hiện tại (fallback về _npcFolders nếu thiếu)
        string[] activeFolders = ActiveLevel?.GetNpcFolders();
        if (activeFolders == null || activeFolders.Length == 0)
        {
            activeFolders = _npcFolders ?? Array.Empty<string>();
        }

        GD.Print($"[GameManager]: Nạp danh sách Day {DayManager.CurrentDay} gồm {activeFolders.Length} NPC.");
        foreach (var folder in activeFolders)
        {
            _characterFoldersQueue.Enqueue(folder);
        }

        // 6. Kích hoạt hook khởi đầu ngày riêng của Level và gọi NPC đầu tiên (hoặc chờ Briefing nếu Level yêu cầu)
        ActiveLevel?.OnDayStart(this);

        // 7. Gắn thanh công cụ Dev Skip Day / Skip NPC ở góc trên trái (nhấn F9 để ẩn/hiện)
        if (_enableDevTools)
        {
            MountDevToolsOverlay();
        }

        if (ActiveLevel != null && ActiveLevel.ShouldPauseForBriefing())
        {
            if (_shiftClock != null && GodotObject.IsInstanceValid(_shiftClock))
            {
                _shiftClock.PauseClock();
            }

            ActiveLevel.ShowPreShiftBriefing(this, () =>
            {
                if (_isDayEnding)
                    return;

                if (_shiftClock != null && GodotObject.IsInstanceValid(_shiftClock))
                {
                    _shiftClock.StartClock();
                }
                AdvanceToNextNPC();
            });
        }
        else
        {
            AdvanceToNextNPC();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (!_enableDevTools || @event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
            return;

        switch (keyEvent.Keycode)
        {
            case Key.F1:
                DevJumpToDay(1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.F2:
                DevJumpToDay(2);
                GetViewport().SetInputAsHandled();
                break;
            case Key.F3:
                DevJumpToDay(3);
                GetViewport().SetInputAsHandled();
                break;
            case Key.F4:
                DevJumpToDay(4);
                GetViewport().SetInputAsHandled();
                break;
            case Key.F5:
                DevJumpToDay(5);
                GetViewport().SetInputAsHandled();
                break;
            case Key.F6:
                DevSkipCurrentDay();
                GetViewport().SetInputAsHandled();
                break;
            case Key.F7:
                DevSkipCurrentNpc();
                GetViewport().SetInputAsHandled();
                break;
            case Key.F9:
                if (_devToolsPanel != null && GodotObject.IsInstanceValid(_devToolsPanel))
                {
                    _devToolsPanel.Visible = !_devToolsPanel.Visible;
                }
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private void MountDevToolsOverlay()
    {
        Node uiHost = GetNodeOrNull<Node>("UI_Layer/HUD") ?? (Node)this;
        FontFile font = GD.Load<FontFile>("res://Assets/Fonts/Font2.ttf");

        var panel = new PanelContainer
        {
            Name = "DevToolsPanel",
            Position = new Vector2(10.0f, 8.0f),
            Size = new Vector2(424.0f, 74.0f)
        };

        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.11f, 0.10f, 0.09f, 0.90f),
            BorderColor = new Color(0.62f, 0.49f, 0.28f, 0.95f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 5,
            ContentMarginBottom = 5
        };
        panel.AddThemeStyleboxOverride("panel", panelStyle);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 4);
        panel.AddChild(vbox);

        // Hàng 1: Chọn nhanh Day 1..5 (hoặc phím F1..F5)
        var dayRow = new HBoxContainer();
        dayRow.AddThemeConstantOverride("separation", 4);
        vbox.AddChild(dayRow);

        var tag = new Label
        {
            Text = "DEV DAY:",
            VerticalAlignment = VerticalAlignment.Center
        };
        if (font != null) tag.AddThemeFontOverride("font", font);
        tag.AddThemeFontSizeOverride("font_size", 11);
        tag.AddThemeColorOverride("font_color", new Color(0.92f, 0.82f, 0.56f, 1.0f));
        dayRow.AddChild(tag);

        int[] availableDays = LevelRegistry.GetAvailableDays();
        foreach (int day in availableDays)
        {
            int capturedDay = day;
            bool isCurrent = (day == DayManager.CurrentDay);
            var btn = new Button
            {
                Text = isCurrent ? $"[D{day}]" : $"D{day}",
                CustomMinimumSize = new Vector2(40.0f, 26.0f),
                FocusMode = Control.FocusModeEnum.None
            };
            if (font != null) btn.AddThemeFontOverride("font", font);
            btn.AddThemeFontSizeOverride("font_size", 11);
            if (isCurrent)
            {
                btn.AddThemeColorOverride("font_color", new Color(0.98f, 0.84f, 0.40f, 1.0f));
            }
            btn.Pressed += () => DevJumpToDay(capturedDay);
            dayRow.AddChild(btn);
        }

        // Hàng 2: Bỏ qua NPC (F7), Bỏ qua Ngày (F6), Ẩn thanh Dev (F9)
        var actionRow = new HBoxContainer();
        actionRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(actionRow);

        var skipNpcBtn = new Button
        {
            Text = "SKIP NPC (F7)",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0.0f, 26.0f),
            FocusMode = Control.FocusModeEnum.None
        };
        if (font != null) skipNpcBtn.AddThemeFontOverride("font", font);
        skipNpcBtn.AddThemeFontSizeOverride("font_size", 11);
        skipNpcBtn.Pressed += DevSkipCurrentNpc;
        actionRow.AddChild(skipNpcBtn);

        var skipDayBtn = new Button
        {
            Text = "SKIP DAY (F6)",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0.0f, 26.0f),
            FocusMode = Control.FocusModeEnum.None
        };
        if (font != null) skipDayBtn.AddThemeFontOverride("font", font);
        skipDayBtn.AddThemeFontSizeOverride("font_size", 11);
        skipDayBtn.Pressed += DevSkipCurrentDay;
        actionRow.AddChild(skipDayBtn);

        var hideBtn = new Button
        {
            Text = "HIDE (F9)",
            CustomMinimumSize = new Vector2(78.0f, 26.0f),
            FocusMode = Control.FocusModeEnum.None
        };
        if (font != null) hideBtn.AddThemeFontOverride("font", font);
        hideBtn.AddThemeFontSizeOverride("font_size", 11);
        hideBtn.Pressed += () => { panel.Visible = false; };
        actionRow.AddChild(hideBtn);

        uiHost.AddChild(panel);
        _devToolsPanel = panel;
    }

    public void DevJumpToDay(int targetDay)
    {
        if (_isDayEnding)
            return;
        _isDayEnding = true;

        Document2D.CurrentDraggedDocument = null;
        _nextNpcTimer?.Stop();
        if (_shiftClock != null && GodotObject.IsInstanceValid(_shiftClock))
        {
            _shiftClock.PauseClock();
            _shiftClock.RotationCompleted -= OnShiftTimeExpired;
        }

        DayManager.JumpToDay(targetDay);
        GD.Print($"[GameManager]: [DEV] Chuyển nhanh sang Day {targetDay}...");

        Error error = GetTree().ChangeSceneToFile(_dayTransitionScenePath);
        if (error != Error.Ok)
        {
            GD.PrintErr($"[GameManager]: [DEV] Không thể nhảy sang Day {targetDay} ('{_dayTransitionScenePath}')! Mã lỗi: {error}");
        }
    }

    public void DevSkipCurrentDay()
    {
        if (_isDayEnding)
            return;

        Document2D.CurrentDraggedDocument = null;
        GD.Print($"[GameManager]: [DEV] Bỏ qua phần còn lại của Day {DayManager.CurrentDay} -> DayResult.");
        FinishDayAndShowResult();
    }

    public void DevSkipCurrentNpc()
    {
        if (_isDayEnding)
            return;

        Document2D.CurrentDraggedDocument = null;
        _nextNpcTimer?.Stop();

        if (_passportDocument != null)
        {
            _passportDocument.Visible = false;
            _passportDocument.ClearInkMarks();
        }
        if (_trainTicketDocument != null) _trainTicketDocument.Visible = false;
        if (_asylumPaperDocument != null) _asylumPaperDocument.Visible = false;
        if (_diplomaticAuthDocument != null) _diplomaticAuthDocument.Visible = false;

        GD.Print($"[GameManager]: [DEV] Bỏ qua NPC hiện tại ({CurrentPassport?.Name ?? "None"}) -> gọi người tiếp theo.");
        AdvanceToNextNPC();
    }
    
    /// <summary>
    /// Hàm nạp NPC tiếp theo từ hàng đợi
    /// </summary>
    private void AdvanceToNextNPC()
    {
        if (_characterFoldersQueue.Count > 0)
        {
            _currentNpcIndex++;
            string nextFolderPath = _characterFoldersQueue.Dequeue();
            ImportCharacterFolder(nextFolderPath);
            ActiveLevel?.OnBeforeNpcEnter(this, _currentNpcIndex, nextFolderPath);
            
            // Chạy thuật toán đối chiếu chéo thông tin giữa các giấy tờ
            RunCrossCheckValidation();

            // Gọi NPC bước vào quầy
            if (_npcBoothController != null)
            {
                _npcBoothController.StartWalkingWithBobbing();
            }
        }
        else
        {
            GD.Print("[GameManager]: Đã hết NPC trong danh sách (End of Day).");
            FinishDayAndShowResult();
        }
    }

    private void OnShiftTimeExpired()
    {
        if (_isDayEnding)
            return;

        GD.Print($"[GameManager]: Hết giờ ca trực Day {DayManager.CurrentDay}! Kết thúc ngày ngay lập tức.");
        DayManager.MarkTimeoutEnd();
        FinishDayAndShowResult();
    }

    /// <summary>
    /// Kích hoạt Game Over ngay lập tức (ví dụ: cho lọt đối tượng truy nã ở Day 5 Super Hard).
    /// </summary>
    public void TriggerImmediateGameOver(string title, string reason, string offenderName = "")
    {
        if (_isDayEnding)
            return;
        _isDayEnding = true;

        _nextNpcTimer?.Stop();
        if (_shiftClock != null && GodotObject.IsInstanceValid(_shiftClock))
        {
            _shiftClock.PauseClock();
            _shiftClock.RotationCompleted -= OnShiftTimeExpired;
        }

        DayManager.TriggerGameOver(title, reason, offenderName);

        // Chớp đỏ báo động an ninh + biểu ngữ cảnh báo trước khi chuyển sang màn hình GameOver
        var alarmLayer = new CanvasLayer { Layer = 110 };

        var flashRect = new ColorRect
        {
            Color = new Color(0.62f, 0.05f, 0.05f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        flashRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        alarmLayer.AddChild(flashRect);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        alarmLayer.AddChild(center);

        var alertBanner = new PanelContainer
        {
            Modulate = new Color(1, 1, 1, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var bannerStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.14f, 0.03f, 0.03f, 0.96f),
            BorderColor = new Color(0.86f, 0.18f, 0.16f, 1.0f),
            BorderWidthLeft = 4,
            BorderWidthTop = 4,
            BorderWidthRight = 4,
            BorderWidthBottom = 4,
            ContentMarginLeft = 36,
            ContentMarginRight = 36,
            ContentMarginTop = 20,
            ContentMarginBottom = 20
        };
        alertBanner.AddThemeStyleboxOverride("panel", bannerStyle);

        var bannerLabel = new Label
        {
            Text = string.IsNullOrWhiteSpace(offenderName)
                ? "SECURITY BREACH — GAME OVER!"
                : $"SECURITY BREACH!\nWANTED FUGITIVE '{offenderName.ToUpperInvariant()}' ADMITTED!",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        FontFile font = GD.Load<FontFile>("res://Assets/Fonts/fonts.ttf") ?? GD.Load<FontFile>("res://Assets/Fonts/Font2.ttf");
        if (font != null) bannerLabel.AddThemeFontOverride("font", font);
        bannerLabel.AddThemeFontSizeOverride("font_size", 28);
        bannerLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.88f, 0.82f, 1.0f));
        alertBanner.AddChild(bannerLabel);
        center.AddChild(alertBanner);

        var fadeRect = new ColorRect
        {
            Color = new Color(0.05f, 0.02f, 0.02f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        fadeRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        alarmLayer.AddChild(fadeRect);

        AddChild(alarmLayer);

        Tween tween = CreateTween();
        tween.SetParallel(false);
        tween.TweenProperty(flashRect, "color:a", 0.55f, 0.14f);
        tween.Parallel().TweenProperty(alertBanner, "modulate:a", 1.0f, 0.18f);
        tween.TweenProperty(flashRect, "color:a", 0.18f, 0.14f);
        tween.TweenProperty(flashRect, "color:a", 0.62f, 0.14f);
        tween.TweenInterval(0.65f);
        tween.TweenProperty(fadeRect, "color:a", 1.0f, 0.55f)
             .SetTrans(Tween.TransitionType.Cubic)
             .SetEase(Tween.EaseType.In);
        tween.Finished += () =>
        {
            Error error = GetTree().ChangeSceneToFile(_gameOverScenePath);
            if (error != Error.Ok)
            {
                GD.PrintErr($"[GameManager]: Không thể chuyển sang màn hình GameOver '{_gameOverScenePath}'! Mã lỗi: {error}");
            }
        };
    }

    private void FinishDayAndShowResult()
    {
        if (_isDayEnding)
            return;

        _nextNpcTimer?.Stop();
        if (_shiftClock != null && GodotObject.IsInstanceValid(_shiftClock))
        {
            _shiftClock.PauseClock();
            _shiftClock.RotationCompleted -= OnShiftTimeExpired;
        }

        DayManager.FinalizeDay();
        ActiveLevel?.OnDayEnd(this);

        // Nếu OnDayEnd của màn chơi đã kích hoạt Game Over (ví dụ không đạt KPI cuối ca Day 11) thì dừng lại
        if (_isDayEnding || DayManager.IsGameOver)
            return;

        _isDayEnding = true;

        // Tạo lớp phủ đen mờ dần trước khi chuyển sang màn hình tổng kết ngày
        var fadeLayer = new CanvasLayer { Layer = 100 };
        var fadeRect = new ColorRect
        {
            Color = new Color(0.05f, 0.04f, 0.04f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        fadeRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        fadeLayer.AddChild(fadeRect);
        AddChild(fadeLayer);

        Tween tween = CreateTween();
        tween.TweenProperty(fadeRect, "color:a", 1.0f, _endOfDayFadeDuration)
             .SetTrans(Tween.TransitionType.Cubic)
             .SetEase(Tween.EaseType.In);
        tween.Finished += () =>
        {
            Error error = GetTree().ChangeSceneToFile(_dayResultScenePath);
            if (error != Error.Ok)
            {
                GD.PrintErr($"[GameManager]: Không thể chuyển sang màn hình tổng kết ngày '{_dayResultScenePath}'! Mã lỗi: {error}");
            }
        };
    }

    /// <summary>
    /// Sự kiện khi Timer 3 giây kết thúc
    /// </summary>
    private void OnNextNpcTimerTimeout()
    {
        AdvanceToNextNPC();
    }
    
    /// <summary>
    /// Quét thư mục nhân vật, nạp tất cả file .json và hình ảnh liên quan
    /// </summary>
    public void ImportCharacterFolder(string folderPath)
    {
        LoadedDocuments.Clear();
        CurrentPassport = null;
        CurrentTicket = null;
        CurrentAsylumPaper = null;
        CurrentDiplomatAuth = null;
        PlayerStampDecision = null;
        _hasReturnedCurrentNpc = false;

        if (_passportDocument != null) _passportDocument.Visible = false;
        if (_trainTicketDocument != null) _trainTicketDocument.Visible = false;
        if (_asylumPaperDocument != null) _asylumPaperDocument.Visible = false;
        if (_diplomaticAuthDocument != null) _diplomaticAuthDocument.Visible = false;
        
        string globalPath = ProjectSettings.GlobalizePath(folderPath);
        if (!DirAccess.DirExistsAbsolute(folderPath) && !Directory.Exists(globalPath))
        {
            GD.PrintErr($"[GameManager]: Không tìm thấy thư mục nhân vật tại '{folderPath}'!");
            return;
        }
        
        GD.Print($"[GameManager]: Bắt đầu import hồ sơ từ '{folderPath}'...");
        
        using var dir = DirAccess.Open(folderPath);
        if (dir == null) return;
        
        dir.ListDirBegin();
        string fileName = dir.GetNext();
        while (!string.IsNullOrEmpty(fileName))
        {
            if (!dir.CurrentIsDir() && fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                string fullPath = folderPath.PathJoin(fileName);
                LoadJsonDocument(fileName.ToLower(), fullPath);
            }
            fileName = dir.GetNext();
        }
        dir.ListDirEnd();
    }
    
    private void LoadJsonDocument(string fileName, string fullPath)
    {
        try
        {
            using var file = Godot.FileAccess.Open(fullPath, Godot.FileAccess.ModeFlags.Read);
            string jsonText = file.GetAsText();
            using JsonDocument doc = JsonDocument.Parse(jsonText);
            LoadedDocuments[fileName] = doc.RootElement.Clone();
            
            if (fileName == "passport.json")
            {
                CurrentPassport = JsonSerializer.Deserialize<PassportJsonData>(jsonText);
                if (_passportDocument != null)
                {
                    _passportDocument.LoadPassportFromJson(fullPath);
                }
                
                // Đồng bộ ảnh NPC đứng quầy dựa trên Avatar của Passport (tự động fallback đồng bộ nếu chưa có sprite riêng)
                string npcImagePath = !string.IsNullOrEmpty(CurrentPassport.AvatarFile)
                    ? CurrentPassport.AvatarFile.Replace("_avatar.png", ".png")
                    : null;

                if (string.IsNullOrEmpty(npcImagePath) || !ResourceLoader.Exists(npcImagePath))
                {
                    string fallbackAvatar = Document2D.ResolveFallbackCharacterAvatar(
                        CurrentPassport.Name,
                        CurrentPassport.Gender,
                        CurrentPassport.Species
                    );
                    npcImagePath = fallbackAvatar?.Replace("_avatar.png", ".png");
                    GD.Print($"[GameManager]: Chưa có sprite riêng cho '{CurrentPassport.Name}', dùng sprite tạm đồng bộ '{npcImagePath}'.");
                }

                if (!string.IsNullOrEmpty(npcImagePath) && ResourceLoader.Exists(npcImagePath))
                {
                    Texture2D npcTexture = GD.Load<Texture2D>(npcImagePath);
                    if (_npcBoothController != null)
                    {
                        _npcBoothController.SetCharacterTexture(npcTexture);
                    }
                    else if (_npcVisual != null)
                    {
                        _npcVisual.Texture = npcTexture;
                    }
                }
                else
                {
                    GD.PrintErr($"[GameManager]: Không tìm thấy ảnh NPC đứng quầy tại '{npcImagePath}'!");
                }
            }
            else if (fileName == "train_ticket.json")
            {
                CurrentTicket = JsonSerializer.Deserialize<TrainTicketJsonData>(jsonText);
                if (_trainTicketDocument != null)
                {
                    _trainTicketDocument.LoadTicketFromJson(fullPath);
                }
            }
            else if (fileName == "asylum_paper.json")
            {
                CurrentAsylumPaper = JsonSerializer.Deserialize<AsylumPaperJsonData>(jsonText);
                if (_asylumPaperDocument != null)
                {
                    _asylumPaperDocument.LoadAsylumFromJson(fullPath);
                }
            }
            else if (fileName == "diplomat_auth.json")
            {
                CurrentDiplomatAuth = JsonSerializer.Deserialize<DiplomatAuthJsonData>(jsonText);
                if (_diplomaticAuthDocument != null)
                {
                    _diplomaticAuthDocument.LoadDiplomatAuthFromJson(fullPath);
                }
            }
            
            GD.Print($"[GameManager]: Đã nạp thành công file '{fileName}'");
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[GameManager]: Lỗi khi đọc file '{fullPath}': {ex.Message}");
        }
    }
    
    /// <summary>
    /// Logic đối chiếu chéo (Cross-Check) toàn bộ giấy tờ của NPC
    /// </summary>
    public void RunCrossCheckValidation()
    {
        DiscrepancyErrors.Clear();
        IsCurrentNPCValid = true;
        
        if (CurrentPassport == null)
        {
            AddDiscrepancy("Thiếu Hộ chiếu (Passport) bắt buộc.");
            PrintValidationSummary();
            return;
        }
        
        if (DateTime.TryParse(CurrentPassport.ExpiryDate, out DateTime expDate) &&
            DateTime.TryParse(_currentGameDate, out DateTime gameDate))
        {
            if (expDate < gameDate)
            {
                AddDiscrepancy($"Hộ chiếu đã hết hạn ({CurrentPassport.ExpiryDate} < {_currentGameDate}).");
            }
        }
        
        if (LoadedDocuments.TryGetValue("train_ticket.json", out JsonElement ticketRoot))
        {
            if (ticketRoot.TryGetProperty("passenger_name", out JsonElement ticketNameProp))
            {
                string ticketName = ticketNameProp.GetString();
                if (!string.Equals(CurrentPassport.Name, ticketName, StringComparison.OrdinalIgnoreCase))
                {
                    AddDiscrepancy($"Lệch tên trên Vé tàu: '{ticketName}' khác với Hộ chiếu '{CurrentPassport.Name}'.");
                }
            }
        }
        
        if (LoadedDocuments.TryGetValue("asylum_paper.json", out JsonElement asylumRoot))
        {
            if (asylumRoot.TryGetProperty("applicant_name", out JsonElement asylumNameProp))
            {
                string asylumName = asylumNameProp.GetString();
                if (!string.Equals(CurrentPassport.Name, asylumName, StringComparison.OrdinalIgnoreCase))
                {
                    AddDiscrepancy($"Lệch tên trên Đơn tị nạn: '{asylumName}' khác với Hộ chiếu '{CurrentPassport.Name}'.");
                }
            }
            if (asylumRoot.TryGetProperty("approval_code", out JsonElement codeProp))
            {
                string code = codeProp.GetString();
                string[] validCodes = { "ALPHA-992-SEC", "SACRED-771-VEX", "REBEL-041-BOOT", "BIO-442-QUAR", "CYBER-009-RAW", "SHIELD-553-SAFE" };
                if (Array.IndexOf(validCodes, code) == -1)
                {
                    AddDiscrepancy($"Mã phê duyệt tị nạn '{code}' không có trong danh mục hợp pháp.");
                }
            }
        }
        
        if (LoadedDocuments.TryGetValue("diplomat_auth.json", out JsonElement dipRoot))
        {
            if (dipRoot.TryGetProperty("diplomat_name", out JsonElement dipNameProp))
            {
                string dipName = dipNameProp.GetString();
                if (!string.Equals(CurrentPassport.Name, dipName, StringComparison.OrdinalIgnoreCase))
                {
                    AddDiscrepancy($"Lệch tên Ngoại giao: '{dipName}' khác với Hộ chiếu '{CurrentPassport.Name}'.");
                }
            }
            if (dipRoot.TryGetProperty("issuing_authority", out JsonElement authProp))
            {
                string authority = authProp.GetString() ?? "";
                if (!authority.Contains(CurrentPassport.IssuingCountry, StringComparison.OrdinalIgnoreCase))
                {
                    AddDiscrepancy($"Cơ quan cấp ngoại giao '{authority}' không khớp với quốc gia '{CurrentPassport.IssuingCountry}'.");
                }
            }
        }

        // Kiểm tra cờ is_valid / error_note khai báo trong hồ sơ JSON (ví dụ: thiếu giấy tờ bắt buộc)
        foreach (var kvp in LoadedDocuments)
        {
            JsonElement docRoot = kvp.Value;
            if (docRoot.TryGetProperty("is_valid", out JsonElement validProp) && IsMarkedInvalid(validProp))
            {
                string note = null;
                if (docRoot.TryGetProperty("error_note", out JsonElement noteProp) && noteProp.ValueKind == JsonValueKind.String)
                {
                    note = noteProp.GetString();
                }

                string errorMsg = !string.IsNullOrWhiteSpace(note)
                    ? note
                    : $"Giấy tờ '{kvp.Key}' không hợp lệ theo quy định biên giới.";

                if (!DiscrepancyErrors.Contains(errorMsg))
                {
                    AddDiscrepancy(errorMsg);
                }
            }
        }

        // Cho phép từng ngày bổ sung luật kiểm tra riêng qua DayXLevel.OnValidateNpc(...)
        int countBeforeLevelRules = DiscrepancyErrors.Count;
        ActiveLevel?.OnValidateNpc(this, DiscrepancyErrors);
        if (DiscrepancyErrors.Count > countBeforeLevelRules)
        {
            IsCurrentNPCValid = false;
        }

        PrintValidationSummary();
    }

    private static bool IsMarkedInvalid(JsonElement validProp)
    {
        if (validProp.ValueKind == JsonValueKind.False)
            return true;

        if (validProp.ValueKind == JsonValueKind.String)
            return string.Equals(validProp.GetString()?.Trim(), "false", StringComparison.OrdinalIgnoreCase);

        return false;
    }
    
    private void AddDiscrepancy(string errorMsg)
    {
        IsCurrentNPCValid = false;
        DiscrepancyErrors.Add(errorMsg);
    }
    
    private void PrintValidationSummary()
    {
        GD.Print("==================================================");
        GD.Print($"[KẾT QUẢ ĐỐI CHIẾU CHÉO - NPC: {CurrentPassport?.Name ?? "Unknown"}]");
        if (IsCurrentNPCValid)
        {
            GD.Print("=> TRẠNG THÁI: HỢP LỆ 100% (Quyết định đúng: APPROVE)");
        }
        else
        {
            GD.Print($"=> TRẠNG THÁI: KHÔNG HỢP LỆ - Phát hiện {DiscrepancyErrors.Count} lỗi (Quyết định đúng: DENIED):");
            foreach (var err in DiscrepancyErrors)
            {
                GD.Print($"   - [LỖI]: {err}");
            }
        }
        GD.Print("==================================================");
    }
    
    /// <summary>
    /// Bước 1: Ghi nhận con dấu khi dập lên Hộ chiếu (Approve = true, Denied = false).
    /// </summary>
    public void OnPassportStamped(bool isApprovedStamp)
    {
        PlayerStampDecision = isApprovedStamp;
        GD.Print($"[GameManager]: Đã đóng dấu {(isApprovedStamp ? "APPROVE" : "DENIED")} lên Hộ chiếu.");
        GD.Print("[GameManager]: Giấy tờ vẫn còn trên bàn. Hãy trả lại giấy tờ cho NPC để kết thúc lượt kiểm tra!");
    }
    
    /// <summary>
    /// Bước 2: Kích hoạt khi trả giấy tờ cho NPC (kéo thả hoặc nhấn nút trả).
    /// </summary>
    public void ReturnDocumentsToNPC()
    {
        if (_hasReturnedCurrentNpc || _isDayEnding)
            return;
        _hasReturnedCurrentNpc = true;

        // Dự phòng: Nếu chưa ghi nhận PlayerStampDecision, kiểm tra xem Hộ chiếu đã có dấu hay chưa
        bool isApproved = PlayerStampDecision ?? false;
        GD.Print($"[GameManager]: Thực hiện ReturnDocumentsToNPC với PlayerStampDecision = {PlayerStampDecision}");
        
        bool wasCorrect = isApproved == IsCurrentNPCValid;
        DayManager.RecordNpcProcessed(wasCorrect);
        ActiveLevel?.OnNpcProcessed(this, _currentNpcIndex, isApproved, wasCorrect);

        // Nếu hook của màn chơi đã kích hoạt Game Over ngay lập tức (ví dụ cho lọt tội phạm truy nã) thì dừng xử lý tiếp
        if (_isDayEnding)
            return;

        if (wasCorrect)
        {
            GD.Print("🎉 [PHÁN QUYẾT CHÍNH XÁC]: Bạn đã xử lý đúng quy định biên giới!");
        }
        else
        {
            string reason = DiscrepancyErrors.Count > 0 ? string.Join(" | ", DiscrepancyErrors) : "Hồ sơ hợp lệ nhưng bị từ chối.";
            GD.PrintErr($"🚨 [VI PHẠM QUY ĐỊNH - CITATION]: Xử lý sai! Lý do: {reason}");
            _citationPrinter?.PrintCitation(reason);
        }
        
        if (_npcBoothController != null)
        {
            _npcBoothController.TakeDocumentsAndExit(isApproved);
        }
        else
        {
            GD.PrintErr("[GameManager]: Không tìm thấy tham chiếu _npcBoothController!");
        }
    }

    /// <summary>
    /// Hàm này được gọi bởi NPCBooth khi NPC hiện tại đã rời khỏi màn hình hoàn toàn
    /// </summary>
    public void OnNPCFinishedExit()
    {
        if (_isDayEnding)
            return;

        float delay = ActiveLevel?.NextNpcDelaySeconds ?? 3.0f;
        GD.Print($"[GameManager]: Bắt đầu chờ {delay:0.#} giây trước khi gọi NPC tiếp theo...");
        _nextNpcTimer.Start();
    }
}