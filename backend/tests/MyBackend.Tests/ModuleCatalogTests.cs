using MyBackend.Modules;
using MyBackend.Modules.Academy;
using MyBackend.Modules.AiAgent;
using MyBackend.Modules.Calendar;
using MyBackend.Modules.Dashboard;
using MyBackend.Modules.Events;
using MyBackend.Modules.FirstSteps;
using MyBackend.Modules.Journal;
using MyBackend.Modules.News;
using MyBackend.Modules.StrategiesScanners;
using MyBackend.Shared.Modules;
using Xunit;

namespace MyBackend.Tests;

public class ModuleCatalogTests
{
    [Fact]
    public void Registry_orders_modules_by_manifest_order()
    {
        var registry = CreateRegistry();

        Assert.Equal(
            Enumerable.Range(1, 22),
            registry.Enabled.Select(module => module.Order));
    }

    [Fact]
    public async Task Entitlement_provider_locks_only_telegram_access()
    {
        var entitlements = new InMemoryEntitlementProvider();

        Assert.False(await entitlements.HasEntitlementAsync(
            "user-1",
            "telegram-access",
            CancellationToken.None));

        Assert.True(await entitlements.HasEntitlementAsync(
            "user-1",
            "loyalty",
            CancellationToken.None));
    }

    [Fact]
    public async Task Catalog_marks_telegram_access_locked_with_upgrade_reason()
    {
        var service = new ModuleCatalogService(
            CreateRegistry(),
            new InMemoryEntitlementProvider(),
            new InMemoryPermissionProvider());

        var modules = await service.GetForUserAsync("user-1", CancellationToken.None);
        var telegram = Assert.Single(modules, module => module.Id == "telegram-access");

        Assert.Equal(ModuleAccessState.Locked, telegram.State);
        Assert.Equal(ModuleLockReason.UpgradeRequired, telegram.Reason);
    }

    [Fact]
    public async Task Catalog_marks_permission_modules_locked_when_permission_is_missing()
    {
        var service = new ModuleCatalogService(
            CreateRegistry(),
            new InMemoryEntitlementProvider(),
            new InMemoryPermissionProvider(new[] { "ib-desk.access" }));

        var modules = await service.GetForUserAsync("user-1", CancellationToken.None);
        var ibDesk = Assert.Single(modules, module => module.Id == "ib-desk");
        var loyalty = Assert.Single(modules, module => module.Id == "loyalty");

        Assert.Equal(ModuleAccessState.Locked, ibDesk.State);
        Assert.Equal(ModuleLockReason.PermissionRequired, ibDesk.Reason);
        Assert.Equal(ModuleAccessState.Available, loyalty.State);
        Assert.Null(loyalty.Reason);
    }

    [Fact]
    public async Task Catalog_returns_available_modules_in_manifest_order()
    {
        var service = new ModuleCatalogService(
            CreateRegistry(),
            new InMemoryEntitlementProvider(),
            new InMemoryPermissionProvider());

        var modules = await service.GetForUserAsync("user-1", CancellationToken.None);

        Assert.Equal(22, modules.Count);
        Assert.Equal("dashboard", modules[0].Id);
        Assert.Equal("strategies-scanners", modules[^1].Id);
        Assert.Equal(ModuleAccessState.Available, modules[0].State);
    }

    [Fact]
    public async Task Catalog_lists_trading_calculator_as_available()
    {
        var service = new ModuleCatalogService(
            CreateRegistry(),
            new InMemoryEntitlementProvider(),
            new InMemoryPermissionProvider());

        var modules = await service.GetForUserAsync("user-1", CancellationToken.None);
        var calculator = Assert.Single(modules, module => module.Id == "trading-calculator");

        Assert.Equal("/trading-calculator", calculator.Route);
        Assert.Equal(ModuleAccessState.Available, calculator.State);
        Assert.Null(calculator.Reason);
    }

    private static ModuleRegistry CreateRegistry() =>
        new(new[]
        {
            DashboardModule.Manifest,
            FirstStepsModule.Manifest,
            JournalModule.Manifest,
            CalendarModule.Manifest,
            AiAgentModule.Manifest,
            EventsModule.Manifest,
            NewsModule.Manifest,
            AcademyModule.Manifest,
            StrategiesScannersModule.Manifest,
        }
            .Concat(ScaffoldModuleCatalog.Manifests));
}
