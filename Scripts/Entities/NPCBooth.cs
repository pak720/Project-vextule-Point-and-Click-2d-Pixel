namespace Game.Entities;

using Godot;
using System;
using Game.Core;

public partial class NPCBooth : Sprite2D
{
    [ExportGroup("Cấu hình tọa độ di chuyển")]
    [Export] private Vector2 _startPosition = new Vector2(-300.0f, 750.0f);
    [Export] private Vector2 _targetPosition = new Vector2(-300.0f, 469.0f);
    [Export] private float _walkDuration = 1.8f;

    [ExportGroup("Khoảng cách rời quầy")]
    [Export] private float _exitDistance = 1200.0f;
    [Export] private float _exitDuration = 1.8f;

    [ExportGroup("Cấu hình hiệu ứng nhấp nhô (Bobbing)")]
    [Export] private float _stepDuration = 0.2f;
    [Export] private float _bobHeight = 6.0f;
    [Export] private float _squishMultiplier = 0.95f;

    [ExportGroup("Tài liệu bàn giao")]
    [Export] private Document2D _passportDocument;
    [Export] private TrainTicket2D _trainTicketDocument;
    [Export] private AsylumPaper2D _asylumPaperDocument;
    [Export] private DiplomaticAuth2D _diplomaticAuthDocument;
    [Export] private Vector2 _boothTableDropPosition = new Vector2(520.0f, 620.0f);

    private bool _isWalking = false;
    private Vector2 _originalScale;
    private float _referenceVisualHeight = 0.0f;
    private float _referenceAspectScaleRatio = 1.0f;
    private Tween _activeMoveTween;
    private Tween _activeBobbingTween;

    public override void _Ready()
    {
        EnsureScaleBaselineInitialized();
        Position = _startPosition;
        FlipH = false;

        if (_passportDocument == null)
            _passportDocument = GetNodeOrNull<Document2D>("../DocumentDeskArea/Document2D");

        if (_trainTicketDocument == null)
            _trainTicketDocument = GetNodeOrNull<TrainTicket2D>("../DocumentDeskArea/TrainTicket2D");
            
        if (_asylumPaperDocument == null)
            _asylumPaperDocument = GetNodeOrNull<AsylumPaper2D>("../DocumentDeskArea/AsylumPaper2D");

        if (_diplomaticAuthDocument == null)
            _diplomaticAuthDocument = GetNodeOrNull<DiplomaticAuth2D>("../DocumentDeskArea/DiplomaticAuth2D");
    }

    private void EnsureScaleBaselineInitialized()
    {
        if (_referenceVisualHeight > 0.0f)
            return;

        _originalScale = Scale;
        if (Scale.Y > 0.0001f)
        {
            _referenceAspectScaleRatio = Scale.X / Scale.Y;
        }
        if (Texture != null && Texture.GetHeight() > 0)
        {
            _referenceVisualHeight = Texture.GetHeight() * Scale.Y;
        }
    }

    /// <summary>
    /// Thay đổi ảnh NPC đứng quầy và tự động chuẩn hóa kích thước theo chiều cao quầy chuẩn
    /// để các nhân vật có độ phân giải ảnh khác nhau (như Seraphina, Lila) không bị hụt chân hoặc lệch khung.
    /// </summary>
    public void SetCharacterTexture(Texture2D texture)
    {
        EnsureScaleBaselineInitialized();
        Texture = texture;

        if (texture != null && texture.GetHeight() > 0 && _referenceVisualHeight > 0.0f)
        {
            float normalizedScaleY = _referenceVisualHeight / texture.GetHeight();
            float normalizedScaleX = normalizedScaleY * _referenceAspectScaleRatio;
            _originalScale = new Vector2(normalizedScaleX, normalizedScaleY);
            Scale = _originalScale;
        }
    }

    /// <summary>
    /// Điều chỉnh tốc độ đi vào / rời quầy của NPC theo nhịp độ từng ngày (Day 4, Day 5 nhanh hơn).
    /// </summary>
    public void SetWalkTiming(float walkDuration, float exitDuration)
    {
        if (walkDuration > 0.2f) _walkDuration = walkDuration;
        if (exitDuration > 0.2f) _exitDuration = exitDuration;
    }

    public void StartWalkingWithBobbing()
    {
        KillAllTweens();
        _isWalking = true;
        Position = _startPosition;
        Scale = _originalScale;
        FlipH = false;

        GD.Print($"[NPCBooth]: '{Name}' bước vào quầy...");

        _activeMoveTween = CreateTween();
        _activeMoveTween.SetParallel(true);
        _activeMoveTween.TweenProperty(this, "position:x", _targetPosition.X, _walkDuration);
        _activeMoveTween.TweenProperty(this, "position:y", _targetPosition.Y, _walkDuration)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);

