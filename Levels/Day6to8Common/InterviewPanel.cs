namespace Game.Levels.Day6To8;

using Godot;

/// <summary>
/// Entrant interview panel with 3 standard questions and typewriter answer playback.
/// </summary>
public partial class InterviewPanel : VBoxContainer
{
    private const float TypewriterDuration = 1.2f;

    private Button _purposeBtn;
    private Button _durationBtn;
    private Button _originBtn;
    private Label _answerLabel;

    private InterviewData _data;
    private bool _toolEnabled = false;
    private bool _isTyping = false;
    private int _npcToken = 0;
    private Tween _typeTween;

    public InterviewPanel()
    {
        AddThemeConstantOverride("separation", 8);
        BuildUi();
    }

    private void BuildUi()
    {
        var title = new Label { Text = "ENTRANT INTERVIEW" };
        title.AddThemeColorOverride("font_color", new Color(0.75f, 0.9f, 1.0f));
        AddChild(title);

        _purposeBtn = CreateQuestionButton("Purpose of your visit?", "purpose");
        _durationBtn = CreateQuestionButton("How long will you stay?", "duration");
        _originBtn = CreateQuestionButton("Where do you live?", "origin");

        _answerLabel = new Label
        {
            Text = "Waiting for entrant...",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(400.0f, 120.0f)
        };
        _answerLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.92f, 0.8f));
        AddChild(_answerLabel);
    }

    private Button CreateQuestionButton(string text, string answerKey)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(400.0f, 34.0f),
            Disabled = true
        };
        btn.Pressed += () => AskQuestion(answerKey);
        AddChild(btn);
        return btn;
    }

    public void Setup(InterviewData data)
    {
        _npcToken++;
        KillTween();
        _data = data;
        _isTyping = false;
        _answerLabel.VisibleRatio = 1.0f;
        _answerLabel.Text = _toolEnabled ? "Select a question to interrogate the entrant." : "Waiting for entrant...";
    }

    public void SetToolEnabled(bool enabled)
    {
        _toolEnabled = enabled;
        if (!enabled)
        {
            KillTween();
            _isTyping = false;
            _answerLabel.VisibleRatio = 1.0f;
            _answerLabel.Text = "Waiting for entrant...";
        }
        else if (!_isTyping)
        {
            _answerLabel.Text = "Select a question to interrogate the entrant.";
        }
        RefreshButtonStates();
    }

    public void ResetState()
    {
        _npcToken++;
        KillTween();
        _data = null;
        _isTyping = false;
        _answerLabel.VisibleRatio = 1.0f;
        SetToolEnabled(false);
    }

    private void AskQuestion(string key)
    {
        if (!_toolEnabled || _isTyping)
            return;

        string reply = "No comment.";
        if (_data != null && _data.Answers.TryGetValue(key, out string found) && !string.IsNullOrWhiteSpace(found))
        {
            reply = found;
        }

        KillTween();
        _isTyping = true;
        RefreshButtonStates();

        _answerLabel.Text = $"\"{reply}\"";
        _answerLabel.VisibleRatio = 0.0f;

        int token = _npcToken;
        _typeTween = CreateTween();
        _typeTween.TweenProperty(_answerLabel, "visible_ratio", 1.0f, TypewriterDuration);
        _typeTween.Finished += () =>
        {
            if (token != _npcToken)
                return;
            _isTyping = false;
            RefreshButtonStates();
        };
    }

    private void RefreshButtonStates()
    {
        bool allowClick = _toolEnabled && !_isTyping;
        _purposeBtn.Disabled = !allowClick;
        _durationBtn.Disabled = !allowClick;
        _originBtn.Disabled = !allowClick;
    }

    private void KillTween()
    {
        if (_typeTween != null && _typeTween.IsValid())
        {
            _typeTween.Kill();
        }
        _typeTween = null;
    }
}
