namespace Game.Levels.Day6To8;

using Godot;
using System.Collections.Generic;

/// <summary>
/// Floating top-left tabbed toolkit overlay with an optional always-visible status strip (Weight Scale)
/// and alert badges on tabs (e.g., incoming Radio broadcast or Moral Dilemma event).
/// </summary>
public partial class BorderToolkit : CanvasLayer
{
    private const string FontPath = "res://Assets/Fonts/Font2.ttf";

    private Control _root;
    private VBoxContainer _vbox;
    private HBoxContainer _tabBar;
    private Control _statusSlot;
    private PanelContainer _contentPanel;
    private MarginContainer _contentMargin;

    private readonly Dictionary<string, Control> _tabs = new();
    private readonly Dictionary<string, Button> _tabButtons = new();
    private readonly HashSet<string> _alertTabs = new();
    private string _activeTab = null;

    public BorderToolkit()
    {
        Layer = 5;
        BuildUi();
    }

    private void BuildUi()
    {
        _root = new Control
        {
            Name = "ToolkitRoot",
            Position = new Vector2(12.0f, 12.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        var theme = new Theme { DefaultFontSize = 14 };
        if (ResourceLoader.Exists(FontPath))
        {
            var font = GD.Load<Font>(FontPath);
            if (font != null)
            {
                theme.DefaultFont = font;
            }
        }
        _root.Theme = theme;
        AddChild(_root);

        _vbox = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _vbox.AddThemeConstantOverride("separation", 6);
        _root.AddChild(_vbox);

        _tabBar = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _tabBar.AddThemeConstantOverride("separation", 6);
        _vbox.AddChild(_tabBar);

        _statusSlot = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _vbox.AddChild(_statusSlot);

        _contentPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(436.0f, 360.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            Visible = false
        };

        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.09f, 0.11f, 0.94f),
            BorderColor = new Color(0.45f, 0.48f, 0.52f, 1.0f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4
        };
        _contentPanel.AddThemeStyleboxOverride("panel", panelStyle);
        _vbox.AddChild(_contentPanel);

        _contentMargin = new MarginContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _contentMargin.AddThemeConstantOverride("margin_left", 12);
        _contentMargin.AddThemeConstantOverride("margin_right", 12);
        _contentMargin.AddThemeConstantOverride("margin_top", 10);
        _contentMargin.AddThemeConstantOverride("margin_bottom", 10);
        _contentPanel.AddChild(_contentMargin);
    }

    public void AddStatusWidget(Control widget)
    {
        if (widget != null)
        {
            _statusSlot.AddChild(widget);
        }
    }

    public void AddTab(string title, Control content)
    {
        if (string.IsNullOrWhiteSpace(title) || content == null)
            return;

        var button = new Button
        {
            Text = title,
            CustomMinimumSize = new Vector2(82.0f, 30.0f)
        };
        button.Pressed += () => ToggleTab(title);
        _tabBar.AddChild(button);

        content.Visible = false;
        _contentMargin.AddChild(content);

        _tabs[title] = content;
        _tabButtons[title] = button;
    }

    public void SetTabAlert(string title, bool hasAlert)
    {
        if (!_tabButtons.TryGetValue(title, out Button btn))
            return;

        if (hasAlert)
        {
            _alertTabs.Add(title);
            btn.Text = title + " [!]";
        }
        else
        {
            _alertTabs.Remove(title);
            btn.Text = title;
        }
        UpdateButtonHighlights();
    }

    public void OpenTab(string title)
    {
        if (!_tabs.ContainsKey(title))
            return;

        _activeTab = title;
        foreach (var kvp in _tabs)
        {
            kvp.Value.Visible = kvp.Key == title;
        }
        _contentPanel.Visible = true;
        UpdateButtonHighlights();
    }

    public void CloseAll()
    {
        _activeTab = null;
        foreach (var kvp in _tabs)
        {
            kvp.Value.Visible = false;
        }
        _contentPanel.Visible = false;
        UpdateButtonHighlights();
    }

    private void ToggleTab(string title)
    {
        if (_activeTab == title)
        {
            CloseAll();
        }
        else
        {
            OpenTab(title);
        }
    }

    private void UpdateButtonHighlights()
    {
        foreach (var kvp in _tabButtons)
        {
            if (_alertTabs.Contains(kvp.Key))
            {
                kvp.Value.Modulate = new Color(1.0f, 0.35f, 0.35f, 1.0f);
            }
            else if (kvp.Key == _activeTab)
            {
                kvp.Value.Modulate = new Color(1.0f, 0.85f, 0.4f, 1.0f);
            }
            else
            {
                kvp.Value.Modulate = Colors.White;
            }
        }
    }
}
