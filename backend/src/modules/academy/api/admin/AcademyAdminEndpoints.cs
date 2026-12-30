using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MyBackend.Modules.Academy.Application;
using MyBackend.Modules.Academy.Domain;
using MyBackend.Modules.Academy.Infrastructure;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Academy.Api.Admin;

public static class AcademyAdminEndpoints
{
    private static readonly HashSet<string> AllowedVideoContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "video/mp4", "video/webm"
    };

    public static IEndpointRouteBuilder MapAdminAcademyApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/academy")
            .WithTags("Academy (admin)")
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        group.MapPost("/courses", async ([FromBody] UpsertCourseRequest body, IAcademyStore store, TimeProvider clock, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Slug) || string.IsNullOrWhiteSpace(body.TitleEn)) return Results.BadRequest(new { error = "Slug and TitleEn are required." });
            var level = NormalizeLevel(body.Level);
            if (body.Level is not null && level is null) return Results.BadRequest(new { error = "Level must be beginner, intermediate or advanced." });
            var now = clock.GetUtcNow().UtcDateTime;
            var course = new AcademyCourse
            {
                Id = Guid.NewGuid(),
                Slug = body.Slug.Trim().ToLowerInvariant(),
                TitleEn = body.TitleEn.Trim(),
                TitleEs = (body.TitleEs ?? body.TitleEn).Trim(),
                DescriptionEn = body.DescriptionEn?.Trim() ?? "",
                DescriptionEs = (body.DescriptionEs ?? body.DescriptionEn ?? "").Trim(),
                CoverObjectKey = NullIfEmpty(body.CoverObjectKey),
                Level = level ?? "beginner",
                SortOrder = body.SortOrder ?? 0,
                IsPublished = body.IsPublished ?? false,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            await store.AddCourseAsync(course, ct);
            return Results.Created($"/api/admin/academy/courses/{course.Id}", course);
        });

        group.MapPut("/courses/{id:guid}", async (Guid id, [FromBody] UpsertCourseRequest body, IAcademyStore store, TimeProvider clock, CancellationToken ct) =>
        {
            var existing = await store.GetCourseByIdAsync(id, ct);
            if (existing is null) return Results.NotFound();
            var now = clock.GetUtcNow().UtcDateTime;
            existing.Slug = string.IsNullOrWhiteSpace(body.Slug) ? existing.Slug : body.Slug.Trim().ToLowerInvariant();
            existing.TitleEn = body.TitleEn?.Trim() ?? existing.TitleEn;
            existing.TitleEs = body.TitleEs?.Trim() ?? existing.TitleEs;
            existing.DescriptionEn = body.DescriptionEn?.Trim() ?? existing.DescriptionEn;
            existing.DescriptionEs = body.DescriptionEs?.Trim() ?? existing.DescriptionEs;
            if (body.CoverObjectKey is not null) existing.CoverObjectKey = NullIfEmpty(body.CoverObjectKey);
            if (body.Level is not null)
            {
                var level = NormalizeLevel(body.Level);
                if (level is null) return Results.BadRequest(new { error = "Level must be beginner, intermediate or advanced." });
                existing.Level = level;
            }
            if (body.SortOrder.HasValue) existing.SortOrder = body.SortOrder.Value;
            if (body.IsPublished.HasValue) existing.IsPublished = body.IsPublished.Value;
            existing.UpdatedAtUtc = now;
            await store.UpdateCourseAsync(existing, ct);
            return Results.Ok(existing);
        });

        group.MapPost("/courses/{courseId:guid}/lessons", async (Guid courseId, [FromBody] UpsertLessonRequest body, IAcademyStore store, TimeProvider clock, CancellationToken ct) =>
        {
            var course = await store.GetCourseByIdAsync(courseId, ct);
            if (course is null) return Results.NotFound(new { error = "Course not found." });
            if (string.IsNullOrWhiteSpace(body.TitleEn)) return Results.BadRequest(new { error = "TitleEn is required." });
            var now = clock.GetUtcNow().UtcDateTime;
            var lesson = new AcademyLesson
            {
                Id = Guid.NewGuid(),
                CourseId = courseId,
                TitleEn = body.TitleEn.Trim(),
                TitleEs = (body.TitleEs ?? body.TitleEn).Trim(),
                DescriptionEn = body.DescriptionEn?.Trim() ?? "",
                DescriptionEs = (body.DescriptionEs ?? body.DescriptionEn ?? "").Trim(),
                VideoObjectKey = NullIfEmpty(body.VideoObjectKey),
                DurationSeconds = Math.Max(0, body.DurationSeconds ?? 0),
                SortOrder = body.SortOrder ?? 0,
                IsPublished = body.IsPublished ?? false,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            await store.AddLessonAsync(lesson, ct);
            return Results.Created($"/api/admin/academy/lessons/{lesson.Id}", lesson);
        });

        group.MapPut("/lessons/{id:guid}", async (Guid id, [FromBody] UpsertLessonRequest body, IAcademyStore store, TimeProvider clock, CancellationToken ct) =>
        {
            var existing = await store.GetLessonAsync(id, ct);
            if (existing is null) return Results.NotFound();
            var now = clock.GetUtcNow().UtcDateTime;
            existing.TitleEn = body.TitleEn?.Trim() ?? existing.TitleEn;
            existing.TitleEs = body.TitleEs?.Trim() ?? existing.TitleEs;
            existing.DescriptionEn = body.DescriptionEn?.Trim() ?? existing.DescriptionEn;
            existing.DescriptionEs = body.DescriptionEs?.Trim() ?? existing.DescriptionEs;
            if (body.VideoObjectKey is not null) existing.VideoObjectKey = NullIfEmpty(body.VideoObjectKey);
            if (body.DurationSeconds.HasValue) existing.DurationSeconds = Math.Max(0, body.DurationSeconds.Value);
            if (body.SortOrder.HasValue) existing.SortOrder = body.SortOrder.Value;
            if (body.IsPublished.HasValue) existing.IsPublished = body.IsPublished.Value;
            existing.UpdatedAtUtc = now;
            await store.UpdateLessonAsync(existing, ct);
            return Results.Ok(existing);
        });

        group.MapPost("/lessons/{id:guid}/video-upload-url", async (Guid id, [FromBody] VideoUploadRequest body, IAcademyStore store, IVideoStorage storage, AcademyOptions options, CancellationToken ct) =>
        {
            var lesson = await store.GetLessonAsync(id, ct);
            if (lesson is null) return Results.NotFound(new { error = "Lesson not found." });
            var contentType = (body.ContentType ?? "video/mp4").Trim().ToLowerInvariant();
            if (!AllowedVideoContentTypes.Contains(contentType))
                return Results.BadRequest(new { error = "Only mp4 or webm content types are allowed." });
            if (body.SizeBytes is > 0 && body.SizeBytes > options.VideoStorage.MaxUploadBytes)
                return Results.BadRequest(new { error = "File is too large." });

            var ext = contentType == "video/webm" ? "webm" : "mp4";
            var objectKey = $"academy/lessons/{lesson.Id}/{Guid.NewGuid():N}.{ext}";
            try
            {
                var upload = await storage.CreateUploadUrlAsync(objectKey, contentType, ct);
                return Results.Ok(new { uploadUrl = upload.Url, objectKey = upload.ObjectKey, expiresAtUtc = upload.ExpiresAtUtc, contentType });
            }
            catch (VideoStorageNotConfiguredException)
            {
                return Results.Json(new { error = "Video storage is not configured." }, statusCode: 503);
            }
        });

        group.MapPost("/lessons/{id:guid}/video-attach", async (Guid id, [FromBody] VideoAttachRequest body, IAcademyStore store, IVideoStorage storage, TimeProvider clock, CancellationToken ct) =>
        {
            var lesson = await store.GetLessonAsync(id, ct);
            if (lesson is null) return Results.NotFound(new { error = "Lesson not found." });
            if (string.IsNullOrWhiteSpace(body.ObjectKey)) return Results.BadRequest(new { error = "ObjectKey is required." });
            var key = body.ObjectKey.Trim();
            if (!key.StartsWith($"academy/lessons/{lesson.Id}/", StringComparison.Ordinal))
                return Results.BadRequest(new { error = "ObjectKey does not belong to this lesson." });

            bool exists;
            try { exists = await storage.DoesObjectExistAsync(key, ct); }
            catch (VideoStorageNotConfiguredException) { return Results.Json(new { error = "Video storage is not configured." }, statusCode: 503); }
            if (!exists) return Results.BadRequest(new { error = "Uploaded object was not found." });

            lesson.VideoObjectKey = key;
            lesson.DurationSeconds = Math.Max(0, body.DurationSeconds ?? lesson.DurationSeconds);
            lesson.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
            await store.UpdateLessonAsync(lesson, ct);
            return Results.Ok(new { lessonId = lesson.Id, videoObjectKey = lesson.VideoObjectKey, durationSeconds = lesson.DurationSeconds });
        });

        group.MapPost("/quizzes", async ([FromBody] UpsertQuizRequest body, IAcademyStore store, TimeProvider clock, CancellationToken ct) =>
        {
            if (body.CourseId is null && body.LessonId is null) return Results.BadRequest(new { error = "CourseId or LessonId is required." });
            var now = clock.GetUtcNow().UtcDateTime;
            var quiz = new AcademyQuiz
            {
                Id = Guid.NewGuid(),
                CourseId = body.CourseId,
                LessonId = body.LessonId,
                TitleEn = body.TitleEn?.Trim() ?? "Quiz",
                TitleEs = (body.TitleEs ?? body.TitleEn ?? "Quiz").Trim(),
                PassPercent = Math.Clamp(body.PassPercent ?? 70, 1, 100),
                IsPublished = body.IsPublished ?? false,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            await store.AddQuizAsync(quiz, ct);
            return Results.Created($"/api/admin/academy/quizzes/{quiz.Id}", quiz);
        });

        group.MapPut("/quizzes/{id:guid}", async (Guid id, [FromBody] UpsertQuizRequest body, IAcademyStore store, TimeProvider clock, CancellationToken ct) =>
        {
            var existing = await store.GetQuizAsync(id, ct);
            if (existing is null) return Results.NotFound();
            existing.TitleEn = body.TitleEn?.Trim() ?? existing.TitleEn;
            existing.TitleEs = body.TitleEs?.Trim() ?? existing.TitleEs;
            if (body.PassPercent.HasValue) existing.PassPercent = Math.Clamp(body.PassPercent.Value, 1, 100);
            if (body.IsPublished.HasValue) existing.IsPublished = body.IsPublished.Value;
            existing.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
            await store.UpdateQuizAsync(existing, ct);
            return Results.Ok(existing);
        });

        group.MapPost("/quizzes/{quizId:guid}/questions", async (Guid quizId, [FromBody] UpsertQuestionRequest body, IAcademyStore store, CancellationToken ct) =>
        {
            var quiz = await store.GetQuizAsync(quizId, ct);
            if (quiz is null) return Results.NotFound(new { error = "Quiz not found." });
            if (body.Options is null || body.Options.Count < 2) return Results.BadRequest(new { error = "At least 2 options are required." });
            if (body.CorrectOptionIndex < 0 || body.CorrectOptionIndex >= body.Options.Count) return Results.BadRequest(new { error = "CorrectOptionIndex is out of range." });
            var q = new AcademyQuestion
            {
                Id = Guid.NewGuid(),
                QuizId = quizId,
                TextEn = body.TextEn?.Trim() ?? "",
                TextEs = (body.TextEs ?? body.TextEn ?? "").Trim(),
                OptionsJson = JsonSerializer.Serialize(body.Options),
                CorrectOptionIndex = body.CorrectOptionIndex,
                ExplanationEn = NullIfEmpty(body.ExplanationEn),
                ExplanationEs = NullIfEmpty(body.ExplanationEs),
                SortOrder = body.SortOrder ?? 0
            };
            await store.AddQuestionAsync(q, ct);
            return Results.Created($"/api/admin/academy/questions/{q.Id}", q);
        });

        group.MapPut("/questions/{id:guid}", async (Guid id, [FromBody] UpsertQuestionRequest body, IAcademyStore store, CancellationToken ct) =>
        {
            // simple replace pattern: load/store by direct record not exposed; keep minimal
            return Results.StatusCode(501); // not needed for v1; create/delete via quiz is enough
        });

        return group;
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    internal static string? NormalizeLevel(string? level)
    {
        if (level is null) return null;
        var normalized = level.Trim().ToLowerInvariant();
        return normalized is "beginner" or "intermediate" or "advanced" ? normalized : null;
    }
}

public sealed record UpsertCourseRequest(string? Slug, string? TitleEn, string? TitleEs, string? DescriptionEn, string? DescriptionEs, string? CoverObjectKey, int? SortOrder, bool? IsPublished, string? Level = null);
public sealed record UpsertLessonRequest(string? TitleEn, string? TitleEs, string? DescriptionEn, string? DescriptionEs, string? VideoObjectKey, int? DurationSeconds, int? SortOrder, bool? IsPublished);
public sealed record VideoUploadRequest(string? ContentType, long? SizeBytes);
public sealed record VideoAttachRequest(string? ObjectKey, int? DurationSeconds);
public sealed record UpsertQuizRequest(Guid? CourseId, Guid? LessonId, string? TitleEn, string? TitleEs, int? PassPercent, bool? IsPublished);
public sealed record UpsertQuestionRequest(string? TextEn, string? TextEs, List<LocalizedOption>? Options, int CorrectOptionIndex, string? ExplanationEn, string? ExplanationEs, int? SortOrder);
public sealed record LocalizedOption(string En, string Es);
