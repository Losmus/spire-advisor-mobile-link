using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using SpireAdvisor.Decisions;
using SpireAdvisor.Ui;

namespace SpireAdvisor.MobileLink;

/// <summary>
/// Standalone Mobile Link settings overlay (Layer 96), opened by clicking the far-left 🔗 icon on the HUD.
/// Kept completely separate from upstream <see cref="SettingsPanel"/> so upstream updates merge cleanly.
/// Uses ONLY plain Godot engine nodes (no custom Node subclasses).
/// </summary>
public sealed class MobileLinkPanel : IDisposable
{
    private const int DefaultMobilePort = MobileLinkDefaults.DefaultServerPort;
    private readonly Config _cfg;
    private readonly string _configPath;
    private readonly float _scale;

    private readonly CanvasLayer _layer;
    private readonly PanelContainer _panel;
    private readonly VBoxContainer _root;
    private readonly Label _badgeLabel;
    private readonly Label _toastLabel;
    private readonly LineEdit _hostInput;
    private readonly LineEdit _portInput;
    private readonly Button _discoverBtn;

    private bool _dragging;
    private Vector2 _dragOffset;
    private bool _positionedOnce;
    private double _toastClearMs;

    private CancellationTokenSource? _discoverCts;
    private bool _discovering;
    private int _discoverPort;
    private volatile bool _discoverDone;
    private string? _discoveredIp;
    private int _discoveredPort;

    /// <summary>Invoked when the user saves a valid PC server host/port and taps Connect.</summary>
    public Action<string, int>? EndpointChangeRequested;

    /// <summary>Invoked when the user taps Reconnect without changing host/port.</summary>
    public Action? ReconnectRequested;

    public bool Visible => _layer.Visible;

