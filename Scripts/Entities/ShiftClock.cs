namespace Game.Entities;

using Godot;
using System;

/// <summary>
/// Đồng hồ đếm giờ treo tường (2 kim: kim giờ cố định ở số 12, kim phút quay 1 vòng = 1 ca trực).
/// Hỗ trợ cả chế độ showcase (Day 1–3) và chế độ giới hạn thời gian ca trực có cảnh báo đỏ (Day 4–5).
/// </summary>
public partial class ShiftClock : Node2D
{
    [Signal]
    public delegate void RotationCompletedEventHandler();

    [ExportGroup("Tham chiếu Node con")]
    [Export] private Sprite2D _mountSprite;
    [Export] private Sprite2D _hourHand;
    [Export] private Sprite2D _minuteHand;
    [Export] private Sprite2D _centerCap;
    [Export] private Sprite2D _glassOverlay;

    [ExportGroup("Cấu hình Thời gian (Showcase / Ca trực)")]
    [Export(PropertyHint.Range, "5,3600,1")]
    private float _fullRotationSeconds = 300.0f; // Mặc định 5 phút = 300 giây cho 1 vòng 360 độ

    [Export(PropertyHint.Range, "0.1,120,0.1")]
    private float _timeScale = 1.0f; // Tăng trong Inspector nếu muốn tua nhanh khi quay showcase

    [Export] private bool _autoStart = true;
    [Export] private bool _loopShowcase = true;

    [ExportGroup("Cảnh báo hết giờ (Khi bật giới hạn thời gian)")]
    [Export] private bool _enableUrgencyPulse = false;
    [Export] private float _warningThresholdSeconds = 45.0f;

    [ExportGroup("Cấu hình Chuyển động Kim phút")]
    [Export] private bool _useSecondTicks = true; // true = nhích từng giây (cơ học), false = quay mượt liên tục
    [Export(PropertyHint.Range, "0.02,0.25,0.01")]
    private float _tickSnapDuration = 0.08f;

    public float ElapsedSeconds { get; private set; } = 0.0f;
    public float FullRotationSeconds => _fullRotationSeconds;
    public float RemainingSeconds => Mathf.Max(0.0f, _fullRotationSeconds - ElapsedSeconds);
    public float NormalizedProgress => _fullRotationSeconds > 0.0f ? Mathf.Clamp(ElapsedSeconds / _fullRotationSeconds, 0.0f, 1.0f) : 0.0f;
    public bool IsRunning { get; private set; } = false;

    private int _lastTickSecond = -1;
    private float _warningPulseTime = 0.0f;
    private Tween _tickTween;
    private Label _timerSubLabel;

    public override void _Ready()
    {
        _mountSprite ??= GetNodeOrNull<Sprite2D>("MountAndBody");
        _hourHand ??= GetNodeOrNull<Sprite2D>("HourHand");
        _minuteHand ??= GetNodeOrNull<Sprite2D>("MinuteHand");
        _centerCap ??= GetNodeOrNull<Sprite2D>("CenterCap");
        _glassOverlay ??= GetNodeOrNull<Sprite2D>("GlassOverlay");

        EnsureNearestFilter(_mountSprite);
        EnsureNearestFilter(_hourHand);
        EnsureNearestFilter(_minuteHand);
        EnsureNearestFilter(_centerCap);
        EnsureNearestFilter(_glassOverlay);

        // Kim giờ luôn đứng yên ở số 12 (0 radian)
        if (_hourHand != null)
        {
            _hourHand.Rotation = 0.0f;
        }

        ResetClock();

        if (_autoStart)
        {
            StartClock();
        }
    }

    /// <summary>
    /// Cấu hình đồng hồ cho từng ngày chơi từ DayConfigData.
    /// Khi enforceTimeLimit = true, đồng hồ sẽ dừng khi hết vòng, hiện nhãn đếm ngược nhỏ bên dưới và phát tín hiệu RotationCompleted.
    /// </summary>
    public void ConfigureForShift(float fullRotationSeconds, bool enforceTimeLimit, float warningSeconds = 45.0f)
    {
        if (fullRotationSeconds > 0.0f)
        {
            _fullRotationSeconds = fullRotationSeconds;
        }

        _loopShowcase = !enforceTimeLimit;
        _enableUrgencyPulse = enforceTimeLimit;
        _warningThresholdSeconds = Mathf.Max(5.0f, warningSeconds);

        if (enforceTimeLimit)
        {
            EnsureTimerSubLabel();
            if (_timerSubLabel != null)
            {
                _timerSubLabel.Visible = true;
            }
        }
        else if (_timerSubLabel != null)
        {
            _timerSubLabel.Visible = false;
        }

        ResetClock();
        StartClock();
        UpdateTimerSubLabel();
    }

