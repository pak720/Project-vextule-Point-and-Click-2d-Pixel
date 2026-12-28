namespace Game.Entities;

using Godot;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

public class DiplomatAuthJsonData
{
    [JsonPropertyName("document_type")] public string DocumentType { get; set; }
    [JsonPropertyName("document_id")] public string DocumentId { get; set; }
    [JsonPropertyName("diplomat_name")] public string DiplomatName { get; set; }
    [JsonPropertyName("issuing_authority")] public string IssuingAuthority { get; set; }
    [JsonPropertyName("mission_rank")] public string MissionRank { get; set; }
    [JsonPropertyName("immunity")] public string Immunity { get; set; }
    [JsonPropertyName("issue_date")] public string IssueDate { get; set; }
    [JsonPropertyName("expiry_date")] public string ExpiryDate { get; set; }
    [JsonPropertyName("official_seal_code")] public string OfficialSealCode { get; set; }
    [JsonPropertyName("is_valid")] public object IsValidRaw { get; set; }
    [JsonPropertyName("error_note")] public string ErrorNote { get; set; }
}

public partial class DiplomaticAuth2D : Area2D
{
    private const string DefaultTemplatePath = "res://Assets/Sprites/Documents/DiplomaticAuth.png";

    [ExportGroup("Cấu hình Thu phóng (Zoom / Normal)")]
    [Export] private Vector2 _smallScale = new Vector2(0.45f, 0.45f);
    [Export] private Vector2 _normalScale = new Vector2(1.0f, 1.0f);

    [ExportGroup("Ranh giới & Vùng bàn quầy (Area2D)")]
    [Export] private float _deskBoundaryX = 460.0f;
    [Export] private Area2D _boothTableArea;
    [Export] private float _dropOffsetBelowMouse = 20.0f;

    [ExportGroup("Liên kết UI Labels")]
    [Export] private Sprite2D _paperSprite;
    [Export] private Label _lblDocumentId;
    [Export] private Label _lblDiplomatName;
    [Export] private Label _lblIssuingAuthority;
    [Export] private Label _lblMissionRank;
    [Export] private Label _lblImmunity;
    [Export] private Label _lblIssueDate;
    [Export] private Label _lblExpiryDate;
    [Export] private Label _lblOfficialSealCode;

    public DiplomatAuthJsonData CurrentData { get; private set; }

    private bool _isDragging = false;
    private bool _isExpanded = false;
    private Vector2 _dragOffset = Vector2.Zero;
    private Tween _dropTween;
    private Tween _scaleTween;
    private readonly PaperDragFeel _dragFeel = new();

    public static Area2D CurrentDraggedDocument
    {
        get => Document2D.CurrentDraggedDocument;
        set => Document2D.CurrentDraggedDocument = value;
    }

    public override void _Ready()
    {
        _paperSprite ??= GetNodeOrNull<Sprite2D>("PaperSprite");
        _lblDocumentId ??= GetNodeOrNull<Label>("FieldsContainer/LblDocumentId");
        _lblDiplomatName ??= GetNodeOrNull<Label>("FieldsContainer/LblDiplomatName");
        _lblIssuingAuthority ??= GetNodeOrNull<Label>("FieldsContainer/LblIssuingAuthority");
        _lblMissionRank ??= GetNodeOrNull<Label>("FieldsContainer/LblMissionRank");
        _lblImmunity ??= GetNodeOrNull<Label>("FieldsContainer/LblImmunity");
        _lblIssueDate ??= GetNodeOrNull<Label>("FieldsContainer/LblIssueDate");
        _lblExpiryDate ??= GetNodeOrNull<Label>("FieldsContainer/LblExpiryDate");
        _lblOfficialSealCode ??= GetNodeOrNull<Label>("FieldsContainer/LblOfficialSealCode");

        if (_paperSprite != null)
        {
            if (_paperSprite.Texture == null)
            {
                _paperSprite.Texture = LoadTextureSafe(DefaultTemplatePath);
            }
            _paperSprite.TextureFilter = TextureFilterEnum.Nearest;
        }

        if (_boothTableArea == null)
        {
            _boothTableArea = GetNodeOrNull<Area2D>("../../BoothTableArea");
        }

        InputEvent += OnInputEvent;
        _dragFeel.AttachHoverCursor(this);
        _dragFeel.AttachDropShadow(_paperSprite);
        Visible = false;
    }

