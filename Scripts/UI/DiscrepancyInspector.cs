namespace Game.UI;

using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core;
using Game.Levels;

/// <summary>
/// Chế độ "Highlight Discrepancies" theo phong cách Papers, Please:
/// - Nút đỏ góc dưới phải (! <-> X) thay cho nút placeholder.
/// - Khung nét đứt đỏ quanh màn hình + chữ "HIGHLIGHT DISCREPANCIES".
/// - Chọn 2 mục (trường giấy tờ, bảng ngày 2130-01-01, ảnh chân dung) -> nối nét chấm trắng +
///   so sánh tức thì: MATCHING DATA / DISCREPANCY DETECTED / NO CORRELATION.
/// - Không dùng popup thừa hay Confirm/Cancel. Chuột phải / Esc để bỏ chọn hoặc thoát.
/// </summary>
public partial class DiscrepancyInspector : Node2D
{
    public enum ReportResult { Match, Discrepancy, NoCorrelation }

    public static event Action<ReportResult, string> InspectionResolved;
    public static event Action<string> ActionChosen;
    public static bool IsInspectModeActive { get; private set; }

    private const string AssetDir = "res://Assets/Sprites/UI/Discrepancy/";
    private const string FontPath = "res://Assets/Fonts/fonts.ttf";

    [ExportGroup("Âm thanh (tùy chọn, kéo file .wav/.ogg)")]
    [Export] private AudioStream _sfxError;
    [Export] private AudioStream _sfxTerminal;
    [Export] private AudioStream _sfxMatch;
    [Export] private AudioStream _sfxSelect;

    [ExportGroup("Vị trí nút góc dưới phải")]
    [Export] private Vector2 _buttonSize = new Vector2(76, 76);
    [Export] private Vector2 _buttonMargin = new Vector2(12, 12);

    private class Target
    {
        public string Id;        // vd: "passport/NameLabel", "system/DateBoard", "npc/Portrait"
        public string Text;      // nội dung hiển thị (nếu là Label)
        public bool IsSprite;    // true nếu là ảnh/bảng ngày (không phủ nền đục che mất hình)
        public Node2D OwnerNode; // dùng để rung khi phát hiện lỗi
        public Rect2 Rect;       // vùng trong tọa độ local của DiscrepancyInspector
    }

    private static readonly string[] DocPaths =
    {
        "DocumentDeskArea/Document2D",
        "DocumentDeskArea/TrainTicket2D",
        "DocumentDeskArea/AsylumPaper2D",
        "DocumentDeskArea/DiplomaticAuth2D"
    };

    // Assets & UI
    private Font _pixelFont;
    private Texture2D _texIdle, _texHover, _texActive, _texActiveHover;
    private CanvasLayer _ui;
    private ColorRect _dim;
    private TextureButton _inspectButton;
    private Label _modeLabel;
    private Button _interrogateButton;
    private Label _toast;

    // State
    private bool _inspectMode;
    private Target _hovered;
    private Target _first;
    private Target _second;
    private object _lastNpcKey;

    private bool _hasResult;
    private ReportResult _result;
    private string _resultReason = "";
    private double _resultTimer;
    private float _scanY = -1f;

    public override void _Ready()
    {
        ZIndex = 200;
        TextureFilter = TextureFilterEnum.Nearest;

        _pixelFont = ResourceLoader.Exists(FontPath) ? GD.Load<Font>(FontPath) : ThemeDB.FallbackFont;
        _texIdle = Tex("btn_inspect_idle.png");
        _texHover = Tex("btn_inspect_hover.png");
        _texActive = Tex("btn_inspect_active.png");
        _texActiveHover = Tex("btn_inspect_active_hover.png");

        // Ẩn nút placeholder cũ ở góc dưới phải để dùng nút ! mới đúng vị trí đó
        var oldBtn = GetNodeOrNull<CanvasItem>("../Button (Placeholder)");
        if (oldBtn != null) oldBtn.Visible = false;

        BuildUi();
        SetInspectMode(false);
    }

