namespace Game.Levels.Day6To8;

using Godot;

/// <summary>Draws the fingerprint timing bar: a green target zone and a moving needle.</summary>
public partial class FingerprintGauge : Control
{
    private float _zoneStart = 0.35f;
    private float _zoneWidth = 0.3f;
    private float _needle = 0.0f;

    public float ZoneStart
    {
        get => _zoneStart;
        set { _zoneStart = value; QueueRedraw(); }
    }

    public float ZoneWidth
    {
        get => _zoneWidth;
        set { _zoneWidth = value; QueueRedraw(); }
    }

    public float Needle
    {
        get => _needle;
        set { _needle = value; QueueRedraw(); }
    }

    public FingerprintGauge()
    {
        CustomMinimumSize = new Vector2(400.0f, 30.0f);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        Vector2 size = Size;
        DrawRect(new Rect2(0.0f, 0.0f, size.X, size.Y), new Color(0.1f, 0.1f, 0.12f));
        DrawRect(new Rect2(_zoneStart * size.X, 0.0f, _zoneWidth * size.X, size.Y), new Color(0.2f, 0.7f, 0.3f));

        float x = Mathf.Clamp(_needle, 0.0f, 1.0f) * size.X;
        DrawLine(new Vector2(x, 0.0f), new Vector2(x, size.Y), Colors.White, 3.0f);
    }
}