    public void LoadDiplomatAuthFromJson(string jsonPath)
    {
        if (!Godot.FileAccess.FileExists(jsonPath))
        {
            GD.PrintErr($"[DiplomaticAuth2D]: Không tìm thấy file JSON tại '{jsonPath}'");
            return;
        }

        try
        {
            using var file = Godot.FileAccess.Open(jsonPath, Godot.FileAccess.ModeFlags.Read);
            string jsonText = file.GetAsText();
            CurrentData = JsonSerializer.Deserialize<DiplomatAuthJsonData>(jsonText);

            if (CurrentData != null)
            {
                if (_lblDocumentId != null) _lblDocumentId.Text = CurrentData.DocumentId ?? "";
                if (_lblDiplomatName != null) _lblDiplomatName.Text = (CurrentData.DiplomatName ?? "").ToUpper();
                if (_lblIssuingAuthority != null) _lblIssuingAuthority.Text = (CurrentData.IssuingAuthority ?? "").ToUpper();
                if (_lblMissionRank != null) _lblMissionRank.Text = (CurrentData.MissionRank ?? "").ToUpper();
                if (_lblImmunity != null) _lblImmunity.Text = (CurrentData.Immunity ?? "").ToUpper();
                if (_lblIssueDate != null) _lblIssueDate.Text = CurrentData.IssueDate ?? "";
                if (_lblExpiryDate != null) _lblExpiryDate.Text = CurrentData.ExpiryDate ?? "";
                if (_lblOfficialSealCode != null) _lblOfficialSealCode.Text = (CurrentData.OfficialSealCode ?? "").ToUpper();

                GD.Print($"[DiplomaticAuth2D]: Đã nạp giấy ngoại giao '{CurrentData.DocumentId}' cho '{CurrentData.DiplomatName}'!");
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[DiplomaticAuth2D]: Lỗi khi đọc diplomat_auth.json: {ex.Message}");
        }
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

    private void OnInputEvent(Node viewport, InputEvent @event, long shapeIdx)
    {
        if (@event is InputEventMouseButton mouseEvent && mouseEvent.ButtonIndex == MouseButton.Left && mouseEvent.Pressed)
        {
            if (CurrentDraggedDocument != null && CurrentDraggedDocument != this)
                return;

            _dropTween?.Kill();
            _isDragging = true;
            CurrentDraggedDocument = this;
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
        if (_isDragging && @event is InputEventMouseButton mouseEvent &&
            mouseEvent.ButtonIndex == MouseButton.Left && !mouseEvent.Pressed)
        {
            EndDrag();
            GetViewport().SetInputAsHandled();
        }
    }

    private void EndDrag()
    {
        _isDragging = false;
        if (CurrentDraggedDocument == this)
        {
            CurrentDraggedDocument = null;
        }

        _dragFeel.EndDrag(
            this,
            applyDeskGlideAndClamp: _isExpanded,
            baseTargetScale: _isExpanded ? _normalScale : _smallScale,
            targetRotation: _isExpanded ? 0.0f : PaperDragFeel.GetRandomHandoverRotation()
        );

        if (!_isExpanded)
        {
            DropToBoothTableAreaUnderMouse();
        }
    }

    public override void _Process(double delta)
    {
        if (_isDragging)
        {
            _dragFeel.UpdateDrag(this, GetGlobalMousePosition() + _dragOffset, delta);

            bool shouldBeExpanded = PaperDragFeel.EvaluateExpandedWithHysteresis(GlobalPosition.X, _isExpanded, _deskBoundaryX);
            if (shouldBeExpanded != _isExpanded)
            {
                SetExpandedState(shouldBeExpanded, animate: true);
            }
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
    }

    private void DropToBoothTableAreaUnderMouse()
    {
        Vector2 mousePos = GetGlobalMousePosition();
        Vector2 finalDropPos = mousePos + new Vector2(0.0f, _dropOffsetBelowMouse);

        if (_boothTableArea != null)
        {
            CollisionShape2D colShape = _boothTableArea.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
            if (colShape != null && colShape.Shape is RectangleShape2D rectShape)
            {
                Vector2 size = rectShape.Size * colShape.GlobalScale;
                Vector2 topLeft = colShape.GlobalPosition - (size * 0.5f);
                Rect2 tableBounds = new Rect2(topLeft, size);

                float clampedX = Mathf.Clamp(mousePos.X, tableBounds.Position.X, tableBounds.End.X);
                float clampedY = Mathf.Clamp(mousePos.Y + _dropOffsetBelowMouse, tableBounds.Position.Y, tableBounds.End.Y);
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

    private static Texture2D LoadTextureSafe(string resPath)
    {
        if (ResourceLoader.Exists(resPath))
        {
            var tex = GD.Load<Texture2D>(resPath);
            if (tex != null) return tex;
        }

        string globalPath = ProjectSettings.GlobalizePath(resPath);
        if (File.Exists(globalPath))
        {
            var img = Image.LoadFromFile(globalPath);
            if (img != null && !img.IsEmpty())
            {
                return ImageTexture.CreateFromImage(img);
            }
        }

        GD.PrintErr($"[DiplomaticAuth2D]: Không thể tải phôi '{resPath}'.");
        return null;
    }
}