    // =================================================================== UI
    private static Texture2D Tex(string name)
    {
        string path = AssetDir + name;
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    private static StyleBoxTexture MakeBox(string name)
    {
        var t = Tex(name);
        if (t == null) return null;
        var sb = new StyleBoxTexture { Texture = t };
        sb.SetTextureMarginAll(3);
        return sb;
    }

    private void BuildUi()
    {
        _ui = new CanvasLayer { Layer = 40 };
        AddChild(_ui);

        // Lớp tối nhẹ toàn màn hình (không chặn chuột)
        _dim = new ColorRect
        {
            Color = new Color(0.05f, 0.02f, 0.02f, 0.42f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false
        };
        _dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _ui.AddChild(_dim);

        // Nút đỏ ! / X góc dưới phải (giống Papers, Please)
        _inspectButton = new TextureButton
        {
            IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.Scale,
            TextureFilter = TextureFilterEnum.Nearest,
            TooltipText = "Highlight Discrepancies (Tab / D)"
        };
        _inspectButton.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        _inspectButton.OffsetLeft = -_buttonSize.X - _buttonMargin.X;
        _inspectButton.OffsetTop = -_buttonSize.Y - _buttonMargin.Y;
        _inspectButton.OffsetRight = -_buttonMargin.X;
        _inspectButton.OffsetBottom = -_buttonMargin.Y;
        _inspectButton.Pressed += () => SetInspectMode(!_inspectMode);
        _ui.AddChild(_inspectButton);

        // Chữ "HIGHLIGHT DISCREPANCIES" nằm sát bên trái nút X ở cạnh dưới
        _modeLabel = new Label
        {
            Text = "HIGHLIGHT DISCREPANCIES",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false
        };
        _modeLabel.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        _modeLabel.OffsetLeft = -520;
        _modeLabel.OffsetRight = _inspectButton.OffsetLeft - 14;
        _modeLabel.OffsetTop = -44;
        _modeLabel.OffsetBottom = -12;
        StyleLabel(_modeLabel, 22, new Color(0.84f, 0.27f, 0.22f));
        _ui.AddChild(_modeLabel);

        // Nút INTERROGATE nhỏ gọn ở quầy bên trái (chỉ hiện khi bắt trúng Discrepancy)
        _interrogateButton = new Button
        {
            Text = "INTERROGATE",
            Visible = false,
            TextureFilter = TextureFilterEnum.Nearest,
            CustomMinimumSize = new Vector2(180, 40)
        };
        _interrogateButton.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _interrogateButton.OffsetLeft = 36;
        _interrogateButton.OffsetTop = -170;
        _interrogateButton.OffsetRight = 216;
        _interrogateButton.OffsetBottom = -130;
        _interrogateButton.AddThemeFontOverride("font", _pixelFont);
        _interrogateButton.AddThemeFontSizeOverride("font_size", 18);
        _interrogateButton.AddThemeColorOverride("font_color", new Color(0.96f, 0.90f, 0.78f));
        var ibNorm = MakeBox("btn_interrogate.png");
        if (ibNorm != null)
        {
            _interrogateButton.AddThemeStyleboxOverride("normal", ibNorm);
            _interrogateButton.AddThemeStyleboxOverride("hover", MakeBox("btn_interrogate_hover.png"));
            _interrogateButton.AddThemeStyleboxOverride("pressed", ibNorm);
            _interrogateButton.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        }
        _interrogateButton.Pressed += OnInterrogatePressed;
        _ui.AddChild(_interrogateButton);

        // Toast phản hồi ngắn khi bấm Interrogate
        _toast = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1, 1, 1, 0)
        };
        _toast.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _toast.OffsetLeft = 36;
        _toast.OffsetRight = 460;
        _toast.OffsetTop = -215;
        _toast.OffsetBottom = -180;
        StyleLabel(_toast, 16, new Color(0.96f, 0.90f, 0.78f));
        _ui.AddChild(_toast);
    }

