using System;
using Godot;
using SpireAdvisor.Decisions;
using SpireAdvisor.Ui;

namespace SpireAdvisor.MobileLink;

/// <summary>
/// Standalone mobile toolbar rendered as Row 2 directly beneath the HUD header in BOTH
/// collapsed (mini-pill) and expanded states so button Y-positions never jump as decision rows change.
/// Order: [LAN ●/○] [高亮 ●/○] [自动 ●/○] | [单步]
/// Toggle buttons have STRICTLY two visual states (ON vs OFF) with no sticky hover/pressed styling
/// on Android touchscreens. [单步] uses a distinct solid accent action-button style.
/// </summary>
public sealed class MobileTouchBar : IDisposable
{
    private readonly RowWidgets _expanded;
    private readonly RowWidgets _mini;
    private readonly float _scale;

    private readonly StyleBoxFlat _toggleIdleStyle;
    private readonly StyleBoxFlat _toggleGoldStyle;
    private readonly StyleBoxFlat _toggleGreenStyle;
    private readonly StyleBoxFlat _toggleAmberStyle;

    private readonly StyleBoxFlat _actionNormalStyle;
    private readonly StyleBoxFlat _actionHoverStyle;
    private readonly StyleBoxFlat _actionPressedStyle;

    public Action? OpenMobileLinkRequested;
    public Action? ToggleHighlightRequested;
    public Action? ToggleAutoPlayRequested;
    public Action? AssistStepRequested;

    private sealed class RowWidgets
    {
        public MarginContainer Wrapper = null!;
        public Button LinkBtn = null!;
        public Button HighlightBtn = null!;
        public Button AutoBtn = null!;
        public Button AssistBtn = null!;
    }

    public MobileTouchBar(Hud hud, float scale)
    {
        _scale = Math.Clamp(scale, 0.65f, 1.8f);
        Color accent = Hud.ThemeAccent;

        // Toggle pill styles (strictly 2-state: flat translucent with border)
        _toggleIdleStyle = MakeStyle(new Color(1f, 1f, 1f, 0.05f), new Color(Hud.ThemeAccentDim, 0.50f), radius: 6, borderW: 1, padX: 8, padY: 4);
        _toggleGoldStyle = MakeStyle(new Color(accent, 0.22f), new Color(accent, 0.90f), radius: 6, borderW: 1, padX: 8, padY: 4);
        _toggleGreenStyle = MakeStyle(new Color(Hud.Good, 0.22f), new Color(Hud.Good, 0.90f), radius: 6, borderW: 1, padX: 8, padY: 4);
        _toggleAmberStyle = MakeStyle(new Color(Hud.Mid, 0.20f), new Color(Hud.Mid, 0.88f), radius: 6, borderW: 1, padX: 8, padY: 4);

        // Distinct solid action-button style for one-shot "单步" (clearly different from toggles)
        _actionNormalStyle = MakeStyle(new Color(accent, 0.86f), new Color(Hud.Cream, 0.72f), radius: 14, borderW: 1, padX: 12, padY: 4);
        _actionHoverStyle = MakeStyle(new Color(accent, 0.96f), Hud.Cream, radius: 14, borderW: 2, padX: 12, padY: 4);
        _actionPressedStyle = MakeStyle(new Color(accent, 0.68f), Hud.Cream, radius: 14, borderW: 2, padX: 12, padY: 4);

        _expanded = BuildRow(topGap: 8f, bottomGap: 4f, expandButtons: true);
        _mini = BuildRow(topGap: 8f, bottomGap: 0f, expandButtons: false);

        hud.AttachMobileTouchControls(_expanded.Wrapper, _mini.Wrapper);
    }

