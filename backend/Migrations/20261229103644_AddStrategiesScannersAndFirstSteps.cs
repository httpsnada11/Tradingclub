using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261229103644_AddStrategiesScannersAndFirstSteps : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "first_steps_progress",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "text", nullable: false),
                step_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                completed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_first_steps_progress", x => x.id);
                table.ForeignKey(
                    name: "FK_first_steps_progress_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "instruments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                canonical_symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                display_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                asset_class = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                base_currency = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                quote_currency = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                digits = table.Column<int>(type: "integer", nullable: false),
                tick_size = table.Column<decimal>(type: "numeric(20,10)", precision: 20, scale: 10, nullable: false),
                contract_size = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                lot_min = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                lot_max = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                lot_step = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                tradingview_symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_instruments", x => x.id);
                table.CheckConstraint("CK_instruments_contract_size_positive", "\"contract_size\" > 0");
                table.CheckConstraint("CK_instruments_digits_range", "\"digits\" >= 0 AND \"digits\" <= 10");
                table.CheckConstraint("CK_instruments_lot_bounds", "\"lot_min\" > 0 AND \"lot_step\" > 0 AND \"lot_max\" >= \"lot_min\"");
                table.CheckConstraint("CK_instruments_tick_size_positive", "\"tick_size\" > 0");
            });

        migrationBuilder.CreateTable(
            name: "strategies",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                name = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "draft"),
                min_subscription_tier = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "free"),
                default_timeframe = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false, defaultValue: "H1"),
                allowed_regimes_json = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "[]"),
                parameters_json = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "{}"),
                version = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                created_by_user_id = table.Column<string>(type: "text", nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_strategies", x => x.id);
                table.CheckConstraint("CK_strategies_status_allowed", "\"status\" IN ('draft', 'active', 'archived')");
                table.CheckConstraint("CK_strategies_tier_allowed", "\"min_subscription_tier\" IN ('free', 'pro', 'vip')");
                table.CheckConstraint("CK_strategies_version_positive", "\"version\" >= 1");
                table.ForeignKey(
                    name: "FK_strategies_users_created_by_user_id",
                    column: x => x.created_by_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "instrument_symbol_mappings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                source_system = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                broker_server = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false, defaultValue: ""),
                external_symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                priority = table.Column<int>(type: "integer", nullable: false, defaultValue: 100),
                is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_instrument_symbol_mappings", x => x.id);
                table.CheckConstraint("CK_instrument_symbol_mappings_priority_positive", "\"priority\" >= 0");
                table.ForeignKey(
                    name: "FK_instrument_symbol_mappings_instruments_instrument_id",
                    column: x => x.instrument_id,
                    principalTable: "instruments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "scanners",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                strategy_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                timeframe = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                poll_interval_seconds = table.Column<int>(type: "integer", nullable: false, defaultValue: 300),
                is_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                last_run_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                last_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_scanners", x => x.id);
                table.CheckConstraint("CK_scanners_poll_interval_positive", "\"poll_interval_seconds\" >= 10");
                table.ForeignKey(
                    name: "FK_scanners_strategies_strategy_id",
                    column: x => x.strategy_id,
                    principalTable: "strategies",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "strategy_instruments",
            columns: table => new
            {
                strategy_id = table.Column<Guid>(type: "uuid", nullable: false),
                instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                override_parameters_json = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "{}"),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_strategy_instruments", x => new { x.strategy_id, x.instrument_id });
                table.ForeignKey(
                    name: "FK_strategy_instruments_instruments_instrument_id",
                    column: x => x.instrument_id,
                    principalTable: "instruments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_strategy_instruments_strategies_strategy_id",
                    column: x => x.strategy_id,
                    principalTable: "strategies",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "scanner_runs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                scanner_id = table.Column<Guid>(type: "uuid", nullable: false),
                started_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                finished_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "running"),
                symbols_evaluated = table.Column<int>(type: "integer", nullable: false),
                hits_found = table.Column<int>(type: "integer", nullable: false),
                error_summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_scanner_runs", x => x.id);
                table.CheckConstraint("CK_scanner_runs_counts_non_negative", "\"symbols_evaluated\" >= 0 AND \"hits_found\" >= 0");
                table.CheckConstraint("CK_scanner_runs_status_allowed", "\"status\" IN ('running', 'completed', 'failed')");
                table.ForeignKey(
                    name: "FK_scanner_runs_scanners_scanner_id",
                    column: x => x.scanner_id,
                    principalTable: "scanners",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "user_scanner_subscriptions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "text", nullable: false),
                scanner_id = table.Column<Guid>(type: "uuid", nullable: false),
                alerts_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_user_scanner_subscriptions", x => x.id);
                table.ForeignKey(
                    name: "FK_user_scanner_subscriptions_scanners_scanner_id",
                    column: x => x.scanner_id,
                    principalTable: "scanners",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_user_scanner_subscriptions_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "scanner_hits",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                scanner_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                scanner_id = table.Column<Guid>(type: "uuid", nullable: false),
                strategy_id = table.Column<Guid>(type: "uuid", nullable: false),
                instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                timeframe = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                bar_time_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                direction = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                score = table.Column<int>(type: "integer", nullable: false),
                regime = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                reason_codes_json = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "[]"),
                metadata_json = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "{}"),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_scanner_hits", x => x.id);
                table.CheckConstraint("CK_scanner_hits_direction_allowed", "\"direction\" IN ('LONG', 'SHORT', 'NEUTRAL')");
                table.CheckConstraint("CK_scanner_hits_score_range", "\"score\" >= 0 AND \"score\" <= 100");
                table.ForeignKey(
                    name: "FK_scanner_hits_instruments_instrument_id",
                    column: x => x.instrument_id,
                    principalTable: "instruments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_scanner_hits_scanner_runs_scanner_run_id",
                    column: x => x.scanner_run_id,
                    principalTable: "scanner_runs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_scanner_hits_scanners_scanner_id",
                    column: x => x.scanner_id,
                    principalTable: "scanners",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_scanner_hits_strategies_strategy_id",
                    column: x => x.strategy_id,
                    principalTable: "strategies",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ux_first_steps_progress_user_step",
            table: "first_steps_progress",
            columns: new[] { "user_id", "step_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_instrument_symbol_mappings_instrument_id",
            table: "instrument_symbol_mappings",
            column: "instrument_id");

        migrationBuilder.CreateIndex(
            name: "ux_instrument_symbol_mappings_source_broker_symbol",
            table: "instrument_symbol_mappings",
            columns: new[] { "source_system", "broker_server", "external_symbol" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_instruments_asset_class_active",
            table: "instruments",
            columns: new[] { "asset_class", "is_active" });

        migrationBuilder.CreateIndex(
            name: "ux_instruments_canonical_symbol",
            table: "instruments",
            column: "canonical_symbol",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_scanner_hits_instrument_bar_time",
            table: "scanner_hits",
            columns: new[] { "instrument_id", "bar_time_utc" },
            descending: new[] { false, true });

        migrationBuilder.CreateIndex(
            name: "IX_scanner_hits_scanner_run_id",
            table: "scanner_hits",
            column: "scanner_run_id");

        migrationBuilder.CreateIndex(
            name: "IX_scanner_hits_strategy_id",
            table: "scanner_hits",
            column: "strategy_id");

        migrationBuilder.CreateIndex(
            name: "ux_scanner_hits_scanner_instrument_tf_bar",
            table: "scanner_hits",
            columns: new[] { "scanner_id", "instrument_id", "timeframe", "bar_time_utc" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_scanner_runs_scanner_started_at",
            table: "scanner_runs",
            columns: new[] { "scanner_id", "started_at_utc" },
            descending: new[] { false, true });

        migrationBuilder.CreateIndex(
            name: "ix_scanners_enabled_timeframe",
            table: "scanners",
            columns: new[] { "is_enabled", "timeframe" });

        migrationBuilder.CreateIndex(
            name: "IX_scanners_strategy_id",
            table: "scanners",
            column: "strategy_id");

        migrationBuilder.CreateIndex(
            name: "IX_strategies_created_by_user_id",
            table: "strategies",
            column: "created_by_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_strategies_status_tier",
            table: "strategies",
            columns: new[] { "status", "min_subscription_tier" });

        migrationBuilder.CreateIndex(
            name: "ux_strategies_code",
            table: "strategies",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_strategy_instruments_instrument_id",
            table: "strategy_instruments",
            column: "instrument_id");

        migrationBuilder.CreateIndex(
            name: "IX_user_scanner_subscriptions_scanner_id",
            table: "user_scanner_subscriptions",
            column: "scanner_id");

        migrationBuilder.CreateIndex(
            name: "ux_user_scanner_subscriptions_user_scanner",
            table: "user_scanner_subscriptions",
            columns: new[] { "user_id", "scanner_id" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "first_steps_progress");

        migrationBuilder.DropTable(
            name: "instrument_symbol_mappings");

        migrationBuilder.DropTable(
            name: "scanner_hits");

        migrationBuilder.DropTable(
            name: "strategy_instruments");

        migrationBuilder.DropTable(
            name: "user_scanner_subscriptions");

        migrationBuilder.DropTable(
            name: "scanner_runs");

        migrationBuilder.DropTable(
            name: "instruments");

        migrationBuilder.DropTable(
            name: "scanners");

        migrationBuilder.DropTable(
            name: "strategies");
    }
}
