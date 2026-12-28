namespace Game.Entities;

using Godot;
using System;
using Game.Levels.Day6To8;

/// <summary>
/// Draggable Baggage Weight Claim Ticket handed over by NPCs on X-Ray levels (Days 6, 8, 10, 14).
/// Displays the passenger's declared luggage/boarding weight (KG) so the inspector can cross-check
/// it directly against the live Booth Scale reading.
/// </summary>
public partial class LuggageTicket2D : Area2D
{
    private const string TicketTexturePath = "res://Assets/Sprites/Documents/Luggage_ticket.png";
    private const string BodyFontPath = "res://Assets/Fonts/Font2.ttf";
    private const string TitleFontPath = "res://Assets/Fonts/fonts.ttf";

    private readonly Vector2 _smallScale = new Vector2(0.36f, 0.36f);
    private readonly Vector2 _normalScale = new Vector2(1.0f, 1.0f);
    private const float SpriteScaleFactor = 1.5f; // 240x140 -> 360x210 while labels stay at crisp 1:1 native pixels!
    private const float DeskBoundaryX = 460.0f;
    private const float DropOffsetBelowMouse = 20.0f;

    private Sprite2D _ticketSprite;
    private Node2D _ticketFields;
    private Area2D _boothTableArea;

    private Label _ownerLabel;
    private Label _docIdLabel;
    private Label _rangeLabel;
    private Label _declaredKgBigLabel;

    private bool _isDragging;
    private bool _isExpanded;
    private Vector2 _dragOffset = Vector2.Zero;
    private Tween _dropTween;
    private Tween _scaleTween;
    private readonly PaperDragFeel _dragFeel = new();

    public int DeclaredKg { get; private set; }
    public int MeasuredKg { get; private set; }
    public bool HasWeightMismatch => MeasuredKg > DeclaredKg;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        BuildVisuals();

