using MyBackend.Shared.Modules;

namespace MyBackend.Modules;

/// <summary>
/// Product manifests for scaffold modules that do not yet have a module class.
/// As a module gains behaviour it moves its manifest into its own public module
/// interface, exactly like the dashboard module.
/// </summary>
public static class ScaffoldModuleCatalog
{
    public static IReadOnlyList<ModuleManifest> Manifests { get; } = new[]
    {
        new ModuleManifest("first-steps", "/first-steps", "module.first-steps.name", "module.first-steps.description", "compass", ModuleLayout.AppShell, 2),
        new ModuleManifest("journal", "/journal", "module.journal.name", "module.journal.description", "journal", ModuleLayout.AppShell, 3),
        new ModuleManifest("trading-ai", "/trading-ai", "module.trading-ai.name", "module.trading-ai.description", "sparkles", ModuleLayout.AppShellImmersive, 4),
        new ModuleManifest("ai-agent", "/ai-agent", "module.ai-agent.name", "module.ai-agent.description", "bot", ModuleLayout.AppShell, 5),
        new ModuleManifest("news", "/news", "module.news.name", "module.news.description", "news", ModuleLayout.AppShell, 6),
        new ModuleManifest("community", "/community", "module.community.name", "module.community.description", "users", ModuleLayout.AppShell, 7),
        new ModuleManifest("telegram-access", "/telegram-access", "module.telegram-access.name", "module.telegram-access.description", "send", ModuleLayout.AppShell, 8, Entitlement: "telegram-access"),
        new ModuleManifest("ib-desk", "/ib-desk", "module.ib-desk.name", "module.ib-desk.description", "briefcase", ModuleLayout.AppShell, 9, Permissions: new[] { "ib-desk.access" }),
        new ModuleManifest("loyalty", "/loyalty", "module.loyalty.name", "module.loyalty.description", "gift", ModuleLayout.AppShell, 10, Permissions: new[] { "loyalty.access" }),
        new ModuleManifest("quant", "/quant", "module.quant.name", "module.quant.description", "sigma", ModuleLayout.AppShellImmersive, 11),
        new ModuleManifest("zoom", "/zoom", "module.zoom.name", "module.zoom.description", "video", ModuleLayout.AppShell, 12),
        new ModuleManifest("events", "/events", "module.events.name", "module.events.description", "ticket", ModuleLayout.AppShell, 13),
        new ModuleManifest("social-trading", "/social-trading", "module.social-trading.name", "module.social-trading.description", "share", ModuleLayout.AppShell, 14),
        new ModuleManifest("tradingview", "/tradingview", "module.tradingview.name", "module.tradingview.description", "chart", ModuleLayout.AppShellImmersive, 16),
        new ModuleManifest("market-analysis", "/market-analysis", "module.market-analysis.name", "module.market-analysis.description", "trending-up", ModuleLayout.AppShell, 17),
        new ModuleManifest("academy", "/academy", "module.academy.name", "module.academy.description", "graduation-cap", ModuleLayout.AppShell, 18),
        new ModuleManifest("games", "/games", "module.games.name", "module.games.description", "gamepad", ModuleLayout.AppShellImmersive, 19),
        new ModuleManifest("trading-calculator", "/trading-calculator", "module.trading-calculator.name", "module.trading-calculator.description", "calculator", ModuleLayout.AppShell, 20),
        new ModuleManifest("optimus-prime", "/optimus-prime", "module.optimus-prime.name", "module.optimus-prime.description", "layers", ModuleLayout.AppShell, 21),
        new ModuleManifest("strategies-scanners", "/strategies-scanners", "module.strategies-scanners.name", "module.strategies-scanners.description", "radar", ModuleLayout.AppShell, 22),
    };
}
