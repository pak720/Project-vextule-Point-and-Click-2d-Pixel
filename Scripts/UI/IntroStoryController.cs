namespace Game.UI;

using Godot;
using System;

public partial class IntroStoryController : Control
{
    [Export] private RichTextLabel _dialogLabel;
    [Export] private Label _continueHint;
    [Export] private TextureRect _backgroundRect;

    // Danh sách 4 ảnh nền bối cảnh được gán trên Inspector (Đã tăng từ 3 lên 4)
    [Export] private Texture2D[] _backgroundTextures;

    // Đích đến sau khi kết thúc Intro: Màn hình chuyển tiếp Day 1
    [Export] private string _dayTransitionScenePath = "res://Scenes/UI/DayTransition.tscn";

    // Danh sách các câu dẫn dắt bối cảnh (Đã bổ sung thêm text cho ảnh 4)
    private readonly string[] _storyLines = new string[]
    {
        // [ẢNH 1 - Index 0] Bối cảnh thế giới (Câu 0, 1)
        "Năm 2130, Khu vực biên giới Kusestan quân sự hóa nghiêm ngặt.",
        "Trật tự cũ sụp đổ, các thành phố giờ đây ngập tràn trong khói đạn và những đống đổ nát lạnh lẽo.",
        
        // [ẢNH 2 - Index 1] Hoàn cảnh nhân vật chính (Câu 2, 3, 4, 5)
        "Bạn — một cựu binh may mắn sống sót, đang phải chật vật từng ngày nuôi sống gia đình trong một căn hầm tối tăm tại thủ đô.",
        "Giữa cái đói và sự kiểm soát gắt gao của chính quyền mới, cơ hội duy nhất đến từ 'Cuộc xổ số việc làm lao động quốc gia'.",
        "Tên của bạn được xướng lên. Bạn được bổ nhiệm làm Thanh tra kiểm soát nhập cảnh tại Trạm biên giới Kusestan.",
        "Một công việc có thể mang lại thức ăn, sưởi ấm cho gia đình, nhưng cái giá phải trả là sự phục tùng tuyệt đối.",

        // [ẢNH 3 - Index 2] Nhiệm vụ bắt đầu (Câu 6, 7)
        "Đứng trước ranh giới của sự chia cắt, thế giới đang chờ đợi một quyết định có thể thay đổi toàn bộ lịch sử.",
        "Nhiệm vụ của bạn bắt đầu ngay hôm nay. Hãy cẩn thận với từng quyết định.",

        // [ẢNH 4 - Index 3] CẢNH MỚI THÊM VÀO (Câu 8, 9) - Bạn hãy sửa lại text ở đây nhé!
        "Biên giới không chỉ chia cắt những vùng đất, mà nó chia cắt cả hy vọng và mạng sống của những người qua đây.",
        "Cánh cổng sắt đã mở. Những người đầu tiên đang tiến đến quầy của bạn..."
    };

    private readonly string[] _storyLinesEn = new string[]
    {
        "Year 2130. The Kusestan border zone is under strict military lockdown.",
        "The old order has collapsed; cities now lie buried in smoke and cold rubble.",
        "You — a surviving veteran — struggle each day to feed your family in a dark basement in the capital.",
        "Amid hunger and tight state surveillance, your only chance arrives through the 'National Labor Lottery'.",
        "Your name is called. You are appointed Border Control Inspector at the Kusestan Checkpoint.",
        "A job that can bring food and warmth to your family — at the price of absolute obedience.",
        "Standing on the dividing line, the world awaits decisions that could reshape history.",
        "Your shift begins today. Be careful with every stamp you make.",
        "The border divides not only nations, but the hopes and lives of everyone who crosses it.",
        "The iron gate opens. The first entrants are approaching your booth..."
    };

    private string[] ActiveStoryLines => Game.Core.SettingsManager.IsVietnamese ? _storyLines : _storyLinesEn;

    private int _currentLineIndex = 0;
    private bool _isTransitioning = false;

    public override void _Ready()
    {
        if (_dialogLabel == null)
            _dialogLabel = GetNodeOrNull<RichTextLabel>("DialogContainer/DialogLabel");

        if (_continueHint == null)
            _continueHint = GetNodeOrNull<Label>("ContinueHint");

        if (_backgroundRect == null)
            _backgroundRect = GetNodeOrNull<TextureRect>("Background");

        ShowCurrentLine();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_isTransitioning) return;

        if (@event is InputEventMouseButton mouseBtn && mouseBtn.ButtonIndex == MouseButton.Left && mouseBtn.Pressed)
        {
            NextDialogue();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_isTransitioning) return;

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && 
            (keyEvent.Keycode == Key.Space || keyEvent.Keycode == Key.Enter))
        {
            NextDialogue();
        }
    }

    private void ShowCurrentLine()
    {
        if (_dialogLabel == null) return;

        if (_currentLineIndex < ActiveStoryLines.Length)
        {
            _dialogLabel.Text = ActiveStoryLines[_currentLineIndex];

            // LOGIC CHUYỂN ẢNH ĐÃ ĐƯỢC CẬP NHẬT CHO 4 ẢNH
            if (_backgroundRect != null && _backgroundTextures != null && _backgroundTextures.Length > 0)
            {
                int textureIndex = 0;

                if (_currentLineIndex >= 2 && _currentLineIndex <= 5)
                {
                    textureIndex = 1; // ẢNH 2
                }
                else if (_currentLineIndex >= 6 && _currentLineIndex <= 7)
                {
                    textureIndex = 2; // ẢNH 3
                }
                else if (_currentLineIndex >= 8)
                {
                    textureIndex = 3; // ẢNH 4 (Mới thêm)
                }

                textureIndex = Math.Min(textureIndex, _backgroundTextures.Length - 1);

                if (_backgroundTextures[textureIndex] != null)
                {
                    _backgroundRect.Texture = _backgroundTextures[textureIndex];
                }
            }

            _dialogLabel.Modulate = new Color(1, 1, 1, 0);
            Tween tween = CreateTween();
            tween.TweenProperty(_dialogLabel, "modulate:a", 1.0f, 0.35f);
        }
    }

    private void NextDialogue()
    {
        _currentLineIndex++;

        if (_currentLineIndex < ActiveStoryLines.Length)
        {
            ShowCurrentLine();
        }
        else
        {
            FinishIntroAndStartGame();
        }
    }

    private void FinishIntroAndStartGame()
    {
        _isTransitioning = true;

        Tween tween = CreateTween();
        tween.TweenProperty(this, "modulate:a", 0.0f, 0.5f);
        tween.Finished += () =>
        {
            Error error = GetTree().ChangeSceneToFile(_dayTransitionScenePath);
            if (error != Error.Ok)
            {
                GD.PrintErr($"[IntroStory]: Không thể nạp DayTransition! Mã lỗi: {error}");
            }
        };
    }
}