namespace Game.Entities;

using Godot;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

public class PassportJsonData
{
    [JsonPropertyName("document_type")] public string DocumentType { get; set; }
    [JsonPropertyName("document_id")] public string DocumentId { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; }
    [JsonPropertyName("gender")] public string Gender { get; set; }
    [JsonPropertyName("birth_date")] public string BirthDate { get; set; }
    [JsonPropertyName("species")] public string Species { get; set; }
    [JsonPropertyName("issuing_country")] public string IssuingCountry { get; set; }
    [JsonPropertyName("expiry_date")] public string ExpiryDate { get; set; }
    [JsonPropertyName("avatar_file")] public string AvatarFile { get; set; }
    [JsonPropertyName("is_valid")] public object IsValidRaw { get; set; }
    [JsonPropertyName("error_note")] public string ErrorNote { get; set; }
}

public partial class Document2D : Area2D
{
    // Biến tĩnh dùng chung trên toàn game: Chỉ cho phép kéo duy nhất 1 giấy tờ tại một thời điểm
    public static Area2D CurrentDraggedDocument { get; set; } = null;
    
    [ExportGroup("Cấu hình Hình ảnh (Gập / Mở)")]
    [Export] private Sprite2D _openSprite;   // Node PassportSprite (Trang mở chi tiết)
    [Export] private Sprite2D _coverSprite;  // Node CoverSprite (Bìa gập nhỏ trên quầy)
    [Export] private CollisionShape2D _collisionShape;
    [Export(PropertyHint.Dir)] private string _passportAssetsDir = "res://Assets/Sprites/Documents/PASSPORT_ASSETS";
    
    [ExportGroup("Các Node hiển thị Thông tin Hộ chiếu")]
    [Export] private TextureRect _avatarRect;
    [Export] private Label _idLabel;
    [Export] private Label _nameLabel;
    [Export] private Label _genderLabel;
    [Export] private Label _dobLabel;
    [Export] private Label _speciesLabel;
    [Export] private Label _expiryLabel;
    [Export] private Label _countryLabel;
    
    [ExportGroup("Ranh giới & Vùng bàn gỗ (Area2D)")]
    [Export] private float _deskBoundaryX = 460.0f;
    [Export] private Area2D _boothTableArea;
    [Export] private float _dropOffsetBelowMouse = 20.0f;
    
    public PassportJsonData CurrentData { get; private set; }
    
    private bool _isDragging = false;
    private bool _isOpen = false;
    private Vector2 _dragOffset = Vector2.Zero;
    private Tween _dropTween;
    private readonly PaperDragFeel _dragFeel = new();
    private Texture2D _defaultOpenTexture;
    private Texture2D _defaultCoverTexture;

    public override void _Ready()
    {
        if (_openSprite == null) _openSprite = GetNodeOrNull<Sprite2D>("PassportSprite");
        if (_coverSprite == null) _coverSprite = GetNodeOrNull<Sprite2D>("CoverSprite");
        if (_collisionShape == null) _collisionShape = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");

        if (_openSprite != null) _defaultOpenTexture = _openSprite.Texture;
        if (_coverSprite != null) _defaultCoverTexture = _coverSprite.Texture;
        
        if (_avatarRect == null) _avatarRect = GetNodeOrNull<TextureRect>("AvatarRect") ?? GetNodeOrNull<TextureRect>("FieldsContainer/AvatarRect");
        if (_idLabel == null) _idLabel = GetNodeOrNull<Label>("FieldsContainer/IdLabel") ?? GetNodeOrNull<Label>("IdLabel");
        if (_nameLabel == null) _nameLabel = GetNodeOrNull<Label>("FieldsContainer/NameLabel") ?? GetNodeOrNull<Label>("NameLabel");
        if (_genderLabel == null) _genderLabel = GetNodeOrNull<Label>("FieldsContainer/GenderLabel") ?? GetNodeOrNull<Label>("GenderLabel");
        if (_dobLabel == null) _dobLabel = GetNodeOrNull<Label>("FieldsContainer/DobLabel") ?? GetNodeOrNull<Label>("DobLabel");
        if (_speciesLabel == null) _speciesLabel = GetNodeOrNull<Label>("FieldsContainer/SpeciesLabel") ?? GetNodeOrNull<Label>("SpeciesLabel");
        if (_expiryLabel == null) _expiryLabel = GetNodeOrNull<Label>("FieldsContainer/ExpiryLabel") ?? GetNodeOrNull<Label>("ExpiryLabel");
        if (_countryLabel == null) _countryLabel = GetNodeOrNull<Label>("FieldsContainer/CountryLabel") ?? GetNodeOrNull<Label>("CountryLabel");
        
        if (_boothTableArea == null)
        {
            _boothTableArea = GetNodeOrNull<Area2D>("../../BoothTableArea");
        }
        
        InputEvent += OnDocumentInput;
        _dragFeel.AttachHoverCursor(this);
        _dragFeel.AttachDropShadow(_openSprite);
        _dragFeel.AttachDropShadow(_coverSprite);
        Visible = false;
    }

