namespace Game.Levels.Day6To8;

using Godot;

/// <summary>
/// Cultural Shibboleth / Spy Quiz tab with compact 6-Nation Gazetteer reference.
/// Placeholder UI: add voice bleeps / nation emblems later.
/// </summary>
public partial class SpyQuizPanel : VBoxContainer
{
    private const string GazetteerText =
        "NATIONS GAZETTEER (OFFICIAL REFERENCE):\n" +
        "- Kuseropia: Capital = Ironspire | Currency = Krons\n" +
        "- Kusestan:  Capital = Ashport   | Currency = Dinars\n" +
        "- Sylvaria:  Capital = Leafhold  | Currency = Shards\n" +
        "- Khanate:   Capital = Redsteppe | Currency = Tusks\n" +
        "- Eldoria:   Capital = Suncrest  | Currency = Crowns\n" +
        "- Othrys:    Capital = Deepcrag  | Currency = Marks";

    private Button _askButton;
    private Label _questionLabel;
    private Label _answerLabel;

    private QuizData _data;
    private bool _enabled = false;
    private bool _isTyping = false;
    private int _npcToken = 0;
    private Tween _tween;

    public SpyQuizPanel()
    {
        AddThemeConstantOverride("separation", 6);
        BuildUi();
    }

    private void BuildUi()
    {
        var title = new Label { Text = "CULTURAL SHIBBOLETH (SPY CHECK)" };
        title.AddThemeColorOverride("font_color", new Color(0.75f, 0.9f, 1.0f));
        AddChild(title);

        _askButton = new Button
        {
            Text = "ASK HOMELAND VERIFICATION QUESTION",
            CustomMinimumSize = new Vector2(408.0f, 34.0f),
            Disabled = true
        };
        _askButton.Pressed += OnAskPressed;
        AddChild(_askButton);

        _questionLabel = new Label
        {
            Text = "Question: ---",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(408.0f, 0.0f)
        };
        _questionLabel.AddThemeColorOverride("font_color", new Color(0.8f, 0.85f, 0.95f));
        AddChild(_questionLabel);

        _answerLabel = new Label
        {
            Text = "Waiting for entrant...",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(408.0f, 54.0f)
        };
        _answerLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.94f, 0.78f));
        AddChild(_answerLabel);

        var sep = new HSeparator();
        AddChild(sep);

        var gazetteer = new Label
        {
            Text = GazetteerText,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(408.0f, 0.0f)
        };
        gazetteer.AddThemeColorOverride("font_color", new Color(0.72f, 0.88f, 0.75f));
        AddChild(gazetteer);
    }

    public void Setup(QuizData data)
    {
        _npcToken++;
        KillTween();
        _data = data;
        _isTyping = false;
        _questionLabel.Text = "Question: ---";
        _answerLabel.VisibleRatio = 1.0f;
        _answerLabel.Text = _enabled ? "Press button to test entrant's homeland knowledge." : "Waiting for entrant...";
    }

    public void SetToolEnabled(bool enabled)
    {
        _enabled = enabled;
        if (!enabled)
        {
            KillTween();
            _isTyping = false;
            _answerLabel.VisibleRatio = 1.0f;
            _answerLabel.Text = "Waiting for entrant...";
        }
        else if (!_isTyping)
        {
            _answerLabel.Text = "Press button to test entrant's homeland knowledge.";
        }
        _askButton.Disabled = !_enabled || _isTyping;
    }

    public void ResetState()
    {
        _npcToken++;
        KillTween();
        _data = null;
        _isTyping = false;
        _questionLabel.Text = "Question: ---";
        SetToolEnabled(false);
    }

    private void OnAskPressed()
    {
        if (!_enabled || _isTyping)
            return;

        string q = _data?.Question ?? "Name your homeland's capital.";
        string a = _data?.Answer ?? "I... prefer not to answer.";

        _questionLabel.Text = "Q: " + q;
        _answerLabel.Text = $"\"{a}\"";
        _answerLabel.VisibleRatio = 0.0f;

        KillTween();
        _isTyping = true;
        _askButton.Disabled = true;

        int token = _npcToken;
        _tween = CreateTween();
        _tween.TweenProperty(_answerLabel, "visible_ratio", 1.0f, 1.0f);
        _tween.Finished += () =>
        {
            if (token != _npcToken)
                return;
            _isTyping = false;
            _askButton.Disabled = !_enabled;
        };
    }

    private void KillTween()
    {
        if (_tween != null && _tween.IsValid())
            _tween.Kill();
        _tween = null;
    }
}
