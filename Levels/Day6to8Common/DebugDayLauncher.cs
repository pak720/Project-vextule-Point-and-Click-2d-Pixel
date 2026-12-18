namespace Game.Levels.Day6To8;

using Godot;
using System.Reflection;
using Game.Core;

/// <summary>
/// Debug-only scene to jump straight into Day 6, Day 7, or Day 8 without editing shared files.
/// Open Levels/Day6to8Common/DebugDayLauncher.tscn in Godot and press F6 (Run Current Scene).
/// </summary>
public partial class DebugDayLauncher : Control
{
    private const string DayTransitionScenePath = "res://Scenes/UI/DayTransition.tscn";

    public override void _Ready()
    {
        var bg = new ColorRect { Color = new Color(0.08f, 0.09f, 0.11f, 1.0f) };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        center.AddChild(vbox);

        var title = new Label
        {
            Text = "DEBUG LAUNCHER - DAYS 6 TO 8",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        vbox.AddChild(title);

        var note = new Label
        {
            Text = "Debug-only scene (Run with F6). Does not modify MainMenu or DayManager.",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        note.AddThemeColorOverride("font_color", new Color(0.75f, 0.75f, 0.8f));
        vbox.AddChild(note);

        AddDayButton(vbox, "Start Day 6 (Weight Scale + Interactive X-Ray)", 6);
        AddDayButton(vbox, "Start Day 7 (BOLO Board + Cultural Spy Quiz)", 7);
        AddDayButton(vbox, "Start Day 8 (Shortwave Radio + Moral Dilemmas)", 8);
    }

    private void AddDayButton(VBoxContainer parent, string text, int dayNumber)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(360.0f, 44.0f)
        };
        btn.Pressed += () => LaunchDay(dayNumber);
        parent.AddChild(btn);
    }

    private void LaunchDay(int dayNumber)
    {
        DayManager.ResetGame();
        PropertyInfo prop = typeof(DayManager).GetProperty("CurrentDay", BindingFlags.Public | BindingFlags.Static);
        prop?.GetSetMethod(true)?.Invoke(null, new object[] { dayNumber });

        GD.Print($"[DebugDayLauncher]: Launching Day {dayNumber} -> {DayTransitionScenePath}");
        Error err = GetTree().ChangeSceneToFile(DayTransitionScenePath);
        if (err != Error.Ok)
        {
            GD.PrintErr($"[DebugDayLauncher]: Failed to open '{DayTransitionScenePath}' (Error: {err}).");
        }
    }
}