    public void LoadPassportFromJson(string jsonFilePath)
    {
        if (!Godot.FileAccess.FileExists(jsonFilePath))
        {
            GD.PrintErr($"[Document2D]: Không tìm thấy file JSON tại '{jsonFilePath}'");
            return;
        }
        
        try
        {
            using var file = Godot.FileAccess.Open(jsonFilePath, Godot.FileAccess.ModeFlags.Read);
            string jsonText = file.GetAsText();
            CurrentData = JsonSerializer.Deserialize<PassportJsonData>(jsonText);
            
            if (CurrentData != null)
            {
                string folderDir = jsonFilePath.GetBaseDir();
                PopulatePassportUI(CurrentData, folderDir);
                _dragFeel.SyncShadows();
                GD.Print($"[Document2D]: Đã điền thông tin hộ chiếu của '{CurrentData.Name}' lên phôi!");
            }
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[Document2D]: Lỗi khi đọc passport.json: {ex.Message}");
        }
    }

    private void PopulatePassportUI(PassportJsonData data, string folderDir)
    {
        ApplyCountryPassportStyle(data.IssuingCountry);

        if (_idLabel != null) _idLabel.Text = data.DocumentId ?? "";
        if (_nameLabel != null) _nameLabel.Text = (data.Name ?? "").ToUpper();
        if (_genderLabel != null) _genderLabel.Text = (data.Gender ?? "").ToUpper();
        if (_dobLabel != null) _dobLabel.Text = data.BirthDate ?? "";
        if (_speciesLabel != null) _speciesLabel.Text = (data.Species ?? "").ToUpper();
        if (_expiryLabel != null) _expiryLabel.Text = data.ExpiryDate ?? "";
        if (_countryLabel != null) _countryLabel.Text = (data.IssuingCountry ?? "").ToUpper();
        
        string localPassportImg = folderDir.PathJoin("passport.png");
        
        if (_avatarRect != null)
        {
            if (!string.IsNullOrEmpty(data.AvatarFile) && ResourceLoader.Exists(data.AvatarFile))
            {
                _avatarRect.Texture = GD.Load<Texture2D>(data.AvatarFile);
            }
            else if (ResourceLoader.Exists(localPassportImg))
            {
                _avatarRect.Texture = GD.Load<Texture2D>(localPassportImg);
            }
            else
            {
                string fallbackAvatar = ResolveFallbackCharacterAvatar(data.Name, data.Gender, data.Species);
                if (!string.IsNullOrEmpty(fallbackAvatar))
                {
                    _avatarRect.Texture = LoadTextureSafe(fallbackAvatar);
                }
            }
        }
        else if (_openSprite != null && ResourceLoader.Exists(localPassportImg))
        {
            if (_idLabel == null && _nameLabel == null)
            {
                _openSprite.Texture = GD.Load<Texture2D>(localPassportImg);
                GD.Print($"[Document2D]: Đã nạp trực tiếp ảnh '{localPassportImg}' làm mặt trong hộ chiếu!");
            }
        }
    }

