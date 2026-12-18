namespace Game.Levels.Day6To8;

using Godot;
using System;

/// <summary>
/// Moral Dilemma & Bribe encounter panel for scripted Day 8 narrative choices.
/// Tracks Moral Points, Bribe Credits, and Moral Shield activations.
/// Placeholder UI: add envelope sprite & coin/whisper SFX later.
/// </summary>
public partial class DilemmaPanel : VBoxContainer
{
    public event Action<DilemmaData, bool> ChoiceResolved;

    public int BribesTaken { get; private set; } = 0;
    public int BribeCredits { get; private set; } = 0;
    public int MercyChoices { get; private set; } = 0;
    public int MoralPoints { get; private set; } = 0;
    public int ShieldsUsed { get; private set; } = 0;

    private Label _promptLabel;
    private HBoxContainer _buttonRow;
    private Button _acceptBtn;
    private Button _refuseBtn;
    private Label _replyLabel;
    private Label _effectLabel;
    private Label _summaryLabel;

    private DilemmaData _current;
    private bool _resolved = false;

    public DilemmaPanel()
    {
        AddThemeConstantOverride("separation", 6);
        BuildUi();
    }

    private void BuildUi()
    {
        var title = new Label { Text = "BOOTH ENCOUNTER / MORAL CHOICE" };
        title.AddThemeColorOverride("font_color", new Color(1.0f, 0.78f, 0.35f));
        AddChild(title);

        _promptLabel = new Label
        {
            Text = "No active booth incident.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(408.0f, 64.0f)
        };
        AddChild(_promptLabel);

        _buttonRow = new HBoxContainer { Visible = false };
        _buttonRow.AddThemeConstantOverride("separation", 10);
        AddChild(_buttonRow);

        _acceptBtn = new Button { Text = "ACCEPT", CustomMinimumSize = new Vector2(190.0f, 36.0f) };
        _acceptBtn.Pressed += () => Resolve(accepted: true);
        _buttonRow.AddChild(_acceptBtn);

        _refuseBtn = new Button { Text = "REFUSE", CustomMinimumSize = new Vector2(190.0f, 36.0f) };
        _refuseBtn.Pressed += () => Resolve(accepted: false);
        _buttonRow.AddChild(_refuseBtn);

        _replyLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(408.0f, 44.0f)
        };
        _replyLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.90f, 0.75f));
        AddChild(_replyLabel);

        _effectLabel = new Label
        {
            Text = "Tip: High Moral (>= 2) grants a Moral Shield (waives a -5 CR fine) & +10 CR shift bonus.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(408.0f, 34.0f)
        };
        _effectLabel.AddThemeColorOverride("font_color", new Color(0.65f, 0.90f, 0.75f));
        AddChild(_effectLabel);

        var sep = new HSeparator();
        AddChild(sep);

        _summaryLabel = new Label();
        _summaryLabel.AddThemeColorOverride("font_color", new Color(0.78f, 0.84f, 0.92f));
        AddChild(_summaryLabel);
        RefreshSummary();
    }

    public void Setup(DilemmaData data)
    {
        _current = data;
        _resolved = false;
        _replyLabel.Text = "";

        if (data == null || string.IsNullOrWhiteSpace(data.Prompt))
        {
            _promptLabel.Text = "No active booth incident.";
            _buttonRow.Visible = false;
            return;
        }

        _promptLabel.Text = data.Prompt;
        bool isBribe = string.Equals(data.Type, "bribe", StringComparison.OrdinalIgnoreCase);
        _acceptBtn.Text = isBribe ? $"TAKE BRIBE (+{data.BribeAmount} CR, PASS)" : "SHOW MERCY (+2 MORAL, PASS)";
        _refuseBtn.Text = isBribe ? "REFUSE (+1 MORAL)" : "FOLLOW PROTOCOL";
        _buttonRow.Visible = true;
    }

    public void ResetCurrent()
    {
        _current = null;
        _resolved = false;
        _promptLabel.Text = "No active booth incident.";
        _replyLabel.Text = "";
        _buttonRow.Visible = false;
    }

    public bool TryConsumeMoralShield()
    {
        if (MoralPoints < 2)
            return false;

        MoralPoints -= 1;
        ShieldsUsed++;
        _effectLabel.Text = "[MORAL SHIELD] Good reputation waived your -5 CR fine! (-1 Moral)";
        _effectLabel.AddThemeColorOverride("font_color", new Color(0.45f, 0.95f, 0.65f));
        RefreshSummary();
        return true;
    }

    public string GetMoralRank()
    {
        if (MoralPoints >= 2) return "HONORABLE GUARDIAN (+10 CR Bonus)";
        if (MoralPoints < 0) return "CORRUPT INSPECTOR";
        return "STRICT BUREAUCRAT";
    }

    private void Resolve(bool accepted)
    {
        if (_current == null || _resolved)
            return;

        _resolved = true;
        _buttonRow.Visible = false;

        bool isBribe = string.Equals(_current.Type, "bribe", StringComparison.OrdinalIgnoreCase);
        if (accepted)
        {
            if (isBribe)
            {
                BribesTaken++;
                BribeCredits += _current.BribeAmount;
                MoralPoints -= 2;
                _effectLabel.Text = $"EFFECT: +{_current.BribeAmount} CR received, -2 Moral. Stamp APPROVE to let them pass cleanly.";
                _effectLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.72f, 0.30f));
            }
            else
            {
                MercyChoices++;
                MoralPoints += 2;
                _effectLabel.Text = "EFFECT: +2 Moral (Moral Shield active!). Stamp APPROVE to let them pass cleanly.";
                _effectLabel.AddThemeColorOverride("font_color", new Color(0.45f, 0.95f, 0.65f));
            }
            _replyLabel.Text = $"\"{_current.AcceptReply}\"";
        }
        else
        {
            if (isBribe)
            {
                MoralPoints += 1;
                _effectLabel.Text = "EFFECT: Bribe refused (+1 Moral). Stamp DENIED per protocol.";
                _effectLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.90f, 1.0f));
            }
            else
            {
                _effectLabel.Text = "EFFECT: Protocol upheld. Stamp DENIED per border rules.";
                _effectLabel.AddThemeColorOverride("font_color", new Color(0.85f, 0.85f, 0.88f));
            }
            _replyLabel.Text = $"\"{_current.RefuseReply}\"";
        }

        RefreshSummary();
        ChoiceResolved?.Invoke(_current, accepted);
    }

    private void RefreshSummary()
    {
        string shieldTag = MoralPoints >= 2 ? "READY" : "OFF";
        _summaryLabel.Text = $"MORAL: {MoralPoints} (Shield: {shieldTag}) | BRIBE: +{BribeCredits} CR | RANK: {GetMoralRank()}";
    }
}
