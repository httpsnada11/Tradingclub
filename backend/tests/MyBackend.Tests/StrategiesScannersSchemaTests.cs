using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using MyBackend.Data;
using MyBackend.Models;
using MyBackend.Modules.FirstSteps.Infrastructure;
using MyBackend.Modules.StrategiesScanners.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class StrategiesScannersSchemaTests
{
    [Fact]
    public void ForeignKeys_HaveExpectedDeleteBehaviors()
    {
        using var dbContext = CreateContext();
        var model = dbContext.GetService<IDesignTimeModel>().Model;

        Assert.Equal(DeleteBehavior.Restrict, ForeignKeyTo(model, typeof(InstrumentSymbolMappingRecord), typeof(InstrumentRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.SetNull, ForeignKeyTo(model, typeof(StrategyRecord), typeof(User)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(StrategyInstrumentRecord), typeof(StrategyRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Restrict, ForeignKeyTo(model, typeof(StrategyInstrumentRecord), typeof(InstrumentRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Restrict, ForeignKeyTo(model, typeof(ScannerRecord), typeof(StrategyRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(ScannerRunRecord), typeof(ScannerRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(ScannerHitRecord), typeof(ScannerRunRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(ScannerHitRecord), typeof(ScannerRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Restrict, ForeignKeyTo(model, typeof(ScannerHitRecord), typeof(StrategyRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Restrict, ForeignKeyTo(model, typeof(ScannerHitRecord), typeof(InstrumentRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(UserScannerSubscriptionRecord), typeof(User)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(UserScannerSubscriptionRecord), typeof(ScannerRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(FirstStepsProgressRecord), typeof(User)).DeleteBehavior);
    }

    [Fact]
    public void ExpectedTables_AndUniqueIndexes_Exist()
    {
        using var dbContext = CreateContext();
        var model = dbContext.GetService<IDesignTimeModel>().Model;

        AssertTable(model, typeof(InstrumentRecord), "instruments");
        AssertTable(model, typeof(InstrumentSymbolMappingRecord), "instrument_symbol_mappings");
        AssertTable(model, typeof(StrategyRecord), "strategies");
        AssertTable(model, typeof(StrategyInstrumentRecord), "strategy_instruments");
        AssertTable(model, typeof(ScannerRecord), "scanners");
        AssertTable(model, typeof(ScannerRunRecord), "scanner_runs");
        AssertTable(model, typeof(ScannerHitRecord), "scanner_hits");
        AssertTable(model, typeof(UserScannerSubscriptionRecord), "user_scanner_subscriptions");
        AssertTable(model, typeof(FirstStepsProgressRecord), "first_steps_progress");

        AssertUniqueIndex(model, typeof(InstrumentRecord), "ux_instruments_canonical_symbol");
        AssertUniqueIndex(model, typeof(InstrumentSymbolMappingRecord), "ux_instrument_symbol_mappings_source_broker_symbol");
        AssertUniqueIndex(model, typeof(StrategyRecord), "ux_strategies_code");
        AssertUniqueIndex(model, typeof(ScannerHitRecord), "ux_scanner_hits_scanner_instrument_tf_bar");
        AssertUniqueIndex(model, typeof(UserScannerSubscriptionRecord), "ux_user_scanner_subscriptions_user_scanner");
        AssertUniqueIndex(model, typeof(FirstStepsProgressRecord), "ux_first_steps_progress_user_step");
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=design_time_only;Username=postgres;Password=unused")
            .Options;
        return new AppDbContext(options);
    }

    private static void AssertTable(IModel model, Type clrType, string expectedTable)
    {
        var entity = model.FindEntityType(clrType);
        Assert.NotNull(entity);
        Assert.Equal(expectedTable, entity!.GetTableName());
    }

    private static void AssertUniqueIndex(IModel model, Type clrType, string indexName)
    {
        var entity = model.FindEntityType(clrType)!;
        var index = Assert.Single(entity.GetIndexes(), i => i.GetDatabaseName() == indexName);
        Assert.True(index.IsUnique);
    }

    private static IForeignKey ForeignKeyTo(IModel model, Type source, Type target)
    {
        var entity = model.FindEntityType(source)!;
        return Assert.Single(entity.GetForeignKeys(), fk => fk.PrincipalEntityType.ClrType == target);
    }
}
