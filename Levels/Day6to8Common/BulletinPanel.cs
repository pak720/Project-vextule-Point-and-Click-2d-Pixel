namespace Game.Levels.Day6To8;

using Godot;
using System.Collections.Generic;

/// <summary>Shows the day's rules; rules introduced today are highlighted as [NEW].</summary>
public partial class BulletinPanel : VBoxContainer
{
    private static readonly Color NewRuleColor = new Color(1.0f, 0.75f, 0.2f);

    public void SetContent(string header, IEnumerable<(string text, bool isNew)> rules)
    {
        foreach (Node child in GetChildren())
        {
            child.QueueFree();
        }

        var headerLabel = new Label { Text = header };
        headerLabel.AddThemeColorOverride("font_color", new Color(0.9f, 0.9f, 0.9f));
        AddChild(headerLabel);

        foreach (var (text, isNew) in rules)
        {
            var label = new Label
            {
                Text = (isNew ? "[NEW] " : "- ") + text,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(400.0f, 0.0f)
            };
            if (isNew)
            {
                label.AddThemeColorOverride("font_color", NewRuleColor);
            }
            AddChild(label);
        }
    }
}
