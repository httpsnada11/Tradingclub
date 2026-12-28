using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261220212626_AddAiTasks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ai_tasks",
            columns: table => new
            {
                task_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                tenant_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                user_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                workflow = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                correlation_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                result_json = table.Column<string>(type: "text", nullable: true),
                model_version = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                cache_hit = table.Column<bool>(type: "boolean", nullable: false),
                total_tokens = table.Column<int>(type: "integer", nullable: false),
                estimated_cost_usd = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false),
                error_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                completed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ai_tasks", x => x.task_id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ai_tasks_user_id_created_at_utc",
            table: "ai_tasks",
            columns: new[] { "user_id", "created_at_utc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ai_tasks");
    }
}
