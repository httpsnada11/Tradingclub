using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261215063729_AddCalendarActualOutcomeAndPeriod : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "actual_outcome",
            table: "calendar_events",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "None");

        migrationBuilder.AddColumn<string>(
            name: "period",
            table: "calendar_events",
            type: "character varying(40)",
            maxLength: 40,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "actual_outcome",
            table: "calendar_events");

        migrationBuilder.DropColumn(
            name: "period",
            table: "calendar_events");
    }
}
