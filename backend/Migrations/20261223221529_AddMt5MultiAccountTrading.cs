using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261223221529_AddMt5MultiAccountTrading : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "mt5_accounts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                nickname = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                api_key_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                api_key_prefix = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                account_login = table.Column<long>(type: "bigint", nullable: true),
                broker_server = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                account_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                currency = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                leverage = table.Column<int>(type: "integer", nullable: false),
                balance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                equity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                margin = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                free_margin = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                floating_profit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                terminal_connected = table.Column<bool>(type: "boolean", nullable: false),
                trade_allowed = table.Column<bool>(type: "boolean", nullable: false),
                max_lot_size = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false, defaultValue: 10.0m),
                last_heartbeat_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                last_synced_deal_time_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                revoked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mt5_accounts", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "mt5_open_positions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                mt5_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                ticket = table.Column<long>(type: "bigint", nullable: false),
                symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                position_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                volume = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                price_open = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                stop_loss = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                take_profit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                price_current = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                swap = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                profit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                comment = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                opened_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mt5_open_positions", x => x.id);
                table.ForeignKey(
                    name: "FK_mt5_open_positions_mt5_accounts_mt5_account_id",
                    column: x => x.mt5_account_id,
                    principalTable: "mt5_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "mt5_trade_commands",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                client_order_id = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                mt5_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                action = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                volume = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                price = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                stop_loss = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                take_profit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                target_ticket = table.Column<long>(type: "bigint", nullable: true),
                comment = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                mt5_retcode = table.Column<int>(type: "integer", nullable: true),
                mt5_ticket = table.Column<long>(type: "bigint", nullable: true),
                executed_price = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                error_message = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                sent_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                completed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mt5_trade_commands", x => x.id);
                table.ForeignKey(
                    name: "FK_mt5_trade_commands_mt5_accounts_mt5_account_id",
                    column: x => x.mt5_account_id,
                    principalTable: "mt5_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "mt5_trade_deals",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                mt5_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                deal_ticket = table.Column<long>(type: "bigint", nullable: false),
                order_ticket = table.Column<long>(type: "bigint", nullable: false),
                position_id = table.Column<long>(type: "bigint", nullable: false),
                symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                deal_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                entry_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                volume = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                price = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                commission = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                swap = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                profit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                fee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                stop_loss = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                take_profit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                comment = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                deal_time_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                synced_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mt5_trade_deals", x => x.id);
                table.ForeignKey(
                    name: "FK_mt5_trade_deals_mt5_accounts_mt5_account_id",
                    column: x => x.mt5_account_id,
                    principalTable: "mt5_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_mt5_accounts_api_key_hash",
            table: "mt5_accounts",
            column: "api_key_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_mt5_accounts_user_active",
            table: "mt5_accounts",
            column: "user_id",
            unique: true,
            filter: "is_active = true AND revoked_at_utc IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_mt5_open_positions_mt5_account_id_ticket",
            table: "mt5_open_positions",
            columns: new[] { "mt5_account_id", "ticket" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_mt5_trade_commands_client_order_id",
            table: "mt5_trade_commands",
            column: "client_order_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_mt5_trade_commands_mt5_account_id_status_expires_at_utc",
            table: "mt5_trade_commands",
            columns: new[] { "mt5_account_id", "status", "expires_at_utc" });

        migrationBuilder.CreateIndex(
            name: "IX_mt5_trade_deals_mt5_account_id_deal_ticket",
            table: "mt5_trade_deals",
            columns: new[] { "mt5_account_id", "deal_ticket" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_mt5_trade_deals_mt5_account_id_deal_time_utc",
            table: "mt5_trade_deals",
            columns: new[] { "mt5_account_id", "deal_time_utc" });

        migrationBuilder.CreateIndex(
            name: "IX_mt5_trade_deals_mt5_account_id_position_id",
            table: "mt5_trade_deals",
            columns: new[] { "mt5_account_id", "position_id" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "mt5_open_positions");

        migrationBuilder.DropTable(
            name: "mt5_trade_commands");

        migrationBuilder.DropTable(
            name: "mt5_trade_deals");

        migrationBuilder.DropTable(
            name: "mt5_accounts");
    }
}
