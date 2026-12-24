namespace Game.UI;

using Godot;
using System;
using Game.Core;
using Game.Levels;

public partial class MainMenuController : Control
{
    private Button _playButton;
    private Button _settingButton;

    // Đường dẫn chuyển tiếp sang màn hình Intro Visual Novel sau khi bấm Play
    [Export] private string _introScenePath = "res://Scenes/UI/IntroStory.tscn";
    [Export] private string _dayTransitionScenePath = "res://Scenes/UI/DayTransition.tscn";

    [ExportGroup("Công cụ Test (Dev Skip Day)")]
    [Export] private bool _enableDevDaySkip = true;
    [Export] private int _devMaxDay = 15;

    public override void _Ready()
    {
        // 1. Kết nối các Node nút bấm từ cây phân cảnh của MainMenu.tscn
        _playButton = GetNode<Button>("VBoxContainer/PlayButton");
        _settingButton = GetNode<Button>("VBoxContainer/SettingButton");

        // 2. Đăng ký sự kiện lắng nghe click chuột
        _playButton.Pressed += OnPlayButtonPressed;
        _settingButton.Pressed += OnSettingButtonPressed;

        if (_enableDevDaySkip)
        {
            BuildDevDaySelectBar();
        }
        
        GD.Print("[Hệ thống UI]: Màn hình Main Menu đã khởi tạo thành công!");
    }

    public override void _Input(InputEvent @event)
    {
        if (!_enableDevDaySkip || @event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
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

    private void BuildDevDaySelectBar()
    {
        FontFile font = GD.Load<FontFile>("res://Assets/Fonts/Font2.ttf");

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
        var daySet = new System.Collections.Generic.HashSet<int>(availableDays);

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
        GD.Print($"[Hệ thống UI]: [DEV] Nhảy thẳng sang Day {targetDay}...");
        DayManager.ResetGame();
        DayManager.JumpToDay(targetDay);

        Error error = GetTree().ChangeSceneToFile(_dayTransitionScenePath);
        if (error != Error.Ok)
        {
            GD.PrintErr($"[Hệ thống UI]: Không thể nhảy sang Day {targetDay} ('{_dayTransitionScenePath}')! Mã lỗi: {error}");
        }
    }

    /// <summary>
    /// Xử lý sự kiện khi người chơi bấm nút PLAY: Chuyển sang màn Intro dẫn dắt cốt truyện
    /// </summary>
    private void OnPlayButtonPressed()
    {
        GD.Print("[Hệ thống UI]: Người chơi bấm PLAY -> Chuyển tiếp sang IntroStory...");
        DayManager.ResetGame();
        
        Error error = GetTree().ChangeSceneToFile(_introScenePath);
        
        if (error != Error.Ok)
        {
            GD.PrintErr($"[Hệ thống UI]: Không thể tải màn hình Intro! Mã lỗi: {error}");
        }
    }

    /// <summary>
    /// Xử lý sự kiện khi người chơi bấm nút SETTING
    /// </summary>
    private void OnSettingButtonPressed()
    {
        GD.Print("[Hệ thống UI]: Người chơi bấm SETTING -> (Đang chờ hoàn thiện Panel cài đặt)");
        // TODO: Mở Panel Popup cài đặt âm lượng / đồ họa tại đây
    }

    /// <summary>
    /// Hàm dọn dẹp bộ nhớ an toàn: Kiểm tra hợp lệ trước khi hủy đăng ký sự kiện
    /// </summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Chỉ gỡ liên kết nếu các Node Button chưa bị engine giải phóng trước đó
            if (GodotObject.IsInstanceValid(_playButton))
            {
                _playButton.Pressed -= OnPlayButtonPressed;
            }
            
            if (GodotObject.IsInstanceValid(_settingButton))
            {
                _settingButton.Pressed -= OnSettingButtonPressed;
            }
            
            GD.Print("[Hệ thống UI]: Đã giải phóng an toàn các liên kết sự kiện của Main Menu.");
        }
        
        base.Dispose(disposing);
    }
}
