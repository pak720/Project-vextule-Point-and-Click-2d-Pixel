namespace Game.Levels.Day6To8;

using Godot;
using System;
using System.Collections.Generic;

/// <summary>Shows the day's rules; rules introduced today are highlighted as [NEW]. Supports click/button zoom.</summary>
public partial class BulletinPanel : VBoxContainer
{
    private static readonly Color NewRuleColor = new Color(1.0f, 0.75f, 0.2f);

    public event Action ZoomRequested;

    public void SetContent(string header, IEnumerable<(string text, bool isNew)> rules)
    {
        foreach (Node child in GetChildren())
        {
            child.QueueFree();
        }

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 8);

        var headerLabel = new Label
        {
            Text = header,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        headerLabel.AddThemeColorOverride("font_color", new Color(0.9f, 0.9f, 0.9f));
        headerRow.AddChild(headerLabel);

        var zoomBtn = new Button
        {
            Text = "ZOOM",
            CustomMinimumSize = new Vector2(68.0f, 24.0f),
            FocusMode = Control.FocusModeEnum.None
        };
        zoomBtn.Pressed += () => ZoomRequested?.Invoke();
        headerRow.AddChild(zoomBtn);

        AddChild(headerRow);

        foreach (var (text, isNew) in rules)
        {
            var label = new Label
            {
                Text = (isNew ? "[NEW] " : "- ") + text,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(400.0f, 0.0f),
                MouseFilter = Control.MouseFilterEnum.Stop
            };
            if (isNew)
            {
                label.AddThemeColorOverride("font_color", NewRuleColor);
            }
            label.GuiInput += (InputEvent ev) =>
            {
                if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    ZoomRequested?.Invoke();
                }
            };
            AddChild(label);
        }
    }
}
