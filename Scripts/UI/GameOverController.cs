namespace Game.UI;

using Godot;
using System;
using System.Collections.Generic;
using Game.Core;

public partial class GameOverController : Control
{
    [ExportGroup("Scene Paths")]
    [Export] private string _dayTransitionScenePath = "res://Scenes/UI/DayTransition.tscn";
    [Export] private string _mainMenuScenePath = "res://Scenes/UI/MainMenu.tscn";

    [ExportGroup("Animation Settings")]
    [Export] private float _fadeDuration = 0.45f;
    [Export] private float _rowRevealDelay = 0.14f;

    private Label _titleLabel;
    private Label _reasonLabel;
    private Label _offenderValueLabel;
    private Label _dayValueLabel;
    private Label _processedValueLabel;
    private Button _retryDayButton;
    private Button _mainMenuButton;

    private readonly List<Control> _revealRows = new();
    private bool _isTransitioning = false;

    public override void _Ready()
    {
        string contentRoot = "CenterContainer/WarrantPaper/OuterMargin/InnerBorder/InnerMargin/ContentVBox";

        _titleLabel = GetNodeOrNull<Label>($"{contentRoot}/TitleLabel");
        _reasonLabel = GetNodeOrNull<Label>($"{contentRoot}/ReasonBox/ReasonMargin/ReasonLabel");
        _offenderValueLabel = GetNodeOrNull<Label>($"{contentRoot}/OffenderRow/ValueLabel");
        _dayValueLabel = GetNodeOrNull<Label>($"{contentRoot}/DayRow/ValueLabel");
        _processedValueLabel = GetNodeOrNull<Label>($"{contentRoot}/ProcessedRow/ValueLabel");
        _retryDayButton = GetNodeOrNull<Button>($"{contentRoot}/ButtonsRow/RetryDayButton");
        _mainMenuButton = GetNodeOrNull<Button>($"{contentRoot}/ButtonsRow/MainMenuButton");

        CollectRevealRows(contentRoot);
        PopulateGameOverDetails();

        if (_retryDayButton != null)
            _retryDayButton.Pressed += OnRetryDayPressed;

        if (_mainMenuButton != null)
            _mainMenuButton.Pressed += OnMainMenuPressed;

        PlayRevealAnimation();
    }

    private void CollectRevealRows(string contentRoot)
    {
        string[] rowNames =
        {
            "ReasonBox",
            "OffenderRow",
            "DayRow",
            "ProcessedRow",
            "ButtonsRow"
        };

        _revealRows.Clear();
        foreach (string rowName in rowNames)
        {
            var ctrl = GetNodeOrNull<Control>($"{contentRoot}/{rowName}");
            if (ctrl != null)
            {
                ctrl.Modulate = new Color(1, 1, 1, 0);
                _revealRows.Add(ctrl);
            }
        }
    }

    private void PopulateGameOverDetails()
    {
        int day = DayManager.CurrentDay;

        if (_titleLabel != null)
        {
            _titleLabel.Text = !string.IsNullOrWhiteSpace(DayManager.GameOverTitle)
                ? DayManager.GameOverTitle
                : "GAME OVER — SECURITY BREACH";
        }

        if (_reasonLabel != null)
        {
            _reasonLabel.Text = !string.IsNullOrWhiteSpace(DayManager.GameOverReason)
                ? DayManager.GameOverReason
                : "A wanted fugitive breached Kusetan Border Control under your watch.\nYour inspector license has been revoked immediately.";
        }

        if (_offenderValueLabel != null)
        {
            _offenderValueLabel.Text = !string.IsNullOrWhiteSpace(DayManager.GameOverOffender)
                ? DayManager.GameOverOffender.ToUpperInvariant()
                : "UNKNOWN FUGITIVE";
        }

        if (_dayValueLabel != null)
            _dayValueLabel.Text = $"DAY {day}";

        if (_processedValueLabel != null)
            _processedValueLabel.Text = DayManager.ProcessedCount.ToString();

        if (_retryDayButton != null)
            _retryDayButton.Text = $"RETRY DAY {day}";
    }

    private void PlayRevealAnimation()
    {
        Modulate = new Color(1, 1, 1, 0);

        Tween tween = CreateTween();
        tween.SetParallel(false);
        tween.TweenProperty(this, "modulate:a", 1.0f, _fadeDuration)
             .SetTrans(Tween.TransitionType.Cubic)
             .SetEase(Tween.EaseType.Out);

        foreach (Control row in _revealRows)
        {
            tween.TweenProperty(row, "modulate:a", 1.0f, _rowRevealDelay)
                 .SetTrans(Tween.TransitionType.Quad)
                 .SetEase(Tween.EaseType.Out);
        }
    }

    private void OnRetryDayPressed()
    {
        if (_isTransitioning)
            return;
        _isTransitioning = true;

        DayManager.PrepareRetryCurrentDay();
        TransitionToScene(_dayTransitionScenePath);
    }

    private void OnMainMenuPressed()
    {
        if (_isTransitioning)
            return;
        _isTransitioning = true;

        DayManager.ResetGame();
        TransitionToScene(_mainMenuScenePath);
    }

    private void TransitionToScene(string scenePath)
    {
        Tween tween = CreateTween();
        tween.TweenProperty(this, "modulate:a", 0.0f, _fadeDuration)
             .SetTrans(Tween.TransitionType.Cubic)
             .SetEase(Tween.EaseType.In);
        tween.Finished += () =>
        {
            Error error = GetTree().ChangeSceneToFile(scenePath);
            if (error != Error.Ok)
            {
                GD.PrintErr($"[GameOverController]: Không thể chuyển sang '{scenePath}'! Mã lỗi: {error}");
            }
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (GodotObject.IsInstanceValid(_retryDayButton))
                _retryDayButton.Pressed -= OnRetryDayPressed;

            if (GodotObject.IsInstanceValid(_mainMenuButton))
                _mainMenuButton.Pressed -= OnMainMenuPressed;
        }
        base.Dispose(disposing);
    }
}
