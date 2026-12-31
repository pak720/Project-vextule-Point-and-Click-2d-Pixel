namespace Game.UI;

using Godot;
using System;
using System.Collections.Generic;
using Game.Levels.Day6To8;

/// <summary>
/// Dedicated full-screen Baggage X-Ray Workspace (1408x950) on CanvasLayer 25.
/// - Booth-side trigger button (ScanButton.png) is ALWAYS clickable when an entrant is present
///   and lights up / pulses amber-red when weight is suspicious or DiscrepancyInspector flags an issue.
/// - Top Half: Interactive Conveyor Belt + X-Ray Scanner Tunnel (place suitcase -> slowly moves through scanner).
/// - Bottom Half: Large CRT X-Ray Monitor synchronized with conveyor position + 3 Filter Modes + Click-to-Tag Contraband.
/// </summary>
public partial class XRayWorkspaceController : CanvasLayer
{
    public event Action<string, bool> ItemInspected;

    private const string FontPath = "res://Assets/Fonts/Font2.ttf";
    private const string TitleFontPath = "res://Assets/Fonts/fonts.ttf";
    private const string ScanButtonPath = "res://Assets/Sprites/UI/ScanButton.png";
    private const string SuitcaseSpritePath = "res://Assets/Sprites/UI/XRay/xray_suitcase.png";
    private const string TunnelSpritePath = "res://Assets/Sprites/UI/XRay/xray_tunnel.png";
    private const string ConveyorTilePath = "res://Assets/Sprites/UI/XRay/xray_conveyor_tile.png";

    public enum FilterMode { Standard, MetalTech, OrganicArcane }

    private Font _bodyFont;
    private Font _titleFont;
    private Texture2D _scanBtnTex;
    private Texture2D _suitcaseTex;
    private Texture2D _tunnelTex;
    private Texture2D _conveyorTex;

    // Booth trigger UI (always on screen during X-Ray levels)
    private PanelContainer _boothBtnFrame;
    private Button _boothOpenBtn;
    private Label _boothAlertBadge;
    private StyleBoxFlat _boothBtnStyle;

    // Full-screen workspace container (slides in/out horizontally)
    private Control _workspaceRoot;
    private Label _headerWeightLabel;
    private Button _backBtn;

    // Top half: Conveyor & Tunnel
    private ConveyorStageView _conveyorStage;
    private Button _loadBeltBtn;
    private Button _playPauseBtn;
    private Button _reverseBtn;
    private Button _resetBeltBtn;
    private Label _beltStatusLabel;

    // Bottom half: CRT Monitor + Control Deck
    private CrtXRayView _crtView;
    private Button _filterStdBtn;
    private Button _filterMetalBtn;
    private Button _filterOrgBtn;
    private Label _deckWeightLabel;
    private Label _deckBannedLabel;
    private Label _deckEvidenceLabel;

    // State
    private bool _isOpen;
    private bool _toolEnabled;
    private bool _weightAlert;
    private bool _discrepancyAlert;
    private bool _contrabandFlagged;
    private bool _hasInspectedAny;
    private float _pulseTime;
    private WeightData _currentWeight;
    private readonly List<string> _flaggedLog = new();

    public bool IsWorkspaceOpen => _isOpen;

    public XRayWorkspaceController()
    {
        Layer = 25;
    }

    public override void _Ready()
    {
        _bodyFont = LoadFontSafe(FontPath) ?? ThemeDB.FallbackFont;
        _titleFont = LoadFontSafe(TitleFontPath) ?? _bodyFont;
        _scanBtnTex = LoadTexSafe(ScanButtonPath);
        _suitcaseTex = LoadTexSafe(SuitcaseSpritePath);
        _tunnelTex = LoadTexSafe(TunnelSpritePath);
        _conveyorTex = LoadTexSafe(ConveyorTilePath);

        BuildBoothTriggerButton();
        BuildWorkspaceOverlay();

        DiscrepancyInspector.InspectionResolved += OnDiscrepancyResolved;
        SetToolEnabled(false);
    }

    public override void _ExitTree()
    {
        DiscrepancyInspector.InspectionResolved -= OnDiscrepancyResolved;
    }

    public override void _Input(InputEvent @event)
    {
        if (!_isOpen)
            return;

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape || key.Keycode == Key.Tab)
            {
                CloseWorkspace();
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Space)
            {
                TogglePlayPause();
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Key1)
            {
                SetFilter(FilterMode.Standard);
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Key2)
            {
                SetFilter(FilterMode.MetalTech);
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Key3)
            {
                SetFilter(FilterMode.OrganicArcane);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        // Pulse Booth X-Ray button when weight is suspicious or discrepancy flagged
        bool shouldPulse = _toolEnabled && (_weightAlert || _discrepancyAlert) && !_contrabandFlagged;
        if (shouldPulse && _boothBtnStyle != null)
        {
            _pulseTime += dt * 5.2f;
            float t = 0.5f + 0.5f * Mathf.Sin(_pulseTime);
            _boothBtnStyle.BorderColor = new Color(1.0f, 0.35f + 0.45f * t, 0.18f, 1.0f);
            _boothBtnStyle.BgColor = new Color(0.24f + 0.16f * t, 0.11f + 0.04f * t, 0.08f, 0.96f);
            if (_boothAlertBadge != null)
            {
                _boothAlertBadge.Visible = true;
                _boothAlertBadge.Text = _weightAlert ? "WEIGHT ALERT!" : "CHECK X-RAY!";
                _boothAlertBadge.AddThemeColorOverride("font_color", new Color(1.0f, 0.72f + 0.25f * t, 0.30f));
            }
        }

        // Advance conveyor & sync CRT scan live when open
        if (_conveyorStage != null && _crtView != null)
        {
            _conveyorStage.StepConveyor(dt);
            _crtView.SetScanProgress(_conveyorStage.ScanProgress, _conveyorStage.IsSuitcaseOnBelt, _conveyorStage.IsScanningInsideTunnel);
            UpdateBeltStatusText();
        }
    }

    // =========================================================================
    // PUBLIC API (called by Day6to8LevelBase / Day14Level)
    // =========================================================================

    public void Setup(List<LuggageItem> items, string[] bannedItems, WeightData weight)
    {
        _currentWeight = weight;
        _weightAlert = weight != null && weight.IsHeavy;
        _discrepancyAlert = false;
        _contrabandFlagged = false;
        _hasInspectedAny = false;
        _flaggedLog.Clear();

        _conveyorStage?.ResetForNewEntrant(items != null && items.Count > 0);
        _crtView?.Setup(items, bannedItems);
        SetFilter(FilterMode.Standard);

        string bannedText = (bannedItems != null && bannedItems.Length > 0)
            ? "BANNED TODAY:\n• " + string.Join("\n• ", bannedItems)
            : "BANNED TODAY:\n• None";
        if (_deckBannedLabel != null) _deckBannedLabel.Text = bannedText;

        UpdateWeightReadouts();
        UpdateEvidenceReadout();
        RefreshBoothButtonAppearance();
    }

