using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261226163115_AddMt5PendingOrdersQuotesBars : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "mt5_market_bars",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                timeframe = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                bar_time_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                open = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                high = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                low = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                close = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                volume = table.Column<long>(type: "bigint", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mt5_market_bars", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "mt5_pending_orders",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                mt5_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                ticket = table.Column<long>(type: "bigint", nullable: false),
                symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                order_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                volume = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                price_open = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                stop_loss = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                take_profit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                price_current = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                comment = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                placed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mt5_pending_orders", x => x.id);
                table.ForeignKey(
                    name: "FK_mt5_pending_orders_mt5_accounts_mt5_account_id",
                    column: x => x.mt5_account_id,
                    principalTable: "mt5_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "mt5_symbol_quotes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                mt5_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                bid = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                ask = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                spread_points = table.Column<int>(type: "integer", nullable: false),
                digits = table.Column<int>(type: "integer", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mt5_symbol_quotes", x => x.id);
                table.ForeignKey(
                    name: "FK_mt5_symbol_quotes_mt5_accounts_mt5_account_id",
                    column: x => x.mt5_account_id,
                    principalTable: "mt5_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_mt5_market_bars_symbol_timeframe_bar_time_utc",
            table: "mt5_market_bars",
            columns: new[] { "symbol", "timeframe", "bar_time_utc" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_mt5_pending_orders_mt5_account_id_ticket",
            table: "mt5_pending_orders",
            columns: new[] { "mt5_account_id", "ticket" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_mt5_symbol_quotes_mt5_account_id_symbol",
            table: "mt5_symbol_quotes",
            columns: new[] { "mt5_account_id", "symbol" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "mt5_market_bars");

        migrationBuilder.DropTable(
            name: "mt5_pending_orders");

        migrationBuilder.DropTable(
            name: "mt5_symbol_quotes");
    }
}
