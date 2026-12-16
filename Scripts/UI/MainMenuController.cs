namespace Game.UI;

using Godot;
using System;
using Game.Core;

public partial class MainMenuController : Control
{
    private Button _playButton;
    private Button _settingButton;

    // Đường dẫn chuyển tiếp sang màn hình Intro Visual Novel sau khi bấm Play
    [Export] private string _introScenePath = "res://Scenes/UI/IntroStory.tscn";
    [Export] private string _gameplayScenePath = "res://Scenes/Gameplay.tscn";

    public override void _Ready()
    {
        // 1. Kết nối các Node nút bấm từ cây phân cảnh của MainMenu.tscn
        _playButton = GetNode<Button>("VBoxContainer/PlayButton");
        _settingButton = GetNode<Button>("VBoxContainer/SettingButton");

        // 2. Đăng ký sự kiện lắng nghe click chuột
        _playButton.Pressed += OnPlayButtonPressed;
        _settingButton.Pressed += OnSettingButtonPressed;

        // 3. Thanh nút nhỏ góc dưới phải để test nhanh Day 12 / 13 / 14 trên nhánh Truong-dev
        BuildDevDayJumpBar();
        
        GD.Print("[Hệ thống UI]: Màn hình Main Menu đã khởi tạo thành công!");
    }

    private void BuildDevDayJumpBar()
    {
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 8);
        bar.SetAnchorsPreset(LayoutPreset.BottomRight);
        bar.OffsetLeft = -380;
        bar.OffsetRight = -20;
        bar.OffsetTop = -56;
        bar.OffsetBottom = -16;

        Font font = ResourceLoader.Exists("res://Assets/Fonts/fonts.ttf")
            ? GD.Load<Font>("res://Assets/Fonts/fonts.ttf")
            : ThemeDB.FallbackFont;

        foreach (int day in new[] { 12, 13, 14 })
        {
            int targetDay = day;
            var btn = new Button
            {
                Text = $"DAY {targetDay}",
                CustomMinimumSize = new Vector2(110, 36)
            };
            btn.AddThemeFontOverride("font", font);
            btn.AddThemeFontSizeOverride("font_size", 15);
            btn.AddThemeColorOverride("font_color", new Color(0.96f, 0.88f, 0.72f));
            btn.AddThemeStyleboxOverride("normal", new StyleBoxFlat
            {
                BgColor = new Color(0.24f, 0.14f, 0.12f, 0.92f),
                BorderColor = new Color(0.75f, 0.30f, 0.24f),
                BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2
            });
            btn.Pressed += () =>
            {
                DayManager.SetCurrentDay(targetDay);
                GetTree().ChangeSceneToFile(_gameplayScenePath);
            };
            bar.AddChild(btn);
        }

        AddChild(bar);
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
