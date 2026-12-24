namespace Game.UI;

using Godot;
using System;
using System.Collections.Generic;
using Game.Core;

public partial class DayResultController : Control
{
    [ExportGroup("Scene Paths")]
    [Export] private string _dayTransitionScenePath = "res://Scenes/UI/DayTransition.tscn";
    [Export] private string _mainMenuScenePath = "res://Scenes/UI/MainMenu.tscn";

    [ExportGroup("Animation Settings")]
    [Export] private float _fadeDuration = 0.45f;
    [Export] private float _rowRevealDelay = 0.14f;

    private Label _titleLabel;
    private Label _processedValueLabel;
    private Label _mistakesValueLabel;
    private Label _salaryTitleLabel;
    private Label _salaryValueLabel;
    private Label _penaltyTitleLabel;
    private Label _penaltyValueLabel;
    private Label _netCreditsValueLabel;
    private Label _totalBalanceValueLabel;
    private Label _stampBadgeLabel;
    private Button _nextDayButton;
    private Button _mainMenuButton;
    private Control _reportPaper;

    private readonly List<Control> _revealRows = new();
    private bool _isTransitioning = false;

    private static readonly Color InkColor = new Color(0.149f, 0.102f, 0.071f, 1.0f);
    private static readonly Color MutedInkColor = new Color(0.420f, 0.325f, 0.243f, 1.0f);
    private static readonly Color ApproveGreen = new Color(0.165f, 0.416f, 0.212f, 1.0f);
    private static readonly Color DeniedRed = new Color(0.635f, 0.145f, 0.145f, 1.0f);

    public override void _Ready()
    {
        _reportPaper = GetNodeOrNull<Control>("CenterContainer/ReportPaper");
        string contentRoot = "CenterContainer/ReportPaper/OuterMargin/InnerBorder/InnerMargin/ContentVBox";

        _titleLabel = GetNodeOrNull<Label>($"{contentRoot}/TitleLabel");
        _processedValueLabel = GetNodeOrNull<Label>($"{contentRoot}/ProcessedRow/ValueLabel");
        _mistakesValueLabel = GetNodeOrNull<Label>($"{contentRoot}/MistakesRow/ValueLabel");
        _salaryTitleLabel = GetNodeOrNull<Label>($"{contentRoot}/SalaryRow/KeyLabel");
        _salaryValueLabel = GetNodeOrNull<Label>($"{contentRoot}/SalaryRow/ValueLabel");
        _penaltyTitleLabel = GetNodeOrNull<Label>($"{contentRoot}/PenaltyRow/KeyLabel");
        _penaltyValueLabel = GetNodeOrNull<Label>($"{contentRoot}/PenaltyRow/ValueLabel");
        _netCreditsValueLabel = GetNodeOrNull<Label>($"{contentRoot}/NetRow/ValueLabel");
        _totalBalanceValueLabel = GetNodeOrNull<Label>($"{contentRoot}/BalanceBox/BalanceMargin/BalanceRow/ValueLabel");
        _stampBadgeLabel = GetNodeOrNull<Label>($"{contentRoot}/HeaderTopRow/StampBadge/StampMargin/StampLabel");
        _nextDayButton = GetNodeOrNull<Button>($"{contentRoot}/ButtonsRow/NextDayButton");
        _mainMenuButton = GetNodeOrNull<Button>($"{contentRoot}/ButtonsRow/MainMenuButton");

        CollectRevealRows(contentRoot);
        PopulateStats();

        if (_nextDayButton != null)
            _nextDayButton.Pressed += OnNextDayPressed;

        if (_mainMenuButton != null)
            _mainMenuButton.Pressed += OnMainMenuPressed;

        PlayRevealAnimation();
    }

