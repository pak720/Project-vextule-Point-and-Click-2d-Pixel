namespace Game.Levels.Day6To8;

using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Interactive suitcase X-Ray viewport.
/// Move/drag the cursor over the dark suitcase to shine the X-Ray lens and reveal hidden items.
/// Click any revealed item to inspect/flag it.
/// Placeholder rendering via _Draw(): swap for suitcase & item sprites later.
/// </summary>
public partial class XRaySuitcaseView : Control
{
    public event Action<string, bool> ItemInspected;

    private const float LensRadius = 60.0f;

    private readonly List<LuggageItem> _items = new();
    private readonly List<Vector2> _itemPositions = new();
    private readonly HashSet<int> _inspectedIndices = new();
    private readonly HashSet<string> _bannedSet = new(StringComparer.OrdinalIgnoreCase);

    private bool _enabled = false;
    private bool _lensActive = false;
    private Vector2 _lensPos = new Vector2(-200.0f, -200.0f);

    public XRaySuitcaseView()
    {
        CustomMinimumSize = new Vector2(408.0f, 210.0f);
        MouseFilter = MouseFilterEnum.Stop;
    }

    public void Setup(List<LuggageItem> items, string[] bannedItems)
    {
        _items.Clear();
        _itemPositions.Clear();
        _inspectedIndices.Clear();
        _bannedSet.Clear();

        if (bannedItems != null)
        {
            foreach (string b in bannedItems)
            {
                if (!string.IsNullOrWhiteSpace(b))
                    _bannedSet.Add(b.Trim());
            }
        }

        if (items != null)
        {
            int count = items.Count;
            for (int i = 0; i < count; i++)
            {
                LuggageItem item = items[i];
                _items.Add(item);

                // Use JSON normalized coordinates if provided; otherwise spread cleanly inside suitcase
                float nx = item.X >= 0.0f ? Mathf.Clamp(item.X, 0.14f, 0.86f) : ((i % 3) + 0.5f) / 3.0f;
                float ny = item.Y >= 0.0f ? Mathf.Clamp(item.Y, 0.22f, 0.82f) : ((i / 3) + 0.5f) / Mathf.Max(1, (count + 2) / 3);
                _itemPositions.Add(new Vector2(nx, ny));
            }
        }

        QueueRedraw();
    }

    public void SetToolEnabled(bool enabled)
    {
        _enabled = enabled;
        if (!enabled)
        {
            _lensActive = false;
        }
        QueueRedraw();
    }

    public void ResetState()
    {
        _items.Clear();
        _itemPositions.Clear();
        _inspectedIndices.Clear();
        _lensActive = false;
        _enabled = false;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!_enabled)
            return;

        if (@event is InputEventMouseMotion motion)
        {
            _lensPos = motion.Position;
            _lensActive = true;
            QueueRedraw();
        }
        else if (@event is InputEventMouseButton btn && btn.ButtonIndex == MouseButton.Left && btn.Pressed)
        {
            _lensPos = btn.Position;
            _lensActive = true;
            TryInspectAt(btn.Position);
            QueueRedraw();
        }
    }

    private void TryInspectAt(Vector2 pos)
    {
        Vector2 size = Size;
        for (int i = 0; i < _items.Count; i++)
        {
            Vector2 itemCenter = new Vector2(_itemPositions[i].X * size.X, _itemPositions[i].Y * size.Y);
            if (pos.DistanceTo(itemCenter) <= 38.0f)
            {
                _inspectedIndices.Add(i);
                bool isContraband = _bannedSet.Contains(_items[i].Name.Trim());
                ItemInspected?.Invoke(_items[i].Name, isContraband);
                return;
            }
        }
    }

    public override void _Draw()
    {
        Vector2 size = Size;
        Font font = GetThemeDefaultFont();

        // Outer scanner bed
        DrawRect(new Rect2(0, 0, size.X, size.Y), new Color(0.05f, 0.06f, 0.08f));

        // Suitcase handle & body silhouette
        DrawRect(new Rect2(size.X * 0.5f - 34, 4, 68, 12), new Color(0.24f, 0.20f, 0.16f));
        Rect2 bagRect = new Rect2(14, 16, size.X - 28, size.Y - 26);
        DrawRect(bagRect, new Color(0.15f, 0.13f, 0.12f));
        DrawRect(bagRect, new Color(0.35f, 0.32f, 0.28f), false, 2.0f);

        if (!_enabled)
        {
            if (font != null)
            {
                DrawString(font, new Vector2(28, size.Y * 0.5f), "WAITING FOR SUITCASE...", HorizontalAlignment.Left, -1, 14, new Color(0.6f, 0.6f, 0.65f));
            }
            return;
        }

        // X-Ray lens glow
        if (_lensActive)
        {
            DrawCircle(_lensPos, LensRadius, new Color(0.08f, 0.34f, 0.24f, 0.45f));
            DrawArc(_lensPos, LensRadius, 0, Mathf.Tau, 36, new Color(0.35f, 0.95f, 0.65f, 0.9f), 2.0f);
        }

        // Draw items that are either under the X-Ray lens or already inspected
        for (int i = 0; i < _items.Count; i++)
        {
            Vector2 center = new Vector2(_itemPositions[i].X * size.X, _itemPositions[i].Y * size.Y);
            bool inspected = _inspectedIndices.Contains(i);
            bool underLens = _lensActive && _lensPos.DistanceTo(center) <= LensRadius;

            if (!inspected && !underLens)
                continue;

            bool isContraband = _bannedSet.Contains(_items[i].Name.Trim());
            Color shapeColor = inspected
                ? (isContraband ? new Color(1.0f, 0.28f, 0.28f, 0.9f) : new Color(0.45f, 0.92f, 0.55f, 0.85f))
                : new Color(0.55f, 0.95f, 0.85f, 0.75f);

            DrawItemShape(center, _items[i].Shape, shapeColor);

            if (font != null)
            {
                string label = inspected
                    ? (isContraband ? $"!! {_items[i].Name} !!" : _items[i].Name)
                    : "??? (Click)";
                DrawString(font, center + new Vector2(-42, 24), label, HorizontalAlignment.Left, -1, 12, shapeColor);
            }
        }
    }

    private void DrawItemShape(Vector2 center, string shape, Color color)
    {
        switch ((shape ?? "box").Trim().ToLowerInvariant())
        {
            case "long":
                DrawRect(new Rect2(center.X - 30, center.Y - 7, 60, 14), color);
                break;
            case "round":
                DrawCircle(center, 15.0f, color);
                break;
            case "small":
                DrawRect(new Rect2(center.X - 10, center.Y - 10, 20, 20), color);
                break;
            default:
                DrawRect(new Rect2(center.X - 20, center.Y - 14, 40, 28), color);
                break;
        }
    }
}
