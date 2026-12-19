using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261218095206_AddNewsModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "news");

        migrationBuilder.CreateTable(
            name: "news_sources",
            schema: "news",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                handle = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                avatar_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_news_sources", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "news_items",
            schema: "news",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                source_id = table.Column<Guid>(type: "uuid", nullable: false),
                title_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                title_es = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                summary = table.Column<string>(type: "character varying(280)", maxLength: 280, nullable: true),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                published_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                tickers = table.Column<string[]>(type: "text[]", nullable: false),
                url_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                external_id = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_news_items", x => x.id);
                table.ForeignKey(
                    name: "FK_news_items_news_sources_source_id",
                    column: x => x.source_id,
                    principalSchema: "news",
                    principalTable: "news_sources",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "news_saved_items",
            schema: "news",
            columns: table => new
            {
                user_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                news_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                saved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_news_saved_items", x => new { x.user_id, x.news_item_id });
                table.ForeignKey(
                    name: "FK_news_saved_items_news_items_news_item_id",
                    column: x => x.news_item_id,
                    principalSchema: "news",
                    principalTable: "news_items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_news_items_category",
            schema: "news",
            table: "news_items",
            column: "category");

        migrationBuilder.CreateIndex(
            name: "IX_news_items_external_id",
            schema: "news",
            table: "news_items",
            column: "external_id",
            unique: true,
            filter: "\"external_id\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_news_items_published_at_utc",
            schema: "news",
            table: "news_items",
            column: "published_at_utc");

        migrationBuilder.CreateIndex(
            name: "IX_news_items_source_id",
            schema: "news",
            table: "news_items",
            column: "source_id");

        migrationBuilder.CreateIndex(
            name: "IX_news_items_url_hash",
            schema: "news",
            table: "news_items",
            column: "url_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_news_saved_items_news_item_id",
            schema: "news",
            table: "news_saved_items",
            column: "news_item_id");

        migrationBuilder.CreateIndex(
            name: "IX_news_saved_items_user_id_saved_at_utc",
            schema: "news",
            table: "news_saved_items",
            columns: new[] { "user_id", "saved_at_utc" });

        migrationBuilder.CreateIndex(
            name: "IX_news_sources_handle",
            schema: "news",
            table: "news_sources",
            column: "handle",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "news_saved_items",
            schema: "news");

        migrationBuilder.DropTable(
            name: "news_items",
            schema: "news");

        migrationBuilder.DropTable(
            name: "news_sources",
            schema: "news");
    }
}
