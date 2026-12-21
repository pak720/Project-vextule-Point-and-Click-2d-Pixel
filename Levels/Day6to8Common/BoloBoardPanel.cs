namespace Game.Levels.Day6To8;

using Godot;
using System;
using System.Collections.Generic;
using Game.Core;

/// <summary>One Wanted / BOLO alert pinned to the checkpoint corkboard.</summary>
public class BoloEntry
{
    public string Title { get; set; } = "";
    public string Clue { get; set; } = "";
    public string MatchIdPrefix { get; set; } = "";
    public string MatchSpecies { get; set; } = "";
    public string MatchBirthYear { get; set; } = "";
    public string MatchCountry { get; set; } = "";

    public bool Matches(GameManager gm)
    {
        if (gm?.CurrentPassport == null)
            return false;

        var p = gm.CurrentPassport;
        bool hasCriteria = false;

        if (!string.IsNullOrWhiteSpace(MatchIdPrefix))
        {
            hasCriteria = true;
            if (string.IsNullOrWhiteSpace(p.DocumentId) ||
                !p.DocumentId.StartsWith(MatchIdPrefix, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        if (!string.IsNullOrWhiteSpace(MatchSpecies))
        {
            hasCriteria = true;
            if (!string.Equals(p.Species?.Trim(), MatchSpecies.Trim(), StringComparison.OrdinalIgnoreCase))
                return false;
        }
        if (!string.IsNullOrWhiteSpace(MatchBirthYear))
        {
            hasCriteria = true;
            if (string.IsNullOrWhiteSpace(p.BirthDate) ||
                !p.BirthDate.StartsWith(MatchBirthYear, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        if (!string.IsNullOrWhiteSpace(MatchCountry))
        {
            hasCriteria = true;
            if (!string.Equals(p.IssuingCountry?.Trim(), MatchCountry.Trim(), StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return hasCriteria;
    }
}

/// <summary>
/// Wanted / BOLO Corkboard tab.
/// Placeholder UI: replace card StyleBoxFlat with pinned paper sprites later.
/// </summary>
public partial class BoloBoardPanel : VBoxContainer
{
    public BoloBoardPanel()
    {
        AddThemeConstantOverride("separation", 8);
    }

    public void SetEntries(IEnumerable<BoloEntry> entries)
    {
        foreach (Node child in GetChildren())
            child.QueueFree();

        var header = new Label { Text = "WANTED / BOLO CORKBOARD (DENY MATCHES)" };
        header.AddThemeColorOverride("font_color", new Color(1.0f, 0.72f, 0.30f));
        AddChild(header);

        foreach (BoloEntry entry in entries)
        {
            var card = new PanelContainer { CustomMinimumSize = new Vector2(408.0f, 0.0f) };
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0.22f, 0.17f, 0.12f, 0.95f),
                BorderColor = new Color(0.75f, 0.30f, 0.25f, 1.0f),
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 3,
                CornerRadiusTopRight = 3,
                CornerRadiusBottomLeft = 3,
                CornerRadiusBottomRight = 3
            };
            card.AddThemeStyleboxOverride("panel", style);

            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", 8);
            margin.AddThemeConstantOverride("margin_right", 8);
            margin.AddThemeConstantOverride("margin_top", 6);
            margin.AddThemeConstantOverride("margin_bottom", 6);
            card.AddChild(margin);

            var box = new VBoxContainer();
            margin.AddChild(box);

            var title = new Label { Text = "[WANTED] " + entry.Title };
            title.AddThemeColorOverride("font_color", new Color(1.0f, 0.45f, 0.40f));
            box.AddChild(title);

            var clue = new Label
            {
                Text = entry.Clue,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(388.0f, 0.0f)
            };
            box.AddChild(clue);

            AddChild(card);
        }
    }
}