    public MobileLinkPanel(Node parent, Config cfg, string configPath, float scale)
    {
        _cfg = cfg;
        _configPath = configPath;
        _scale = Math.Clamp(scale, 0.65f, 1.8f);

        bool zh = Labels.Chinese;
        Color accent = Hud.ThemeAccent;
        Color accentDim = Hud.ThemeAccentDim;

        _layer = new CanvasLayer { Layer = 96, Visible = false };
        parent.AddChild(_layer);

        _panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        StyleBoxFlat panelStyle = MakeStyle(new Color(0.08f, 0.09f, 0.12f, 0.96f), new Color(accent, 0.72f), 10, 14, 12, borderWidth: 2);
        _panel.AddThemeStyleboxOverride("panel", panelStyle);
        _panel.GuiInput += OnPanelGuiInput;
        _layer.AddChild(_panel);

        _root = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.AddThemeConstantOverride("separation", (int)(10 * _scale));
        _panel.AddChild(_root);
        VBoxContainer root = _root;

        // ---- Header ----
        HBoxContainer head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", (int)(8 * _scale));
        root.AddChild(head);

        Label title = MakeLabel(head, zh ? "◆ 尖塔顾问 · 手机连线设置" : "◆ SpireAdvisor Mobile Link", 16, accent, bold: true);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        Button closeBtn = MakeButton(head, "✕", 13, new Color(1f, 1f, 1f, 0.08f), new Color(accentDim, 0.60f), Hud.Cream);
        closeBtn.CustomMinimumSize = new Vector2(36f * _scale, 32f * _scale);
        closeBtn.Pressed += Hide;

        // ---- Connection Status Badge ----
        _badgeLabel = MakeLabel(root,
            zh ? $"● 未连接 {_cfg.ServerHost}:{_cfg.ServerPort}" : $"● Disconnected {_cfg.ServerHost}:{_cfg.ServerPort}",
            13,
            new Color(0.95f, 0.72f, 0.30f),
            bold: true);
        _badgeLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        // ---- Explanation (Mobile Link identity) ----
        Label info = MakeLabel(root,
            zh ? "本 Mod 不在手机本地运行 AI 模型，仅采集公开游戏状态并通过局域网 TCP 连向电脑端 SpireAdvisor 推理服务。\n请在电脑运行 start_pc_lan_server.bat，并确保手机与电脑处于同一 Wi-Fi。"
               : "AI inference runs on your PC over LAN TCP, not locally on your phone.\nStart start_pc_lan_server.bat on your PC and join the same Wi-Fi network.",
            12,
            Hud.Muted);
        info.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        // ---- Endpoint Inputs ----
        HBoxContainer endpointRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        endpointRow.AddThemeConstantOverride("separation", (int)(8 * _scale));
        root.AddChild(endpointRow);

        _hostInput = MakeLineEdit(_cfg.ServerHost, zh ? "电脑 IP，如 192.168.1.3" : "PC IP, e.g. 192.168.1.3", 128, expand: true, accent, accentDim);
        _hostInput.ClearButtonEnabled = true;
        _hostInput.TextSubmitted += _ => ApplyEndpoint();
        endpointRow.AddChild(_hostInput);

        _portInput = MakeLineEdit(_cfg.ServerPort.ToString(), "47811", 5, expand: false, accent, accentDim);
        _portInput.CustomMinimumSize = new Vector2(88f * _scale, 36f * _scale);
        _portInput.TextSubmitted += _ => ApplyEndpoint();
        endpointRow.AddChild(_portInput);

        // ---- Actions ----
        HFlowContainer btnRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        btnRow.AddThemeConstantOverride("h_separation", (int)(8 * _scale));
        btnRow.AddThemeConstantOverride("v_separation", (int)(6 * _scale));
        root.AddChild(btnRow);

        Button connectBtn = MakeButton(btnRow, zh ? "保存并连接" : "Save & Connect", 13, new Color(accent, 0.20f), new Color(accent, 0.85f), accent);
        connectBtn.CustomMinimumSize = new Vector2(0, 36f * _scale);
        connectBtn.Pressed += ApplyEndpoint;

        Button reconnectBtn = MakeButton(btnRow, zh ? "立即重连" : "Reconnect", 13, new Color(1f, 1f, 1f, 0.08f), new Color(accentDim, 0.65f), Hud.Cream);
        reconnectBtn.CustomMinimumSize = new Vector2(0, 36f * _scale);
        reconnectBtn.Pressed += () =>
        {
            ShowToast(zh ? "正在重新连接…" : "Reconnecting…", new Color(0.95f, 0.80f, 0.40f));
            ReconnectRequested?.Invoke();
        };

        _discoverBtn = MakeButton(btnRow, zh ? "自动搜索电脑" : "Auto-Find PC", 13, new Color(0.45f, 0.84f, 0.56f, 0.16f), new Color(0.45f, 0.84f, 0.56f, 0.72f), Hud.Good);
        _discoverBtn.CustomMinimumSize = new Vector2(0, 36f * _scale);
        _discoverBtn.Pressed += StartAutoDiscover;

        Button dismissBtn = MakeButton(btnRow, zh ? "关闭" : "Close", 13, new Color(1f, 1f, 1f, 0.06f), new Color(accentDim, 0.45f), Hud.Muted);
        dismissBtn.CustomMinimumSize = new Vector2(0, 36f * _scale);
        dismissBtn.Pressed += Hide;

        // ---- Hint / Toast Footer ----
        _toastLabel = MakeLabel(root, DefaultFooterText(), 11, Hud.Muted);
        _toastLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }

    public void Toggle()
    {
        if (Visible) Hide();
        else Show();
    }

    public void Show()
    {
        if (!_hostInput.HasFocus()) _hostInput.Text = _cfg.ServerHost;
        if (!_portInput.HasFocus()) _portInput.Text = _cfg.ServerPort.ToString();
        _layer.Visible = true;
        FitAndPosition();
        Callable.From(FitAndPosition).CallDeferred();
    }

    public void Hide()
    {
        _dragging = false;
        _layer.Visible = false;
    }

    public void StartAutoDiscover()
    {
        if (_discovering) return;
        bool zh = Labels.Chinese;
        int port = _cfg.ServerPort;
        if (int.TryParse((_portInput.Text ?? "").Trim(), out int parsedPort) && parsedPort is >= 1 and <= 65535)
        {
            port = parsedPort;
        }
        string preferred = (_hostInput.Text ?? _cfg.ServerHost ?? "").Trim();

        _discovering = true;
        _discoverPort = port;
        _discoverDone = false;
        _discoveredIp = null;
        _discoveredPort = 0;
        _discoverBtn.Disabled = true;
        _discoverBtn.Text = zh ? "搜索中…" : "Scanning…";
        ShowToast(zh ? $"正在扫描局域网端口 {port}…" : $"Scanning LAN port {port}…", new Color(0.95f, 0.80f, 0.40f), durationMs: 6000);

        CancellationTokenSource cts = new CancellationTokenSource();
        _discoverCts = cts;
        Task.Run(async () =>
        {
            string? ip = null;
            int hitPort = port;
            try
            {
                ip = await LanDiscovery.FindServerAsync(port, preferred, cts.Token).ConfigureAwait(false);
                if (string.IsNullOrEmpty(ip) && port != DefaultMobilePort && !cts.IsCancellationRequested)
                {
                    ip = await LanDiscovery.FindServerAsync(DefaultMobilePort, preferred, cts.Token).ConfigureAwait(false);
                    if (!string.IsNullOrEmpty(ip))
                    {
                        hitPort = DefaultMobilePort;
                    }
                }
            }
            catch { }
            finally
            {
                Volatile.Write(ref _discoveredIp, ip);
                Volatile.Write(ref _discoveredPort, hitPort);
                _discoverDone = true;
            }
        });
    }

