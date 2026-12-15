using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class AddMetaQuotesCalendarStorage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "calendar_events",
            columns: table => new
            {
                source_event_id = table.Column<long>(type: "bigint", nullable: false),
                source_value_id = table.Column<long>(type: "bigint", nullable: false),
                starts_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                country = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                title_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                title_es = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                impact = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                unit = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                multiplier = table.Column<long>(type: "bigint", nullable: false),
                digits = table.Column<int>(type: "integer", nullable: false),
                forecast = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                previous = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                actual = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                revised_previous = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                last_change_id = table.Column<long>(type: "bigint", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_calendar_events", x => new { x.source_event_id, x.source_value_id });
            });

        migrationBuilder.CreateTable(
            name: "calendar_ingest_state",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                last_received_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                last_change_id = table.Column<long>(type: "bigint", nullable: true),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_calendar_ingest_state", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_calendar_events_currency",
            table: "calendar_events",
            column: "currency");

        migrationBuilder.CreateIndex(
            name: "IX_calendar_events_starts_at_utc",
            table: "calendar_events",
            column: "starts_at_utc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "calendar_events");

        migrationBuilder.DropTable(
            name: "calendar_ingest_state");
    }
}