    /// <summary>
    /// Tự động đổi phôi hộ chiếu (_openSprite & _coverSprite) theo quốc gia cấp (issuing_country).
    /// </summary>
    private void ApplyCountryPassportStyle(string issuingCountry)
    {
        string countryKey = ResolveCountryAssetKey(issuingCountry);

        Texture2D openTex = _defaultOpenTexture;
        Texture2D coverTex = _defaultCoverTexture;

        if (!string.IsNullOrEmpty(countryKey) && !string.IsNullOrEmpty(_passportAssetsDir))
        {
            string openPath = _passportAssetsDir.PathJoin($"passport_{countryKey}.png");
            string coverPath = _passportAssetsDir.PathJoin($"passcover_{countryKey}.png");

            openTex = LoadTextureSafe(openPath) ?? _defaultOpenTexture;
            coverTex = LoadTextureSafe(coverPath) ?? _defaultCoverTexture;
            GD.Print($"[Document2D]: Đã áp dụng phôi hộ chiếu quốc gia '{countryKey}' ({issuingCountry}).");
        }
        else
        {
            GD.Print($"[Document2D]: Quốc gia '{issuingCountry}' không có phôi riêng -> dùng phôi mặc định.");
        }

        if (_openSprite != null && openTex != null)
        {
            _openSprite.Texture = openTex;
            _openSprite.TextureFilter = TextureFilterEnum.Nearest;
        }

        if (_coverSprite != null && coverTex != null)
        {
            _coverSprite.Texture = coverTex;
            _coverSprite.TextureFilter = TextureFilterEnum.Nearest;
        }
    }

    private static string ResolveCountryAssetKey(string issuingCountry)
    {
        if (string.IsNullOrWhiteSpace(issuingCountry))
            return null;

        string normalized = issuingCountry.Trim().ToLowerInvariant();
        if (normalized.Contains("kuseropia")) return "kuseropia";
        if (normalized.Contains("sylvaria")) return "sylvaria";
        if (normalized.Contains("kusestan")) return "kusestan";
        if (normalized.Contains("khanate")) return "khanate";
        if (normalized.Contains("eldoria")) return "eldoria";
        if (normalized.Contains("othrys")) return "othrys";

        return null;
    }

    /// <summary>
    /// Chọn ảnh avatar fallback ổn định theo chủng tộc, giới tính và tên NPC khi NPC chưa có sprite riêng,
    /// đảm bảo ảnh trên Hộ chiếu luôn khớp 100% với nhân vật đứng quầy.
    /// </summary>
    public static string ResolveFallbackCharacterAvatar(string npcName, string gender, string species = null)
    {
        string normalizedSpecies = (species ?? "").Trim().ToLowerInvariant();
        bool isFemale = string.Equals(gender?.Trim(), "F", StringComparison.OrdinalIgnoreCase);

        string[] pool;
        if (normalizedSpecies.Contains("orc"))
        {
            pool = new[]
            {
                "res://Assets/Sprites/Characters/ragnar_bloodtusk_avatar.png"
            };
        }
        else if (normalizedSpecies.Contains("beast"))
        {
            pool = new[]
            {
                "res://Assets/Sprites/Characters/seraphina_swiftpaw_avatar.png"
            };
        }
        else if (normalizedSpecies.Contains("elf"))
        {
            pool = new[]
            {
                "res://Assets/Sprites/Characters/thalia_silverleaf_avatar.png",
                "res://Assets/Sprites/Characters/elowen_starweaver_avatar.png",
                "res://Assets/Sprites/Characters/lyra_vance_solis_avatar.png",
                "res://Assets/Sprites/Characters/elena_vasquez_avatar.png"
            };
        }
        else if (isFemale)
        {
            pool = new[]
            {
                "res://Assets/Sprites/Characters/nadia_al_mansoor_avatar.png",
                "res://Assets/Sprites/Characters/lila_moonwhisper_avatar.png"
            };
        }
        else
        {
            pool = new[]
            {
                "res://Assets/Sprites/Characters/arthur_pendelton_avatar.png",
                "res://Assets/Sprites/Characters/aleksei_volkov_avatar.png",
                "res://Assets/Sprites/Characters/viktor_morozov_avatar.png",
                "res://Assets/Sprites/Characters/marcus_sterling_avatar.png",
                "res://Assets/Sprites/Characters/julian_thorne_avatar.png"
            };
        }

        int hash = 0;
        if (!string.IsNullOrEmpty(npcName))
        {
            foreach (char c in npcName)
            {
                hash = (hash * 31 + c) & 0x7FFFFFFF;
            }
        }

        return pool[hash % pool.Length];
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

        GD.PrintErr($"[Document2D]: Không thể tải texture phôi hộ chiếu tại '{resPath}'.");
        return null;
    }