    public override void _Process(double delta)
    {
        if (!IsRunning || _minuteHand == null || _fullRotationSeconds <= 0.0f)
            return;

        ElapsedSeconds += (float)delta * _timeScale;

        bool completedCycle = false;
        if (ElapsedSeconds >= _fullRotationSeconds)
        {
            completedCycle = true;
            if (_loopShowcase)
            {
                ElapsedSeconds %= _fullRotationSeconds;
                _lastTickSecond = -1;
            }
            else
            {
                ElapsedSeconds = _fullRotationSeconds;
                IsRunning = false;
            }
        }

        if (_useSecondTicks)
        {
            int currentSecond = Mathf.FloorToInt(ElapsedSeconds);
            if (currentSecond != _lastTickSecond)
            {
                _lastTickSecond = currentSecond;
                float targetAngle = (currentSecond / _fullRotationSeconds) * Mathf.Tau;
                AnimateMinuteHandTick(targetAngle, completedCycle);
            }
        }
        else
        {
            _minuteHand.Rotation = (ElapsedSeconds / _fullRotationSeconds) * Mathf.Tau;
        }

        UpdateUrgencyVisual((float)delta);
        UpdateTimerSubLabel();

        if (completedCycle)
        {
            EmitSignal(SignalName.RotationCompleted);
        }
    }

    public void StartClock()
    {
        IsRunning = true;
    }

    public void PauseClock()
    {
        IsRunning = false;
    }

    public void ResetClock()
    {
        _tickTween?.Kill();
        ElapsedSeconds = 0.0f;
        _lastTickSecond = 0;
        _warningPulseTime = 0.0f;
        Modulate = Colors.White;

        if (_hourHand != null)
        {
            _hourHand.Rotation = 0.0f;
        }

        if (_minuteHand != null)
        {
            _minuteHand.Rotation = 0.0f;
        }

        UpdateTimerSubLabel();
    }

    private void UpdateUrgencyVisual(float delta)
    {
        if (!_enableUrgencyPulse || _mountSprite == null)
            return;

        if (RemainingSeconds <= _warningThresholdSeconds && RemainingSeconds > 0.0f)
        {
            _warningPulseTime += delta * (RemainingSeconds <= 15.0f ? 8.0f : 4.2f);
            float pulse = (Mathf.Sin(_warningPulseTime) + 1.0f) * 0.5f;
            _mountSprite.Modulate = Colors.White.Lerp(new Color(1.0f, 0.55f, 0.50f, 1.0f), pulse * 0.65f);
        }
        else
        {
            _mountSprite.Modulate = Colors.White;
        }
    }

    private void EnsureTimerSubLabel()
    {
        if (_timerSubLabel != null && GodotObject.IsInstanceValid(_timerSubLabel))
            return;

        var badgePanel = new PanelContainer
        {
            Name = "ShiftTimerBadge",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new Vector2(-56.0f, 108.0f),
            CustomMinimumSize = new Vector2(112.0f, 28.0f)
        };

        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.11f, 0.10f, 0.09f, 0.94f),
            BorderColor = new Color(0.55f, 0.44f, 0.25f, 1.0f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 2,
            CornerRadiusTopRight = 2,
            CornerRadiusBottomLeft = 2,
            CornerRadiusBottomRight = 2
        };
        badgePanel.AddThemeStyleboxOverride("panel", style);

        _timerSubLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        FontFile font = GD.Load<FontFile>("res://Assets/Fonts/Font2.ttf");
        if (font != null)
        {
            _timerSubLabel.AddThemeFontOverride("font", font);
        }
        _timerSubLabel.AddThemeFontSizeOverride("font_size", 15);
        _timerSubLabel.AddThemeColorOverride("font_color", new Color(0.92f, 0.87f, 0.72f, 1.0f));

        badgePanel.AddChild(_timerSubLabel);
        AddChild(badgePanel);
    }

    private void UpdateTimerSubLabel()
    {
        if (_timerSubLabel == null || !_timerSubLabel.Visible)
            return;

        int totalSec = Mathf.CeilToInt(RemainingSeconds);
        int mins = totalSec / 60;
        int secs = totalSec % 60;
        _timerSubLabel.Text = $"{mins:00}:{secs:00}";

        bool isUrgent = RemainingSeconds <= _warningThresholdSeconds;
        _timerSubLabel.AddThemeColorOverride(
            "font_color",
            isUrgent ? new Color(0.98f, 0.36f, 0.30f, 1.0f) : new Color(0.92f, 0.87f, 0.72f, 1.0f)
        );
    }

    private void AnimateMinuteHandTick(float targetAngle, bool wrappedAround)
    {
        if (_minuteHand == null)
            return;

        _tickTween?.Kill();

        if (wrappedAround)
        {
            // Khi vừa hoàn thành 1 vòng, nhảy mượt qua 360° rồi chuẩn hóa về 0°
            _tickTween = CreateTween();
            _tickTween.TweenProperty(_minuteHand, "rotation", Mathf.Tau, _tickSnapDuration)
                      .SetTrans(Tween.TransitionType.Back)
                      .SetEase(Tween.EaseType.Out);
            _tickTween.TweenCallback(Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(_minuteHand))
                {
                    _minuteHand.Rotation = targetAngle;
                }
            }));
            return;
        }

        _tickTween = CreateTween();
        _tickTween.TweenProperty(_minuteHand, "rotation", targetAngle, _tickSnapDuration)
                  .SetTrans(Tween.TransitionType.Back)
                  .SetEase(Tween.EaseType.Out);
    }

    private static void EnsureNearestFilter(Sprite2D sprite)
    {
        if (sprite != null)
        {
            sprite.TextureFilter = TextureFilterEnum.Nearest;
        }
    }
}
