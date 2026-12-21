namespace Game.Levels.Day6To8;

using Godot;
using System.Collections.Generic;

/// <summary>
/// Interactive Suitcase X-Ray panel combining banned contraband reference,
/// live draggable lens viewport, and inspection readout.
/// </summary>
public partial class XRayScannerPanel : VBoxContainer
{
    private Label _bannedLabel;
    private Label _statusLabel;
    private XRaySuitcaseView _suitcaseView;

    public XRayScannerPanel()
    {
        AddThemeConstantOverride("separation", 6);
        BuildUi();
    }

    private void BuildUi()
    {
        var title = new Label { Text = "INTERACTIVE SUITCASE X-RAY" };
        title.AddThemeColorOverride("font_color", new Color(0.75f, 0.9f, 1.0f));
        AddChild(title);

        _bannedLabel = new Label
        {
            Text = "BANNED: None",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(408.0f, 0.0f)
        };
        _bannedLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.55f, 0.35f));
        AddChild(_bannedLabel);

        _suitcaseView = new XRaySuitcaseView();
        _suitcaseView.ItemInspected += OnItemInspected;
        AddChild(_suitcaseView);

        _statusLabel = new Label
        {
            Text = "Move mouse over suitcase to scan. Click revealed silhouettes.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(408.0f, 0.0f)
        };
        AddChild(_statusLabel);
    }

    public void Setup(List<LuggageItem> items, string[] bannedItems, float _unusedScanSeconds = 0.0f)
    {
        _bannedLabel.Text = (bannedItems != null && bannedItems.Length > 0)
            ? "BANNED: " + string.Join(", ", bannedItems)
            : "BANNED: None";

        _suitcaseView.Setup(items, bannedItems);
        _statusLabel.Text = (items == null || items.Count == 0)
            ? "No suitcase declared."
            : "Move mouse over suitcase to scan. Click revealed silhouettes.";
        _statusLabel.AddThemeColorOverride("font_color", Colors.White);
    }

    public void SetToolEnabled(bool enabled)
    {
        _suitcaseView.SetToolEnabled(enabled);
        if (!enabled)
        {
            _statusLabel.Text = "Waiting for entrant...";
            _statusLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.75f, 0.75f));
        }
        else
        {
            _statusLabel.Text = "Sweep cursor over bag & click silhouettes to identify.";
            _statusLabel.AddThemeColorOverride("font_color", Colors.White);
        }
    }

    public void ResetState()
    {
        _suitcaseView.ResetState();
        SetToolEnabled(false);
    }

    private void OnItemInspected(string itemName, bool isContraband)
    {
        if (isContraband)
        {
            _statusLabel.Text = $"CONTRABAND DETECTED: {itemName} -> DENY ENTRANT!";
            _statusLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.32f, 0.32f));
        }
        else
        {
            _statusLabel.Text = $"Identified: {itemName} (Harmless)";
            _statusLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.95f, 0.65f));
        }
    }
}
