using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using MyBackend.Modules.Academy.Application;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Academy.Api.Customer;

public static class AcademyEndpoints
{
    public static IEndpointRouteBuilder MapCustomerAcademyApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/academy")
            .WithTags("Academy (customer)")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("/courses", async (HttpContext http, [FromQuery] string? lang, [FromQuery] string? q, [FromQuery] string? level, [FromQuery] string? language, AcademyService service, CancellationToken ct) =>
        {
            var userId = GetUserId(http);
            return Results.Ok(await service.GetCoursesAsync(userId, NormalizeLang(lang), q, level, language, ct));
        }).WithName("GetAcademyCourses");

        group.MapGet("/my-courses", async (HttpContext http, [FromQuery] string? lang, AcademyService service, CancellationToken ct) =>
        {
            return Results.Ok(await service.GetMyCoursesAsync(GetUserId(http), NormalizeLang(lang), ct));
        }).WithName("GetAcademyMyCourses");

        group.MapGet("/courses/{slug}", async (HttpContext http, string slug, [FromQuery] string? lang, AcademyService service, CancellationToken ct) =>
        {
            var result = await service.GetCourseAsync(GetUserId(http), slug, NormalizeLang(lang), ct);
            return result.Ok ? Results.Ok(result.Value) : Problem(result);
        }).WithName("GetAcademyCourse");

        group.MapGet("/lessons/{lessonId:guid}", async (HttpContext http, Guid lessonId, [FromQuery] string? lang, AcademyService service, CancellationToken ct) =>
        {
            var result = await service.GetLessonAsync(GetUserId(http), lessonId, NormalizeLang(lang), ct);
            return result.Ok ? Results.Ok(result.Value) : Problem(result);
        }).WithName("GetAcademyLesson");

        group.MapGet("/lessons/{lessonId:guid}/video-url", async (HttpContext http, Guid lessonId, AcademyService service, CancellationToken ct) =>
        {
            var result = await service.GetVideoUrlAsync(GetUserId(http), lessonId, ct);
            return result.Ok ? Results.Ok(result.Value) : Problem(result);
        }).WithName("GetAcademyLessonVideoUrl");

        group.MapPut("/lessons/{lessonId:guid}/progress", async (HttpContext http, Guid lessonId, [FromBody] UpdateProgressRequest body, AcademyService service, CancellationToken ct) =>
        {
            var result = await service.UpdateProgressAsync(GetUserId(http), lessonId, body.PositionSeconds, body.WatchedSecondsDelta, body.Completed, ct);
            return result.Ok ? Results.Ok(result.Value) : Problem(result);
        }).WithName("UpdateAcademyLessonProgress");

        group.MapGet("/quizzes/{quizId:guid}", async (HttpContext http, Guid quizId, [FromQuery] string? lang, AcademyService service, CancellationToken ct) =>
        {
            var result = await service.GetQuizAsync(GetUserId(http), quizId, NormalizeLang(lang), ct);
            return result.Ok ? Results.Ok(result.Value) : Problem(result);
        }).WithName("GetAcademyQuiz");

        group.MapPost("/quizzes/{quizId:guid}/submit", async (HttpContext http, Guid quizId, [FromBody] SubmitQuizRequest body, AcademyService service, CancellationToken ct) =>
        {
            var answers = (body.Answers ?? new Dictionary<Guid, int>()).ToDictionary(k => k.Key, v => v.Value);
            var result = await service.SubmitQuizAsync(GetUserId(http), quizId, answers, ct);
            return result.Ok ? Results.Ok(result.Value) : Problem(result);
        }).WithName("SubmitAcademyQuiz");

        group.MapGet("/home", async (HttpContext http, [FromQuery] string? lang, AcademyService service, CancellationToken ct) =>
        {
            return Results.Ok(await service.GetHomeAsync(GetUserId(http), NormalizeLang(lang), ct));
        }).WithName("GetAcademyHome");

        group.MapGet("/missions", async (HttpContext http, [FromQuery] string? lang, AcademyService service, CancellationToken ct) =>
        {
            return Results.Ok(await service.GetMissionsAsync(GetUserId(http), NormalizeLang(lang), ct));
        }).WithName("GetAcademyMissions");

        group.MapPost("/missions/{code}/claim", async (HttpContext http, string code, AcademyService service, CancellationToken ct) =>
        {
            var result = await service.ClaimMissionAsync(GetUserId(http), code, ct);
            return result.Ok ? Results.Ok(result.Value) : Problem(result);
        }).WithName("ClaimAcademyMission");

        group.MapGet("/certificates", async (HttpContext http, AcademyService service, CancellationToken ct) =>
        {
            return Results.Ok(await service.GetCertificatesAsync(GetUserId(http), ct));
        }).WithName("GetAcademyCertificates");

        group.MapGet("/certificates/{code}", async (string code, AcademyService service, CancellationToken ct) =>
        {
            var result = await service.GetCertificateByCodeAsync(code, ct);
            return result.Ok ? Results.Ok(result.Value) : Problem(result);
        }).WithName("GetAcademyCertificateByCode").AllowAnonymous().RequireRateLimiting(AcademyRateLimit.CertificatePolicy); // public verification by code

        group.MapGet("/certificates/{code}/pdf", async (HttpContext http, string code, [FromQuery] string? lang, AcademyService service, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store, private";
            var result = await service.GetCertificatePdfAsync(GetUserId(http), code, NormalizeLang(lang), ct);
            return result.Ok && result.Value is not null
                ? Results.File(result.Value.Content, "application/pdf", result.Value.FileName)
                : Problem(result);
        }).WithName("GetAcademyCertificatePdf").RequireRateLimiting(AcademyRateLimit.CertificatePdfPolicy);

        return app;
    }

    internal static string NormalizeLang(string? lang)
        => string.Equals(lang?.Trim(), "es", StringComparison.OrdinalIgnoreCase) ? "es" : "en";

    internal static string GetUserId(HttpContext http)
        => http.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? http.User.FindFirstValue("sub")
            ?? throw new InvalidOperationException("Authenticated user id is missing.");

    internal static IResult Problem<T>(AcademyServiceResult<T> result)
        => Results.Json(new { error = result.Error ?? "Error" }, statusCode: result.StatusCode);
}

public sealed record UpdateProgressRequest(int? PositionSeconds, int? WatchedSecondsDelta, bool? Completed);
public sealed record SubmitQuizRequest(Dictionary<Guid, int>? Answers);
