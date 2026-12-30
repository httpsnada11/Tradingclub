using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using MyBackend.Data;
using MyBackend.Models;
using MyBackend.Modules.Academy;
using MyBackend.Modules.Academy.Application;
using MyBackend.Modules.Academy.Infrastructure;
using MyBackend.Shared;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class AcademyApiTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private IDbContextFactory<AppDbContext> _dbFactory = null!;
    private IConfiguration _config = null!;
    private readonly string _dbName = "academy-tests-" + Guid.NewGuid();

    public async Task InitializeAsync()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
            ["Academy:SeedDevelopmentData"] = "false",
            ["Academy:VideoStorage:Provider"] = "LocalDisk",
            ["Academy:VideoStorage:LocalRoot"] = Path.Combine(Path.GetTempPath(), "academy-tests-" + Guid.NewGuid()),
            ["Academy:VideoStorage:PlaybackTokenKey"] = "TEST_ONLY_ACADEMY_PLAYBACK_KEY_32_CHARS_MIN",
            ["Academy:CertificateRateLimitPerMinute"] = "3"
        };
        _config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddSingleton<IDbContextFactory<AppDbContext>>(_ => new TestDbContextFactory(_dbName));
        builder.Services.AddScoped<AppDbContext>(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
        builder.Services.AddPlatformShared(_config);
        builder.Services.AddAcademyModule(_config);
        _app = builder.Build();
        _app.UseRouting();
        _app.UseRateLimiter();
        _app.UseAuthentication();
        _app.UseMiddleware<AuthMiddleware>();
        _app.UseAuthorization();
        _app.MapAcademyModule();
        await _app.StartAsync();
        _client = _app.GetTestClient();
        _dbFactory = _app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await SeedAsync();
    }

    public async Task DisposeAsync() { _client.Dispose(); await _app.DisposeAsync(); }

    [Fact] public async Task Missing_token_returns_401() { var r = await _client.GetAsync("/api/academy/courses"); Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode); }

    [Fact]
    public async Task Non_customer_token_returns_403()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses");
        AddToken(request, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
    [Fact]
    public async Task Customer_can_list_courses_and_get_course()
    {
        using var listReq = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses?lang=en");
        AddCustomerToken(listReq, "cust-1");
        var listRes = await _client.SendAsync(listReq);
        Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);
        var listJson = JsonDocument.Parse(await listRes.Content.ReadAsStringAsync()).RootElement;
        Assert.Contains(listJson.EnumerateArray(), x => x.GetProperty("slug").GetString() == "foundations");

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses/foundations?lang=es");
        AddCustomerToken(req, "cust-1");
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Fundamentos", json.GetProperty("title").GetString());
        Assert.Equal(2, json.GetProperty("lessonCount").GetInt32());
    }

    [Fact]
    public async Task Unknown_course_returns_404()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses/nope");
        AddCustomerToken(req, "cust-1");
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }
    [Fact]
    public async Task Progress_upsert_enforces_90_percent_for_video_lessons()
    {
        var lessonId = await GetLessonIdAsync("foundations", "Video lesson");
        using var tooEarly = new HttpRequestMessage(HttpMethod.Put, $"/api/academy/lessons/{lessonId}/progress")
        { Content = JsonContent.Create(new { positionSeconds = 10, watchedSecondsDelta = 30, completed = true }) };
        AddCustomerToken(tooEarly, "cust-1");
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(tooEarly)).StatusCode);

        using var enough = new HttpRequestMessage(HttpMethod.Put, $"/api/academy/lessons/{lessonId}/progress")
        { Content = JsonContent.Create(new { positionSeconds = 95, watchedSecondsDelta = 90, completed = true }) };
        AddCustomerToken(enough, "cust-1");
        var okRes = await _client.SendAsync(enough);
        Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
        var json = JsonDocument.Parse(await okRes.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isCompleted").GetBoolean());
    }

    [Fact]
    public async Task Lesson_points_are_not_double_awarded()
    {
        var lessonId = await GetLessonIdAsync("foundations", "Text lesson");
        await CompleteTextLessonAsync("cust-points", lessonId);
        await CompleteTextLessonAsync("cust-points", lessonId);
        await using var db = await _dbFactory.CreateDbContextAsync();
        var points = await db.Set<AcademyPointsLedgerRecord>().Where(p => p.UserId == "cust-points").ToListAsync();
        Assert.Single(points);
        Assert.Equal($"lesson:{lessonId}", points[0].SourceKey);
    }
    [Fact]
    public async Task Quiz_scoring_and_first_try_rule()
    {
        var quizId = await GetQuizIdAsync();
        using var submit = new HttpRequestMessage(HttpMethod.Post, $"/api/academy/quizzes/{quizId}/submit")
        { Content = JsonContent.Create(new { answers = await GetCorrectAnswersAsync(quizId) }) };
        AddCustomerToken(submit, "cust-quiz");
        var res = await _client.SendAsync(submit);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("passed").GetBoolean());
        Assert.Equal(1, json.GetProperty("attemptNumber").GetInt32());
        Assert.Equal(100, json.GetProperty("scorePercent").GetInt32());

        using var submit2 = new HttpRequestMessage(HttpMethod.Post, $"/api/academy/quizzes/{quizId}/submit")
        { Content = JsonContent.Create(new { answers = await GetCorrectAnswersAsync(quizId) }) };
        AddCustomerToken(submit2, "cust-quiz");
        var res2 = await _client.SendAsync(submit2);
        var json2 = JsonDocument.Parse(await res2.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(2, json2.GetProperty("attemptNumber").GetInt32());
        await using var db = await _dbFactory.CreateDbContextAsync();
        Assert.Single(await db.Set<AcademyPointsLedgerRecord>().Where(p => p.UserId == "cust-quiz" && p.SourceKey == $"quiz-first-try:{quizId}").ToListAsync());
    }

    [Fact]
    public async Task Mission_claim_is_once_per_period()
    {
        var lessonId = await GetLessonIdAsync("foundations", "Text lesson");
        await CompleteTextLessonAsync("cust-mission", lessonId);
        using var claim = new HttpRequestMessage(HttpMethod.Post, "/api/academy/missions/complete-lesson-today/claim");
        AddCustomerToken(claim, "cust-mission");
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(claim)).StatusCode);
        using var claim2 = new HttpRequestMessage(HttpMethod.Post, "/api/academy/missions/complete-lesson-today/claim");
        AddCustomerToken(claim2, "cust-mission");
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(claim2)).StatusCode);
    }
    [Fact]
    public void Streak_calculation_respects_utc_boundaries()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.Equal(3, AcademyService.ComputeStreak(new HashSet<DateOnly> { today.AddDays(-2), today.AddDays(-1), today }, today));
        Assert.Equal(2, AcademyService.ComputeStreak(new HashSet<DateOnly> { today.AddDays(-2), today.AddDays(-1) }, today));
        Assert.Equal(2, AcademyService.ComputeStreak(new HashSet<DateOnly> { today.AddDays(-3), today.AddDays(-1), today }, today));
    }

    [Fact]
    public async Task Certificate_issued_only_once_on_full_completion()
    {
        var lesson1 = await GetLessonIdAsync("foundations", "Text lesson");
        var lesson2 = await GetLessonIdAsync("foundations", "Video lesson");
        await CompleteTextLessonAsync("cust-cert", lesson1);
        using (var notYetReq = new HttpRequestMessage(HttpMethod.Get, "/api/academy/certificates")) { AddCustomerToken(notYetReq, "cust-cert"); var notYet = await _client.SendAsync(notYetReq); var notYetJson = JsonDocument.Parse(await notYet.Content.ReadAsStringAsync()).RootElement; Assert.Empty(notYetJson.EnumerateArray()); }
        await CompleteVideoLessonAsync("cust-cert", lesson2);
        var quizId = await GetQuizIdAsync();
        using (var submit = new HttpRequestMessage(HttpMethod.Post, $"/api/academy/quizzes/{quizId}/submit") { Content = JsonContent.Create(new { answers = await GetCorrectAnswersAsync(quizId) }) }) { AddCustomerToken(submit, "cust-cert"); var s = await _client.SendAsync(submit); Assert.Equal(HttpStatusCode.OK, s.StatusCode); }
        await CompleteVideoLessonAsync("cust-cert", lesson2); // idempotent progress update; cert must not duplicate
        using var certReq = new HttpRequestMessage(HttpMethod.Get, "/api/academy/certificates");
        AddCustomerToken(certReq, "cust-cert");
        var certRes = await _client.SendAsync(certReq);
        var certJson = JsonDocument.Parse(await certRes.Content.ReadAsStringAsync()).RootElement;
        Assert.Single(certJson.EnumerateArray());
    }

    [Fact]
    public async Task Video_url_returns_unavailable_when_no_video()
    {
        var lessonId = await GetLessonIdAsync("foundations", "Text lesson");
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/academy/lessons/{lessonId}/video-url");
        AddCustomerToken(req, "cust-1");
        var res = await _client.SendAsync(req);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.False(json.GetProperty("videoAvailable").GetBoolean());
    }
    [Fact]
    public void Local_disk_token_validation_and_expired_token()
    {
        var opts = new VideoStorageOptions { LocalRoot = Path.Combine(Path.GetTempPath(), "academy-tests-" + Guid.NewGuid()), PlaybackTokenKey = "k", PlaybackUrlTtlSeconds = 300 };
        var storage = new LocalDiskVideoStorage(opts, Microsoft.Extensions.Logging.Abstractions.NullLogger<LocalDiskVideoStorage>.Instance);
        var key = "academy/lessons/x/sample.mp4";
        var fullPath = storage.GetFullPath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, "hello");
        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        var token = LocalDiskVideoStorage.CreateToken(key, expires, "k");
        Assert.True(storage.ValidateToken(key, token, expires.ToUnixTimeSeconds()));
        Assert.False(storage.ValidateToken(key, token, DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeSeconds()));
        Assert.False(storage.ValidateToken(key, "bad", expires.ToUnixTimeSeconds()));
    }

    [Fact]
    public async Task S3_adapter_uses_presigner_shape()
    {
        var fake = new FakeS3();
        var opts = new VideoStorageOptions { Bucket = "bucket", Endpoint = "http://localhost:9000", AccessKey = "a", SecretKey = "b" };
        var storage = new S3VideoStorage(fake, opts, Microsoft.Extensions.Logging.Abstractions.NullLogger<S3VideoStorage>.Instance);
        var playback = await storage.CreatePlaybackUrlAsync("academy/lessons/x/y.mp4", CancellationToken.None);
        Assert.Contains("bucket", playback.Url);
        Assert.True(playback.ExpiresAtUtc > DateTimeOffset.UtcNow);
        var upload = await storage.CreateUploadUrlAsync("academy/lessons/x/y.mp4", "video/mp4", CancellationToken.None);
        Assert.Contains("upload", upload.Url);
        Assert.NotNull(fake.LastGetRequest);
        Assert.NotNull(fake.LastPutRequest);
    }
    [Fact]
    public async Task Course_list_and_detail_include_level_metrics_and_next_lesson()
    {
        var lessonId = await GetLessonIdAsync("foundations", "Text lesson");
        using var listReq = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses?lang=en");
        AddCustomerToken(listReq, "cust-fields");
        var listRes = await _client.SendAsync(listReq);
        Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);
        var list = JsonDocument.Parse(await listRes.Content.ReadAsStringAsync()).RootElement;
        var foundations = list.EnumerateArray().Single(c => c.GetProperty("slug").GetString() == "foundations");
        Assert.Equal("beginner", foundations.GetProperty("level").GetString());
        Assert.Equal(2, foundations.GetProperty("lessonCount").GetInt32());
        Assert.Equal(2, foundations.GetProperty("totalDurationMinutes").GetInt32());
        Assert.Equal(new[] { "en", "es" }, foundations.GetProperty("availableLanguages").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Equal(0, foundations.GetProperty("progressPercent").GetInt32());
        Assert.Equal(0, foundations.GetProperty("completedLessons").GetInt32());
        Assert.False(foundations.GetProperty("isCompleted").GetBoolean());
        Assert.Equal("Text lesson", foundations.GetProperty("nextLesson").GetProperty("title").GetString());
        Assert.Equal(1, foundations.GetProperty("nextLesson").GetProperty("order").GetInt32());
        Assert.Equal(lessonId, foundations.GetProperty("nextLesson").GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, foundations.GetProperty("lastActivityAt").ValueKind);

        using var detailReq = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses/foundations?lang=es");
        AddCustomerToken(detailReq, "cust-fields");
        var detailRes = await _client.SendAsync(detailReq);
        Assert.Equal(HttpStatusCode.OK, detailRes.StatusCode);
        var detail = JsonDocument.Parse(await detailRes.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("beginner", detail.GetProperty("level").GetString());
        Assert.Equal(2, detail.GetProperty("totalDurationMinutes").GetInt32());
        Assert.Equal(2, detail.GetProperty("lessonCount").GetInt32());
        Assert.Equal("Leccion texto", detail.GetProperty("nextLesson").GetProperty("title").GetString());
        Assert.Equal(2, detail.GetProperty("lessons").GetArrayLength());
    }

    [Fact]
    public async Task Course_filters_support_q_level_and_language()
    {
        using var qReq = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses?q=FUNDAMENTOS");
        AddCustomerToken(qReq, "cust-filter");
        var qJson = JsonDocument.Parse(await (await _client.SendAsync(qReq)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(new[] { "foundations" }, qJson.EnumerateArray().Select(c => c.GetProperty("slug").GetString()).ToArray());

        using var descReq = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses?q=MARKET%20STRUCTURE");
        AddCustomerToken(descReq, "cust-filter");
        var descJson = JsonDocument.Parse(await (await _client.SendAsync(descReq)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(new[] { "advanced-path" }, descJson.EnumerateArray().Select(c => c.GetProperty("slug").GetString()).ToArray());

        using var levelReq = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses?level=advanced");
        AddCustomerToken(levelReq, "cust-filter");
        var levelJson = JsonDocument.Parse(await (await _client.SendAsync(levelReq)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(new[] { "advanced-path" }, levelJson.EnumerateArray().Select(c => c.GetProperty("slug").GetString()).ToArray());

        using var langReq = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses?language=es");
        AddCustomerToken(langReq, "cust-filter");
        var langJson = JsonDocument.Parse(await (await _client.SendAsync(langReq)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(new[] { "foundations" }, langJson.EnumerateArray().Select(c => c.GetProperty("slug").GetString()).ToArray());

        using var noneReq = new HttpRequestMessage(HttpMethod.Get, "/api/academy/courses?q=not-a-course");
        AddCustomerToken(noneReq, "cust-filter");
        var noneJson = JsonDocument.Parse(await (await _client.SendAsync(noneReq)).Content.ReadAsStringAsync()).RootElement;
        Assert.Empty(noneJson.EnumerateArray());
    }

    [Fact]
    public async Task Admin_can_create_and_update_course_level()
    {
        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/admin/academy/courses")
        { Content = JsonContent.Create(new { slug = "intermediate-lab", titleEn = "Intermediate Lab", level = "intermediate", isPublished = true }) };
        AddToken(create, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var created = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("intermediate", createdJson.GetProperty("level").GetString());

        using var invalid = new HttpRequestMessage(HttpMethod.Post, "/api/admin/academy/courses")
        { Content = JsonContent.Create(new { slug = "bad-level", titleEn = "Bad", level = "expert" }) };
        AddToken(invalid, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(invalid)).StatusCode);

        var id = createdJson.GetProperty("id").GetGuid();
        using var update = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/academy/courses/{id}")
        { Content = JsonContent.Create(new { level = "ADVANCED" }) };
        AddToken(update, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var updated = await _client.SendAsync(update);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("advanced", JsonDocument.Parse(await updated.Content.ReadAsStringAsync()).RootElement.GetProperty("level").GetString());
    }

    [Fact]
    public async Task My_courses_orders_by_last_activity_and_returns_continue_target()
    {
        var foundationsLesson1 = await GetLessonIdAsync("foundations", "Text lesson");
        var advancedLesson1 = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1");
        var now = DateTime.UtcNow;
        await using (var db = await _dbFactory.CreateDbContextAsync())
        {
            db.Set<AcademyLessonProgressRecord>().AddRange(
                new AcademyLessonProgressRecord { UserId = "cust-my", LessonId = foundationsLesson1, IsCompleted = true, LastWatchedAtUtc = now.AddMinutes(-20) },
                new AcademyLessonProgressRecord { UserId = "cust-my", LessonId = advancedLesson1, IsCompleted = false, LastWatchedAtUtc = now.AddMinutes(-2) });
            await db.SaveChangesAsync();
        }

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/academy/my-courses?lang=en");
        AddCustomerToken(req, "cust-my");
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        var courses = json.GetProperty("courses").EnumerateArray().ToList();
        Assert.Equal(2, courses.Count);
        Assert.Equal("advanced-path", courses[0].GetProperty("slug").GetString());
        Assert.Equal("foundations", courses[1].GetProperty("slug").GetString());
        Assert.Equal("Structure basics", courses[0].GetProperty("nextLesson").GetProperty("title").GetString());
        Assert.Equal("Video lesson", courses[1].GetProperty("nextLesson").GetProperty("title").GetString());
        Assert.Equal(50, courses[1].GetProperty("progressPercent").GetInt32());
        Assert.Equal("advanced-path", json.GetProperty("continue").GetProperty("slug").GetString());
        Assert.Equal("Structure basics", json.GetProperty("continue").GetProperty("nextLesson").GetProperty("title").GetString());
        Assert.NotEqual(JsonValueKind.Null, courses[0].GetProperty("lastActivityAt").ValueKind);

        var lesson2 = await GetLessonIdAsync("foundations", "Video lesson");
        await CompleteVideoLessonAsync("cust-my-complete", lesson2);
        await using (var db = await _dbFactory.CreateDbContextAsync())
        {
            db.Set<AcademyLessonProgressRecord>().Add(new AcademyLessonProgressRecord { UserId = "cust-my-complete", LessonId = foundationsLesson1, IsCompleted = true, LastWatchedAtUtc = now });
            await db.SaveChangesAsync();
        }
        using var req2 = new HttpRequestMessage(HttpMethod.Get, "/api/academy/my-courses?lang=en");
        AddCustomerToken(req2, "cust-my-complete");
        var json2 = JsonDocument.Parse(await (await _client.SendAsync(req2)).Content.ReadAsStringAsync()).RootElement;
        Assert.Single(json2.GetProperty("courses").EnumerateArray());
        Assert.True(json2.GetProperty("courses")[0].GetProperty("isCompleted").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json2.GetProperty("continue").ValueKind);
    }

    [Fact]
    public async Task Admin_can_update_and_delete_question()
    {
        var quizId = await GetQuizIdAsync();
        using var create = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/academy/quizzes/{quizId}/questions")
        { Content = JsonContent.Create(new { textEn = "Original", textEs = "Original ES", options = new[] { new { en = "Yes", es = "Sí" }, new { en = "No", es = "No" } }, correctOptionIndex = 0, explanationEn = "because", sortOrder = 5 }) };
        AddToken(create, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var createRes = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var questionId = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        using var update = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/academy/questions/{questionId}")
        { Content = JsonContent.Create(new { textEn = "Updated", textEs = "Actualizada", options = new[] { new { en = "A", es = "A" }, new { en = "B", es = "B" }, new { en = "C", es = "C" } }, correctOptionIndex = 2, explanationEs = "porque", sortOrder = 1 }) };
        AddToken(update, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var updateRes = await _client.SendAsync(update);
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var updated = JsonDocument.Parse(await updateRes.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Updated", updated.GetProperty("textEn").GetString());
        Assert.Equal(2, updated.GetProperty("correctOptionIndex").GetInt32());
        Assert.Equal(1, updated.GetProperty("sortOrder").GetInt32());

        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/admin/academy/questions/{questionId}");
        AddToken(delete, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(delete)).StatusCode);

        using var detail = new HttpRequestMessage(HttpMethod.Get, $"/api/admin/academy/quizzes/{quizId}");
        AddToken(detail, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var detailJson = JsonDocument.Parse(await (await _client.SendAsync(detail)).Content.ReadAsStringAsync()).RootElement;
        Assert.DoesNotContain(detailJson.GetProperty("questions").EnumerateArray(), q => q.GetProperty("id").GetGuid() == questionId);
    }

    [Fact]
    public async Task Admin_can_reorder_courses_and_lessons()
    {
        using var listReq = new HttpRequestMessage(HttpMethod.Get, "/api/admin/academy/courses");
        AddToken(listReq, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var list = JsonDocument.Parse(await (await _client.SendAsync(listReq)).Content.ReadAsStringAsync()).RootElement;
        var courseIds = list.EnumerateArray().OrderBy(c => c.GetProperty("sortOrder").GetInt32()).Select(c => c.GetProperty("id").GetGuid()).Reverse().ToList();

        using var reorder = new HttpRequestMessage(HttpMethod.Put, "/api/admin/academy/courses/reorder") { Content = JsonContent.Create(new { ids = courseIds }) };
        AddToken(reorder, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(reorder)).StatusCode);

        using var listReq2 = new HttpRequestMessage(HttpMethod.Get, "/api/admin/academy/courses");
        AddToken(listReq2, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var list2 = JsonDocument.Parse(await (await _client.SendAsync(listReq2)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(courseIds[0], list2.EnumerateArray().OrderBy(c => c.GetProperty("sortOrder").GetInt32()).First().GetProperty("id").GetGuid());

        var courseId = courseIds[0];
        using var detailReq = new HttpRequestMessage(HttpMethod.Get, $"/api/admin/academy/courses/{courseId}");
        AddToken(detailReq, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var detail = JsonDocument.Parse(await (await _client.SendAsync(detailReq)).Content.ReadAsStringAsync()).RootElement;
        var lessonIds = detail.GetProperty("lessons").EnumerateArray().OrderBy(l => l.GetProperty("sortOrder").GetInt32()).Select(l => l.GetProperty("id").GetGuid()).Reverse().ToList();
        if (lessonIds.Count > 1)
        {
            using var lessonReorder = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/academy/courses/{courseId}/lessons/reorder") { Content = JsonContent.Create(new { ids = lessonIds }) };
            AddToken(lessonReorder, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
            Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(lessonReorder)).StatusCode);
            using var detailReq2 = new HttpRequestMessage(HttpMethod.Get, $"/api/admin/academy/courses/{courseId}");
            AddToken(detailReq2, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
            var detail2 = JsonDocument.Parse(await (await _client.SendAsync(detailReq2)).Content.ReadAsStringAsync()).RootElement;
            Assert.Equal(lessonIds[0], detail2.GetProperty("lessons").EnumerateArray().OrderBy(l => l.GetProperty("sortOrder").GetInt32()).First().GetProperty("id").GetGuid());
        }
    }

    [Fact]
    public async Task Admin_delete_blocks_with_learner_activity_and_hard_deletes_clean_content()
    {
        var lessonId = await GetLessonIdAsync("foundations", "Video lesson");
        await CompleteVideoLessonAsync("cust-delete", lessonId);

        using var blockedLesson = new HttpRequestMessage(HttpMethod.Delete, $"/api/admin/academy/lessons/{lessonId}");
        AddToken(blockedLesson, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(blockedLesson)).StatusCode);

        using var blockedCourse = new HttpRequestMessage(HttpMethod.Delete, "/api/admin/academy/courses/aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        AddToken(blockedCourse, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(blockedCourse)).StatusCode);

        using var createCourse = new HttpRequestMessage(HttpMethod.Post, "/api/admin/academy/courses")
        { Content = JsonContent.Create(new { slug = "throwaway-" + Guid.NewGuid().ToString("N"), titleEn = "Throwaway", level = "beginner" }) };
        AddToken(createCourse, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var courseRes = await _client.SendAsync(createCourse);
        Assert.Equal(HttpStatusCode.Created, courseRes.StatusCode);
        var throwawayId = JsonDocument.Parse(await courseRes.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        using var createLesson = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/academy/courses/{throwawayId}/lessons")
        { Content = JsonContent.Create(new { titleEn = "Throwaway lesson" }) };
        AddToken(createLesson, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var lessonRes = await _client.SendAsync(createLesson);
        Assert.Equal(HttpStatusCode.Created, lessonRes.StatusCode);
        var throwawayLessonId = JsonDocument.Parse(await lessonRes.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        using var deleteLesson = new HttpRequestMessage(HttpMethod.Delete, $"/api/admin/academy/lessons/{throwawayLessonId}");
        AddToken(deleteLesson, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(deleteLesson)).StatusCode);

        using var deleteCourse = new HttpRequestMessage(HttpMethod.Delete, $"/api/admin/academy/courses/{throwawayId}");
        AddToken(deleteCourse, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(deleteCourse)).StatusCode);

        using var getDeleted = new HttpRequestMessage(HttpMethod.Get, $"/api/admin/academy/courses/{throwawayId}");
        AddToken(getDeleted, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(getDeleted)).StatusCode);
    }

    [Fact]
    public async Task Admin_course_list_includes_drafts_counts_and_video_status()
    {
        using var createCourse = new HttpRequestMessage(HttpMethod.Post, "/api/admin/academy/courses")
        { Content = JsonContent.Create(new { slug = "draft-" + Guid.NewGuid().ToString("N"), titleEn = "Draft course", level = "intermediate", isPublished = false }) };
        AddToken(createCourse, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var courseRes = await _client.SendAsync(createCourse);
        var courseId = JsonDocument.Parse(await courseRes.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        Guid lesson1;
        using (var createLesson1 = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/academy/courses/{courseId}/lessons") { Content = JsonContent.Create(new { titleEn = "No video", sortOrder = 1 }) })
        {
            AddToken(createLesson1, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
            lesson1 = JsonDocument.Parse(await (await _client.SendAsync(createLesson1)).Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
        }
        Guid lesson2;
        using (var createLesson2 = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/academy/courses/{courseId}/lessons") { Content = JsonContent.Create(new { titleEn = "With video", sortOrder = 2 }) })
        {
            AddToken(createLesson2, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
            lesson2 = JsonDocument.Parse(await (await _client.SendAsync(createLesson2)).Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
        }
        using (var updateLesson = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/academy/lessons/{lesson2}") { Content = JsonContent.Create(new { videoObjectKey = $"academy/lessons/{lesson2}/sample.mp4", durationSeconds = 42 }) })
        {
            AddToken(updateLesson, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
            Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(updateLesson)).StatusCode);
        }

        using var listReq = new HttpRequestMessage(HttpMethod.Get, "/api/admin/academy/courses");
        AddToken(listReq, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var list = JsonDocument.Parse(await (await _client.SendAsync(listReq)).Content.ReadAsStringAsync()).RootElement;
        var draft = list.EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == courseId);
        Assert.False(draft.GetProperty("isPublished").GetBoolean());
        Assert.Equal(2, draft.GetProperty("lessonCount").GetInt32());
        Assert.Equal(1, draft.GetProperty("videosAttached").GetInt32());
        Assert.Equal("attached", draft.GetProperty("videoStatus").GetString());

        using var detailReq = new HttpRequestMessage(HttpMethod.Get, $"/api/admin/academy/courses/{courseId}");
        AddToken(detailReq, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var detail = JsonDocument.Parse(await (await _client.SendAsync(detailReq)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(new[] { "none", "attached" }, detail.GetProperty("lessons").EnumerateArray().OrderBy(l => l.GetProperty("sortOrder").GetInt32()).Select(l => l.GetProperty("videoStatus").GetString()).ToArray());

        using var lessonsReq = new HttpRequestMessage(HttpMethod.Get, $"/api/admin/academy/lessons?courseId={courseId}");
        AddToken(lessonsReq, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var lessonsJson = JsonDocument.Parse(await (await _client.SendAsync(lessonsReq)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(2, lessonsJson.GetArrayLength());
        Assert.All(lessonsJson.EnumerateArray(), lesson => Assert.Equal(courseId, lesson.GetProperty("courseId").GetGuid()));
        Assert.Equal(new[] { "none", "attached" }, lessonsJson.EnumerateArray().OrderBy(l => l.GetProperty("sortOrder").GetInt32()).Select(l => l.GetProperty("videoStatus").GetString()).ToArray());
    }

    [Fact]
    public async Task Local_disk_upload_url_accepts_put_and_attach()
    {
        using var createCourse = new HttpRequestMessage(HttpMethod.Post, "/api/admin/academy/courses")
        { Content = JsonContent.Create(new { slug = "upload-" + Guid.NewGuid().ToString("N"), titleEn = "Upload course", level = "beginner" }) };
        AddToken(createCourse, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var courseId = JsonDocument.Parse(await (await _client.SendAsync(createCourse)).Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        using var createLesson = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/academy/courses/{courseId}/lessons")
        { Content = JsonContent.Create(new { titleEn = "Upload lesson" }) };
        AddToken(createLesson, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var lessonId = JsonDocument.Parse(await (await _client.SendAsync(createLesson)).Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        using var uploadReq = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/academy/lessons/{lessonId}/video-upload-url")
        { Content = JsonContent.Create(new { contentType = "video/mp4", sizeBytes = 4 }) };
        AddToken(uploadReq, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var uploadRes = await _client.SendAsync(uploadReq);
        Assert.Equal(HttpStatusCode.OK, uploadRes.StatusCode);
        var uploadJson = JsonDocument.Parse(await uploadRes.Content.ReadAsStringAsync()).RootElement;
        var uploadUrl = uploadJson.GetProperty("uploadUrl").GetString()!;
        var objectKey = uploadJson.GetProperty("objectKey").GetString()!;
        Assert.Contains("upload=1", uploadUrl);
        Assert.True(uploadJson.GetProperty("maxUploadBytes").GetInt64() > 0);

        using var put = new HttpRequestMessage(HttpMethod.Put, uploadUrl) { Content = new ByteArrayContent(new byte[] { 1, 2, 3, 4 }) };
        put.Content.Headers.ContentType = new MediaTypeHeaderValue("video/mp4");
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(put)).StatusCode);

        using var attach = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/academy/lessons/{lessonId}/video-attach")
        { Content = JsonContent.Create(new { objectKey, durationSeconds = 12 }) };
        AddToken(attach, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var attachRes = await _client.SendAsync(attach);
        Assert.Equal(HttpStatusCode.OK, attachRes.StatusCode);
        Assert.Equal(12, JsonDocument.Parse(await attachRes.Content.ReadAsStringAsync()).RootElement.GetProperty("durationSeconds").GetInt32());
    }

    [Fact]
    public async Task Certificate_detail_is_minimal_and_rate_limited()
    {
        await using (var db = await _dbFactory.CreateDbContextAsync())
        {
            db.Set<AcademyCertificateRecord>().Add(new AcademyCertificateRecord
            {
                Id = Guid.NewGuid(),
                UserId = "cust-cert-min",
                CourseId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
                IssuedAtUtc = DateTime.UtcNow,
                PublicCode = "CERTMIN"
            });
            await db.SaveChangesAsync();
        }

        using (var first = new HttpRequestMessage(HttpMethod.Get, "/api/academy/certificates/CERTMIN"))
        {
            var firstRes = await _client.SendAsync(first);
            Assert.Equal(HttpStatusCode.OK, firstRes.StatusCode);
            var json = JsonDocument.Parse(await firstRes.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal(new[] { "courseTitle", "initials", "issuedAtUtc" }, json.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray());
            Assert.Equal("Advanced Path", json.GetProperty("courseTitle").GetString());
            Assert.Equal("AL", json.GetProperty("initials").GetString());
        }
        using (var second = new HttpRequestMessage(HttpMethod.Get, "/api/academy/certificates/CERTMIN")) Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(second)).StatusCode);
        using (var third = new HttpRequestMessage(HttpMethod.Get, "/api/academy/certificates/CERTMIN")) Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(third)).StatusCode);
        using (var fourth = new HttpRequestMessage(HttpMethod.Get, "/api/academy/certificates/CERTMIN")) Assert.Equal(HttpStatusCode.TooManyRequests, (await _client.SendAsync(fourth)).StatusCode);
    }

    [Fact]
    public async Task Certificate_pdf_is_owner_only_and_renders_spanish_text()
    {
        var courseId = Guid.NewGuid();
        await using (var db = await _dbFactory.CreateDbContextAsync())
        {
            db.Users.Add(new User { Id = "cust-pdf", FullName = "José Álvarez", Email = "jose@example.test", Role = "customer" });
            db.AddRange(
                new AcademyCourseRecord
                {
                    Id = courseId,
                    Slug = "income-investing",
                    TitleEn = "Income Investing",
                    TitleEs = "Inversión y rentas",
                    DescriptionEn = "d",
                    DescriptionEs = "d",
                    Level = "beginner",
                    SortOrder = 9,
                    IsPublished = true,
                    CreatedAtUtc = DateTime.UtcNow,
                    UpdatedAtUtc = DateTime.UtcNow
                },
                new AcademyCertificateRecord
                {
                    Id = Guid.NewGuid(),
                    UserId = "cust-pdf",
                    CourseId = courseId,
                    IssuedAtUtc = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc),
                    PublicCode = "PDFCERT"
                });
            await db.SaveChangesAsync();
        }

        using (var anonymous = new HttpRequestMessage(HttpMethod.Get, "/api/academy/certificates/PDFCERT/pdf"))
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(anonymous)).StatusCode);

        using (var other = new HttpRequestMessage(HttpMethod.Get, "/api/academy/certificates/PDFCERT/pdf"))
        {
            AddCustomerToken(other, "cust-other");
            Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(other)).StatusCode);
        }

        using var owner = new HttpRequestMessage(HttpMethod.Get, "/api/academy/certificates/PDFCERT/pdf?lang=es");
        AddCustomerToken(owner, "cust-pdf");
        var response = await _client.SendAsync(owner);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("tradingclub-certificate-income-investing.pdf", response.Content.Headers.ContentDisposition?.FileName ?? "");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Certificate_pdf_qr_text_matches_code()
    {
        var url = AcademyCertificatePdf.BuildVerificationUrl("https://tradingclub.test/", "ABC 123");
        Assert.Equal("https://tradingclub.test/verify/ABC%20123", url);
        var pdf = AcademyCertificatePdf.Generate(
            new AcademyCertificatePdfModel("José Álvarez", "Inversión y rentas", new DateTime(2026, 5, 4, 0, 0, 0, DateTimeKind.Utc), "ABC 123", url),
            out var qrText);
        Assert.Equal(url, qrText);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
    }

    private async Task SeedAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        var course = new AcademyCourseRecord { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), Slug = "foundations", TitleEn = "Foundations", TitleEs = "Fundamentos", DescriptionEn = "desc", DescriptionEs = "desc es", Level = "beginner", SortOrder = 1, IsPublished = true, CreatedAtUtc = now, UpdatedAtUtc = now };
        var lesson1 = new AcademyLessonRecord { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"), CourseId = course.Id, TitleEn = "Text lesson", TitleEs = "Leccion texto", DescriptionEn = "d", DescriptionEs = "d", SortOrder = 1, IsPublished = true, DurationSeconds = 0, CreatedAtUtc = now, UpdatedAtUtc = now };
        var lesson2 = new AcademyLessonRecord { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"), CourseId = course.Id, TitleEn = "Video lesson", TitleEs = "Leccion video", DescriptionEn = "d", DescriptionEs = "d", SortOrder = 2, IsPublished = true, DurationSeconds = 100, VideoObjectKey = "academy/lessons/aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2/video.mp4", CreatedAtUtc = now, UpdatedAtUtc = now };
        var course2 = new AcademyCourseRecord { Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), Slug = "advanced-path", TitleEn = "Advanced Path", TitleEs = "", DescriptionEn = "deep dive into market structure", DescriptionEs = "", Level = "advanced", SortOrder = 2, IsPublished = true, CreatedAtUtc = now, UpdatedAtUtc = now };
        var lesson3 = new AcademyLessonRecord { Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1"), CourseId = course2.Id, TitleEn = "Structure basics", TitleEs = "", DescriptionEn = "d", DescriptionEs = "", SortOrder = 1, IsPublished = true, DurationSeconds = 1800, CreatedAtUtc = now, UpdatedAtUtc = now };
        var lesson4 = new AcademyLessonRecord { Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb2"), CourseId = course2.Id, TitleEn = "Execution models", TitleEs = "", DescriptionEn = "d", DescriptionEs = "", SortOrder = 2, IsPublished = true, DurationSeconds = 1200, CreatedAtUtc = now, UpdatedAtUtc = now };
        var quiz = new AcademyQuizRecord { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa10"), CourseId = course.Id, TitleEn = "Quiz", TitleEs = "Quiz", PassPercent = 70, IsPublished = true, CreatedAtUtc = now, UpdatedAtUtc = now };
        var q1 = new AcademyQuestionRecord { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa11"), QuizId = quiz.Id, SortOrder = 1, TextEn = "Q1", TextEs = "P1", OptionsJson = "[{\"en\":\"A\",\"es\":\"A\"},{\"en\":\"B\",\"es\":\"B\"}]", CorrectOptionIndex = 1 };
        var user = new User { Id = "cust-cert-min", FullName = "Ada Lovelace", Email = "ada@example.test", Role = "customer" };
        db.AddRange(course, lesson1, lesson2, course2, lesson3, lesson4, quiz, q1, user);
        await db.SaveChangesAsync();
    }

    private async Task<Guid> GetLessonIdAsync(string slug, string titleEn)
    { await using var db = await _dbFactory.CreateDbContextAsync(); var course = await db.Set<AcademyCourseRecord>().FirstAsync(c => c.Slug == slug); return (await db.Set<AcademyLessonRecord>().FirstAsync(l => l.CourseId == course.Id && l.TitleEn == titleEn)).Id; }
    private async Task<Guid> GetQuizIdAsync()
    { await using var db = await _dbFactory.CreateDbContextAsync(); return (await db.Set<AcademyQuizRecord>().FirstAsync()).Id; }
    private async Task<Dictionary<Guid, int>> GetCorrectAnswersAsync(Guid quizId)
    { await using var db = await _dbFactory.CreateDbContextAsync(); return (await db.Set<AcademyQuestionRecord>().Where(q => q.QuizId == quizId).ToListAsync()).ToDictionary(q => q.Id, q => q.CorrectOptionIndex); }
    private async Task CompleteTextLessonAsync(string userId, Guid lessonId)
    { using var req = new HttpRequestMessage(HttpMethod.Put, $"/api/academy/lessons/{lessonId}/progress") { Content = JsonContent.Create(new { completed = true }) }; AddCustomerToken(req, userId); var res = await _client.SendAsync(req); Assert.Equal(HttpStatusCode.OK, res.StatusCode); }
    private async Task CompleteVideoLessonAsync(string userId, Guid lessonId)
    { using var req = new HttpRequestMessage(HttpMethod.Put, $"/api/academy/lessons/{lessonId}/progress") { Content = JsonContent.Create(new { positionSeconds = 100, watchedSecondsDelta = 95, completed = true }) }; AddCustomerToken(req, userId); var res = await _client.SendAsync(req); Assert.Equal(HttpStatusCode.OK, res.StatusCode); }
    private void AddCustomerToken(HttpRequestMessage request, string userId = "cust-1") => AddToken(request, userId, "User", UserRoles.Customer, UserAudiences.Customer);
    private void AddToken(HttpRequestMessage request, string userId, string displayName, string role, string audience)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(issuer: _config["Jwt:Issuer"], audience: _config["Jwt:Audience"], claims: new[] { new Claim(ClaimTypes.NameIdentifier, userId), new Claim(ClaimTypes.Name, displayName), new Claim(ClaimTypes.Role, role), new Claim("audience", audience) }, expires: DateTime.UtcNow.AddMinutes(30), signingCredentials: creds);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
    }
    private sealed class FakeS3 : MyBackend.Modules.Academy.Infrastructure.IS3PresignClient
    {
        public Amazon.S3.Model.GetPreSignedUrlRequest? LastGetRequest { get; private set; }
        public Amazon.S3.Model.GetPreSignedUrlRequest? LastPutRequest { get; private set; }
        public string GetPreSignedURL(Amazon.S3.Model.GetPreSignedUrlRequest request)
        {
            if (request.Verb == Amazon.S3.HttpVerb.PUT) { LastPutRequest = request; return $"https://example.test/upload/{request.Key}"; }
            LastGetRequest = request; return $"https://example.test/{request.BucketName}/{request.Key}?signed=1";
        }
        public Task<Amazon.S3.Model.GetObjectMetadataResponse> GetObjectMetadataAsync(Amazon.S3.Model.GetObjectMetadataRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new Amazon.S3.Model.GetObjectMetadataResponse());
    }
}