    public void Tick(double nowMs)
    {
        if (_discoverDone)
        {
            _discoverDone = false;
            _discovering = false;
            string? found = Volatile.Read(ref _discoveredIp);
            int foundPort = Volatile.Read(ref _discoveredPort);
            if (foundPort is < 1 or > 65535) foundPort = _discoverPort;
            _discoverCts?.Dispose();
            _discoverCts = null;

            bool zh = Labels.Chinese;
            _discoverBtn.Disabled = false;
            _discoverBtn.Text = zh ? "自动搜索电脑" : "Auto-Find PC";

            if (!string.IsNullOrEmpty(found))
            {
                bool fallbackToDefault = foundPort != _discoverPort;
                _cfg.ServerHost = found;
                _cfg.ServerPort = foundPort;
                _cfg.ClampTimings();
                try { _cfg.Save(_configPath); }
                catch (Exception e) { Log.Warn("failed to save discovered endpoint: " + e.Message); }

                _hostInput.Text = _cfg.ServerHost;
                _portInput.Text = _cfg.ServerPort.ToString();
                SetConnectionStatus(false, _cfg.ServerHost, _cfg.ServerPort, zh ? "正在连接…" : "connecting…");
                ShowToast(
                    fallbackToDefault
                        ? (zh ? $"端口 {_discoverPort} 未找到，已自动回退到默认端口并找到 {found}:{foundPort}！" : $"Not found on {_discoverPort}; found PC on default port {found}:{foundPort}!")
                        : (zh ? $"已找到电脑 {found}:{foundPort}，正在连接…" : $"Found PC {found}:{foundPort}, connecting…"),
                    Hud.Good,
                    durationMs: 3600);
                EndpointChangeRequested?.Invoke(_cfg.ServerHost, _cfg.ServerPort);
            }
            else
            {
                string portsHint = _discoverPort == DefaultMobilePort ? $"{DefaultMobilePort}" : $"{_discoverPort} / {DefaultMobilePort}";
                ShowToast(zh ? $"未找到开放 {portsHint} 端口的电脑，请确认已启动 start_pc_lan_server.bat 且在同一 Wi-Fi" : $"No PC server found on port {portsHint}. Check start_pc_lan_server.bat and Wi-Fi.", Hud.Bad, durationMs: 4200);
            }
        }

        if (_toastClearMs > 0 && nowMs >= _toastClearMs)
        {
            _toastClearMs = 0;
            _toastLabel.Text = DefaultFooterText();
            _toastLabel.AddThemeColorOverride("font_color", Hud.Muted);
        }
    }

