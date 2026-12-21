namespace Game.Levels.Day6To8;

using Godot;
using System;
using System.Collections.Generic;

/// <summary>One mid-shift radio broadcast that activates a new rule dynamically.</summary>
public class RadioBroadcast
{
    public int TriggerNpcIndex { get; set; } = 0;
    public string Headline { get; set; } = "";
    public string Detail { get; set; } = "";
    public string BanTrainId { get; set; } = "";
    public string BanCountry { get; set; } = "";
    public bool TriggerPowerFlicker { get; set; } = false;
}

/// <summary>
/// Live Shortwave Radio tab for mid-shift rule changes.
/// Placeholder UI: add static crackle / siren SFX later.
/// </summary>
public partial class RadioPanel : VBoxContainer
{
    public event Action Acknowledged;

    private Label _statusLabel;
    private Button _ackButton;
    private VBoxContainer _logBox;

    public RadioPanel()
    {
        AddThemeConstantOverride("separation", 8);
        BuildUi();
    }

    private void BuildUi()
    {
        var title = new Label { Text = "SHORTWAVE BORDER RADIO" };
        title.AddThemeColorOverride("font_color", new Color(0.75f, 0.9f, 1.0f));
        AddChild(title);

        _statusLabel = new Label
        {
            Text = "STATIC... No active emergency broadcasts.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(408.0f, 0.0f)
        };
        AddChild(_statusLabel);

        _ackButton = new Button
        {
            Text = "ACKNOWLEDGE BROADCAST",
            CustomMinimumSize = new Vector2(240.0f, 32.0f),
            Visible = false
        };
        _ackButton.Pressed += () =>
        {
            _ackButton.Visible = false;
            Acknowledged?.Invoke();
        };
        AddChild(_ackButton);

        var sep = new HSeparator();
        AddChild(sep);

        _logBox = new VBoxContainer();
        _logBox.AddThemeConstantOverride("separation", 6);
        AddChild(_logBox);
    }

    public void AddBroadcast(RadioBroadcast broadcast)
    {
        _statusLabel.Text = "INCOMING URGENT DIRECTIVE!";
        _statusLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.35f, 0.35f));
        _ackButton.Visible = true;

        var entry = new Label
        {
            Text = $"[ALERT] {broadcast.Headline}\n{broadcast.Detail}",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(408.0f, 0.0f)
        };
        entry.AddThemeColorOverride("font_color", new Color(1.0f, 0.80f, 0.32f));
        _logBox.AddChild(entry);
    }
}
