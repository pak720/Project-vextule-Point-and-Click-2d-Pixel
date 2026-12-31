namespace Game.Entities;

using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Shared "Juicy Paper Feel" helper for all draggable border documents
/// (Passport, Train Ticket, Asylum Paper, Diplomatic Auth, Luggage Ticket, RuleBook).
/// Provides:
/// - Framerate-independent exponential smooth follow (eliminates rigid 1:1 snap)
/// - Velocity-based paper tilt while dragging & gentle settle back to 0°
/// - Subtle "+4%" lift scale when picked up
/// - Short inertia glide + desk boundary clamping on release (never loses papers off-screen)
/// - Hysteresis threshold around the booth/desk boundary (prevents zoom flicker)
/// - Automatic PointingHand / Drag cursor feedback
/// </summary>
public class PaperDragFeel
{
    public const float UnifiedDeskBoundaryX = 460.0f;
    public const float LiftScaleMultiplier = 1.045f;

    private const string DropShadowShaderPath = "res://Assets/Shaders/drop_shadow_2d.gdshader";
    private static readonly Vector2 RestingShadowOffset = new Vector2(4.0f, 5.0f);
    private static readonly Vector2 LiftedShadowOffset = new Vector2(13.0f, 17.0f);

    private const float FollowStiffness = 28.0f;
    private const float TiltStiffness = 14.0f;
    private const float MaxTiltRadians = 0.13f; // ~7.5 degrees
    private const float TiltVelocityFactor = 0.00011f;
    private const float HysteresisOpenOffset = 14.0f;
    private const float HysteresisCloseOffset = 24.0f;

    private static readonly Rect2 DefaultDeskClampBounds = new Rect2(485.0f, 145.0f, 860.0f, 740.0f);
    private static Shader _cachedShadowShader;

    private readonly List<(Sprite2D source, Sprite2D shadow, ShaderMaterial mat)> _shadows = new();
    private Vector2 _velocity = Vector2.Zero;
    private Vector2 _lastGlobalPos = Vector2.Zero;
    private bool _isHovering = false;
    private bool _isDragging = false;
    private Tween _settleTween;
    private Tween _shadowTween;

    public Vector2 Velocity => _velocity;

    /// <summary>
    /// Returns a natural random tilt angle (in radians) for papers tossed onto the booth counter by an NPC.
    /// Avoids near-zero angles so every handover looks organic.
    /// </summary>
    public static float GetRandomHandoverRotation(float minDegrees = 3.5f, float maxDegrees = 13.0f)
    {
        float deg = (float)GD.RandRange(minDegrees, maxDegrees);
        if (GD.Randf() < 0.5f) deg = -deg;
        return Mathf.DegToRad(deg);
    }

    /// <summary>
    /// Attaches a shader-powered 2D drop shadow behind the given Sprite2D.
    /// Automatically mirrors texture/frame changes and lifts smoothly when dragged.
    /// </summary>
    public void AttachDropShadow(Sprite2D sourceSprite)
    {
        if (sourceSprite == null || !GodotObject.IsInstanceValid(sourceSprite))
            return;

        if (_cachedShadowShader == null && ResourceLoader.Exists(DropShadowShaderPath))
            _cachedShadowShader = GD.Load<Shader>(DropShadowShaderPath);

        if (_cachedShadowShader == null)
            return;

        var mat = new ShaderMaterial { Shader = _cachedShadowShader };
        mat.SetShaderParameter("shadow_color", new Color(0.05f, 0.03f, 0.02f, 1.0f));
        mat.SetShaderParameter("shadow_opacity", 0.38f);
        mat.SetShaderParameter("softness", 1.1f);

        var shadow = new Sprite2D
        {
            Name = "DropShadowShaderSprite",
            Texture = sourceSprite.Texture,
            Centered = sourceSprite.Centered,
            Offset = sourceSprite.Offset,
            FlipH = sourceSprite.FlipH,
            FlipV = sourceSprite.FlipV,
            Hframes = sourceSprite.Hframes,
            Vframes = sourceSprite.Vframes,
            Frame = sourceSprite.Frame,
            RegionEnabled = sourceSprite.RegionEnabled,
            RegionRect = sourceSprite.RegionRect,
            ShowBehindParent = true,
            Visible = Game.Core.SettingsManager.VisualFxEnabled,
            Position = RestingShadowOffset,
            Material = mat,
            TextureFilter = sourceSprite.TextureFilter
        };
        sourceSprite.AddChild(shadow);
        _shadows.Add((sourceSprite, shadow, mat));
        Game.Core.SettingsManager.SettingsChanged += SyncShadows;
    }

    /// <summary>
    /// Attaches drop shadows to every direct Sprite2D child of the given node.
    /// </summary>
    public void AttachDropShadowToAllSprites(Node root)
    {
        if (root == null) return;
        foreach (Node child in root.GetChildren())
        {
            if (child is Sprite2D spr && spr.Name != "DropShadowShaderSprite")
                AttachDropShadow(spr);
        }
    }

    public void SyncShadows()
    {
        bool fxEnabled = Game.Core.SettingsManager.VisualFxEnabled;
        foreach (var (source, shadow, _) in _shadows)
        {
            if (!GodotObject.IsInstanceValid(source) || !GodotObject.IsInstanceValid(shadow))
                continue;
            if (shadow.Visible != fxEnabled) shadow.Visible = fxEnabled;
            if (shadow.Texture != source.Texture) shadow.Texture = source.Texture;
            if (shadow.Frame != source.Frame) shadow.Frame = source.Frame;
            if (shadow.FlipH != source.FlipH) shadow.FlipH = source.FlipH;
        }
    }