        _activeBobbingTween = CreateTween();
        int totalSteps = Math.Max(1, (int)(_walkDuration / (_stepDuration * 2)));
        _activeBobbingTween.SetLoops(totalSteps);
        _activeBobbingTween.TweenProperty(this, "position:y", -_bobHeight, _stepDuration).AsRelative().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _activeBobbingTween.Parallel().TweenProperty(this, "scale:y", _originalScale.Y * _squishMultiplier, _stepDuration);
        _activeBobbingTween.TweenProperty(this, "position:y", _bobHeight, _stepDuration).AsRelative().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        _activeBobbingTween.Parallel().TweenProperty(this, "scale:y", _originalScale.Y, _stepDuration);

        _activeMoveTween.Finished += () =>
        {
            KillAllTweens();
            Position = _targetPosition;
            Scale = _originalScale;
            _isWalking = false;
            OnNPCArrivedAtBooth();
        };
    }

    private void OnNPCArrivedAtBooth()
    {
        // 1. CHỈ HIỆN HỘ CHIẾU NẾU CÓ DỮ LIỆU
        if (_passportDocument != null)
        {
            if (GameManager.Instance?.CurrentPassport != null)
            {
                _passportDocument.Visible = true;
                _passportDocument.Scale = new Vector2(1.0f, 1.0f); // KHÔI PHỤC KÍCH THƯỚC (QUAN TRỌNG)

                Vector2 passStartPos = new Vector2(_boothTableDropPosition.X - 80.0f, _boothTableDropPosition.Y - 60.0f);
                _passportDocument.SpawnAsCoverOnBooth(passStartPos, _boothTableDropPosition);
            }
            else
            {
                _passportDocument.Visible = false;
            }
        }

        // 2. CHỈ HIỆN VÉ TÀU NẾU CÓ DỮ LIỆU
        if (_trainTicketDocument != null)
        {
            if (GameManager.Instance?.CurrentTicket != null)
            {
                _trainTicketDocument.Visible = true;
                _trainTicketDocument.Scale = new Vector2(1.0f, 1.0f); // Khôi phục kích thước dự phòng

                Vector2 ticketDropPos = _boothTableDropPosition + new Vector2(50.0f, 15.0f);
                Vector2 ticketStartPos = new Vector2(ticketDropPos.X - 80.0f, ticketDropPos.Y - 60.0f);
                _trainTicketDocument.SpawnAsSmallOnBooth(ticketStartPos, ticketDropPos);
            }
            else
            {
                _trainTicketDocument.Visible = false;
            }
        }
        
        // 3. CHỈ HIỆN ĐƠN TỊ NẠN NẾU CÓ DỮ LIỆU
        if (_asylumPaperDocument != null)
        {
            if (GameManager.Instance?.CurrentAsylumPaper != null)
            {
                _asylumPaperDocument.Visible = true;
                _asylumPaperDocument.Scale = new Vector2(1.0f, 1.0f);

                Vector2 asylumDropPos = _boothTableDropPosition + new Vector2(-40.0f, 30.0f);
                Vector2 asylumStartPos = new Vector2(asylumDropPos.X - 80.0f, asylumDropPos.Y - 60.0f);
                _asylumPaperDocument.SpawnAsSmallOnBooth(asylumStartPos, asylumDropPos);
            }
            else
            {
                _asylumPaperDocument.Visible = false;
            }
        }

        // 4. CHỈ HIỆN GIẤY ỦY QUYỀN NGOẠI GIAO NẾU CÓ DỮ LIỆU
        if (_diplomaticAuthDocument != null)
        {
            if (GameManager.Instance?.CurrentDiplomatAuth != null)
            {
                _diplomaticAuthDocument.Visible = true;
                _diplomaticAuthDocument.Scale = new Vector2(1.0f, 1.0f);

                Vector2 dipDropPos = _boothTableDropPosition + new Vector2(-45.0f, 20.0f);
                Vector2 dipStartPos = new Vector2(dipDropPos.X - 80.0f, dipDropPos.Y - 60.0f);
                _diplomaticAuthDocument.SpawnAsSmallOnBooth(dipStartPos, dipDropPos);
            }
            else
            {
                _diplomaticAuthDocument.Visible = false;
            }
        }
    }

    /// <summary>
    /// Thu hồi tài liệu trên bàn rồi kích hoạt rời quầy theo phán quyết
    /// </summary>
    public void TakeDocumentsAndExit(bool isApproved)
    {
        if (GameManager.Instance?.PlayerStampDecision.HasValue == true)
        {
            isApproved = GameManager.Instance.PlayerStampDecision.Value;
        }

        KillAllTweens();

        Vector2 handoverTarget = new Vector2(Position.X, Position.Y + 80.0f);
        bool hasVisibleDocument =
            (_passportDocument != null && _passportDocument.Visible) ||
            (_trainTicketDocument != null && _trainTicketDocument.Visible) ||
            (_asylumPaperDocument != null && _asylumPaperDocument.Visible) ||
            (_diplomaticAuthDocument != null && _diplomaticAuthDocument.Visible);

        if (!hasVisibleDocument)
        {
            ExitBooth(isApproved);
            return;
        }

        Tween docTween = CreateTween();
        docTween.SetParallel(true);

        if (_passportDocument != null && _passportDocument.Visible)
        {
            docTween.TweenProperty(_passportDocument, "global_position", handoverTarget, 0.35f);
            docTween.TweenProperty(_passportDocument, "scale", Vector2.Zero, 0.35f);
        }

        if (_trainTicketDocument != null && _trainTicketDocument.Visible)
        {
            docTween.TweenProperty(_trainTicketDocument, "global_position", handoverTarget, 0.35f);
            docTween.TweenProperty(_trainTicketDocument, "scale", Vector2.Zero, 0.35f);
        }
        
        if (_asylumPaperDocument != null && _asylumPaperDocument.Visible)
        {
            docTween.TweenProperty(_asylumPaperDocument, "global_position", handoverTarget, 0.35f);
            docTween.TweenProperty(_asylumPaperDocument, "scale", Vector2.Zero, 0.35f);
        }

        if (_diplomaticAuthDocument != null && _diplomaticAuthDocument.Visible)
        {
            docTween.TweenProperty(_diplomaticAuthDocument, "global_position", handoverTarget, 0.35f);
            docTween.TweenProperty(_diplomaticAuthDocument, "scale", Vector2.Zero, 0.35f);
        }

        bool finalApproved = isApproved;
        docTween.Finished += () =>
        {
            if (_passportDocument != null)
            {
                _passportDocument.Visible = false;
                _passportDocument.ClearInkMarks();
            }

            if (_trainTicketDocument != null)
            {
                _trainTicketDocument.Visible = false;
            }
            
            if (_asylumPaperDocument != null)
            {
                _asylumPaperDocument.Visible = false;
            }

            if (_diplomaticAuthDocument != null)
            {
                _diplomaticAuthDocument.Visible = false;
            }

            ExitBooth(finalApproved);
        };
    }

    /// <summary>
    /// NPC đi sang phải nếu Approve (+), đi sang trái nếu Denied (-)
    /// </summary>
    public void ExitBooth(bool isApproved)
    {
        if (GameManager.Instance?.PlayerStampDecision.HasValue == true)
        {
            isApproved = GameManager.Instance.PlayerStampDecision.Value;
        }

        KillAllTweens();
        _isWalking = true;

        float direction = isApproved ? 1.0f : -1.0f;
        FlipH = !isApproved; 

        float targetExitX = Position.X + (direction * _exitDistance);

        _activeMoveTween = CreateTween();
        _activeMoveTween.SetParallel(true);
        _activeMoveTween.TweenProperty(this, "position:x", targetExitX, _exitDuration)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.In);

        _activeBobbingTween = CreateTween();
        int totalSteps = Math.Max(1, (int)(_exitDuration / (_stepDuration * 2)));
        _activeBobbingTween.SetLoops(totalSteps);
        _activeBobbingTween.TweenProperty(this, "position:y", -_bobHeight, _stepDuration).AsRelative().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _activeBobbingTween.Parallel().TweenProperty(this, "scale:y", _originalScale.Y * _squishMultiplier, _stepDuration);
        _activeBobbingTween.TweenProperty(this, "position:y", _bobHeight, _stepDuration).AsRelative().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        _activeBobbingTween.Parallel().TweenProperty(this, "scale:y", _originalScale.Y, _stepDuration);

        _activeMoveTween.Finished += () =>
        {
            KillAllTweens();
            Scale = _originalScale;
            _isWalking = false;
            FlipH = false;
            Position = _startPosition;
            
            GameManager.Instance?.OnNPCFinishedExit(); 
        };
    }

    public void WalkAwayAndFinishTurn()
    {
        bool decision = GameManager.Instance?.PlayerStampDecision ?? false;
        TakeDocumentsAndExit(decision);
    }

    private void KillAllTweens()
    {
        if (_activeMoveTween != null && _activeMoveTween.IsValid())
        {
            _activeMoveTween.Kill();
            _activeMoveTween = null;
        }

        if (_activeBobbingTween != null && _activeBobbingTween.IsValid())
        {
            _activeBobbingTween.Kill();
            _activeBobbingTween = null;
        }
    }
}