    public void SpawnAsCoverOnBooth(Vector2 startPos, Vector2 dropTargetPos)
    {
        Visible = true;
        GlobalPosition = startPos;
        Rotation = 0.0f;
        SetOpenState(false, animate: false);
        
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

    private void OnDocumentInput(Node viewport, InputEvent @event, long shapeIdx)
    {
        if (@event is InputEventMouseButton mouseEvent && mouseEvent.ButtonIndex == MouseButton.Left && mouseEvent.Pressed)
        {
            // Kiểm tra xung đột: Nếu đang kéo một giấy tờ khác thì chặn lại
            if (CurrentDraggedDocument != null && CurrentDraggedDocument != this)
                return;

            _dropTween?.Kill();
            _isDragging = true;
            CurrentDraggedDocument = this;
            _dragOffset = GlobalPosition - GetGlobalMousePosition();
            _dragFeel.BeginDrag(this);
            CreateTween().TweenProperty(this, "scale", Vector2.One * PaperDragFeel.LiftScaleMultiplier, 0.09f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

            // Đưa hộ chiếu lên trên cùng để không bị che khuất
            GetParent()?.MoveChild(this, GetParent().GetChildCount() - 1);

            // Chặn sự kiện click chuột không truyền xuyên thấu xuống các đối tượng nằm dưới
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Input(InputEvent @event)
    {
        // Bắt nhả chuột trái ở _Input để không bao giờ bị kẹt drag khi chuột trượt ra ngoài collider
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
            applyDeskGlideAndClamp: _isOpen,
            baseTargetScale: Vector2.One,
            targetRotation: _isOpen ? 0.0f : PaperDragFeel.GetRandomHandoverRotation()
        );

        if (!_isOpen)
        {
            DropToBoothTableAreaUnderMouse();
        }
    }

    public override void _Process(double delta)
    {
        if (_isDragging)
        {
            _dragFeel.UpdateDrag(this, GetGlobalMousePosition() + _dragOffset, delta);
            bool shouldBeOpen = PaperDragFeel.EvaluateExpandedWithHysteresis(GlobalPosition.X, _isOpen, _deskBoundaryX);
            if (shouldBeOpen != _isOpen)
            {
                SetOpenState(shouldBeOpen, animate: true);
            }
        }
    }

    private void DropToBoothTableAreaUnderMouse()
    {
        Vector2 mousePos = GetGlobalMousePosition();
        Vector2 finalDropPos = mousePos + new Vector2(0, _dropOffsetBelowMouse);
        
        if (_boothTableArea != null)
        {
            Rect2 tableBounds = GetAreaGlobalRect(_boothTableArea);
            if (tableBounds.Size != Vector2.Zero)
            {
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
                  
        _dropTween.Finished += () =>
        {
            if (Game.Core.GameManager.Instance != null &&
                Game.Core.GameManager.Instance.PlayerStampDecision != null)
            {
                Game.Core.GameManager.Instance.ReturnDocumentsToNPC();
            }
        };
    }

    private Rect2 GetAreaGlobalRect(Area2D area)
    {
        CollisionShape2D colShape = area.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
        if (colShape != null && colShape.Shape is RectangleShape2D rectShape)
        {
            Vector2 size = rectShape.Size * colShape.GlobalScale;
            Vector2 topLeft = colShape.GlobalPosition - (size * 0.5f);
            return new Rect2(topLeft, size);
        }
        return new Rect2();
    }

    private void SetOpenState(bool open, bool animate)
    {
        _isOpen = open;
        if (_openSprite != null) _openSprite.Visible = open;
        if (_coverSprite != null) _coverSprite.Visible = !open;
        
        foreach (Node child in GetChildren())
        {
            if (child is CanvasItem item && item != _openSprite && item != _coverSprite && item != _collisionShape)
            {
                item.Visible = open;
            }
        }
        
        if (open)
        {
            AddToGroup("passport");
            if (animate && _openSprite != null)
            {
                _openSprite.Scale = new Vector2(0.8f, 0.8f);
                Tween popTween = CreateTween();
                popTween.TweenProperty(_openSprite, "scale", Vector2.One, 0.15f)
                        .SetTrans(Tween.TransitionType.Back)
                        .SetEase(Tween.EaseType.Out);
            }
        }
        else
        {
            if (IsInGroup("passport")) RemoveFromGroup("passport");
        }
    }

    /// <summary>
    /// Xóa toàn bộ các vết mực đã đóng trên hộ chiếu khi kết thúc lượt của NPC
    /// </summary>
    public void ClearInkMarks()
    {
        foreach (Node child in GetChildren())
        {
            if (child is Sprite2D sprite && sprite != _openSprite && sprite != _coverSprite)
            {
                sprite.QueueFree();
            }
        }
        GD.Print("[Document2D]: Đã xóa sạch các vết mực cũ trên hộ chiếu!");
    }
}
