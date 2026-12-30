using Microsoft.EntityFrameworkCore;
using MyBackend.Models;

namespace MyBackend.Modules.StrategiesScanners.Infrastructure;

public static class StrategiesScannersModelBuilderExtensions
{
    public static ModelBuilder ApplyStrategiesScannersStorage(this ModelBuilder modelBuilder)
    {
        var instruments = modelBuilder.Entity<InstrumentRecord>();
        instruments.ToTable("instruments", table =>
        {
            table.HasCheckConstraint("CK_instruments_digits_range", "\"digits\" >= 0 AND \"digits\" <= 10");
            table.HasCheckConstraint("CK_instruments_tick_size_positive", "\"tick_size\" > 0");
            table.HasCheckConstraint("CK_instruments_contract_size_positive", "\"contract_size\" > 0");
            table.HasCheckConstraint("CK_instruments_lot_bounds", "\"lot_min\" > 0 AND \"lot_step\" > 0 AND \"lot_max\" >= \"lot_min\"");
        });
        instruments.HasKey(i => i.Id);
        instruments.Property(i => i.Id).HasColumnName("id");
        instruments.Property(i => i.CanonicalSymbol).HasColumnName("canonical_symbol").HasMaxLength(32).IsRequired();
        instruments.Property(i => i.DisplayName).HasColumnName("display_name").HasMaxLength(120).IsRequired();
        instruments.Property(i => i.AssetClass).HasColumnName("asset_class").HasMaxLength(24).IsRequired();
        instruments.Property(i => i.BaseCurrency).HasColumnName("base_currency").HasMaxLength(16).IsRequired();
        instruments.Property(i => i.QuoteCurrency).HasColumnName("quote_currency").HasMaxLength(16).IsRequired();
        instruments.Property(i => i.Digits).HasColumnName("digits").IsRequired();
        instruments.Property(i => i.TickSize).HasColumnName("tick_size").HasPrecision(20, 10).IsRequired();
        instruments.Property(i => i.ContractSize).HasColumnName("contract_size").HasPrecision(20, 4).IsRequired();
        instruments.Property(i => i.LotMin).HasColumnName("lot_min").HasPrecision(18, 6).IsRequired();
        instruments.Property(i => i.LotMax).HasColumnName("lot_max").HasPrecision(18, 6).IsRequired();
        instruments.Property(i => i.LotStep).HasColumnName("lot_step").HasPrecision(18, 6).IsRequired();
        instruments.Property(i => i.TradingViewSymbol).HasColumnName("tradingview_symbol").HasMaxLength(64);
        instruments.Property(i => i.IsActive).HasColumnName("is_active").IsRequired().HasDefaultValue(true);
        instruments.Property(i => i.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        instruments.Property(i => i.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        instruments.HasIndex(i => i.CanonicalSymbol).IsUnique().HasDatabaseName("ux_instruments_canonical_symbol");
        instruments.HasIndex(i => new { i.AssetClass, i.IsActive }).HasDatabaseName("ix_instruments_asset_class_active");

        var mappings = modelBuilder.Entity<InstrumentSymbolMappingRecord>();
        mappings.ToTable("instrument_symbol_mappings", table =>
        {
            table.HasCheckConstraint("CK_instrument_symbol_mappings_priority_positive", "\"priority\" >= 0");
        });
        mappings.HasKey(m => m.Id);
        mappings.Property(m => m.Id).HasColumnName("id");
        mappings.Property(m => m.InstrumentId).HasColumnName("instrument_id").IsRequired();
        mappings.Property(m => m.SourceSystem).HasColumnName("source_system").HasMaxLength(24).IsRequired();
        mappings.Property(m => m.BrokerServer).HasColumnName("broker_server").HasMaxLength(120).IsRequired().HasDefaultValue(string.Empty);
        mappings.Property(m => m.ExternalSymbol).HasColumnName("external_symbol").HasMaxLength(64).IsRequired();
        mappings.Property(m => m.Priority).HasColumnName("priority").IsRequired().HasDefaultValue(100);
        mappings.Property(m => m.IsActive).HasColumnName("is_active").IsRequired().HasDefaultValue(true);
        mappings.Property(m => m.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        mappings.Property(m => m.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        mappings.HasOne(m => m.Instrument)
            .WithMany(i => i.SymbolMappings)
            .HasForeignKey(m => m.InstrumentId)
            .HasConstraintName("FK_instrument_symbol_mappings_instruments_instrument_id")
            .OnDelete(DeleteBehavior.Restrict);
        mappings.HasIndex(m => new { m.SourceSystem, m.BrokerServer, m.ExternalSymbol })
            .IsUnique()
            .HasDatabaseName("ux_instrument_symbol_mappings_source_broker_symbol");
        mappings.HasIndex(m => m.InstrumentId).HasDatabaseName("ix_instrument_symbol_mappings_instrument_id");

        var strategies = modelBuilder.Entity<StrategyRecord>();
        strategies.ToTable("strategies", table =>
        {
            table.HasCheckConstraint("CK_strategies_version_positive", "\"version\" >= 1");
            table.HasCheckConstraint("CK_strategies_status_allowed", "\"status\" IN ('draft', 'active', 'archived')");
            table.HasCheckConstraint("CK_strategies_tier_allowed", "\"min_subscription_tier\" IN ('free', 'pro', 'vip')");
        });
        strategies.HasKey(s => s.Id);
        strategies.Property(s => s.Id).HasColumnName("id");
        strategies.Property(s => s.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        strategies.Property(s => s.Name).HasColumnName("name").HasMaxLength(140).IsRequired();
        strategies.Property(s => s.Description).HasColumnName("description").HasMaxLength(1000);
        strategies.Property(s => s.Category).HasColumnName("category").HasMaxLength(40).IsRequired();
        strategies.Property(s => s.Status).HasColumnName("status").HasMaxLength(20).IsRequired().HasDefaultValue("draft");
        strategies.Property(s => s.MinSubscriptionTier).HasColumnName("min_subscription_tier").HasMaxLength(16).IsRequired().HasDefaultValue("free");
        strategies.Property(s => s.DefaultTimeframe).HasColumnName("default_timeframe").HasMaxLength(12).IsRequired().HasDefaultValue("H1");
        strategies.Property(s => s.AllowedRegimesJson).HasColumnName("allowed_regimes_json").HasColumnType("jsonb").IsRequired().HasDefaultValue("[]");
        strategies.Property(s => s.ParametersJson).HasColumnName("parameters_json").HasColumnType("jsonb").IsRequired().HasDefaultValue("{}");
        strategies.Property(s => s.Version).HasColumnName("version").IsRequired().HasDefaultValue(1);
        strategies.Property(s => s.CreatedByUserId).HasColumnName("created_by_user_id");
        strategies.Property(s => s.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        strategies.Property(s => s.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        strategies.HasOne<User>()
            .WithMany()
            .HasForeignKey(s => s.CreatedByUserId)
            .HasConstraintName("FK_strategies_users_created_by_user_id")
            .OnDelete(DeleteBehavior.SetNull);
        strategies.HasIndex(s => s.Code).IsUnique().HasDatabaseName("ux_strategies_code");
        strategies.HasIndex(s => new { s.Status, s.MinSubscriptionTier }).HasDatabaseName("ix_strategies_status_tier");

        var strategyInstruments = modelBuilder.Entity<StrategyInstrumentRecord>();
        strategyInstruments.ToTable("strategy_instruments");
        strategyInstruments.HasKey(si => new { si.StrategyId, si.InstrumentId });
        strategyInstruments.Property(si => si.StrategyId).HasColumnName("strategy_id");
        strategyInstruments.Property(si => si.InstrumentId).HasColumnName("instrument_id");
        strategyInstruments.Property(si => si.OverrideParametersJson).HasColumnName("override_parameters_json").HasColumnType("jsonb").IsRequired().HasDefaultValue("{}");
        strategyInstruments.Property(si => si.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        strategyInstruments.HasOne(si => si.Strategy)
            .WithMany(s => s.StrategyInstruments)
            .HasForeignKey(si => si.StrategyId)
            .HasConstraintName("FK_strategy_instruments_strategies_strategy_id")
            .OnDelete(DeleteBehavior.Cascade);
        strategyInstruments.HasOne(si => si.Instrument)
            .WithMany(i => i.StrategyInstruments)
            .HasForeignKey(si => si.InstrumentId)
            .HasConstraintName("FK_strategy_instruments_instruments_instrument_id")
            .OnDelete(DeleteBehavior.Restrict);

        var scanners = modelBuilder.Entity<ScannerRecord>();
        scanners.ToTable("scanners", table =>
        {
            table.HasCheckConstraint("CK_scanners_poll_interval_positive", "\"poll_interval_seconds\" >= 10");
        });
        scanners.HasKey(sc => sc.Id);
        scanners.Property(sc => sc.Id).HasColumnName("id");
        scanners.Property(sc => sc.StrategyId).HasColumnName("strategy_id").IsRequired();
        scanners.Property(sc => sc.Name).HasColumnName("name").HasMaxLength(140).IsRequired();
        scanners.Property(sc => sc.Timeframe).HasColumnName("timeframe").HasMaxLength(12).IsRequired();
        scanners.Property(sc => sc.PollIntervalSeconds).HasColumnName("poll_interval_seconds").IsRequired().HasDefaultValue(300);
        scanners.Property(sc => sc.IsEnabled).HasColumnName("is_enabled").IsRequired().HasDefaultValue(true);
        scanners.Property(sc => sc.LastRunAtUtc).HasColumnName("last_run_at_utc");
        scanners.Property(sc => sc.LastStatus).HasColumnName("last_status").HasMaxLength(32);
        scanners.Property(sc => sc.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        scanners.Property(sc => sc.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        scanners.HasOne(sc => sc.Strategy)
            .WithMany(s => s.Scanners)
            .HasForeignKey(sc => sc.StrategyId)
            .HasConstraintName("FK_scanners_strategies_strategy_id")
            .OnDelete(DeleteBehavior.Restrict);
        scanners.HasIndex(sc => new { sc.IsEnabled, sc.Timeframe }).HasDatabaseName("ix_scanners_enabled_timeframe");

        var runs = modelBuilder.Entity<ScannerRunRecord>();
        runs.ToTable("scanner_runs", table =>
        {
            table.HasCheckConstraint("CK_scanner_runs_counts_non_negative", "\"symbols_evaluated\" >= 0 AND \"hits_found\" >= 0");
            table.HasCheckConstraint("CK_scanner_runs_status_allowed", "\"status\" IN ('running', 'completed', 'failed')");
        });
        runs.HasKey(r => r.Id);
        runs.Property(r => r.Id).HasColumnName("id");
        runs.Property(r => r.ScannerId).HasColumnName("scanner_id").IsRequired();
        runs.Property(r => r.StartedAtUtc).HasColumnName("started_at_utc").IsRequired();
        runs.Property(r => r.FinishedAtUtc).HasColumnName("finished_at_utc");
        runs.Property(r => r.Status).HasColumnName("status").HasMaxLength(20).IsRequired().HasDefaultValue("running");
        runs.Property(r => r.SymbolsEvaluated).HasColumnName("symbols_evaluated").IsRequired();
        runs.Property(r => r.HitsFound).HasColumnName("hits_found").IsRequired();
        runs.Property(r => r.ErrorSummary).HasColumnName("error_summary").HasMaxLength(500);
        runs.HasOne(r => r.Scanner)
            .WithMany(sc => sc.Runs)
            .HasForeignKey(r => r.ScannerId)
            .HasConstraintName("FK_scanner_runs_scanners_scanner_id")
            .OnDelete(DeleteBehavior.Cascade);
        runs.HasIndex(r => new { r.ScannerId, r.StartedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("ix_scanner_runs_scanner_started_at");

        var hits = modelBuilder.Entity<ScannerHitRecord>();
        hits.ToTable("scanner_hits", table =>
        {
            table.HasCheckConstraint("CK_scanner_hits_score_range", "\"score\" >= 0 AND \"score\" <= 100");
            table.HasCheckConstraint("CK_scanner_hits_direction_allowed", "\"direction\" IN ('LONG', 'SHORT', 'NEUTRAL')");
        });
        hits.HasKey(h => h.Id);
        hits.Property(h => h.Id).HasColumnName("id");
        hits.Property(h => h.ScannerRunId).HasColumnName("scanner_run_id").IsRequired();
        hits.Property(h => h.ScannerId).HasColumnName("scanner_id").IsRequired();
        hits.Property(h => h.StrategyId).HasColumnName("strategy_id").IsRequired();
        hits.Property(h => h.InstrumentId).HasColumnName("instrument_id").IsRequired();
        hits.Property(h => h.Timeframe).HasColumnName("timeframe").HasMaxLength(12).IsRequired();
        hits.Property(h => h.BarTimeUtc).HasColumnName("bar_time_utc").IsRequired();
        hits.Property(h => h.Direction).HasColumnName("direction").HasMaxLength(12).IsRequired();
        hits.Property(h => h.Score).HasColumnName("score").IsRequired();
        hits.Property(h => h.Regime).HasColumnName("regime").HasMaxLength(40);
        hits.Property(h => h.ReasonCodesJson).HasColumnName("reason_codes_json").HasColumnType("jsonb").IsRequired().HasDefaultValue("[]");
        hits.Property(h => h.MetadataJson).HasColumnName("metadata_json").HasColumnType("jsonb").IsRequired().HasDefaultValue("{}");
        hits.Property(h => h.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        hits.HasOne(h => h.ScannerRun)
            .WithMany(r => r.Hits)
            .HasForeignKey(h => h.ScannerRunId)
            .HasConstraintName("FK_scanner_hits_scanner_runs_scanner_run_id")
            .OnDelete(DeleteBehavior.Cascade);
        hits.HasOne(h => h.Scanner)
            .WithMany(sc => sc.Hits)
            .HasForeignKey(h => h.ScannerId)
            .HasConstraintName("FK_scanner_hits_scanners_scanner_id")
            .OnDelete(DeleteBehavior.Cascade);
        hits.HasOne(h => h.Strategy)
            .WithMany()
            .HasForeignKey(h => h.StrategyId)
            .HasConstraintName("FK_scanner_hits_strategies_strategy_id")
            .OnDelete(DeleteBehavior.Restrict);
        hits.HasOne(h => h.Instrument)
            .WithMany(i => i.ScannerHits)
            .HasForeignKey(h => h.InstrumentId)
            .HasConstraintName("FK_scanner_hits_instruments_instrument_id")
            .OnDelete(DeleteBehavior.Restrict);
        hits.HasIndex(h => new { h.ScannerId, h.InstrumentId, h.Timeframe, h.BarTimeUtc })
            .IsUnique()
            .HasDatabaseName("ux_scanner_hits_scanner_instrument_tf_bar");
        hits.HasIndex(h => new { h.InstrumentId, h.BarTimeUtc })
            .IsDescending(false, true)
            .HasDatabaseName("ix_scanner_hits_instrument_bar_time");

        var subscriptions = modelBuilder.Entity<UserScannerSubscriptionRecord>();
        subscriptions.ToTable("user_scanner_subscriptions");
        subscriptions.HasKey(su => su.Id);
        subscriptions.Property(su => su.Id).HasColumnName("id");
        subscriptions.Property(su => su.UserId).HasColumnName("user_id").IsRequired();
        subscriptions.Property(su => su.ScannerId).HasColumnName("scanner_id").IsRequired();
        subscriptions.Property(su => su.AlertsEnabled).HasColumnName("alerts_enabled").IsRequired().HasDefaultValue(true);
        subscriptions.Property(su => su.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        subscriptions.Property(su => su.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        subscriptions.HasOne<User>()
            .WithMany()
            .HasForeignKey(su => su.UserId)
            .HasConstraintName("FK_user_scanner_subscriptions_users_user_id")
            .OnDelete(DeleteBehavior.Cascade);
        subscriptions.HasOne(su => su.Scanner)
            .WithMany(sc => sc.Subscriptions)
            .HasForeignKey(su => su.ScannerId)
            .HasConstraintName("FK_user_scanner_subscriptions_scanners_scanner_id")
            .OnDelete(DeleteBehavior.Cascade);
        subscriptions.HasIndex(su => new { su.UserId, su.ScannerId })
            .IsUnique()
            .HasDatabaseName("ux_user_scanner_subscriptions_user_scanner");

        return modelBuilder;
    }
}
