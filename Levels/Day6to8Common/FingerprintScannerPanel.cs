namespace Game.Levels.Day6To8;

using Godot;
using System;

/// <summary>
/// Timing minigame for biometric fingerprint scanning.
/// Hold the scan button for at least 0.5s and release while the needle is in the green zone.
/// </summary>
public partial class FingerprintScannerPanel : VBoxContainer
{
    private const float MinHoldSeconds = 0.5f;

    private readonly Random _rng = new();

    private Label _statusLabel;
    private FingerprintGauge _gauge;
    private Button _scanButton;
    private Label _readoutLabel;
    private Label _hintLabel;

    private string _fingerprintId = null;
    private float _zoneWidth = 0.3f;
    private float _needleSpeed = 0.8f;

    private bool _toolEnabled = false;
    private bool _isHolding = false;
    private float _holdTime = 0.0f;
    private float _phase = 0.0f;
    private int _npcToken = 0;

    public FingerprintScannerPanel()
    {
        AddThemeConstantOverride("separation", 10);
        BuildUi();
    }

    private void BuildUi()
    {
        var title = new Label { Text = "BIOMETRIC FINGERPRINT SCANNER" };
        title.AddThemeColorOverride("font_color", new Color(0.75f, 0.9f, 1.0f));
        AddChild(title);

        _statusLabel = new Label
        {
            Text = "Waiting for entrant...",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(400.0f, 0.0f)
        };
        AddChild(_statusLabel);

        _gauge = new FingerprintGauge();
        AddChild(_gauge);

        _scanButton = new Button
        {
            Text = "HOLD TO SCAN",
            CustomMinimumSize = new Vector2(200.0f, 40.0f),
            Disabled = true
        };
        _scanButton.ButtonDown += OnScanButtonDown;
        _scanButton.ButtonUp += OnScanButtonUp;
        AddChild(_scanButton);

        _readoutLabel = new Label
        {
            Text = "SCANNED PRINT: ---",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(400.0f, 0.0f)
        };
        AddChild(_readoutLabel);

        _hintLabel = new Label
        {
            Text = "Compare with Fingerprint ID on the Asylum Paper (asylum seekers only).",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(400.0f, 0.0f)
        };
        _hintLabel.AddThemeColorOverride("font_color", new Color(0.7f, 0.7f, 0.75f));
        AddChild(_hintLabel);
    }

    public void Setup(string fingerprintId, float zoneWidth, float needleSpeed)
    {
        _npcToken++;
        _fingerprintId = fingerprintId;
        _zoneWidth = Mathf.Clamp(zoneWidth, 0.08f, 0.6f);
        _needleSpeed = Mathf.Max(0.2f, needleSpeed);

        _isHolding = false;
        _holdTime = 0.0f;
        _phase = 0.0f;

        _gauge.ZoneWidth = _zoneWidth;
        RandomizeZone();
        _gauge.Needle = 0.0f;

        _readoutLabel.Text = "SCANNED PRINT: ---";
        _readoutLabel.AddThemeColorOverride("font_color", Colors.White);
    }

    public void SetToolEnabled(bool enabled)
    {
        _toolEnabled = enabled;
        _scanButton.Disabled = !enabled;

        if (!enabled)
        {
            _isHolding = false;
            _holdTime = 0.0f;
            _statusLabel.Text = "Waiting for entrant...";
            _statusLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.75f, 0.75f));
        }
        else
        {
            _statusLabel.Text = "Place finger on pad (hold >= 0.5s, release in green)";
            _statusLabel.AddThemeColorOverride("font_color", Colors.White);
        }
    }

    public void ResetState()
    {
        _npcToken++;
        _fingerprintId = null;
        _isHolding = false;
        _holdTime = 0.0f;
        _phase = 0.0f;
        _gauge.Needle = 0.0f;
        _readoutLabel.Text = "SCANNED PRINT: ---";
        _readoutLabel.AddThemeColorOverride("font_color", Colors.White);
        SetToolEnabled(false);
    }

    public override void _Process(double delta)
    {
        if (!_isHolding || !_toolEnabled)
            return;

        float dt = (float)delta;
        _holdTime += dt;
        _phase += dt * _needleSpeed * 2.0f;

        float mod = _phase % 2.0f;
        _gauge.Needle = mod <= 1.0f ? mod : 2.0f - mod;
    }

    private void OnScanButtonDown()
    {
        if (!_toolEnabled)
            return;

        _isHolding = true;
        _holdTime = 0.0f;
        _phase = 0.0f;
        _gauge.Needle = 0.0f;
        _statusLabel.Text = "Scanning... release inside green zone!";
        _statusLabel.AddThemeColorOverride("font_color", new Color(0.8f, 0.9f, 1.0f));
    }

    private void OnScanButtonUp()
    {
        if (!_isHolding)
            return;

        _isHolding = false;
        if (!_toolEnabled)
            return;

        if (_holdTime < MinHoldSeconds)
        {
            _statusLabel.Text = "HOLD LONGER";
            _statusLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.75f, 0.2f));
            return;
        }

        bool inZone = _gauge.Needle >= _gauge.ZoneStart &&
                      _gauge.Needle <= _gauge.ZoneStart + _gauge.ZoneWidth;

        if (inZone)
        {
            string displayPrint = string.IsNullOrWhiteSpace(_fingerprintId) ? "NO PRINT DATA" : _fingerprintId;
            _readoutLabel.Text = $"SCANNED PRINT: {displayPrint}";
            _readoutLabel.AddThemeColorOverride("font_color", new Color(0.3f, 0.95f, 0.45f));
            _statusLabel.Text = "SCAN COMPLETE";
            _statusLabel.AddThemeColorOverride("font_color", new Color(0.3f, 0.95f, 0.45f));
        }
        else
        {
            _statusLabel.Text = "SMUDGED - TRY AGAIN";
            _statusLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.35f, 0.35f));
            RandomizeZone();
        }
    }

    private void RandomizeZone()
    {
        float maxStart = Mathf.Max(0.0f, 1.0f - _zoneWidth);
        _gauge.ZoneStart = (float)_rng.NextDouble() * maxStart;
    }
}
