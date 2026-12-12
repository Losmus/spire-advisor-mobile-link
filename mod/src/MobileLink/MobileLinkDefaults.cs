namespace SpireAdvisor.MobileLink;

/// <summary>
/// Centralized Mobile Link default overrides applied on top of upstream <see cref="Config"/>
/// when generating a fresh config file on first install.
/// Keep all non-listed options identical to upstream SpireAdvisor v1.9.0.
/// </summary>
public static class MobileLinkDefaults
{
    public const int DefaultServerPort = 47811;
    public const float DefaultHudScale = 1.5f;

    /// <summary>
    /// Overlays Mobile Link-specific initial defaults onto an upstream default <see cref="Config"/>.
    /// </summary>
    public static void Apply(Config cfg)
    {
        // LAN connection defaults (isolated from PC SpireAdvisor's 47800)
        cfg.ServerPort = DefaultServerPort;
        cfg.AutoManageServer = false;

        // Feature toggles (ON by default)
        cfg.HighlightEnabled = true;      // 画面高亮
        cfg.AssistClickEnabled = true;    // 单步辅助
        cfg.BackgroundKeepAlive = true;   // 自动运行时后台保活

        // Feature toggles (OFF by default)
        cfg.AutoplayEnabled = false;      // 自动爬塔
        cfg.AutoplayAutoRestart = false;  // 结算后自动开新局
        cfg.ShowTopbarWinrate = false;    // 顶栏实时胜率

        // UI scale (150% for mobile readability)
        cfg.HudScale = DefaultHudScale;
    }
}
