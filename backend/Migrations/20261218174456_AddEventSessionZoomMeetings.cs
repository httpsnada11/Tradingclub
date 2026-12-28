using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261218174456_AddEventSessionZoomMeetings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "event_session_zoom_meetings",
            columns: table => new
            {
                event_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                zoom_meeting_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                zoom_meeting_uuid = table.Column<string>(type: "character varying(191)", maxLength: 191, nullable: true),
                sync_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "not_synced"),
                last_synced_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                last_sync_error_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_event_session_zoom_meetings", x => x.event_session_id);
                table.CheckConstraint("CK_esz_meeting_id_not_empty", "\"zoom_meeting_id\" IS NULL OR \"zoom_meeting_id\" <> ''");
                table.CheckConstraint("CK_esz_meeting_uuid_not_empty", "\"zoom_meeting_uuid\" IS NULL OR \"zoom_meeting_uuid\" <> ''");
                table.ForeignKey(
                    name: "FK_event_session_zoom_meetings_event_sessions_event_session_id",
                    column: x => x.event_session_id,
                    principalTable: "event_sessions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_event_session_zoom_meetings_zoom_meeting_id",
            table: "event_session_zoom_meetings",
            column: "zoom_meeting_id",
            unique: true,
            filter: "\"zoom_meeting_id\" IS NOT NULL AND \"zoom_meeting_id\" <> ''");

        migrationBuilder.CreateIndex(
            name: "IX_event_session_zoom_meetings_zoom_meeting_uuid",
            table: "event_session_zoom_meetings",
            column: "zoom_meeting_uuid",
            unique: true,
            filter: "\"zoom_meeting_uuid\" IS NOT NULL AND \"zoom_meeting_uuid\" <> ''");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "event_session_zoom_meetings");
    }
}