    private void CollectRevealRows(string contentRoot)
    {
        string[] rowNames =
        {
            "ProcessedRow",
            "MistakesRow",
            "SalaryRow",
            "PenaltyRow",
            "NetRow",
            "BalanceBox",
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

    private void PopulateStats()
    {
        DayManager.FinalizeDay();

        int day = DayManager.CurrentDay;
        int processed = DayManager.ProcessedCount;
        int mistakes = DayManager.MistakeCount;
        int warnings = DayManager.WarningCount;
        int penalizedMistakes = DayManager.PenalizedMistakeCount;
        int salary = DayManager.SalaryEarned;
        int penalty = DayManager.PenaltyDeducted;
        int netDay = DayManager.NetDayCredits;
        int totalBalance = DayManager.TotalCredits;

        if (_titleLabel != null)
            _titleLabel.Text = $"Ch.{DayManager.CurrentChapter}-{DayManager.StageInChapter} | Result: Day {day}";

        if (_nextDayButton != null)
        {
            if (day >= DayManager.StagesPerChapter * DayManager.TotalChapters)
                _nextDayButton.Text = "REPLAY CAMPAIGN";
            else if (DayManager.IsChapterFinale)
                _nextDayButton.Text = $"CHAPTER {DayManager.CurrentChapter + 1} >";
            else
                _nextDayButton.Text = $"NEXT DAY ({day + 1})";
        }

        if (_processedValueLabel != null)
        {
            _processedValueLabel.Text = processed.ToString();
            _processedValueLabel.AddThemeColorOverride("font_color", InkColor);
        }

        if (_mistakesValueLabel != null)
        {
            _mistakesValueLabel.Text = mistakes.ToString();
            _mistakesValueLabel.AddThemeColorOverride("font_color", mistakes > 0 ? DeniedRed : ApproveGreen);
        }

        if (_salaryTitleLabel != null)
            _salaryTitleLabel.Text = $"Salary ({processed} x {DayManager.ActiveCreditsPerNpc} CR)";

        if (_salaryValueLabel != null)
        {
            _salaryValueLabel.Text = $"+{salary} CR";
            _salaryValueLabel.AddThemeColorOverride("font_color", salary > 0 ? ApproveGreen : MutedInkColor);
        }

        if (_penaltyTitleLabel != null)
        {
            if (mistakes == 0)
            {
                _penaltyTitleLabel.Text = "Citation Penalties";
            }
            else if (penalizedMistakes == 0)
            {
                _penaltyTitleLabel.Text = $"Citation Penalties ({warnings} Warning{(warnings > 1 ? "s" : "")})";
            }
            else
            {
                _penaltyTitleLabel.Text = $"Citation Penalties ({penalizedMistakes} x {DayManager.ActivePenaltyPerMistake} CR)";
            }
        }

        if (_penaltyValueLabel != null)
        {
            _penaltyValueLabel.Text = penalty > 0 ? $"-{penalty} CR" : "0 CR";
            _penaltyValueLabel.AddThemeColorOverride("font_color", penalty > 0 ? DeniedRed : MutedInkColor);
        }

        if (_netCreditsValueLabel != null)
        {
            string sign = netDay > 0 ? "+" : "";
            _netCreditsValueLabel.Text = $"{sign}{netDay} CR";
            _netCreditsValueLabel.AddThemeColorOverride("font_color", netDay >= 0 ? ApproveGreen : DeniedRed);
        }

        if (_totalBalanceValueLabel != null)
        {
            _totalBalanceValueLabel.Text = $"{totalBalance} CR";
            _totalBalanceValueLabel.AddThemeColorOverride("font_color", totalBalance >= 0 ? InkColor : DeniedRed);
        }

        if (_stampBadgeLabel != null)
        {
            if (DayManager.EndedByTimeout && penalty > 0)
            {
                _stampBadgeLabel.Text = "TIME UP / FINED";
                _stampBadgeLabel.AddThemeColorOverride("font_color", DeniedRed);
            }
            else if (DayManager.EndedByTimeout)
            {
                _stampBadgeLabel.Text = "SHIFT TIME UP";
                _stampBadgeLabel.AddThemeColorOverride("font_color", MutedInkColor);
            }
            else if (mistakes == 0)
            {
                _stampBadgeLabel.Text = "EXEMPLARY";
                _stampBadgeLabel.AddThemeColorOverride("font_color", ApproveGreen);
            }
            else if (penalty == 0)
            {
                _stampBadgeLabel.Text = "RECORDED";
                _stampBadgeLabel.AddThemeColorOverride("font_color", MutedInkColor);
            }
            else
            {
                _stampBadgeLabel.Text = "PENALIZED";
                _stampBadgeLabel.AddThemeColorOverride("font_color", DeniedRed);
            }
        }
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

    private void OnNextDayPressed()
    {
        if (_isTransitioning)
            return;
        _isTransitioning = true;

        if (DayManager.CurrentDay >= DayManager.StagesPerChapter * DayManager.TotalChapters)
        {
            DayManager.ResetGame();
            TransitionToScene(_mainMenuScenePath);
            return;
        }

        DayManager.AdvanceToNextDay();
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
                GD.PrintErr($"[DayResultController]: Không thể chuyển sang '{scenePath}'! Mã lỗi: {error}");
            }
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (GodotObject.IsInstanceValid(_nextDayButton))
                _nextDayButton.Pressed -= OnNextDayPressed;

            if (GodotObject.IsInstanceValid(_mainMenuButton))
                _mainMenuButton.Pressed -= OnMainMenuPressed;
        }
        base.Dispose(disposing);
    }
}