    public void SetConnectionStatus(bool connected, string host, int port, string? detail = null)
    {
        bool zh = Labels.Chinese;
        string endpoint = $"{host}:{port}";
        if (connected)
        {
            _badgeLabel.Text = zh
                ? $"● 已连接电脑算力端 {endpoint}"
                : $"● Connected to PC server {endpoint}";
            _badgeLabel.AddThemeColorOverride("font_color", new Color(0.45f, 0.90f, 0.56f));
        }
        else
        {
            string suffix = string.IsNullOrWhiteSpace(detail) ? "" : $" ({detail})";
            _badgeLabel.Text = zh
                ? $"○ 未连接电脑算力端 {endpoint}{suffix}"
                : $"○ Disconnected {endpoint}{suffix}";
            _badgeLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.72f, 0.30f));
        }
    }

    private void ApplyEndpoint()
    {
        bool zh = Labels.Chinese;
        string rawHost = (_hostInput.Text ?? "").Trim();
        string rawPort = (_portInput.Text ?? "").Trim();

        // Support pasting "192.168.1.3:47800" directly into the IP box.
        int colon = rawHost.LastIndexOf(':');
        if (colon > 0 && colon < rawHost.Length - 1 && !rawHost.Contains(']'))
        {
            string maybePort = rawHost.Substring(colon + 1).Trim();
            if (int.TryParse(maybePort, out int parsedFromHost) && parsedFromHost is >= 1 and <= 65535)
            {
                rawHost = rawHost.Substring(0, colon).Trim();
                rawPort = parsedFromHost.ToString();
            }
        }

        if (string.IsNullOrWhiteSpace(rawHost))
        {
            ShowToast(zh ? "请输入有效的电脑局域网 IP 地址" : "Please enter a valid PC LAN IP address", new Color(0.95f, 0.45f, 0.45f));
            return;
        }
        if (!int.TryParse(rawPort, out int port) || port is < 1 or > 65535)
        {
            ShowToast(zh ? "端口必须是 1~65535 之间的数字（默认 47811）" : "Port must be between 1 and 65535 (default 47811)", new Color(0.95f, 0.45f, 0.45f));
            return;
        }

        _cfg.ServerHost = rawHost;
        _cfg.ServerPort = port;
        _cfg.ClampTimings();
        try { _cfg.Save(_configPath); }
        catch (Exception e) { Log.Warn("failed to save mobile link endpoint: " + e.Message); }

        _hostInput.Text = _cfg.ServerHost;
        _portInput.Text = _cfg.ServerPort.ToString();
        SetConnectionStatus(false, _cfg.ServerHost, _cfg.ServerPort, zh ? "正在连接…" : "connecting…");
        ShowToast(zh ? $"已保存并连接 {_cfg.ServerHost}:{_cfg.ServerPort}…" : $"Saved, connecting to {_cfg.ServerHost}:{_cfg.ServerPort}…", new Color(0.95f, 0.80f, 0.40f));
        EndpointChangeRequested?.Invoke(_cfg.ServerHost, _cfg.ServerPort);
    }

    private void FitAndPosition()
    {
        Vector2 vp = _panel.GetViewportRect().Size;
        if (vp.X <= 0 || vp.Y <= 0) vp = new Vector2(1920, 1080);

        float panelW = Math.Clamp(520f * _scale, 340f, Math.Max(340f, vp.X - 32f));
        float padX = 14f * _scale * 2f;
        float contentW = Math.Max(260f, panelW - padX);

        // Give inner VBox a real width BEFORE ResetSize so WordSmart labels never compute 1-char-wide tall heights.
        _root.CustomMinimumSize = new Vector2(contentW, 0);
        _panel.CustomMinimumSize = new Vector2(panelW, 0);
        _panel.Size = new Vector2(panelW, 0);
        _panel.ResetSize();

        Vector2 sz = _panel.GetCombinedMinimumSize();
        float finalW = Math.Max(panelW, sz.X);
        float finalH = Math.Min(sz.Y, Math.Max(200f, vp.Y - 24f));
        _panel.Size = new Vector2(finalW, finalH);

        if (!_positionedOnce)
        {
            _positionedOnce = true;
            _panel.Position = new Vector2(
                Math.Max(12f, (vp.X - finalW) * 0.5f),
                Math.Max(12f, (vp.Y - finalH) * 0.30f));
        }
        else
        {
            _panel.Position = new Vector2(
                Math.Clamp(_panel.Position.X, 8f, Math.Max(8f, vp.X - finalW - 8f)),
                Math.Clamp(_panel.Position.Y, 8f, Math.Max(8f, vp.Y - finalH - 8f)));
        }
    }

    private void OnPanelGuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                _dragging = true;
                _dragOffset = mb.GlobalPosition - _panel.Position;
            }
            else
            {
                _dragging = false;
            }
        }
        else if (e is InputEventMouseMotion mm && _dragging)
        {
            MovePanelTo(mm.GlobalPosition - _dragOffset);
        }
        else if (e is InputEventScreenTouch st)
        {
            Vector2 globalPos = _panel.GlobalPosition + st.Position;
            if (st.Pressed)
            {
                _dragging = true;
                _dragOffset = globalPos - _panel.Position;
            }
            else
            {
                _dragging = false;
            }
        }
        else if (e is InputEventScreenDrag sd && _dragging)
        {
            Vector2 globalPos = _panel.GlobalPosition + sd.Position;
            MovePanelTo(globalPos - _dragOffset);
        }
    }

    private void MovePanelTo(Vector2 next)
    {
        Vector2 vp = _panel.GetViewportRect().Size;
        Vector2 sz = _panel.Size;
        _panel.Position = new Vector2(
            Math.Clamp(next.X, 8f, Math.Max(8f, vp.X - sz.X - 8f)),
            Math.Clamp(next.Y, 8f, Math.Max(8f, vp.Y - sz.Y - 8f)));
    }

    private static string DefaultFooterText() =>
        Labels.Chinese
            ? "提示：支持直接粘贴 IP:端口 · 拖动面板空白处可移动 · 原版 ⚙ 设置保持不变"
            : "Tip: Paste IP:port directly · Drag panel to move · Upstream ⚙ settings unchanged";

    private void ShowToast(string text, Color color, double durationMs = 2400)
    {
        _toastLabel.Text = text;
        _toastLabel.AddThemeColorOverride("font_color", color);
        _toastClearMs = Time.GetTicksMsec() + durationMs;
    }

    private Label MakeLabel(Control parent, string text, int size, Color color, bool bold = false)
    {
        Label l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        Font? f = bold ? (Hud.BoldFont ?? Hud.BodyFont) : Hud.BodyFont;
        if (f != null) l.AddThemeFontOverride("font", f);
        l.AddThemeFontSizeOverride("font_size", Math.Max(10, (int)(size * _scale)));
        l.AddThemeColorOverride("font_color", color);
        parent.AddChild(l);
        return l;
    }

    private LineEdit MakeLineEdit(string text, string placeholder, int maxLen, bool expand, Color accent, Color accentDim)
    {
        LineEdit edit = new LineEdit
        {
            Text = text,
            PlaceholderText = placeholder,
            MaxLength = maxLen,
            SizeFlagsHorizontal = expand ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill,
            MouseFilter = Control.MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(0, 36f * _scale),
        };
        if (Hud.BodyFont != null) edit.AddThemeFontOverride("font", Hud.BodyFont);
        edit.AddThemeFontSizeOverride("font_size", Math.Max(11, (int)(13 * _scale)));
        edit.AddThemeColorOverride("font_color", Hud.Cream);
        edit.AddThemeColorOverride("font_placeholder_color", Hud.Muted);
        edit.AddThemeStyleboxOverride("normal", MakeStyle(new Color(1f, 1f, 1f, 0.06f), new Color(accentDim, 0.55f), 6, 8, 5));
        edit.AddThemeStyleboxOverride("focus", MakeStyle(new Color(1f, 1f, 1f, 0.10f), new Color(accent, 0.90f), 6, 8, 5));
        return edit;
    }

    private Button MakeButton(Control parent, string text, int fontSize, Color bg, Color border, Color fg)
    {
        Button b = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        if (Hud.BodyFont != null) b.AddThemeFontOverride("font", Hud.BodyFont);
        b.AddThemeFontSizeOverride("font_size", Math.Max(10, (int)(fontSize * _scale)));
        b.AddThemeColorOverride("font_color", fg);
        b.AddThemeColorOverride("font_hover_color", Hud.Cream);
        b.AddThemeColorOverride("font_pressed_color", Hud.Cream);
        b.AddThemeStyleboxOverride("normal", MakeStyle(bg, border, 6, 10, 5));
        b.AddThemeStyleboxOverride("hover", MakeStyle(new Color(bg.R, bg.G, bg.B, Math.Min(1f, bg.A + 0.12f)), new Color(border.R, border.G, border.B, 0.95f), 6, 10, 5));
        b.AddThemeStyleboxOverride("pressed", MakeStyle(new Color(bg.R, bg.G, bg.B, Math.Min(1f, bg.A + 0.22f)), border, 6, 10, 5));
        parent.AddChild(b);
        return b;
    }

    private StyleBoxFlat MakeStyle(Color bg, Color border, int radius, int padX, int padY, int borderWidth = 1)
    {
        StyleBoxFlat s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        s.SetBorderWidthAll(Math.Max(1, (int)(borderWidth * _scale)));
        s.SetCornerRadiusAll(Math.Max(3, (int)(radius * _scale)));
        s.ContentMarginLeft = padX * _scale;
        s.ContentMarginRight = padX * _scale;
        s.ContentMarginTop = padY * _scale;
        s.ContentMarginBottom = padY * _scale;
        return s;
    }

    public void Dispose()
    {
        try { _discoverCts?.Cancel(); } catch { }
        try { _discoverCts?.Dispose(); } catch { }
        _discoverCts = null;
        if (GodotObject.IsInstanceValid(_layer))
        {
            _layer.QueueFree();
        }
    }
}
