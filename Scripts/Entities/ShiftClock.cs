namespace Game.Entities;

using Godot;
using System;

/// <summary>
/// Đồng hồ đếm giờ treo tường (2 kim: kim giờ cố định ở số 12, kim phút quay 1 vòng = 5 phút).
/// Hiện tại chỉ chạy animation showcase, chưa tích hợp logic kết thúc ngày.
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

    [ExportGroup("Cấu hình Thời gian (Showcase)")]
    [Export(PropertyHint.Range, "5,3600,1")]
    private float _fullRotationSeconds = 300.0f; // 5 phút = 300 giây cho 1 vòng 360 độ

    [Export(PropertyHint.Range, "0.1,120,0.1")]
    private float _timeScale = 1.0f; // Tăng trong Inspector nếu muốn tua nhanh khi quay showcase

    [Export] private bool _autoStart = true;
    [Export] private bool _loopShowcase = true;

    [ExportGroup("Cấu hình Chuyển động Kim phút")]
    [Export] private bool _useSecondTicks = true; // true = nhích từng giây (cơ học), false = quay mượt liên tục
    [Export(PropertyHint.Range, "0.02,0.25,0.01")]
    private float _tickSnapDuration = 0.08f;

    public float ElapsedSeconds { get; private set; } = 0.0f;
    public float FullRotationSeconds => _fullRotationSeconds;
    public float NormalizedProgress => _fullRotationSeconds > 0.0f ? Mathf.Clamp(ElapsedSeconds / _fullRotationSeconds, 0.0f, 1.0f) : 0.0f;
    public bool IsRunning { get; private set; } = false;

    private int _lastTickSecond = -1;
    private Tween _tickTween;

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

        if (_hourHand != null)
        {
            _hourHand.Rotation = 0.0f;
        }

        if (_minuteHand != null)
        {
            _minuteHand.Rotation = 0.0f;
        }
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