    private RowWidgets BuildRow(float topGap, float bottomGap, bool expandButtons)
    {
        bool zh = Labels.Chinese;

        MarginContainer wrapper = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        wrapper.AddThemeConstantOverride("margin_top", (int)(topGap * _scale));
        wrapper.AddThemeConstantOverride("margin_bottom", (int)(bottomGap * _scale));

        HBoxContainer row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", (int)(6 * _scale));
        wrapper.AddChild(row);

        // 1. LAN (strict 2-state toggle look + opens MobileLinkPanel)
        Button linkBtn = MakeToggleButton("LAN ○", expandButtons);
        linkBtn.Pressed += () => OpenMobileLinkRequested?.Invoke();
        row.AddChild(linkBtn);

        // 2. 高亮 (strict 2-state toggle)
        Button highlightBtn = MakeToggleButton(zh ? "高亮 ●" : "Mark ●", expandButtons);
        highlightBtn.Pressed += () => ToggleHighlightRequested?.Invoke();
        row.AddChild(highlightBtn);

        // 3. 自动 (strict 2-state toggle)
        Button autoBtn = MakeToggleButton(zh ? "自动 ○" : "Auto ○", expandButtons);
        autoBtn.Pressed += () => ToggleAutoPlayRequested?.Invoke();
        row.AddChild(autoBtn);

        // Visual separator before the one-shot action button
        VSeparator sep = new VSeparator { MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBoxLine line = new StyleBoxLine { Color = new Color(Hud.ThemeAccentDim, 0.45f), Thickness = Math.Max(1, (int)_scale), Vertical = true };
        sep.AddThemeStyleboxOverride("separator", line);
        row.AddChild(sep);

        // 4. 单步 (distinct solid one-shot action button)
        Button assistBtn = MakeActionButton(zh ? "单步" : "Step", expandButtons);
        assistBtn.Pressed += () => AssistStepRequested?.Invoke();
        row.AddChild(assistBtn);

        return new RowWidgets
        {
            Wrapper = wrapper,
            LinkBtn = linkBtn,
            HighlightBtn = highlightBtn,
            AutoBtn = autoBtn,
            AssistBtn = assistBtn,
        };
    }

    public void SyncLinkState(bool connected, string tooltip)
    {
        string text = connected ? "LAN ●" : "LAN ○";
        Color fg = connected ? Hud.Good : Hud.Mid;
        StyleBoxFlat style = connected ? _toggleGreenStyle : _toggleAmberStyle;

        foreach (RowWidgets w in new[] { _expanded, _mini })
        {
            w.LinkBtn.TooltipText = tooltip;
            ApplyStrictToggleState(w.LinkBtn, text, fg, style);
        }
    }

    public void SyncState(bool highlightOn, bool autoPlayOn)
    {
        bool zh = Labels.Chinese;
        string hText = zh ? (highlightOn ? "高亮 ●" : "高亮 ○") : (highlightOn ? "Mark ●" : "Mark ○");
        Color hColor = highlightOn ? Hud.ThemeAccent : Hud.Muted;
        StyleBoxFlat hStyle = highlightOn ? _toggleGoldStyle : _toggleIdleStyle;

        string aText = zh ? (autoPlayOn ? "自动 ●" : "自动 ○") : (autoPlayOn ? "Auto ●" : "Auto ○");
        Color aColor = autoPlayOn ? Hud.Good : Hud.Muted;
        StyleBoxFlat aStyle = autoPlayOn ? _toggleGreenStyle : _toggleIdleStyle;

        foreach (RowWidgets w in new[] { _expanded, _mini })
        {
            ApplyStrictToggleState(w.HighlightBtn, hText, hColor, hStyle);
            ApplyStrictToggleState(w.AutoBtn, aText, aColor, aStyle);
        }
    }

    /// <summary>
    /// Forces normal/hover/pressed/hover_pressed/focus to share the exact same style and text color,
    /// eliminating sticky touch-hover highlights on Android so only ON vs OFF is ever visible.
    /// </summary>
    private static void ApplyStrictToggleState(Button b, string text, Color fg, StyleBoxFlat style)
    {
        b.Text = text;
        b.AddThemeColorOverride("font_color", fg);
        b.AddThemeColorOverride("font_hover_color", fg);
        b.AddThemeColorOverride("font_pressed_color", fg);
        b.AddThemeColorOverride("font_hover_pressed_color", fg);
        b.AddThemeColorOverride("font_focus_color", fg);
        b.AddThemeStyleboxOverride("normal", style);
        b.AddThemeStyleboxOverride("hover", style);
        b.AddThemeStyleboxOverride("pressed", style);
        b.AddThemeStyleboxOverride("hover_pressed", style);
        b.AddThemeStyleboxOverride("focus", style);
    }

    private Button MakeToggleButton(string text, bool expand)
    {
        Button b = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            SizeFlagsHorizontal = expand ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill,
            CustomMinimumSize = new Vector2(0, 32f * _scale),
        };
        if (Hud.BodyFont != null) b.AddThemeFontOverride("font", Hud.BodyFont);
        b.AddThemeFontSizeOverride("font_size", Math.Max(11, (int)(12 * _scale)));
        ApplyStrictToggleState(b, text, Hud.Muted, _toggleIdleStyle);
        return b;
    }

    private Button MakeActionButton(string text, bool expand)
    {
        Color darkText = new Color(0.08f, 0.09f, 0.12f);
        Button b = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            SizeFlagsHorizontal = expand ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill,
            CustomMinimumSize = new Vector2(58f * _scale, 32f * _scale),
        };
        Font? f = Hud.BoldFont ?? Hud.BodyFont;
        if (f != null) b.AddThemeFontOverride("font", f);
        b.AddThemeFontSizeOverride("font_size", Math.Max(11, (int)(12 * _scale)));
        b.AddThemeColorOverride("font_color", darkText);
        b.AddThemeColorOverride("font_hover_color", darkText);
        b.AddThemeColorOverride("font_pressed_color", darkText);
        b.AddThemeStyleboxOverride("normal", _actionNormalStyle);
        b.AddThemeStyleboxOverride("hover", _actionHoverStyle);
        b.AddThemeStyleboxOverride("pressed", _actionPressedStyle);
        return b;
    }

    private StyleBoxFlat MakeStyle(Color bg, Color border, int radius, int borderW, int padX, int padY)
    {
        StyleBoxFlat s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        s.SetBorderWidthAll(Math.Max(1, (int)(borderW * _scale)));
        s.SetCornerRadiusAll(Math.Max(3, (int)(radius * _scale)));
        s.ContentMarginLeft = padX * _scale;
        s.ContentMarginRight = padX * _scale;
        s.ContentMarginTop = padY * _scale;
        s.ContentMarginBottom = padY * _scale;
        return s;
    }

    public void Dispose()
    {
        if (GodotObject.IsInstanceValid(_expanded.Wrapper)) _expanded.Wrapper.QueueFree();
        if (GodotObject.IsInstanceValid(_mini.Wrapper)) _mini.Wrapper.QueueFree();
    }
}
