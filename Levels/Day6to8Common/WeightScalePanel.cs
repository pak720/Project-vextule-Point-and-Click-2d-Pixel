namespace Game.Levels.Day6To8;

using Godot;

/// <summary>
/// Always-visible booth weight scale strip.
/// Placeholder UI: replace StyleBoxFlat / labels with pixel-art scale dial + SFX later.
/// </summary>
public partial class WeightScalePanel : PanelContainer
{
    private Label _label;

    public WeightScalePanel()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(436.0f, 30.0f);

        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.11f, 0.14f, 0.90f),
            BorderColor = new Color(0.40f, 0.44f, 0.50f, 1.0f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3
        };
        AddThemeStyleboxOverride("panel", style);

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", 10);
        margin.AddThemeConstantOverride("margin_right", 10);
        margin.AddThemeConstantOverride("margin_top", 4);
        margin.AddThemeConstantOverride("margin_bottom", 4);
        AddChild(margin);

        _label = new Label
        {
            Text = "BOOTH SCALE: --- kg (Waiting for entrant...)",
            MouseFilter = MouseFilterEnum.Ignore
        };
        margin.AddChild(_label);
    }

    public void SetWaiting()
    {
        _label.Text = "BOOTH SCALE: --- kg (Waiting for entrant...)";
        _label.AddThemeColorOverride("font_color", new Color(0.72f, 0.72f, 0.76f));
    }

    public void ShowWeight(WeightData data)
    {
        if (data == null)
        {
            _label.Text = "BOOTH SCALE: NO READING";
            _label.AddThemeColorOverride("font_color", Colors.White);
            return;
        }

        if (data.IsHeavy)
        {
            _label.Text = $"BOOTH SCALE: {data.MeasuredKg} kg  [HEAVY +{data.ExcessKg} kg! Expected {data.SpeciesLabel}: {data.ExpectedMinKg}-{data.ExpectedMaxKg} kg]";
            _label.AddThemeColorOverride("font_color", new Color(1.0f, 0.42f, 0.30f));
        }
        else
        {
            _label.Text = $"BOOTH SCALE: {data.MeasuredKg} kg  (Normal {data.SpeciesLabel}: {data.ExpectedMinKg}-{data.ExpectedMaxKg} kg)";
            _label.AddThemeColorOverride("font_color", new Color(0.55f, 0.95f, 0.65f));
        }
    }
}
