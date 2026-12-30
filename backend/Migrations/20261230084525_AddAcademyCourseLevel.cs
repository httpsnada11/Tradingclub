using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261230084525_AddAcademyCourseLevel : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "level",
            table: "academy_courses",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "beginner");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "level",
            table: "academy_courses");
    }
}
