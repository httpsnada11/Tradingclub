using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261217071333_AddEventsModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "events",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                slug = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                description = table.Column<string>(type: "text", nullable: true),
                event_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                delivery_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                starts_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ends_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                timezone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                location = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                meeting_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                capacity_nullable = table.Column<int>(type: "integer", nullable: true),
                recording_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                zoom_meeting_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                created_by_user_id = table.Column<string>(type: "text", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_events", x => x.id);
                table.ForeignKey(
                    name: "FK_events_users_created_by_user_id",
                    column: x => x.created_by_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "event_sessions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                event_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                starts_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ends_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                host_name_nullable = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                join_url_nullable = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_event_sessions", x => x.id);
                table.UniqueConstraint("AK_event_sessions_id_event_id", x => new { x.id, x.event_id });
                table.ForeignKey(
                    name: "FK_event_sessions_events_event_id",
                    column: x => x.event_id,
                    principalTable: "events",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "event_registrations",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                event_id = table.Column<Guid>(type: "uuid", nullable: false),
                event_session_id = table.Column<Guid>(type: "uuid", nullable: true),
                user_id = table.Column<string>(type: "text", nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                attendance_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "pending"),
                recording_consent_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "web"),
                registered_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                cancelled_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_event_registrations", x => x.id);
                table.ForeignKey(
                    name: "FK_event_registrations_event_sessions_event_session_id_event_id",
                    columns: x => new { x.event_session_id, x.event_id },
                    principalTable: "event_sessions",
                    principalColumns: new[] { "id", "event_id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_event_registrations_events_event_id",
                    column: x => x.event_id,
                    principalTable: "events",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_event_registrations_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_event_registrations_event_id_user_id",
            table: "event_registrations",
            columns: new[] { "event_id", "user_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_event_registrations_event_session_id_event_id",
            table: "event_registrations",
            columns: new[] { "event_session_id", "event_id" });

        migrationBuilder.CreateIndex(
            name: "IX_event_registrations_user_id",
            table: "event_registrations",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "IX_event_sessions_event_id_starts_at_utc",
            table: "event_sessions",
            columns: new[] { "event_id", "starts_at_utc" });

        migrationBuilder.CreateIndex(
            name: "IX_event_sessions_id_event_id",
            table: "event_sessions",
            columns: new[] { "id", "event_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_events_created_by_user_id",
            table: "events",
            column: "created_by_user_id");

        migrationBuilder.CreateIndex(
            name: "IX_events_slug",
            table: "events",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_events_starts_at_utc_status",
            table: "events",
            columns: new[] { "starts_at_utc", "status" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "event_registrations");

        migrationBuilder.DropTable(
            name: "event_sessions");

        migrationBuilder.DropTable(
            name: "events");
    }
}