    private void StyleLabel(Label l, int size, Color color)
    {
        l.AddThemeFontOverride("font", _pixelFont);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        l.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.04f, 0.04f));
        l.AddThemeConstantOverride("outline_size", 5);
    }

    private void UpdateButtonTextures()
    {
        if (_inspectMode)
        {
            _inspectButton.TextureNormal = _texActive;
            _inspectButton.TextureHover = _texActiveHover ?? _texActive;
            _inspectButton.TexturePressed = _texActive;
        }
        else
        {
            _inspectButton.TextureNormal = _texIdle;
            _inspectButton.TextureHover = _texHover ?? _texIdle;
            _inspectButton.TexturePressed = _texActive ?? _texIdle;
        }
    }

    public override void _ExitTree()
    {
        IsInspectModeActive = false;
    }

    private void SetInspectMode(bool on)
    {
        _inspectMode = on;
        IsInspectModeActive = on;
        _first = null;
        _second = null;
        _hovered = null;
        _hasResult = false;
        _scanY = -1f;
        _dim.Visible = on;
        _modeLabel.Visible = on;
        _interrogateButton.Visible = false;
        UpdateButtonTextures();
        Input.SetDefaultCursorShape(on ? Input.CursorShape.Cross : Input.CursorShape.Arrow);
        QueueRedraw();
    }

    // =============================================================== Targets
    private List<Target> CollectTargets()
    {
        var list = new List<Target>();

        // 1. Bảng ngày hiện tại 2130-01-01 trên tường
        var dateBoard = GetNodeOrNull<Sprite2D>("../DocumentDeskArea/Sprite2D");
        if (dateBoard != null && dateBoard.IsVisibleInTree() && dateBoard.Texture != null)
        {
            list.Add(new Target
            {
                Id = "system/DateBoard",
                Text = GameManager.Instance?.CurrentGameDate ?? "2130-01-01",
                IsSprite = true,
                OwnerNode = dateBoard,
                Rect = SpriteRect(dateBoard)
            });
        }

        // 2. NPC đứng ở quầy (để so sánh ảnh mặt nếu cần)
        var npc = GetNodeOrNull<Sprite2D>("../TEST3");
        if (npc != null && npc.IsVisibleInTree() && npc.Texture != null)
        {
            Rect2 r = SpriteRect(npc);
            // Lấy phần đầu & vai của NPC trong khung kính
            var faceRect = new Rect2(r.Position + new Vector2(r.Size.X * 0.15f, r.Size.Y * 0.05f),
                                     new Vector2(r.Size.X * 0.70f, r.Size.Y * 0.55f));
            list.Add(new Target
            {
                Id = "npc/Portrait",
                Text = "NPC",
                IsSprite = true,
                OwnerNode = npc,
                Rect = faceRect
            });
        }

        // 3. Toàn bộ Label & Avatar đang hiển thị trên các giấy tờ đã mở
        foreach (string path in DocPaths)
        {
            var doc = GetNodeOrNull<Node2D>("../" + path);
            if (doc == null || !doc.IsVisibleInTree()) continue;
            string docKey = path.Contains("TrainTicket") ? "ticket"
                          : path.Contains("Asylum") ? "asylum"
                          : path.Contains("Diplomatic") ? "diplomat"
                          : "passport";

            foreach (var c in FindControls(doc))
            {
                if (!c.IsVisibleInTree()) continue;
                if (c is Label lbl && !string.IsNullOrWhiteSpace(lbl.Text))
                {
                    list.Add(new Target
                    {
                        Id = $"{docKey}/{lbl.Name}",
                        Text = lbl.Text.Trim(),
                        IsSprite = false,
                        OwnerNode = doc,
                        Rect = ControlRect(lbl)
                    });
                }
                else if (c is TextureRect tr && tr.Texture != null)
                {
                    list.Add(new Target
                    {
                        Id = $"{docKey}/{tr.Name}",
                        Text = "PHOTO",
                        IsSprite = true,
                        OwnerNode = doc,
                        Rect = ControlRect(tr)
                    });
                }
            }
        }

        return list;
    }

    private static IEnumerable<Control> FindControls(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is Label or TextureRect) yield return (Control)child;
            foreach (var sub in FindControls(child)) yield return sub;
        }
    }

    private Rect2 ControlRect(Control c)
    {
        var xf = c.GetGlobalTransform();
        Vector2 s = c.Size;
        var pts = new[] { Vector2.Zero, new Vector2(s.X, 0), s, new Vector2(0, s.Y) }
            .Select(p => ToLocal(xf * p)).ToArray();
        Vector2 min = pts[0], max = pts[0];
        foreach (var p in pts) { min = min.Min(p); max = max.Max(p); }
        return new Rect2(min, max - min);
    }

    private Rect2 SpriteRect(Sprite2D s)
    {
        var xf = s.GetGlobalTransform();
        Vector2 sz = s.Texture.GetSize();
        Vector2 tl = s.Centered ? -sz * 0.5f : Vector2.Zero;
        var pts = new[] { tl, tl + new Vector2(sz.X, 0), tl + sz, tl + new Vector2(0, sz.Y) }
            .Select(p => ToLocal(xf * p)).ToArray();
        Vector2 min = pts[0], max = pts[0];
        foreach (var p in pts) { min = min.Min(p); max = max.Max(p); }
        return new Rect2(min, max - min);
    }

    // ================================================================= Input
    public override void _Process(double delta)
    {
        var gm = GameManager.Instance;
        object npcKey = gm?.CurrentPassport;
        if (!ReferenceEquals(npcKey, _lastNpcKey))
        {
            _lastNpcKey = npcKey;
            if (_inspectMode) SetInspectMode(false);
        }

        if (!_inspectMode) return;

        if (_hasResult) _resultTimer += delta;

        Vector2 mouse = GetLocalMousePosition();
        var targets = CollectTargets();
        _hovered = targets.LastOrDefault(t => t.Rect.Grow(4).HasPoint(mouse));

        // Cập nhật tọa độ mới nhất cho _first / _second nếu giấy tờ vừa rung
        if (_first != null) _first = targets.FirstOrDefault(t => t.Id == _first.Id) ?? _first;
        if (_second != null) _second = targets.FirstOrDefault(t => t.Id == _second.Id) ?? _second;

        QueueRedraw();
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode is Key.D or Key.Tab)
            {
                SetInspectMode(!_inspectMode);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode == Key.Escape && _inspectMode)
            {
                CancelOrExit();
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (!_inspectMode) return;
        if (@event is not InputEventMouseButton mb) return;
        if (GetViewport().GuiGetHoveredControl() != null) return; // đang bấm nút ! / X / INTERROGATE

        if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
        {
            CancelOrExit();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mb.ButtonIndex == MouseButton.Left)
        {
            GetViewport().SetInputAsHandled(); // chặn kéo giấy tờ khi đang Inspect
            if (!mb.Pressed) return;

            if (_hovered == null)
            {
                // Bấm ra vùng trống khi đang hiện kết quả -> xóa kết quả để chọn cặp mới
                if (_hasResult) ClearSelection();
                return;
            }

            // Nếu đã có kết quả trước đó, bấm tiếp sẽ bắt đầu chọn cặp mới
            if (_hasResult) ClearSelection();

            if (_first == null)
            {
                _first = _hovered;
                Play(_sfxSelect);
            }
            else if (_first.Id == _hovered.Id)
            {
                _first = null; // bấm lại để bỏ chọn
                Play(_sfxSelect);
            }
            else
            {
                _second = _hovered;
                ResolvePair(_first, _second);
            }
            QueueRedraw();
        }
    }

    private void ClearSelection()
    {
        _first = null;
        _second = null;
        _hasResult = false;
        _interrogateButton.Visible = false;
    }

    private void CancelOrExit()
    {
        if (_first != null || _hasResult) ClearSelection();
        else SetInspectMode(false);
        QueueRedraw();
    }

    // =============================================================== Compare
    private void ResolvePair(Target a, Target b)
    {
        var (res, reason) = CompareTargets(a, b);
        _result = res;
        _resultReason = reason;
        _hasResult = true;
        _resultTimer = 0;

        RunScanSweep();

        if (res == ReportResult.Discrepancy)
        {
            Play(_sfxError);
            Play(_sfxTerminal);
            ShakeOwner(a.OwnerNode);
            if (b.OwnerNode != a.OwnerNode) ShakeOwner(b.OwnerNode);
            NpcRecoil();
            _interrogateButton.Visible = true;
        }
        else if (res == ReportResult.Match)
        {
            Play(_sfxMatch);
            _interrogateButton.Visible = false;
        }
        else
        {
            _interrogateButton.Visible = false;
        }

        InspectionResolved?.Invoke(res, reason);
    }

    private static (ReportResult, string) CompareTargets(Target a, Target b)
    {
        var gm = GameManager.Instance;
        var ids = new HashSet<string> { a.Id, b.Id };
        string normA = (a.Text ?? "").Trim().ToUpperInvariant();
        string normB = (b.Text ?? "").Trim().ToUpperInvariant();

        // 1. So sánh Tên giữa 2 giấy tờ bất kỳ
        var nameIds = new HashSet<string>
        {
            "passport/NameLabel", "ticket/PassengerNameLabel",
            "asylum/LblApplicantName", "diplomat/LblDiplomatName"
        };
        if (nameIds.Contains(a.Id) && nameIds.Contains(b.Id))
        {
            return normA == normB
                ? (ReportResult.Match, "MATCHING DATA")
                : (ReportResult.Discrepancy, "NAME MISMATCH");
        }

        // 2. So sánh Document ID giữa 2 giấy tờ (và kiểm tra ID nhân bản ở Day 12)
        var idFields = new HashSet<string>
        {
            "passport/IdLabel", "ticket/DocumentIdLabel",
            "asylum/LblDocumentId", "diplomat/LblDocumentId"
        };
        if (idFields.Contains(a.Id) && idFields.Contains(b.Id))
        {
            if (LateGameDayLevel.CurrentNpcHasClonedId)
                return (ReportResult.Discrepancy, $"CLONED ID (USED BY {LateGameDayLevel.CurrentNpcClonedIdSource.ToUpperInvariant()})");
            return normA == normB
                ? (ReportResult.Match, "MATCHING DATA")
                : (ReportResult.Discrepancy, "DOCUMENT ID MISMATCH");
        }

        // 3. So sánh Ảnh chân dung (Avatar trên Hộ chiếu <-> NPC đứng quầy)
        if (ids.Contains("passport/AvatarRect") && ids.Contains("npc/Portrait"))
        {
            return LateGameDayLevel.CurrentNpcHasFaceMismatch
                ? (ReportResult.Discrepancy, "PHOTO MISMATCH")
                : (ReportResult.Match, "MATCHING DATA");
        }

        // 4. So sánh Ngày trên giấy tờ với Bảng ngày hiện tại
        if (ids.Contains("system/DateBoard"))
        {
            Target other = a.Id == "system/DateBoard" ? b : a;
            DateTime.TryParse(gm?.CurrentGameDate ?? "2130-01-01", out var today);

            if (other.Id == "passport/ExpiryLabel" && DateTime.TryParse(other.Text, out var exp))
            {
                return exp < today
                    ? (ReportResult.Discrepancy, "PASSPORT EXPIRED")
                    : (ReportResult.Match, "MATCHING DATA");
            }
            if (other.Id == "ticket/TravelDateLabel" && DateTime.TryParse(other.Text, out var travel))
            {
                if (travel.Date > today.Date) return (ReportResult.Discrepancy, "TRAVEL DATE > CURRENT DATE");
                if (travel.Date < today.Date) return (ReportResult.Discrepancy, "TRAVEL DATE < CURRENT DATE");
                return (ReportResult.Match, "MATCHING DATA");
            }
            if ((other.Id == "asylum/LblExpiryDate" || other.Id == "diplomat/LblExpiryDate")
                && DateTime.TryParse(other.Text, out var docExp))
            {
                return docExp < today
                    ? (ReportResult.Discrepancy, "DOCUMENT EXPIRED")
                    : (ReportResult.Match, "MATCHING DATA");
            }
            if ((other.Id == "asylum/LblIssueDate" || other.Id == "diplomat/LblIssueDate")
                && DateTime.TryParse(other.Text, out var issueDate))
            {
                return issueDate.Date > today.Date
                    ? (ReportResult.Discrepancy, "ISSUE DATE > CURRENT DATE")
                    : (ReportResult.Match, "MATCHING DATA");
            }
            if (other.Id == "passport/DobLabel" && gm?.CurrentDiplomatAuth != null
                && DateTime.TryParse(other.Text, out var dob))
            {
                int age = today.Year - dob.Year;
                if (dob.Date > today.AddYears(-age)) age--;
                return age < 25
                    ? (ReportResult.Discrepancy, $"DIPLOMAT UNDERAGE ({age} YRS)")
                    : (ReportResult.Match, "MATCHING DATA");
            }
        }

        // 4b. So sánh Ngày cấp <-> Ngày hết hạn trên cùng giấy phụ
        if ((ids.Contains("asylum/LblIssueDate") && ids.Contains("asylum/LblExpiryDate")) ||
            (ids.Contains("diplomat/LblIssueDate") && ids.Contains("diplomat/LblExpiryDate")))
        {
            string issTxt = a.Id.Contains("Issue") ? a.Text : b.Text;
            string expTxt = a.Id.Contains("Expiry") ? a.Text : b.Text;
            if (DateTime.TryParse(issTxt, out var iss) && DateTime.TryParse(expTxt, out var exp))
            {
                return iss > exp
                    ? (ReportResult.Discrepancy, "ISSUE DATE > EXPIRY DATE")
                    : (ReportResult.Match, "MATCHING DATA");
            }
        }

        // 4c. So sánh Ngày sinh <-> Chức vụ Ngoại giao (kiểm tra tuổi >= 25)
        if (ids.Contains("passport/DobLabel") && ids.Contains("diplomat/LblMissionRank"))
        {
            string dobTxt = a.Id == "passport/DobLabel" ? a.Text : b.Text;
            if (DateTime.TryParse(dobTxt, out var dob) && DateTime.TryParse(gm?.CurrentGameDate ?? "2130-01-01", out var today))
            {
                int age = today.Year - dob.Year;
                if (dob.Date > today.AddYears(-age)) age--;
                return age < 25
                    ? (ReportResult.Discrepancy, $"DIPLOMAT UNDERAGE ({age} YRS)")
                    : (ReportResult.Match, "MATCHING DATA");
            }
        }

        // 4d. So sánh Chủng tộc Hộ chiếu <-> Mã vân tay Đơn tị nạn
        if (ids.Contains("passport/SpeciesLabel") && ids.Contains("asylum/LblFingerprintId"))
        {
            string sp = (a.Id == "passport/SpeciesLabel" ? normA : normB).Replace("SPECIES:", "").Trim().ToLowerInvariant();
            string fp = a.Id == "asylum/LblFingerprintId" ? normA : normB;
            string expected = sp switch { "human" => "FP_HUMAN_", "elf" => "FP_ELF_", "orc" => "FP_ORC_", "beastman" => "FP_BEAST_", _ => "" };
            if (!string.IsNullOrEmpty(expected))
                return fp.StartsWith(expected) ? (ReportResult.Match, "MATCHING DATA") : (ReportResult.Discrepancy, "FINGERPRINT SPECIES MISMATCH");
        }

        // 4e. So sánh Quốc gia Hộ chiếu <-> Mã con dấu Ngoại giao / Document ID
        if (ids.Contains("passport/CountryLabel") && (ids.Contains("diplomat/LblOfficialSealCode") || ids.Contains("passport/IdLabel")))
        {
            string country = a.Id == "passport/CountryLabel" ? normA : normB;
            string code = a.Id == "passport/CountryLabel" ? normB : normA;
            string expectedPrefix = country.Contains("KUSEROPIA") ? "KUP"
                                  : country.Contains("KUSESTAN") ? "KUS"
                                  : country.Contains("ELDORIA") ? "ELD"
                                  : country.Contains("KHANATE") ? "KHA"
                                  : country.Contains("OTHRYS") ? "OTH"
                                  : country.Contains("SYLVARIA") ? "SYL" : "";
            if (!string.IsNullOrEmpty(expectedPrefix))
            {
                bool ok = ids.Contains("diplomat/LblOfficialSealCode")
                    ? code.Contains($"MOFA-{expectedPrefix}-")
                    : code.Contains($"{expectedPrefix}-");
                return ok
                    ? (ReportResult.Match, "MATCHING DATA")
                    : (ReportResult.Discrepancy, ids.Contains("diplomat/LblOfficialSealCode") ? "SEAL CODE MISMATCH" : "ID PREFIX MISMATCH");
            }
        }

        // 5. So sánh Quốc gia Hộ chiếu <-> Cơ quan cấp Ngoại giao
        if (ids.Contains("passport/CountryLabel") && ids.Contains("diplomat/LblIssuingAuthority"))
        {
            string country = a.Id == "passport/CountryLabel" ? normA : normB;
            string auth = a.Id == "diplomat/LblIssuingAuthority" ? normA : normB;
            return !string.IsNullOrEmpty(country) && auth.Contains(country)
                ? (ReportResult.Match, "MATCHING DATA")
                : (ReportResult.Discrepancy, "ISSUING AUTHORITY MISMATCH");
        }

        // 6. So sánh Hạn Hộ chiếu <-> Ngày đi tàu (nếu vé đi sau ngày hộ chiếu hết hạn)
        if (ids.Contains("passport/ExpiryLabel") && ids.Contains("ticket/TravelDateLabel"))
        {
            string expTxt = a.Id == "passport/ExpiryLabel" ? a.Text : b.Text;
            string trvTxt = a.Id == "ticket/TravelDateLabel" ? a.Text : b.Text;
            if (DateTime.TryParse(expTxt, out var exp) && DateTime.TryParse(trvTxt, out var trv))
            {
                return trv > exp
                    ? (ReportResult.Discrepancy, "PASSPORT EXPIRES BEFORE TRAVEL")
                    : (ReportResult.Match, "MATCHING DATA");
            }
        }

        return (ReportResult.NoCorrelation, "NO CORRELATION");
    }

    // ================================================================== Draw
    public override void _Draw()
    {
        if (!_inspectMode) return;

        Vector2 vp = GetViewportRect().Size;

        // 1. Viền nét đứt màu đỏ gạch quanh khung làm việc (đúng phong cách Papers, Please)
        DrawDashedRect(new Rect2(14, 14, vp.X - 28, vp.Y - 28), new Color(0.78f, 0.24f, 0.20f, 0.85f), 2f, 6f);

        // 2. Đường scanline đỏ quét nhanh khi vừa kiểm tra
        if (_scanY >= 0f)
        {
            DrawRect(new Rect2(16, _scanY - 4, vp.X - 32, 8), new Color(0.85f, 0.25f, 0.22f, 0.28f), true);
            DrawLine(new Vector2(16, _scanY), new Vector2(vp.X - 16, _scanY), new Color(1f, 0.45f, 0.40f, 0.75f), 2f);
        }

        // 3. Khung hover (có đường gióng mảnh màu trắng kiểu Papers, Please)
        if (_hovered != null && _hovered.Id != _first?.Id && _hovered.Id != _second?.Id)
        {
            DrawTargetHighlight(_hovered, isSelected: false, accent: new Color(0.94f, 0.90f, 0.82f));
        }

        // 4. Mục đã chọn 1 & 2
        bool blinkOn = !_hasResult || _result != ReportResult.Discrepancy || ((int)(_resultTimer * 7)) % 2 == 0;
        Color stateColor = !_hasResult ? new Color(0.95f, 0.90f, 0.78f) : _result switch
        {
            ReportResult.Discrepancy => new Color(0.86f, 0.26f, 0.22f),
            ReportResult.Match => new Color(0.95f, 0.91f, 0.82f),
            _ => new Color(0.62f, 0.59f, 0.54f)
        };

        if (_first != null && blinkOn) DrawTargetHighlight(_first, isSelected: true, accent: stateColor);
        if (_second != null && blinkOn) DrawTargetHighlight(_second, isSelected: true, accent: stateColor);

        // 5. Đường chấm trắng nối 2 mục + chữ kết quả ngay giữa đường nối
        if (_first != null && _second != null)
        {
            Vector2 p1 = _first.Rect.GetCenter();
            Vector2 p2 = _second.Rect.GetCenter();
            DrawDottedLine(p1, p2, stateColor, 3f, 7f);

            if (_hasResult)
            {
                Vector2 mid = (p1 + p2) * 0.5f;
                mid.X = Mathf.Clamp(mid.X, 180, vp.X - 180);
                mid.Y = Mathf.Clamp(mid.Y, 90, vp.Y - 120);

                string title = _result switch
                {
                    ReportResult.Discrepancy => "DISCREPANCY DETECTED",
                    ReportResult.Match => "MATCHING DATA",
                    _ => "NO CORRELATION"
                };

                DrawPixelTag(mid, title, stateColor, 20);
                if (_result == ReportResult.Discrepancy && !string.IsNullOrEmpty(_resultReason))
                {
                    DrawPixelTag(mid + new Vector2(0, 26), _resultReason, new Color(0.96f, 0.88f, 0.76f), 14);
                }
            }
        }
    }

    private void DrawTargetHighlight(Target t, bool isSelected, Color accent)
    {
        Rect2 r = t.Rect.Grow(4);
        Color darkBorder = new Color(0.14f, 0.08f, 0.07f);

        if (!t.IsSprite)
        {
            // Hộp kem nổi bật giống tag "1982.12.07" của Papers, Please
            Color fill = isSelected && _hasResult && _result == ReportResult.Discrepancy
                ? new Color(0.96f, 0.86f, 0.82f)
                : new Color(0.94f, 0.90f, 0.81f);
            DrawRect(r.Grow(2), darkBorder, true);
            DrawRect(r, fill, true);
            DrawRect(r, accent, false, 2f);

            Color txtCol = isSelected && _hasResult && _result == ReportResult.Discrepancy
                ? new Color(0.72f, 0.14f, 0.14f)
                : new Color(0.18f, 0.11f, 0.09f);
            int fontSize = Mathf.Clamp((int)(t.Rect.Size.Y * 0.72f), 11, 20);
            Vector2 pos = new Vector2(r.Position.X + 4, r.Position.Y + r.Size.Y * 0.5f + fontSize * 0.35f);
            DrawString(_pixelFont, pos, t.Text, HorizontalAlignment.Left, r.Size.X - 6, fontSize, txtCol);
        }
        else
        {
            // Với ảnh / bảng ngày: chỉ vẽ viền sáng + nền mờ để không che hình
            DrawRect(r, new Color(accent, 0.16f), true);
            DrawRect(r.Grow(2), darkBorder, false, 3f);
            DrawRect(r, accent, false, 2f);
        }

        // Đường gióng trắng mảnh khi hover (tinh tế như ảnh tham khảo 3)
        if (!isSelected)
        {
            Color guide = new Color(0.96f, 0.94f, 0.88f, 0.45f);
            float g = 18f;
            DrawLine(new Vector2(r.Position.X - g, r.Position.Y), new Vector2(r.Position.X, r.Position.Y), guide, 1f);
            DrawLine(new Vector2(r.End.X, r.Position.Y), new Vector2(r.End.X + g, r.Position.Y), guide, 1f);
            DrawLine(new Vector2(r.Position.X, r.Position.Y - g), new Vector2(r.Position.X, r.Position.Y), guide, 1f);
            DrawLine(new Vector2(r.Position.X, r.End.Y), new Vector2(r.Position.X, r.End.Y + g), guide, 1f);
        }
    }

    private void DrawPixelTag(Vector2 center, string text, Color color, int size)
    {
        Vector2 sz = _pixelFont.GetStringSize(text, HorizontalAlignment.Center, -1, size);
        Vector2 pos = new Vector2(center.X - sz.X * 0.5f, center.Y + sz.Y * 0.32f);
        Rect2 bg = new Rect2(center.X - sz.X * 0.5f - 8, center.Y - sz.Y * 0.5f - 2, sz.X + 16, sz.Y + 6);
        DrawRect(bg, new Color(0.08f, 0.04f, 0.04f, 0.82f), true);
        DrawString(_pixelFont, pos + new Vector2(2, 2), text, HorizontalAlignment.Left, -1, size, new Color(0.06f, 0.03f, 0.03f));
        DrawString(_pixelFont, pos, text, HorizontalAlignment.Left, -1, size, color);
    }

    private void DrawDottedLine(Vector2 from, Vector2 to, Color color, float dotSize, float step)
    {
        float dist = from.DistanceTo(to);
        if (dist < 1f) return;
        Vector2 dir = (to - from) / dist;
        for (float d = 0; d <= dist; d += step)
        {
            Vector2 p = from + dir * d;
            DrawRect(new Rect2(p - Vector2.One * (dotSize * 0.5f + 1f), Vector2.One * (dotSize + 2f)), new Color(0.08f, 0.04f, 0.04f, 0.7f), true);
            DrawRect(new Rect2(p - Vector2.One * (dotSize * 0.5f), Vector2.One * dotSize), color, true);
        }
    }

    private void DrawDashedRect(Rect2 r, Color c, float width, float dash)
    {
        Vector2 tl = r.Position, tr = new(r.End.X, r.Position.Y), br = r.End, bl = new(r.Position.X, r.End.Y);
        DrawDashedLine(tl, tr, c, width, dash);
        DrawDashedLine(tr, br, c, width, dash);
        DrawDashedLine(br, bl, c, width, dash);
        DrawDashedLine(bl, tl, c, width, dash);
    }

    // =============================================================== Effects
    private void RunScanSweep()
    {
        _scanY = 20f;
        var tw = CreateTween();
        tw.TweenMethod(Callable.From<float>(y => { _scanY = y; QueueRedraw(); }), 20f, GetViewportRect().Size.Y - 20f, 0.22f);
        tw.TweenCallback(Callable.From(() => { _scanY = -1f; QueueRedraw(); }));
    }

    private void ShakeOwner(Node2D node)
    {
        if (node == null || node.Name == "Sprite2D" || node.Name == "TEST3") return;
        Vector2 origin = node.Position;
        var tw = CreateTween();
        for (int i = 0; i < 4; i++)
            tw.TweenProperty(node, "position", origin + new Vector2((i % 2 == 0 ? 1 : -1) * 4f, 0), 0.035f);
        tw.TweenProperty(node, "position", origin, 0.035f);
    }

    private void NpcRecoil()
    {
        var npc = GetNodeOrNull<Node2D>("../TEST3");
        if (npc == null || !npc.Visible) return;
        Vector2 origin = npc.Position;
        var tw = CreateTween();
        tw.TweenProperty(npc, "position", origin + new Vector2(-12, 0), 0.08f);
        tw.TweenInterval(0.22f);
        tw.TweenProperty(npc, "position", origin, 0.18f);
    }

    private void OnInterrogatePressed()
    {
        ActionChosen?.Invoke("Interrogate");
        string reason = string.IsNullOrEmpty(_resultReason) ? "DISCREPANCY" : _resultReason;
        _toast.Text = $"[INTERROGATE]: {reason}";
        var tw = CreateTween();
        tw.TweenProperty(_toast, "modulate:a", 1f, 0.1f);
        tw.TweenInterval(2.0f);
        tw.TweenProperty(_toast, "modulate:a", 0f, 0.4f);
        SetInspectMode(false);
    }

    private void Play(AudioStream s)
    {
        if (s == null) return;
        var p = new AudioStreamPlayer { Stream = s };
        AddChild(p);
        p.Finished += p.QueueFree;
        p.Play();
    }
}