        _boothTableArea = GetNodeOrNull<Area2D>("../../BoothTableArea");
        InputEvent += OnTicketInput;
        _dragFeel.AttachHoverCursor(this);
        _dragFeel.AttachDropShadow(_ticketSprite);
        Visible = false;
    }

    private void BuildVisuals()
    {
        Texture2D tex = ResourceLoader.Exists(TicketTexturePath) ? GD.Load<Texture2D>(TicketTexturePath) : null;
        Font bodyFont = ResourceLoader.Exists(BodyFontPath) ? GD.Load<Font>(BodyFontPath) : ThemeDB.FallbackFont;
        Font titleFont = ResourceLoader.Exists(TitleFontPath) ? GD.Load<Font>(TitleFontPath) : bodyFont;

        _ticketSprite = new Sprite2D
        {
            Name = "TicketSprite",
            Texture = tex,
            Scale = new Vector2(SpriteScaleFactor, SpriteScaleFactor),
            TextureFilter = TextureFilterEnum.Nearest
        };
        AddChild(_ticketSprite);

        var col = new CollisionShape2D
        {
            Name = "CollisionShape2D",
            Shape = new RectangleShape2D { Size = new Vector2(236f * SpriteScaleFactor, 136f * SpriteScaleFactor) }
        };
        AddChild(col);

        _ticketFields = new Node2D { Name = "TicketFields" };
        AddChild(_ticketFields);

        Color inkDark = new Color(0.149f, 0.102f, 0.071f);
        Color inkMuted = new Color(0.38f, 0.29f, 0.21f);
        Color headerCream = new Color(0.96f, 0.91f, 0.76f);

        // Ticket visual bounds at 1.5x sprite scale: 360x210 centered at (0,0) -> (-180,-105) to (+180,+105)
        // Top teal banner: y = -93..-54
        var headerLbl = MakeLabel("BAGGAGE WEIGHT TICKET", titleFont, 15, headerCream, new Vector2(-166f, -86f), new Vector2(332f, 26f));
        headerLbl.HorizontalAlignment = HorizontalAlignment.Center;
        headerLbl.VerticalAlignment = VerticalAlignment.Center;
        _ticketFields.AddChild(headerLbl);

        // Left info column: x = -160..+76 (width 236)
        _ticketFields.AddChild(MakeLabel("PASSENGER:", bodyFont, 11, inkMuted, new Vector2(-160f, -44f), new Vector2(230f, 16f)));
        _ownerLabel = MakeLabel("---", bodyFont, 15, inkDark, new Vector2(-160f, -27f), new Vector2(236f, 22f));
        _ticketFields.AddChild(_ownerLabel);

        _ticketFields.AddChild(MakeLabel("CLAIM ID:", bodyFont, 11, inkMuted, new Vector2(-160f, 4f), new Vector2(230f, 16f)));
        _docIdLabel = MakeLabel("---", bodyFont, 15, inkDark, new Vector2(-160f, 21f), new Vector2(236f, 22f));
        _ticketFields.AddChild(_docIdLabel);

        _ticketFields.AddChild(MakeLabel("SPECIES LIMIT:", bodyFont, 11, inkMuted, new Vector2(-160f, 50f), new Vector2(230f, 16f)));
        _rangeLabel = MakeLabel("---", bodyFont, 14, inkDark, new Vector2(-160f, 67f), new Vector2(236f, 22f));
        _ticketFields.AddChild(_rangeLabel);

        // Right cream stub box at 1.5x: x = +99..+159 (width 60), y = -33..+42 (height 75)
        var stubTitle = MakeLabel("WEIGHT", bodyFont, 10, inkMuted, new Vector2(98f, -31f), new Vector2(62f, 16f));
        stubTitle.HorizontalAlignment = HorizontalAlignment.Center;
        stubTitle.VerticalAlignment = VerticalAlignment.Center;
        _ticketFields.AddChild(stubTitle);

        _declaredKgBigLabel = MakeLabel("--\nKG", titleFont, 19, new Color(0.14f, 0.30f, 0.26f), new Vector2(98f, -15f), new Vector2(62f, 56f));
        _declaredKgBigLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _declaredKgBigLabel.VerticalAlignment = VerticalAlignment.Center;
        _ticketFields.AddChild(_declaredKgBigLabel);
    }

    private static Label MakeLabel(string text, Font font, int size, Color color, Vector2 pos, Vector2 boxSize)
    {
        var l = new Label
        {
            Text = text,
            Position = pos,
            Size = boxSize,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        if (font != null) l.AddThemeFontOverride("font", font);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }

    public void Populate(string passengerName, string docId, WeightData weight)
    {
        if (weight == null)
        {
            Visible = false;
            return;
        }

        DeclaredKg = weight.DeclaredKg;
        MeasuredKg = weight.MeasuredKg;

        if (_ownerLabel != null) _ownerLabel.Text = (passengerName ?? "UNKNOWN").ToUpperInvariant();
        if (_docIdLabel != null) _docIdLabel.Text = string.IsNullOrWhiteSpace(docId) ? "BG-0000" : docId.ToUpperInvariant();
        if (_rangeLabel != null) _rangeLabel.Text = $"{weight.SpeciesLabel}: {weight.ExpectedMinKg}-{weight.ExpectedMaxKg} KG";
        if (_declaredKgBigLabel != null) _declaredKgBigLabel.Text = $"{weight.DeclaredKg}\nKG";
    }

    public void SpawnAsSmallOnBooth(Vector2 startPos, Vector2 dropTargetPos)
    {
        Visible = true;
        GlobalPosition = startPos;
        Rotation = 0.0f;
        SetExpandedState(false, animate: false);

        _dropTween?.Kill();
        _dropTween = CreateTween();
        _dropTween.SetParallel(true);
        _dropTween.TweenProperty(this, "global_position", dropTargetPos, 0.35f)
                  .SetTrans(Tween.TransitionType.Quad)
                  .SetEase(Tween.EaseType.Out);
        _dropTween.TweenProperty(this, "rotation", PaperDragFeel.GetRandomHandoverRotation(), 0.35f)
                  .SetTrans(Tween.TransitionType.Quad)
                  .SetEase(Tween.EaseType.Out);
    }

    public void ReturnAndHide(Vector2 returnTargetPos)
    {
        if (!Visible) return;

        _isDragging = false;
        if (Document2D.CurrentDraggedDocument == this)
            Document2D.CurrentDraggedDocument = null;

        SetExpandedState(false, animate: true);
        _dropTween?.Kill();
        _dropTween = CreateTween();
        _dropTween.TweenProperty(this, "global_position", returnTargetPos, 0.25f)
                  .SetTrans(Tween.TransitionType.Quad)
                  .SetEase(Tween.EaseType.In);
        _dropTween.TweenCallback(Callable.From(() => Visible = false));
    }

    private void OnTicketInput(Node viewport, InputEvent @event, long shapeIdx)
    {
        if (@event is InputEventMouseButton mouseEvent && mouseEvent.ButtonIndex == MouseButton.Left && mouseEvent.Pressed)
        {
            if (Document2D.CurrentDraggedDocument != null && Document2D.CurrentDraggedDocument != this)
                return;

            _dropTween?.Kill();
            _isDragging = true;
            Document2D.CurrentDraggedDocument = this;
            _dragOffset = GlobalPosition - GetGlobalMousePosition();
            _dragFeel.BeginDrag(this);
            Vector2 liftScale = (_isExpanded ? _normalScale : _smallScale) * PaperDragFeel.LiftScaleMultiplier;
            _scaleTween?.Kill();
            _scaleTween = CreateTween();
            _scaleTween.TweenProperty(this, "scale", liftScale, 0.09f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

            GetParent()?.MoveChild(this, GetParent().GetChildCount() - 1);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_isDragging && @event is InputEventMouseButton mouseEvent && mouseEvent.ButtonIndex == MouseButton.Left && !mouseEvent.Pressed)
        {
            EndDrag();
            GetViewport().SetInputAsHandled();
        }
    }

    private void EndDrag()
    {
        _isDragging = false;
        if (Document2D.CurrentDraggedDocument == this)
            Document2D.CurrentDraggedDocument = null;

        _dragFeel.EndDrag(
            this,
            applyDeskGlideAndClamp: _isExpanded,
            baseTargetScale: _isExpanded ? _normalScale : _smallScale,
            targetRotation: _isExpanded ? 0.0f : PaperDragFeel.GetRandomHandoverRotation()
        );

        if (!_isExpanded)
            DropToBoothTableAreaUnderMouse();
    }

    public override void _Process(double delta)
    {
        if (_isDragging)
        {
            _dragFeel.UpdateDrag(this, GetGlobalMousePosition() + _dragOffset, delta);

            bool shouldBeExpanded = PaperDragFeel.EvaluateExpandedWithHysteresis(GlobalPosition.X, _isExpanded, DeskBoundaryX);
            if (shouldBeExpanded != _isExpanded)
                SetExpandedState(shouldBeExpanded, animate: true);
        }
    }

    private void SetExpandedState(bool expanded, bool animate)
    {
        _isExpanded = expanded;
        Vector2 baseScale = expanded ? _normalScale : _smallScale;
        Vector2 targetScale = _isDragging ? baseScale * PaperDragFeel.LiftScaleMultiplier : baseScale;

        if (_isDragging && Scale.X > 0.001f && Scale.Y > 0.001f)
        {
            Vector2 scaleRatio = new Vector2(targetScale.X / Scale.X, targetScale.Y / Scale.Y);
            _dragOffset = _dragOffset.Lerp(_dragOffset * scaleRatio, 0.65f);
        }

        _scaleTween?.Kill();
        if (animate)
        {
            _scaleTween = CreateTween();
            _scaleTween.TweenProperty(this, "scale", targetScale, 0.16f)
                       .SetTrans(Tween.TransitionType.Back)
                       .SetEase(Tween.EaseType.Out);
        }
        else
        {
            Scale = targetScale;
        }

        if (_ticketFields != null)
            _ticketFields.Visible = expanded;
    }

    private void DropToBoothTableAreaUnderMouse()
    {
        Vector2 mousePos = GetGlobalMousePosition();
        Vector2 finalDropPos = mousePos + new Vector2(0, DropOffsetBelowMouse);

        if (_boothTableArea != null)
        {
            CollisionShape2D colShape = _boothTableArea.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
            if (colShape != null && colShape.Shape is RectangleShape2D rectShape)
            {
                Vector2 size = rectShape.Size * colShape.GlobalScale;
                Vector2 topLeft = colShape.GlobalPosition - (size * 0.5f);
                Rect2 tableBounds = new Rect2(topLeft, size);

                float clampedX = Mathf.Clamp(mousePos.X, tableBounds.Position.X, tableBounds.End.X);
                float clampedY = Mathf.Clamp(mousePos.Y + DropOffsetBelowMouse, tableBounds.Position.Y, tableBounds.End.Y);
                finalDropPos = new Vector2(clampedX, clampedY);
            }
        }

        float distance = GlobalPosition.DistanceTo(finalDropPos);
        float duration = Mathf.Clamp(distance / 900.0f, 0.12f, 0.4f);

        _dropTween?.Kill();
        _dropTween = CreateTween();
        _dropTween.TweenProperty(this, "global_position", finalDropPos, duration)
                  .SetTrans(Tween.TransitionType.Bounce)
                  .SetEase(Tween.EaseType.Out);
    }
}