    public void SetToolEnabled(bool enabled)
    {
        _toolEnabled = enabled;
        if (_boothOpenBtn != null)
            _boothOpenBtn.Disabled = !enabled;

        if (!enabled && _isOpen)
            CloseWorkspace();

        RefreshBoothButtonAppearance();
    }

    public void ResetState()
    {
        if (_isOpen) CloseWorkspace();
        _currentWeight = null;
        _weightAlert = false;
        _discrepancyAlert = false;
        _contrabandFlagged = false;
        _hasInspectedAny = false;
        _flaggedLog.Clear();
        _conveyorStage?.ResetForNewEntrant(false);
        _crtView?.ResetState();
        SetToolEnabled(false);
    }

    public void OpenWorkspace()
    {
        if (!_toolEnabled || _isOpen || _workspaceRoot == null)
            return;

        _isOpen = true;
        _workspaceRoot.Visible = true;
        _workspaceRoot.Position = new Vector2(1408f, 0f);
        Tween tw = CreateTween();
        tw.TweenProperty(_workspaceRoot, "position:x", 0f, 0.24f)
          .SetTrans(Tween.TransitionType.Cubic)
          .SetEase(Tween.EaseType.Out);
    }

    public void CloseWorkspace()
    {
        if (!_isOpen || _workspaceRoot == null)
            return;

        _isOpen = false;
        _conveyorStage?.Pause();
        Tween tw = CreateTween();
        tw.TweenProperty(_workspaceRoot, "position:x", 1408f, 0.20f)
          .SetTrans(Tween.TransitionType.Cubic)
          .SetEase(Tween.EaseType.In);
        tw.TweenCallback(Callable.From(() =>
        {
            if (!_isOpen && _workspaceRoot != null)
                _workspaceRoot.Visible = false;
        }));
        RefreshBoothButtonAppearance();
    }

    // =========================================================================
    // UI CONSTRUCTION
    // =========================================================================