    private void AnimateShadows(Node2D owner, bool lifted)
    {
        if (_shadows.Count == 0 || owner == null) return;
        _shadowTween?.Kill();
        _shadowTween = owner.CreateTween();
        _shadowTween.SetParallel(true);

        Vector2 targetPos = lifted ? LiftedShadowOffset : RestingShadowOffset;
        float targetOpacity = lifted ? 0.28f : 0.38f;
        float targetSoftness = lifted ? 2.4f : 1.1f;
        float dur = lifted ? 0.10f : 0.16f;

        foreach (var (_, shadow, mat) in _shadows)
        {
            if (!GodotObject.IsInstanceValid(shadow)) continue;
            _shadowTween.TweenProperty(shadow, "position", targetPos, dur)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            mat.SetShaderParameter("shadow_opacity", targetOpacity);
            mat.SetShaderParameter("softness", targetSoftness);
        }
    }

    public void AttachHoverCursor(Area2D area)
    {
        if (area == null) return;
        area.MouseEntered += () =>
        {
            _isHovering = true;
            if (Document2D.CurrentDraggedDocument == null)
                Input.SetDefaultCursorShape(Input.CursorShape.PointingHand);
        };
        area.MouseExited += () =>
        {
            _isHovering = false;
            if (!_isDragging && Document2D.CurrentDraggedDocument == null)
                Input.SetDefaultCursorShape(Input.CursorShape.Arrow);
        };
    }

    public void BeginDrag(Node2D node)
    {
        _settleTween?.Kill();
        _isDragging = true;
        _velocity = Vector2.Zero;
        _lastGlobalPos = node.GlobalPosition;
        Input.SetDefaultCursorShape(Input.CursorShape.Drag);
        SyncShadows();
        AnimateShadows(node, lifted: true);
    }

    /// <summary>
    /// Updates smooth position & velocity-based tilt each frame while dragging.
    /// </summary>
    public void UpdateDrag(Node2D node, Vector2 targetGlobalPos, double delta)
    {
        SyncShadows();
        float dt = Mathf.Max((float)delta, 0.0001f);
        float alpha = 1.0f - Mathf.Exp(-FollowStiffness * dt);

        Vector2 prevPos = node.GlobalPosition;
        Vector2 nextPos = prevPos.Lerp(targetGlobalPos, alpha);
        node.GlobalPosition = nextPos;

        Vector2 instantVel = (nextPos - prevPos) / dt;
        _velocity = _velocity.Lerp(instantVel, 1.0f - Mathf.Exp(-18.0f * dt));
        _lastGlobalPos = nextPos;

        float targetRot = Mathf.Clamp(_velocity.X * TiltVelocityFactor, -MaxTiltRadians, MaxTiltRadians);
        float rotAlpha = 1.0f - Mathf.Exp(-TiltStiffness * dt);
        node.Rotation = Mathf.Lerp(node.Rotation, targetRot, rotAlpha);
    }

    /// <summary>
    /// Hysteresis check for booth-vs-desk expansion so hovering right on the divider never flickers.
    /// </summary>
    public static bool EvaluateExpandedWithHysteresis(float currentX, bool currentlyExpanded, float boundaryX = UnifiedDeskBoundaryX)
    {
        if (currentlyExpanded)
            return currentX > (boundaryX - HysteresisCloseOffset);
        return currentX >= (boundaryX + HysteresisOpenOffset);
    }

    /// <summary>
    /// Releases drag, restores cursor, and optionally runs a smooth inertia glide + rotation settle
    /// clamped cleanly inside the desk area.
    /// </summary>
    public void EndDrag(Node2D node, bool applyDeskGlideAndClamp, Vector2 baseTargetScale, Rect2? customDeskBounds = null, float? targetRotation = null)
    {
        _isDragging = false;
        Input.SetDefaultCursorShape(_isHovering ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
        AnimateShadows(node, lifted: false);

        _settleTween?.Kill();
        _settleTween = node.CreateTween();
        _settleTween.SetParallel(true);

        // Gently settle rotation to 0° on desk, or random natural angle when tossed onto NPC booth counter
        _settleTween.TweenProperty(node, "rotation", targetRotation ?? 0.0f, 0.22f)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);

        // Settle lift scale back to resting scale
        _settleTween.TweenProperty(node, "scale", baseTargetScale, 0.14f)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);

        if (applyDeskGlideAndClamp)
        {
            // Short natural paper glide from release velocity, clamped inside desk bounds
            Vector2 glideOffset = (_velocity * 0.055f).LimitLength(68.0f);
            Rect2 bounds = customDeskBounds ?? DefaultDeskClampBounds;
            Vector2 finalPos = new Vector2(
                Mathf.Clamp(node.GlobalPosition.X + glideOffset.X, bounds.Position.X, bounds.End.X),
                Mathf.Clamp(node.GlobalPosition.Y + glideOffset.Y, bounds.Position.Y, bounds.End.Y)
            );

            _settleTween.TweenProperty(node, "global_position", finalPos, 0.20f)
                .SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);
        }

        _velocity = Vector2.Zero;
    }

    public void ResetVisuals(Node2D node)
    {
        _settleTween?.Kill();
        _isDragging = false;
        _velocity = Vector2.Zero;
        if (node != null)
            node.Rotation = 0.0f;
        if (Document2D.CurrentDraggedDocument == null)
            Input.SetDefaultCursorShape(Input.CursorShape.Arrow);
    }
}
