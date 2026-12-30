using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyBackend.Migrations;

/// <inheritdoc />
public partial class _20261230064908_AddAcademyModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "academy_courses",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                slug = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                title_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                title_es = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description_en = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                description_es = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                cover_object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_published = table.Column<bool>(type: "boolean", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_academy_courses", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "academy_mission_claims",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                mission_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                period_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                claimed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_academy_mission_claims", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "academy_points_ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                points = table.Column<int>(type: "integer", nullable: false),
                reason = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                source_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                occurred_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_academy_points_ledger", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "academy_quiz_attempts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                quiz_id = table.Column<Guid>(type: "uuid", nullable: false),
                score_percent = table.Column<int>(type: "integer", nullable: false),
                passed = table.Column<bool>(type: "boolean", nullable: false),
                attempt_number = table.Column<int>(type: "integer", nullable: false),
                submitted_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_academy_quiz_attempts", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "academy_quizzes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                course_id = table.Column<Guid>(type: "uuid", nullable: true),
                lesson_id = table.Column<Guid>(type: "uuid", nullable: true),
                title_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                title_es = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                pass_percent = table.Column<int>(type: "integer", nullable: false),
                is_published = table.Column<bool>(type: "boolean", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_academy_quizzes", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "academy_certificates",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                course_id = table.Column<Guid>(type: "uuid", nullable: false),
                issued_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                public_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_academy_certificates", x => x.id);
                table.ForeignKey(
                    name: "FK_academy_certificates_academy_courses_course_id",
                    column: x => x.course_id,
                    principalTable: "academy_courses",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "academy_lessons",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                course_id = table.Column<Guid>(type: "uuid", nullable: false),
                title_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                title_es = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description_en = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                description_es = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                video_object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                duration_seconds = table.Column<int>(type: "integer", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_published = table.Column<bool>(type: "boolean", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_academy_lessons", x => x.id);
                table.ForeignKey(
                    name: "FK_academy_lessons_academy_courses_course_id",
                    column: x => x.course_id,
                    principalTable: "academy_courses",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "academy_questions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                quiz_id = table.Column<Guid>(type: "uuid", nullable: false),
                text_en = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                text_es = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                options_json = table.Column<string>(type: "jsonb", nullable: false),
                correct_option_index = table.Column<int>(type: "integer", nullable: false),
                explanation_en = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                explanation_es = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_academy_questions", x => x.id);
                table.ForeignKey(
                    name: "FK_academy_questions_academy_quizzes_quiz_id",
                    column: x => x.quiz_id,
                    principalTable: "academy_quizzes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "academy_lesson_progress",
            columns: table => new
            {
                user_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                position_seconds = table.Column<int>(type: "integer", nullable: false),
                watched_seconds = table.Column<int>(type: "integer", nullable: false),
                is_completed = table.Column<bool>(type: "boolean", nullable: false),
                completed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                last_watched_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_academy_lesson_progress", x => new { x.user_id, x.lesson_id });
                table.ForeignKey(
                    name: "FK_academy_lesson_progress_academy_lessons_lesson_id",
                    column: x => x.lesson_id,
                    principalTable: "academy_lessons",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_academy_certificates_course_id",
            table: "academy_certificates",
            column: "course_id");

        migrationBuilder.CreateIndex(
            name: "IX_academy_certificates_public_code",
            table: "academy_certificates",
            column: "public_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_academy_certificates_user_id_course_id",
            table: "academy_certificates",
            columns: new[] { "user_id", "course_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_academy_courses_slug",
            table: "academy_courses",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_academy_lesson_progress_lesson_id",
            table: "academy_lesson_progress",
            column: "lesson_id");

        migrationBuilder.CreateIndex(
            name: "IX_academy_lesson_progress_user_id",
            table: "academy_lesson_progress",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "IX_academy_lessons_course_id_sort_order",
            table: "academy_lessons",
            columns: new[] { "course_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_academy_mission_claims_user_id_mission_code_period_key",
            table: "academy_mission_claims",
            columns: new[] { "user_id", "mission_code", "period_key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_academy_points_ledger_user_id_occurred_at_utc",
            table: "academy_points_ledger",
            columns: new[] { "user_id", "occurred_at_utc" });

        migrationBuilder.CreateIndex(
            name: "IX_academy_points_ledger_user_id_source_key",
            table: "academy_points_ledger",
            columns: new[] { "user_id", "source_key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_academy_questions_quiz_id_sort_order",
            table: "academy_questions",
            columns: new[] { "quiz_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_academy_quiz_attempts_user_id_quiz_id_attempt_number",
            table: "academy_quiz_attempts",
            columns: new[] { "user_id", "quiz_id", "attempt_number" });

        migrationBuilder.CreateIndex(
            name: "IX_academy_quizzes_course_id",
            table: "academy_quizzes",
            column: "course_id");

        migrationBuilder.CreateIndex(
            name: "IX_academy_quizzes_lesson_id",
            table: "academy_quizzes",
            column: "lesson_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "academy_certificates");

        migrationBuilder.DropTable(
            name: "academy_lesson_progress");

        migrationBuilder.DropTable(
            name: "academy_mission_claims");

        migrationBuilder.DropTable(
            name: "academy_points_ledger");

        migrationBuilder.DropTable(
            name: "academy_questions");

        migrationBuilder.DropTable(
            name: "academy_quiz_attempts");

        migrationBuilder.DropTable(
            name: "academy_lessons");

        migrationBuilder.DropTable(
            name: "academy_quizzes");

        migrationBuilder.DropTable(
            name: "academy_courses");
    }
}