    private void BuildBoothTriggerButton()
    {
        _boothBtnFrame = new PanelContainer
        {
            Name = "XRayBoothLaunchPanel",
            Position = new Vector2(1182f, 846f),
            Size = new Vector2(126f, 92f)
        };
        _boothBtnStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.11f, 0.14f, 0.16f, 0.94f),
            BorderColor = new Color(0.36f, 0.56f, 0.58f, 1.0f),
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4,
            ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 5, ContentMarginBottom = 5
        };
        _boothBtnFrame.AddThemeStyleboxOverride("panel", _boothBtnStyle);
        AddChild(_boothBtnFrame);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 3);
        _boothBtnFrame.AddChild(col);

        _boothOpenBtn = new Button
        {
            Text = "X-RAY",
            CustomMinimumSize = new Vector2(110f, 56f),
            Icon = _scanBtnTex,
            ExpandIcon = true,
            TooltipText = "Open Baggage X-Ray Conveyor Station"
        };
        _boothOpenBtn.AddThemeFontOverride("font", _titleFont);
        _boothOpenBtn.AddThemeFontSizeOverride("font_size", 14);
        _boothOpenBtn.Pressed += OpenWorkspace;
        col.AddChild(_boothOpenBtn);

        _boothAlertBadge = new Label
        {
            Text = "X-RAY READY",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _boothAlertBadge.AddThemeFontOverride("font", _bodyFont);
        _boothAlertBadge.AddThemeFontSizeOverride("font_size", 10);
        _boothAlertBadge.AddThemeColorOverride("font_color", new Color(0.62f, 0.88f, 0.82f));
        col.AddChild(_boothAlertBadge);
    }

    private void BuildWorkspaceOverlay()
    {
        _workspaceRoot = new Control
        {
            Name = "XRayWorkspaceRoot",
            Position = new Vector2(1408f, 0f),
            Size = new Vector2(1408f, 950f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        AddChild(_workspaceRoot);

        // Industrial dark room backdrop
        var bg = new ColorRect
        {
            Color = new Color(0.08f, 0.09f, 0.10f, 0.99f),
            Size = new Vector2(1408f, 950f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _workspaceRoot.AddChild(bg);

        // --- TOP HEADER BAR (y: 0..54) ---
        var headerBar = new PanelContainer
        {
            Position = new Vector2(0f, 0f),
            Size = new Vector2(1408f, 54f)
        };
        headerBar.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.13f, 0.15f, 0.17f, 1.0f),
            BorderColor = new Color(0.32f, 0.38f, 0.42f),
            BorderWidthBottom = 3,
            ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 6, ContentMarginBottom = 6
        });
        _workspaceRoot.AddChild(headerBar);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 16);
        headerBar.AddChild(headerRow);

        var titleLbl = new Label
        {
            Text = "KUSESTAN BAGGAGE X-RAY STATION",
            VerticalAlignment = VerticalAlignment.Center
        };
        titleLbl.AddThemeFontOverride("font", _titleFont);
        titleLbl.AddThemeFontSizeOverride("font_size", 19);
        titleLbl.AddThemeColorOverride("font_color", new Color(0.92f, 0.85f, 0.65f));
        headerRow.AddChild(titleLbl);

        _headerWeightLabel = new Label
        {
            Text = "SCALE: --- kg",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _headerWeightLabel.AddThemeFontOverride("font", _bodyFont);
        _headerWeightLabel.AddThemeFontSizeOverride("font_size", 15);
        headerRow.AddChild(_headerWeightLabel);

        _backBtn = new Button
        {
            Text = "<- BACK TO BOOTH [ESC]",
            CustomMinimumSize = new Vector2(220f, 36f)
        };
        _backBtn.AddThemeFontOverride("font", _titleFont);
        _backBtn.AddThemeFontSizeOverride("font_size", 14);
        _backBtn.Pressed += CloseWorkspace;
        headerRow.AddChild(_backBtn);

        // --- TOP HALF: CONVEYOR BELT & X-RAY TUNNEL (y: 62..434) ---
        var conveyorFrame = new PanelContainer
        {
            Position = new Vector2(18f, 62f),
            Size = new Vector2(1372f, 372f)
        };
        conveyorFrame.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.11f, 0.12f, 0.14f, 1.0f),
            BorderColor = new Color(0.32f, 0.36f, 0.40f),
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 8, ContentMarginBottom = 8
        });
        _workspaceRoot.AddChild(conveyorFrame);

        var topVBox = new VBoxContainer();
        topVBox.AddThemeConstantOverride("separation", 6);
        conveyorFrame.AddChild(topVBox);

        _conveyorStage = new ConveyorStageView(_suitcaseTex, _tunnelTex, _conveyorTex, _bodyFont, _titleFont)
        {
            CustomMinimumSize = new Vector2(1348f, 304f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _conveyorStage.SuitcasePlacedOnBelt += () =>
        {
            UpdateBeltStatusText();
            UpdateBeltControlButtons();
        };
        topVBox.AddChild(_conveyorStage);

        // Conveyor Controls Row
        var ctrlRow = new HBoxContainer();
        ctrlRow.AddThemeConstantOverride("separation", 10);
        topVBox.AddChild(ctrlRow);

        _loadBeltBtn = MakeActionButton("PLACE SUITCASE ON BELT", 220f, () =>
        {
            _conveyorStage.PlaceSuitcaseAndStart();
            UpdateBeltControlButtons();
        });
        ctrlRow.AddChild(_loadBeltBtn);

        _reverseBtn = MakeActionButton("<< REV", 96f, () =>
        {
            _conveyorStage.SetDirection(-1);
            UpdateBeltControlButtons();
        });
        ctrlRow.AddChild(_reverseBtn);

        _playPauseBtn = MakeActionButton("PAUSE / SCAN", 148f, TogglePlayPause);
        ctrlRow.AddChild(_playPauseBtn);

        _resetBeltBtn = MakeActionButton("RESCAN", 104f, () =>
        {
            _conveyorStage.RestartBelt();
            UpdateBeltControlButtons();
        });
        ctrlRow.AddChild(_resetBeltBtn);

        _beltStatusLabel = new Label
        {
            Text = "CONVEYOR: Click the suitcase or 'PLACE SUITCASE ON BELT' to begin scanning.",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        _beltStatusLabel.AddThemeFontOverride("font", _bodyFont);
        _beltStatusLabel.AddThemeFontSizeOverride("font_size", 13);
        _beltStatusLabel.AddThemeColorOverride("font_color", new Color(0.84f, 0.88f, 0.82f));
        ctrlRow.AddChild(_beltStatusLabel);

        // --- BOTTOM HALF: CRT X-RAY MONITOR + CONTROL DECK (y: 444..934) ---
        var bottomRow = new HBoxContainer
        {
            Position = new Vector2(18f, 444f),
            Size = new Vector2(1372f, 490f)
        };
        bottomRow.AddThemeConstantOverride("separation", 14);
        _workspaceRoot.AddChild(bottomRow);

        // Left/Center: CRT Monitor Housing (920px wide)
        var crtHousing = new PanelContainer
        {
            CustomMinimumSize = new Vector2(920f, 490f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        crtHousing.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.14f, 0.16f, 0.15f, 1.0f),
            BorderColor = new Color(0.30f, 0.42f, 0.38f),
            BorderWidthLeft = 4, BorderWidthRight = 4, BorderWidthTop = 4, BorderWidthBottom = 4,
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 10, ContentMarginBottom = 10
        });
        bottomRow.AddChild(crtHousing);

        var crtVBox = new VBoxContainer();
        crtVBox.AddThemeConstantOverride("separation", 8);
        crtHousing.AddChild(crtVBox);

        var crtTopBar = new HBoxContainer();
        crtTopBar.AddThemeConstantOverride("separation", 8);
        crtVBox.AddChild(crtTopBar);

        var crtTitle = new Label
        {
            Text = "CRT LIVE X-RAY MONITOR  (Click revealed silhouettes to TAG)",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        crtTitle.AddThemeFontOverride("font", _titleFont);
        crtTitle.AddThemeFontSizeOverride("font_size", 13);
        crtTitle.AddThemeColorOverride("font_color", new Color(0.45f, 0.95f, 0.68f));
        crtTopBar.AddChild(crtTitle);

        _filterStdBtn = MakeActionButton("[1] STANDARD", 122f, () => SetFilter(FilterMode.Standard));
        _filterMetalBtn = MakeActionButton("[2] METAL/TECH", 134f, () => SetFilter(FilterMode.MetalTech));
        _filterOrgBtn = MakeActionButton("[3] ORGANIC/MANA", 150f, () => SetFilter(FilterMode.OrganicArcane));
        crtTopBar.AddChild(_filterStdBtn);
        crtTopBar.AddChild(_filterMetalBtn);
        crtTopBar.AddChild(_filterOrgBtn);

        _crtView = new CrtXRayView(_bodyFont)
        {
            CustomMinimumSize = new Vector2(884f, 418f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _crtView.ItemInspected += OnCrtItemInspected;
        crtVBox.AddChild(_crtView);

        // Right: Inspection Deck (438px wide)
        var deckPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(438f, 490f)
        };
        deckPanel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.906f, 0.851f, 0.725f, 0.98f),
            BorderColor = new Color(0.24f, 0.18f, 0.13f, 1.0f),
            BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3,
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 12, ContentMarginBottom = 12
        });
        bottomRow.AddChild(deckPanel);

        var deckVBox = new VBoxContainer();
        deckVBox.AddThemeConstantOverride("separation", 10);
        deckPanel.AddChild(deckVBox);

        var deckHeader = new Label { Text = "INSPECTION REPORT & CONTRABAND" };
        deckHeader.AddThemeFontOverride("font", _titleFont);
        deckHeader.AddThemeFontSizeOverride("font_size", 15);
        deckHeader.AddThemeColorOverride("font_color", new Color(0.149f, 0.102f, 0.071f));
        deckVBox.AddChild(deckHeader);

        deckVBox.AddChild(new ColorRect { Color = new Color(0.24f, 0.18f, 0.13f), CustomMinimumSize = new Vector2(0, 2) });

        _deckWeightLabel = new Label
        {
            Text = "WEIGHT CHECK:\nWaiting for entrant...",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _deckWeightLabel.AddThemeFontOverride("font", _bodyFont);
        _deckWeightLabel.AddThemeFontSizeOverride("font_size", 13);
        _deckWeightLabel.AddThemeColorOverride("font_color", new Color(0.149f, 0.102f, 0.071f));
        deckVBox.AddChild(_deckWeightLabel);

        deckVBox.AddChild(new ColorRect { Color = new Color(0.58f, 0.49f, 0.36f), CustomMinimumSize = new Vector2(0, 1) });

        _deckBannedLabel = new Label
        {
            Text = "BANNED TODAY:\n• None",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _deckBannedLabel.AddThemeFontOverride("font", _bodyFont);
        _deckBannedLabel.AddThemeFontSizeOverride("font_size", 13);
        _deckBannedLabel.AddThemeColorOverride("font_color", new Color(0.64f, 0.14f, 0.14f));
        deckVBox.AddChild(_deckBannedLabel);

        deckVBox.AddChild(new ColorRect { Color = new Color(0.58f, 0.49f, 0.36f), CustomMinimumSize = new Vector2(0, 1) });

        _deckEvidenceLabel = new Label
        {
            Text = "TAGGED ITEMS:\n(None yet — scan suitcase & click silhouettes on CRT)",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _deckEvidenceLabel.AddThemeFontOverride("font", _bodyFont);
        _deckEvidenceLabel.AddThemeFontSizeOverride("font_size", 13);
        _deckEvidenceLabel.AddThemeColorOverride("font_color", new Color(0.24f, 0.18f, 0.13f));
        deckVBox.AddChild(_deckEvidenceLabel);

        var tipLbl = new Label
        {
            Text = "TIP: Heavy bags can contain harmless items (e.g. Sculpting Stone). Always verify on CRT before denying!",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        tipLbl.AddThemeFontOverride("font", _bodyFont);
        tipLbl.AddThemeFontSizeOverride("font_size", 11);
        tipLbl.AddThemeColorOverride("font_color", new Color(0.38f, 0.29f, 0.21f));
        deckVBox.AddChild(tipLbl);
    }

    // =========================================================================
    // INTERACTION & STATE UPDATES
    // =========================================================================

    private void OnDiscrepancyResolved(DiscrepancyInspector.ReportResult result, string reason)
    {
        if (result == DiscrepancyInspector.ReportResult.Discrepancy && _toolEnabled)
        {
            _discrepancyAlert = true;
            RefreshBoothButtonAppearance();
        }
    }

    private void OnCrtItemInspected(string itemName, bool isContraband)
    {
        _hasInspectedAny = true;
        if (isContraband)
            _contrabandFlagged = true;

        string entry = isContraband ? $"[!] CONTRABAND: {itemName} -> DENY!" : $"[OK] {itemName} (Harmless)";
        if (!_flaggedLog.Contains(entry))
            _flaggedLog.Add(entry);

        UpdateEvidenceReadout();
        RefreshBoothButtonAppearance();
        ItemInspected?.Invoke(itemName, isContraband);
    }

    private void TogglePlayPause()
    {
        if (_conveyorStage == null) return;
        if (!_conveyorStage.IsSuitcaseOnBelt)
            _conveyorStage.PlaceSuitcaseAndStart();
        else
            _conveyorStage.TogglePause();
        UpdateBeltControlButtons();
    }

    private void SetFilter(FilterMode mode)
    {
        _crtView?.SetFilterMode(mode);
        HighlightFilterButton(_filterStdBtn, mode == FilterMode.Standard, new Color(0.18f, 0.48f, 0.30f));
        HighlightFilterButton(_filterMetalBtn, mode == FilterMode.MetalTech, new Color(0.16f, 0.38f, 0.62f));
        HighlightFilterButton(_filterOrgBtn, mode == FilterMode.OrganicArcane, new Color(0.56f, 0.32f, 0.16f));
    }

    private void HighlightFilterButton(Button btn, bool active, Color activeColor)
    {
        if (btn == null) return;
        btn.Modulate = active ? new Color(1.0f, 1.0f, 1.0f) : new Color(0.72f, 0.72f, 0.72f);
        var style = new StyleBoxFlat
        {
            BgColor = active ? activeColor : new Color(0.16f, 0.18f, 0.20f),
            BorderColor = active ? Colors.White : new Color(0.35f, 0.38f, 0.40f),
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4
        };
        btn.AddThemeStyleboxOverride("normal", style);
        btn.AddThemeStyleboxOverride("hover", style);
    }

    private void UpdateWeightReadouts()
    {
        if (_currentWeight == null)
        {
            if (_headerWeightLabel != null)
            {
                _headerWeightLabel.Text = "BOOTH SCALE: NO READING";
                _headerWeightLabel.AddThemeColorOverride("font_color", Colors.White);
            }
            if (_deckWeightLabel != null)
                _deckWeightLabel.Text = "WEIGHT CHECK:\nNo scale reading available.";
            return;
        }

        if (_currentWeight.IsHeavy)
        {
            if (_headerWeightLabel != null)
            {
                _headerWeightLabel.Text = $"SCALE: {_currentWeight.MeasuredKg} kg  [+{_currentWeight.ExcessKg} kg MISMATCH vs TICKET: {_currentWeight.DeclaredKg} kg!]";
                _headerWeightLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.42f, 0.30f));
            }
            if (_deckWeightLabel != null)
            {
                _deckWeightLabel.Text = $"WEIGHT CHECK: MISMATCH (+{_currentWeight.ExcessKg} kg)\nScale Measured: {_currentWeight.MeasuredKg} kg\nBaggage Ticket: {_currentWeight.DeclaredKg} kg\n({_currentWeight.SpeciesLabel} range: {_currentWeight.ExpectedMinKg}-{_currentWeight.ExpectedMaxKg} kg)";
                _deckWeightLabel.AddThemeColorOverride("font_color", new Color(0.64f, 0.14f, 0.14f));
            }
        }
        else
        {
            if (_headerWeightLabel != null)
            {
                _headerWeightLabel.Text = $"SCALE: {_currentWeight.MeasuredKg} kg  (Matches Baggage Ticket: {_currentWeight.DeclaredKg} kg)";
                _headerWeightLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.95f, 0.65f));
            }
            if (_deckWeightLabel != null)
            {
                _deckWeightLabel.Text = $"WEIGHT CHECK: MATCHED\nScale Measured: {_currentWeight.MeasuredKg} kg\nBaggage Ticket: {_currentWeight.DeclaredKg} kg\n({_currentWeight.SpeciesLabel} range: {_currentWeight.ExpectedMinKg}-{_currentWeight.ExpectedMaxKg} kg)";
                _deckWeightLabel.AddThemeColorOverride("font_color", new Color(0.16f, 0.42f, 0.21f));
            }
        }
    }

    private void UpdateEvidenceReadout()
    {
        if (_deckEvidenceLabel == null) return;
        if (_flaggedLog.Count == 0)
        {
            _deckEvidenceLabel.Text = "TAGGED ITEMS:\n(None yet — place suitcase on belt, then click silhouettes on the CRT monitor)";
            _deckEvidenceLabel.AddThemeColorOverride("font_color", new Color(0.24f, 0.18f, 0.13f));
            return;
        }

        _deckEvidenceLabel.Text = "TAGGED ITEMS:\n" + string.Join("\n", _flaggedLog);
        _deckEvidenceLabel.AddThemeColorOverride("font_color",
            _contrabandFlagged ? new Color(0.64f, 0.14f, 0.14f) : new Color(0.16f, 0.42f, 0.21f));
    }

    private void UpdateBeltStatusText()
    {
        if (_beltStatusLabel == null || _conveyorStage == null) return;
        if (!_conveyorStage.HasLuggage)
        {
            _beltStatusLabel.Text = "CONVEYOR: No suitcase declared by this entrant.";
        }
        else if (!_conveyorStage.IsSuitcaseOnBelt)
        {
            _beltStatusLabel.Text = "CONVEYOR: Click the suitcase on the left tray (or 'PLACE SUITCASE ON BELT') to start scanning.";
        }
        else if (_conveyorStage.IsScanningInsideTunnel)
        {
            int pct = Mathf.Clamp((int)(_conveyorStage.ScanProgress * 100f), 0, 100);
            _beltStatusLabel.Text = $"X-RAY BEAM ACTIVE ({pct}%) — Inspect silhouettes on the CRT monitor below! [SPACE = Pause]";
        }
        else if (_conveyorStage.ScanProgress >= 0.99f)
        {
            _beltStatusLabel.Text = "SCAN COMPLETE — Full X-Ray image frozen on CRT below. Click items to tag or hit RESCAN.";
        }
        else
        {
            _beltStatusLabel.Text = _conveyorStage.IsRunning ? "CONVEYOR MOVING — Advancing suitcase toward X-Ray tunnel..." : "CONVEYOR PAUSED — Press [SPACE] or 'PAUSE / SCAN' to resume.";
        }
    }

    private void UpdateBeltControlButtons()
    {
        if (_conveyorStage == null) return;
        bool hasBag = _conveyorStage.HasLuggage;
        if (_loadBeltBtn != null) _loadBeltBtn.Disabled = !hasBag || _conveyorStage.IsSuitcaseOnBelt;
        if (_playPauseBtn != null) _playPauseBtn.Disabled = !hasBag;
        if (_reverseBtn != null) _reverseBtn.Disabled = !hasBag || !_conveyorStage.IsSuitcaseOnBelt;
        if (_resetBeltBtn != null) _resetBeltBtn.Disabled = !hasBag || !_conveyorStage.IsSuitcaseOnBelt;
    }

    private void RefreshBoothButtonAppearance()
    {
        if (_boothBtnStyle == null || _boothAlertBadge == null) return;

        if (!_toolEnabled)
        {
            _boothBtnStyle.BgColor = new Color(0.10f, 0.11f, 0.13f, 0.75f);
            _boothBtnStyle.BorderColor = new Color(0.28f, 0.30f, 0.33f);
            _boothAlertBadge.Text = "STANDBY";
            _boothAlertBadge.AddThemeColorOverride("font_color", new Color(0.55f, 0.55f, 0.58f));
            return;
        }

        if (_contrabandFlagged)
        {
            _boothBtnStyle.BgColor = new Color(0.38f, 0.09f, 0.09f, 0.96f);
            _boothBtnStyle.BorderColor = new Color(1.0f, 0.32f, 0.28f);
            _boothAlertBadge.Text = "CONTRABAND!";
            _boothAlertBadge.AddThemeColorOverride("font_color", new Color(1.0f, 0.45f, 0.40f));
        }
        else if (_weightAlert || _discrepancyAlert)
        {
            _boothBtnStyle.BorderColor = new Color(1.0f, 0.55f, 0.22f);
            _boothAlertBadge.Text = _weightAlert ? "WEIGHT ALERT!" : "CHECK X-RAY!";
            _boothAlertBadge.AddThemeColorOverride("font_color", new Color(1.0f, 0.75f, 0.32f));
        }
        else if (_hasInspectedAny)
        {
            _boothBtnStyle.BgColor = new Color(0.10f, 0.22f, 0.14f, 0.95f);
            _boothBtnStyle.BorderColor = new Color(0.36f, 0.85f, 0.52f);
            _boothAlertBadge.Text = "BAG SCANNED";
            _boothAlertBadge.AddThemeColorOverride("font_color", new Color(0.55f, 0.95f, 0.65f));
        }
        else
        {
            _boothBtnStyle.BgColor = new Color(0.11f, 0.15f, 0.17f, 0.95f);
            _boothBtnStyle.BorderColor = new Color(0.36f, 0.60f, 0.62f);
            _boothAlertBadge.Text = "X-RAY READY";
            _boothAlertBadge.AddThemeColorOverride("font_color", new Color(0.65f, 0.90f, 0.85f));
        }
    }

    private Button MakeActionButton(string text, float minWidth, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(minWidth, 34f)
        };
        btn.AddThemeFontOverride("font", _bodyFont);
        btn.AddThemeFontSizeOverride("font_size", 12);
        btn.Pressed += onClick;
        return btn;
    }

    private static Font LoadFontSafe(string path) => ResourceLoader.Exists(path) ? GD.Load<Font>(path) : null;
    private static Texture2D LoadTexSafe(string path) => ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;

    // =========================================================================
    // INNER VIEW 1: TOP-HALF CONVEYOR BELT + X-RAY TUNNEL
    // =========================================================================

    private partial class ConveyorStageView : Control
    {
        public event Action SuitcasePlacedOnBelt;

        private readonly Texture2D _suitcaseTex;
        private readonly Texture2D _tunnelTex;
        private readonly Texture2D _conveyorTex;
        private readonly Font _bodyFont;
        private readonly Font _titleFont;

        public bool HasLuggage { get; private set; }
        public bool IsSuitcaseOnBelt { get; private set; }
        public bool IsRunning { get; private set; }
        public float ScanProgress { get; private set; } // 0.0 (left) -> 1.0 (right)
        public bool IsScanningInsideTunnel => IsSuitcaseOnBelt && ScanProgress >= 0.18f && ScanProgress <= 0.84f;

        private int _direction = 1;
        private float _beltScrollOffset;
        private float _beaconPhase;
        private Rect2 _stagingSuitcaseRect;

        public ConveyorStageView(Texture2D suitcase, Texture2D tunnel, Texture2D conveyor, Font bodyFont, Font titleFont)
        {
            _suitcaseTex = suitcase;
            _tunnelTex = tunnel;
            _conveyorTex = conveyor;
            _bodyFont = bodyFont;
            _titleFont = titleFont;
            MouseFilter = MouseFilterEnum.Stop;
            TextureFilter = TextureFilterEnum.Nearest;
        }

        public void ResetForNewEntrant(bool hasLuggage)
        {
            HasLuggage = hasLuggage;
            IsSuitcaseOnBelt = false;
            IsRunning = false;
            ScanProgress = 0.0f;
            _direction = 1;
            QueueRedraw();
        }

        public void PlaceSuitcaseAndStart()
        {
            if (!HasLuggage) return;
            IsSuitcaseOnBelt = true;
            IsRunning = true;
            _direction = 1;
            if (ScanProgress >= 0.99f) ScanProgress = 0.0f;
            SuitcasePlacedOnBelt?.Invoke();
            QueueRedraw();
        }

        public void TogglePause()
        {
            if (!HasLuggage || !IsSuitcaseOnBelt) return;
            if (ScanProgress >= 0.99f && _direction > 0)
                ScanProgress = 0.0f;
            IsRunning = !IsRunning;
            QueueRedraw();
        }

        public void Pause()
        {
            IsRunning = false;
            QueueRedraw();
        }

        public void SetDirection(int dir)
        {
            if (!HasLuggage || !IsSuitcaseOnBelt) return;
            _direction = dir < 0 ? -1 : 1;
            IsRunning = true;
            QueueRedraw();
        }

        public void RestartBelt()
        {
            if (!HasLuggage) return;
            IsSuitcaseOnBelt = true;
            ScanProgress = 0.0f;
            _direction = 1;
            IsRunning = true;
            QueueRedraw();
        }

        public void StepConveyor(float dt)
        {
            _beaconPhase += dt * 4.0f;
            if (!IsRunning || !IsSuitcaseOnBelt)
            {
                if (IsScanningInsideTunnel) QueueRedraw();
                return;
            }

            // Slow, inspectable traversal (~7.5 seconds across full conveyor)
            const float speed = 0.135f;
            ScanProgress += _direction * speed * dt;
            _beltScrollOffset = (_beltScrollOffset + _direction * 110f * dt) % 64f;
            if (_beltScrollOffset < 0f) _beltScrollOffset += 64f;

            if (ScanProgress >= 1.0f)
            {
                ScanProgress = 1.0f;
                IsRunning = false;
            }
            else if (ScanProgress <= 0.0f)
            {
                ScanProgress = 0.0f;
                IsRunning = false;
            }
            QueueRedraw();
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton btn && btn.ButtonIndex == MouseButton.Left && btn.Pressed)
            {
                if (HasLuggage && !IsSuitcaseOnBelt && _stagingSuitcaseRect.Grow(16f).HasPoint(btn.Position))
                {
                    PlaceSuitcaseAndStart();
                }
            }
        }

        public override void _Draw()
        {
            Vector2 s = Size;
            // Industrial tiled wall background
            DrawRect(new Rect2(0, 0, s.X, s.Y), new Color(0.14f, 0.15f, 0.16f));
            for (float gx = 0; gx < s.X; gx += 64f)
                DrawLine(new Vector2(gx, 0), new Vector2(gx, s.Y), new Color(0.18f, 0.19f, 0.21f), 1f);
            for (float gy = 0; gy < s.Y; gy += 64f)
                DrawLine(new Vector2(0, gy), new Vector2(s.X, gy), new Color(0.18f, 0.19f, 0.21f), 1f);

            // Belt track coordinates
            float beltY = s.Y - 76f;
            float beltH = 48f;
            float beltLeft = 175f;
            float beltRight = s.X - 40f;

            // Left staging table (where suitcase rests before being placed on conveyor)
            Rect2 stageRect = new Rect2(14f, beltY - 6f, 152f, beltH + 22f);
            DrawRect(stageRect, new Color(0.24f, 0.20f, 0.16f));
            DrawRect(stageRect, new Color(0.55f, 0.46f, 0.34f), false, 2f);
            if (_bodyFont != null)
                DrawString(_bodyFont, new Vector2(24f, beltY + 42f), "STAGING TRAY", HorizontalAlignment.Left, -1, 11, new Color(0.86f, 0.78f, 0.62f));

            // Conveyor legs
            DrawRect(new Rect2(beltLeft + 24f, beltY + beltH, 16f, 26f), new Color(0.22f, 0.25f, 0.28f));
            DrawRect(new Rect2(beltRight - 40f, beltY + beltH, 16f, 26f), new Color(0.22f, 0.25f, 0.28f));

            // Tiled scrolling conveyor belt
            if (_conveyorTex != null)
            {
                for (float x = beltLeft - 64f + _beltScrollOffset; x < beltRight; x += 64f)
                {
                    float drawX = Mathf.Max(beltLeft, x);
                    float drawEnd = Mathf.Min(beltRight, x + 64f);
                    if (drawEnd <= drawX) continue;
                    Rect2 dst = new Rect2(drawX, beltY, drawEnd - drawX, beltH);
                    float srcX = drawX - x;
                    Rect2 src = new Rect2(srcX, 0f, drawEnd - drawX, 32f);
                    DrawTextureRectRegion(_conveyorTex, dst, src);
                }
            }
            else
            {
                DrawRect(new Rect2(beltLeft, beltY, beltRight - beltLeft, beltH), new Color(0.18f, 0.20f, 0.22f));
            }
            DrawRect(new Rect2(beltLeft, beltY, beltRight - beltLeft, beltH), new Color(0.45f, 0.50f, 0.54f), false, 2f);

            // Tunnel dimensions (centered on conveyor)
            float tunnelW = 360f;
            float tunnelH = 248f;
            float tunnelX = (beltLeft + beltRight) * 0.5f - tunnelW * 0.5f;
            float tunnelY = beltY - tunnelH + 34f;

            // Suitcase sprite (drawn BEHIND the shielded tunnel so it enters/exits naturally!)
            float bagW = 144f;
            float bagH = 96f;
            if (HasLuggage)
            {
                Vector2 bagPos;
                if (!IsSuitcaseOnBelt)
                {
                    bagPos = new Vector2(18f, beltY - bagH + 6f);
                    _stagingSuitcaseRect = new Rect2(bagPos, new Vector2(bagW, bagH));
                    // Subtle highlight around clickable staging suitcase
                    float glow = 0.55f + 0.45f * Mathf.Sin(_beaconPhase);
                    DrawRect(_stagingSuitcaseRect.Grow(4f), new Color(0.96f, 0.80f, 0.32f, 0.30f * glow));
                    DrawRect(_stagingSuitcaseRect.Grow(4f), new Color(0.96f, 0.80f, 0.32f, 0.85f), false, 2f);
                }
                else
                {
                    float travelStart = beltLeft + 12f;
                    float travelEnd = beltRight - bagW - 12f;
                    float bagX = Mathf.Lerp(travelStart, travelEnd, ScanProgress);
                    bagPos = new Vector2(bagX, beltY - bagH + 10f);
                }

                if (_suitcaseTex != null)
                {
                    DrawTextureRect(_suitcaseTex, new Rect2(bagPos, new Vector2(bagW, bagH)), false);
                }
                else
                {
                    DrawRect(new Rect2(bagPos, new Vector2(bagW, bagH)), new Color(0.45f, 0.28f, 0.16f));
                }

                if (!IsSuitcaseOnBelt && _bodyFont != null)
                {
                    DrawString(_bodyFont, new Vector2(20f, bagPos.Y - 12f), "CLICK TO LOAD ->", HorizontalAlignment.Left, -1, 12, new Color(0.98f, 0.84f, 0.40f));
                }
            }

            // Shielded X-Ray Tunnel Arch (drawn IN FRONT OF suitcase!)
            if (_tunnelTex != null)
            {
                DrawTextureRect(_tunnelTex, new Rect2(tunnelX, tunnelY, tunnelW, tunnelH), false);
            }
            else
            {
                DrawRect(new Rect2(tunnelX, tunnelY, tunnelW, tunnelH), new Color(0.24f, 0.28f, 0.30f));
            }

            // Live Radiation Status Beacon on top of tunnel
            Color beaconColor = IsScanningInsideTunnel
                ? new Color(1.0f, 0.25f + 0.35f * (0.5f + 0.5f * Mathf.Sin(_beaconPhase * 2.5f)), 0.15f)
                : (IsRunning ? new Color(0.95f, 0.78f, 0.22f) : new Color(0.22f, 0.82f, 0.45f));
            DrawRect(new Rect2(tunnelX + tunnelW * 0.5f - 18f, tunnelY + 8f, 36f, 12f), beaconColor);

            if (_titleFont != null)
            {
                string statusTag = IsScanningInsideTunnel ? "X-RAY EMITTING" : "KUS-SCAN MK.IV";
                DrawString(_titleFont, new Vector2(tunnelX + 76f, tunnelY + 132f), statusTag, HorizontalAlignment.Left, -1, 14,
                    IsScanningInsideTunnel ? new Color(1.0f, 0.55f, 0.32f) : new Color(0.70f, 0.80f, 0.78f));
            }
        }
    }

    // =========================================================================
    // INNER VIEW 2: BOTTOM-HALF LIVE CRT X-RAY MONITOR
    // =========================================================================

    private partial class CrtXRayView : Control
    {
        public event Action<string, bool> ItemInspected;

        private readonly Font _font;
        private readonly List<LuggageItem> _items = new();
        private readonly List<Vector2> _itemPositions = new();
        private readonly HashSet<int> _inspectedIndices = new();
        private readonly HashSet<string> _bannedSet = new(StringComparer.OrdinalIgnoreCase);

        private FilterMode _filter = FilterMode.Standard;
        private float _scanProgress;
        private float _maxRevealedProgress;
        private bool _suitcaseOnBelt;
        private bool _insideTunnel;

        public CrtXRayView(Font font)
        {
            _font = font;
            MouseFilter = MouseFilterEnum.Stop;
        }

        public void Setup(List<LuggageItem> items, string[] bannedItems)
        {
            _items.Clear();
            _itemPositions.Clear();
            _inspectedIndices.Clear();
            _bannedSet.Clear();
            _scanProgress = 0f;
            _maxRevealedProgress = 0f;
            _suitcaseOnBelt = false;
            _insideTunnel = false;

            if (bannedItems != null)
            {
                foreach (string b in bannedItems)
                    if (!string.IsNullOrWhiteSpace(b)) _bannedSet.Add(b.Trim());
            }

            if (items != null)
            {
                int count = items.Count;
                for (int i = 0; i < count; i++)
                {
                    LuggageItem item = items[i];
                    _items.Add(item);
                    float nx = item.X >= 0.0f ? Mathf.Clamp(item.X, 0.14f, 0.86f) : ((i % 3) + 0.5f) / 3.0f;
                    float ny = item.Y >= 0.0f ? Mathf.Clamp(item.Y, 0.22f, 0.80f) : ((i / 3) + 0.5f) / Mathf.Max(1, (count + 2) / 3);
                    _itemPositions.Add(new Vector2(nx, ny));
                }
            }
            QueueRedraw();
        }

        public void ResetState()
        {
            _items.Clear();
            _itemPositions.Clear();
            _inspectedIndices.Clear();
            _scanProgress = 0f;
            _maxRevealedProgress = 0f;
            _suitcaseOnBelt = false;
            _insideTunnel = false;
            QueueRedraw();
        }

        public void SetFilterMode(FilterMode mode)
        {
            _filter = mode;
            QueueRedraw();
        }

        public void SetScanProgress(float progress, bool onBelt, bool insideTunnel)
        {
            _scanProgress = progress;
            _suitcaseOnBelt = onBelt;
            _insideTunnel = insideTunnel;
            // Reveal luggage interior progressively as suitcase passes through tunnel (0.18 -> 0.82)
            float reveal = Mathf.Clamp((progress - 0.18f) / 0.64f, 0f, 1f);
            if (reveal > _maxRevealedProgress)
                _maxRevealedProgress = reveal;
            QueueRedraw();
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton btn && btn.ButtonIndex == MouseButton.Left && btn.Pressed)
            {
                TryInspectAt(btn.Position);
            }
        }

        private Rect2 GetBagRect()
        {
            return new Rect2(64f, 44f, Size.X - 128f, Size.Y - 82f);
        }

        private void TryInspectAt(Vector2 pos)
        {
            if (!_suitcaseOnBelt || _maxRevealedProgress <= 0.02f)
                return;

            Rect2 bag = GetBagRect();
            for (int i = 0; i < _items.Count; i++)
            {
                if (_itemPositions[i].X > _maxRevealedProgress + 0.04f)
                    continue;

                Vector2 center = new Vector2(
                    bag.Position.X + _itemPositions[i].X * bag.Size.X,
                    bag.Position.Y + _itemPositions[i].Y * bag.Size.Y
                );

                if (pos.DistanceTo(center) <= 52f)
                {
                    _inspectedIndices.Add(i);
                    bool isContraband = _bannedSet.Contains(_items[i].Name.Trim());
                    ItemInspected?.Invoke(_items[i].Name, isContraband);
                    QueueRedraw();
                    return;
                }
            }
        }

        private static string ClassifyItem(string name, string shape)
        {
            string lower = (name ?? "").ToLowerInvariant();
            if (lower.Contains("pistol") || lower.Contains("drone") || lower.Contains("detonator") ||
                lower.Contains("watch") || lower.Contains("seal") || lower.Contains("tin") || shape == "long")
                return "metal";
            if (lower.Contains("mana") || lower.Contains("spore") || lower.Contains("herb") ||
                lower.Contains("tea") || lower.Contains("crystal") || shape == "round")
                return "organic";
            return "harmless";
        }

        public override void _Draw()
        {
            Vector2 s = Size;
            // CRT Phosphor screen background tinted by active filter
            Color screenBg = _filter switch
            {
                FilterMode.MetalTech => new Color(0.03f, 0.06f, 0.11f),
                FilterMode.OrganicArcane => new Color(0.08f, 0.05f, 0.04f),
                _ => new Color(0.03f, 0.08f, 0.06f)
            };
            DrawRect(new Rect2(0, 0, s.X, s.Y), screenBg);

            // Subtle CRT scanlines (toggled by Visual FX setting)
            if (Game.Core.SettingsManager.VisualFxEnabled)
            {
                for (float y = 0; y < s.Y; y += 4f)
                    DrawLine(new Vector2(0, y), new Vector2(s.X, y), new Color(0f, 0f, 0f, 0.22f), 1f);
            }

            Rect2 bag = GetBagRect();

            if (!_suitcaseOnBelt || _maxRevealedProgress <= 0.01f)
            {
                DrawRect(bag, new Color(0.20f, 0.42f, 0.34f, 0.35f), false, 2f);
                if (_font != null)
                {
                    string msg = _items.Count == 0
                        ? "NO BAGGAGE LOADED"
                        : "NO SIGNAL — PLACE SUITCASE ON CONVEYOR ABOVE TO SCAN";
                    DrawString(_font, new Vector2(bag.Position.X + 24f, s.Y * 0.5f), msg, HorizontalAlignment.Left, -1, 15, new Color(0.45f, 0.78f, 0.62f));
                }
                return;
            }

            // Revealed portion of the suitcase X-Ray frame
            float revealedW = bag.Size.X * _maxRevealedProgress;
            Rect2 revealedRect = new Rect2(bag.Position.X, bag.Position.Y, revealedW, bag.Size.Y);
            Color bagFill = _filter switch
            {
                FilterMode.MetalTech => new Color(0.06f, 0.16f, 0.26f, 0.65f),
                FilterMode.OrganicArcane => new Color(0.20f, 0.12f, 0.08f, 0.65f),
                _ => new Color(0.06f, 0.20f, 0.14f, 0.65f)
            };
            Color bagOutline = _filter switch
            {
                FilterMode.MetalTech => new Color(0.32f, 0.72f, 1.0f, 0.90f),
                FilterMode.OrganicArcane => new Color(0.95f, 0.62f, 0.28f, 0.90f),
                _ => new Color(0.32f, 0.92f, 0.62f, 0.90f)
            };
            DrawRect(revealedRect, bagFill);
            DrawRect(revealedRect, bagOutline, false, 2f);

            // Live vertical X-Ray scan beam while inside tunnel
            if (_insideTunnel)
            {
                float beamX = bag.Position.X + Mathf.Clamp((_scanProgress - 0.18f) / 0.64f, 0f, 1f) * bag.Size.X;
                DrawRect(new Rect2(beamX - 6f, bag.Position.Y - 12f, 12f, bag.Size.Y + 24f), new Color(0.55f, 1.0f, 0.80f, 0.22f));
                DrawLine(new Vector2(beamX, bag.Position.Y - 12f), new Vector2(beamX, bag.Position.Y + bag.Size.Y + 12f), new Color(0.75f, 1.0f, 0.88f, 0.95f), 2f);
            }

            // Draw revealed luggage items
            for (int i = 0; i < _items.Count; i++)
            {
                if (_itemPositions[i].X > _maxRevealedProgress + 0.03f)
                    continue;

                Vector2 center = new Vector2(
                    bag.Position.X + _itemPositions[i].X * bag.Size.X,
                    bag.Position.Y + _itemPositions[i].Y * bag.Size.Y
                );

                bool inspected = _inspectedIndices.Contains(i);
                bool isContraband = _bannedSet.Contains(_items[i].Name.Trim());
                string cat = ClassifyItem(_items[i].Name, _items[i].Shape);

                // Filter emphasis
                float alpha = 0.85f;
                Color baseColor = new Color(0.50f, 0.95f, 0.78f);
                if (_filter == FilterMode.MetalTech)
                {
                    baseColor = cat == "metal" ? new Color(0.35f, 0.85f, 1.0f) : new Color(0.28f, 0.40f, 0.50f);
                    alpha = cat == "metal" ? 0.96f : 0.35f;
                }
                else if (_filter == FilterMode.OrganicArcane)
                {
                    baseColor = cat == "organic" ? new Color(1.0f, 0.64f, 0.22f) : new Color(0.40f, 0.35f, 0.30f);
                    alpha = cat == "organic" ? 0.96f : 0.35f;
                }

                Color shapeColor = inspected
                    ? (isContraband ? new Color(1.0f, 0.28f, 0.28f, 0.96f) : new Color(0.42f, 0.95f, 0.56f, 0.90f))
                    : new Color(baseColor.R, baseColor.G, baseColor.B, alpha);

                DrawItemSilhouette(center, _items[i].Shape, shapeColor);

                // Selection / tag frame
                if (inspected)
                {
                    DrawRect(new Rect2(center.X - 42f, center.Y - 28f, 84f, 56f), shapeColor, false, 2f);
                }

                if (_font != null)
                {
                    string lbl = inspected
                        ? (isContraband ? $"!! {_items[i].Name} !!" : _items[i].Name)
                        : "[CLICK TO TAG]";
                    DrawString(_font, center + new Vector2(-52f, 40f), lbl, HorizontalAlignment.Left, -1, 12, shapeColor);
                }
            }

            // CRT inner border glow
            DrawRect(new Rect2(1, 1, s.X - 2, s.Y - 2), new Color(0.25f, 0.45f, 0.38f, 0.55f), false, 2f);
        }

        private void DrawItemSilhouette(Vector2 center, string shape, Color color)
        {
            switch ((shape ?? "box").ToLowerInvariant())
            {
                case "long":
                    DrawRect(new Rect2(center.X - 38f, center.Y - 9f, 76f, 18f), color);
                    DrawRect(new Rect2(center.X - 28f, center.Y + 6f, 16f, 16f), color);
                    break;
                case "round":
                    DrawCircle(center, 22f, color);
                    DrawArc(center, 26f, 0, Mathf.Tau, 24, color, 2f);
                    break;
                case "small":
                    DrawRect(new Rect2(center.X - 18f, center.Y - 14f, 36f, 28f), color);
                    break;
                default:
                    DrawRect(new Rect2(center.X - 30f, center.Y - 20f, 60f, 40f), color);
                    break;
            }
        }
    }
}
