using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261223101115_AddJournalModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "connected_accounts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "text", nullable: false),
                platform = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                broker = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                server = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                external_account_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                account_mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                key_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "active"),
                last_sync_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_connected_accounts", x => x.id);
                table.ForeignKey(
                    name: "FK_connected_accounts_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "journal_entries",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "text", nullable: false),
                entry_kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                review_period = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                period_start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                period_end_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                rating = table.Column<short>(type: "smallint", nullable: true),
                summary = table.Column<string>(type: "text", nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_journal_entries", x => x.id);
                table.CheckConstraint("CK_journal_entries_rating_range", "\"rating\" IS NULL OR (\"rating\" >= 1 AND \"rating\" <= 5)");
                table.ForeignKey(
                    name: "FK_journal_entries_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "journal_tags",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                normalized_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_journal_tags", x => x.id);
                table.ForeignKey(
                    name: "FK_journal_tags_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "trades",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "text", nullable: false),
                connected_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                platform = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                external_trade_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                symbol = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                direction = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                volume = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false),
                open_price = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                close_price = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                opened_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                closed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                realized_pnl = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                commission = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                swap = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                raw_payload = table.Column<string>(type: "jsonb", nullable: true),
                schema_version = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                deleted_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_trades", x => x.id);
                table.ForeignKey(
                    name: "FK_trades_connected_accounts_connected_account_id",
                    column: x => x.connected_account_id,
                    principalTable: "connected_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_trades_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "journal_attachments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                journal_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "text", nullable: false),
                file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                size_bytes = table.Column<int>(type: "integer", nullable: false),
                content = table.Column<byte[]>(type: "bytea", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_journal_attachments", x => x.id);
                table.CheckConstraint("CK_journal_attachments_size_bytes_positive", "\"size_bytes\" > 0");
                table.ForeignKey(
                    name: "FK_journal_attachments_journal_entries_journal_entry_id",
                    column: x => x.journal_entry_id,
                    principalTable: "journal_entries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_journal_attachments_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "journal_notes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                journal_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "text", nullable: false),
                body = table.Column<string>(type: "text", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_journal_notes", x => x.id);
                table.ForeignKey(
                    name: "FK_journal_notes_journal_entries_journal_entry_id",
                    column: x => x.journal_entry_id,
                    principalTable: "journal_entries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_journal_notes_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "journal_entry_tags",
            columns: table => new
            {
                journal_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                tag_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_journal_entry_tags", x => new { x.journal_entry_id, x.tag_id });
                table.ForeignKey(
                    name: "FK_journal_entry_tags_journal_entries_journal_entry_id",
                    column: x => x.journal_entry_id,
                    principalTable: "journal_entries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_journal_entry_tags_journal_tags_tag_id",
                    column: x => x.tag_id,
                    principalTable: "journal_tags",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "journal_entry_trades",
            columns: table => new
            {
                journal_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                trade_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_journal_entry_trades", x => new { x.journal_entry_id, x.trade_id });
                table.ForeignKey(
                    name: "FK_journal_entry_trades_journal_entries_journal_entry_id",
                    column: x => x.journal_entry_id,
                    principalTable: "journal_entries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_journal_entry_trades_trades_trade_id",
                    column: x => x.trade_id,
                    principalTable: "trades",
                    principalColumn: "id");
            });

        migrationBuilder.CreateTable(
            name: "trade_fills",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                trade_id = table.Column<Guid>(type: "uuid", nullable: false),
                external_fill_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                fill_kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                volume = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false),
                price = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: false),
                filled_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                realized_pnl = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                commission = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                swap = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                raw_payload = table.Column<string>(type: "jsonb", nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_trade_fills", x => x.id);
                table.ForeignKey(
                    name: "FK_trade_fills_trades_trade_id",
                    column: x => x.trade_id,
                    principalTable: "trades",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_connected_accounts_user_id",
            table: "connected_accounts",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ux_connected_accounts_key_hash",
            table: "connected_accounts",
            column: "key_hash",
            unique: true,
            filter: "\"key_hash\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ux_connected_accounts_platform_server_external",
            table: "connected_accounts",
            columns: new[] { "platform", "server", "external_account_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_journal_attachments_entry_id",
            table: "journal_attachments",
            column: "journal_entry_id");

        migrationBuilder.CreateIndex(
            name: "ix_journal_attachments_user_id",
            table: "journal_attachments",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_journal_entries_user_created_at",
            table: "journal_entries",
            columns: new[] { "user_id", "created_at_utc" },
            descending: new[] { false, true });

        migrationBuilder.CreateIndex(
            name: "ix_journal_entry_tags_tag_id",
            table: "journal_entry_tags",
            column: "tag_id");

        migrationBuilder.CreateIndex(
            name: "ix_journal_entry_trades_trade_id",
            table: "journal_entry_trades",
            column: "trade_id");

        migrationBuilder.CreateIndex(
            name: "ix_journal_notes_entry_created_at",
            table: "journal_notes",
            columns: new[] { "journal_entry_id", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_journal_notes_user_id",
            table: "journal_notes",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ux_journal_tags_user_kind_normalized",
            table: "journal_tags",
            columns: new[] { "user_id", "kind", "normalized_name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_trade_fills_trade_filled_at",
            table: "trade_fills",
            columns: new[] { "trade_id", "filled_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ux_trade_fills_trade_external",
            table: "trade_fills",
            columns: new[] { "trade_id", "external_fill_id" },
            unique: true,
            filter: "\"external_fill_id\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_trades_connected_account_id",
            table: "trades",
            column: "connected_account_id");

        migrationBuilder.CreateIndex(
            name: "ix_trades_user_opened_at",
            table: "trades",
            columns: new[] { "user_id", "opened_at_utc" },
            descending: new[] { false, true },
            filter: "\"deleted_at_utc\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_trades_connected_account_external",
            table: "trades",
            columns: new[] { "connected_account_id", "external_trade_id" },
            unique: true);

        // HAND-EDITED SQL (not representable in EF Core model snapshot, which records DeleteBehavior.NoAction):
        // On PostgreSQL, a non-deferrable NO ACTION FK causes DELETE FROM users to fail while cascading
        // deletes from journal_entries and trades are still in progress inside the same statement.
        // Making FK_journal_entry_trades_trades_trade_id DEFERRABLE INITIALLY DEFERRED allows user-deletion
        // cascades to complete cleanly while still rejecting any direct trade delete that remains referenced
        // by a journal_entry_trades row at COMMIT.
        migrationBuilder.Sql(
            """
            ALTER TABLE journal_entry_trades DROP CONSTRAINT "FK_journal_entry_trades_trades_trade_id";
            ALTER TABLE journal_entry_trades ADD CONSTRAINT "FK_journal_entry_trades_trades_trade_id"
                FOREIGN KEY (trade_id) REFERENCES trades (id) ON DELETE NO ACTION DEFERRABLE INITIALLY DEFERRED;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "journal_attachments");

        migrationBuilder.DropTable(
            name: "journal_entry_tags");

        migrationBuilder.DropTable(
            name: "journal_entry_trades");

        migrationBuilder.DropTable(
            name: "journal_notes");

        migrationBuilder.DropTable(
            name: "trade_fills");

        migrationBuilder.DropTable(
            name: "journal_tags");

        migrationBuilder.DropTable(
            name: "journal_entries");

        migrationBuilder.DropTable(
            name: "trades");

        migrationBuilder.DropTable(
            name: "connected_accounts");
    }
}
