using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MyBackend.Modules.Academy.Domain;

namespace MyBackend.Modules.Academy.Application;

public sealed record AcademyServiceResult<T>(bool Ok, int StatusCode, T? Value, string? Error = null)
{
    public static AcademyServiceResult<T> Success(T value) => new(true, 200, value);
    public static AcademyServiceResult<T> Fail(int status, string error) => new(false, status, default, error);
}

public sealed record AcademyNextLessonDto(Guid Id, string Title, int Order);

public record AcademyCourseCardDto(
    Guid Id,
    string Slug,
    string Title,
    string Description,
    string? CoverObjectKey,
    string Level,
    int LessonCount,
    int TotalDurationMinutes,
    IReadOnlyList<string> AvailableLanguages,
    int ProgressPercent,
    int CompletedLessons,
    bool IsCompleted,
    AcademyNextLessonDto? NextLesson,
    DateTime? LastActivityAt);

public sealed record AcademyCourseDetailDto(
    Guid Id,
    string Slug,
    string Title,
    string Description,
    string? CoverObjectKey,
    string Level,
    int LessonCount,
    int TotalDurationMinutes,
    IReadOnlyList<string> AvailableLanguages,
    int ProgressPercent,
    int CompletedLessons,
    bool IsCompleted,
    AcademyNextLessonDto? NextLesson,
    DateTime? LastActivityAt,
    IReadOnlyList<object> Lessons,
    IReadOnlyList<object> Quizzes)
    : AcademyCourseCardDto(Id, Slug, Title, Description, CoverObjectKey, Level, LessonCount, TotalDurationMinutes, AvailableLanguages, ProgressPercent, CompletedLessons, IsCompleted, NextLesson, LastActivityAt);

public sealed record AcademyMyCoursesDto(AcademyCourseCardDto? Continue, IReadOnlyList<AcademyCourseCardDto> Courses);

public sealed record AcademyCertificatePdfFile(byte[] Content, string FileName);

public sealed class AcademyService
{
    private const int MaxPositionSeconds = 86400;
    private readonly IAcademyStore _store;
    private readonly IVideoStorage _videoStorage;
    private readonly AcademyOptions _options;
    private readonly TimeProvider _clock;

    public AcademyService(IAcademyStore store, IVideoStorage videoStorage, AcademyOptions options, TimeProvider clock)
    {
        _store = store;
        _videoStorage = videoStorage;
        _options = options;
        _clock = clock;
    }

    public async Task<IReadOnlyList<AcademyCourseCardDto>> GetCoursesAsync(string userId, string lang, string? q = null, string? level = null, string? language = null, CancellationToken cancellationToken = default)
    {
        var courses = await _store.GetPublishedCoursesAsync(cancellationToken);
        var query = q?.Trim();
        if (!string.IsNullOrWhiteSpace(query))
        {
            courses = courses.Where(c =>
                Contains(c.TitleEn, query!) || Contains(c.TitleEs, query!) ||
                Contains(c.DescriptionEn, query!) || Contains(c.DescriptionEs, query!)).ToList();
        }
        var normalizedLevel = NormalizeLevel(level);
        if (level is not null)
        {
            if (normalizedLevel is null) return Array.Empty<AcademyCourseCardDto>();
            courses = courses.Where(c => string.Equals(c.Level, normalizedLevel, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var normalizedLanguage = NormalizeLanguage(language);
        var result = new List<AcademyCourseCardDto>(courses.Count);
        foreach (var course in courses)
        {
            var card = await BuildCourseCardAsync(course, userId, lang, cancellationToken);
            if (normalizedLanguage is not null && !card.AvailableLanguages.Contains(normalizedLanguage, StringComparer.OrdinalIgnoreCase)) continue;
            result.Add(card);
        }
        return result;
    }

    public async Task<AcademyMyCoursesDto> GetMyCoursesAsync(string userId, string lang, CancellationToken cancellationToken)
    {
        var courses = await _store.GetPublishedCoursesAsync(cancellationToken);
        var allLessons = new List<AcademyLesson>();
        foreach (var course in courses) allLessons.AddRange(await _store.GetPublishedLessonsByCourseAsync(course.Id, cancellationToken));
        var allProgress = await _store.GetProgressForUserAsync(userId, allLessons.Select(l => l.Id), cancellationToken);
        var progressByLesson = allProgress.ToDictionary(p => p.LessonId);

        var started = new List<(AcademyCourseCardDto Card, int SortOrder)>();
        foreach (var course in courses)
        {
            var lessons = allLessons.Where(l => l.CourseId == course.Id).ToList();
            var progress = lessons.Where(l => progressByLesson.ContainsKey(l.Id)).Select(l => progressByLesson[l.Id]).ToList();
            if (progress.Count == 0) continue;
            started.Add((BuildCourseCard(course, lessons, progress, lang), course.SortOrder));
        }

        var ordered = started.OrderByDescending(x => x.Card.LastActivityAt).ThenBy(x => x.SortOrder).Select(x => x.Card).ToList();
        var continueTarget = ordered.FirstOrDefault(c => c.NextLesson is not null);
        return new AcademyMyCoursesDto(continueTarget, ordered);
    }

    public async Task<AcademyServiceResult<object>> GetCourseAsync(string userId, string slug, string lang, CancellationToken cancellationToken)
    {
        var course = await _store.GetCourseBySlugAsync(slug, cancellationToken);
        if (course is null || !course.IsPublished) return AcademyServiceResult<object>.Fail(404, "Course not found.");
        var lessons = await _store.GetPublishedLessonsByCourseAsync(course.Id, cancellationToken);
        var progress = await _store.GetProgressForUserAsync(userId, lessons.Select(l => l.Id), cancellationToken);
        var card = BuildCourseCard(course, lessons, progress, lang);
        var map = progress.ToDictionary(p => p.LessonId);
        var lessonDtos = lessons.Select(l =>
        {
            map.TryGetValue(l.Id, out var p);
            return (object)new
            {
                id = l.Id,
                title = Pick(lang, l.TitleEn, l.TitleEs),
                description = Pick(lang, l.DescriptionEn, l.DescriptionEs),
                durationSeconds = l.DurationSeconds,
                sortOrder = l.SortOrder,
                videoAvailable = !string.IsNullOrWhiteSpace(l.VideoObjectKey),
                isCompleted = p?.IsCompleted ?? false,
                positionSeconds = p?.PositionSeconds ?? 0,
                watchedSeconds = p?.WatchedSeconds ?? 0
            };
        }).ToList();

        var quizzes = await _store.GetQuizzesByCourseAsync(course.Id, cancellationToken);
        return AcademyServiceResult<object>.Success(new AcademyCourseDetailDto(
            card.Id, card.Slug, card.Title, card.Description, card.CoverObjectKey, card.Level,
            card.LessonCount, card.TotalDurationMinutes, card.AvailableLanguages, card.ProgressPercent,
            card.CompletedLessons, card.IsCompleted, card.NextLesson, card.LastActivityAt,
            lessonDtos,
            quizzes.Where(q => q.IsPublished).Select(q => (object)new { id = q.Id, title = Pick(lang, q.TitleEn, q.TitleEs), passPercent = q.PassPercent }).ToList()));
    }

    private async Task<AcademyCourseCardDto> BuildCourseCardAsync(AcademyCourse course, string userId, string lang, CancellationToken cancellationToken)
    {
        var lessons = await _store.GetPublishedLessonsByCourseAsync(course.Id, cancellationToken);
        var progress = await _store.GetProgressForUserAsync(userId, lessons.Select(l => l.Id), cancellationToken);
        return BuildCourseCard(course, lessons, progress, lang);
    }

    private static AcademyCourseCardDto BuildCourseCard(AcademyCourse course, IReadOnlyList<AcademyLesson> lessons, IReadOnlyList<AcademyLessonProgress> progress, string lang)
    {
        var ordered = lessons.OrderBy(l => l.SortOrder).ThenBy(l => l.TitleEn).ToList();
        var map = progress.ToDictionary(p => p.LessonId);
        var completed = ordered.Count(l => map.TryGetValue(l.Id, out var p) && p.IsCompleted);
        var lessonCount = ordered.Count;
        var isCompleted = lessonCount > 0 && completed == lessonCount;
        var progressPercent = lessonCount == 0 ? 0 : (int)Math.Round(completed * 100.0 / lessonCount, MidpointRounding.AwayFromZero);
        var totalSeconds = ordered.Sum(l => Math.Max(0, l.DurationSeconds));
        var totalDurationMinutes = (int)Math.Ceiling(totalSeconds / 60.0);

        var languages = new List<string>();
        if (!string.IsNullOrWhiteSpace(course.TitleEn) || ordered.Any(l => !string.IsNullOrWhiteSpace(l.TitleEn))) languages.Add("en");
        if (!string.IsNullOrWhiteSpace(course.TitleEs) || ordered.Any(l => !string.IsNullOrWhiteSpace(l.TitleEs))) languages.Add("es");

        var next = ordered.FirstOrDefault(l => !map.TryGetValue(l.Id, out var p) || !p.IsCompleted);
        var nextLesson = next is null ? null : new AcademyNextLessonDto(next.Id, Pick(lang, next.TitleEn, next.TitleEs), next.SortOrder);
        var lastActivityAt = progress.Count > 0 ? progress.Max(p => (DateTime?)p.LastWatchedAtUtc) : null;

        return new AcademyCourseCardDto(
            course.Id,
            course.Slug,
            Pick(lang, course.TitleEn, course.TitleEs),
            Pick(lang, course.DescriptionEn, course.DescriptionEs),
            course.CoverObjectKey,
            course.Level,
            lessonCount,
            totalDurationMinutes,
            languages,
            progressPercent,
            completed,
            isCompleted,
            nextLesson,
            lastActivityAt);
    }

    private static bool Contains(string? value, string query)
        => !string.IsNullOrWhiteSpace(value) && value.Contains(query, StringComparison.OrdinalIgnoreCase);

    internal static string? NormalizeLevel(string? level)
    {
        if (level is null) return null;
        var normalized = level.Trim().ToLowerInvariant();
        return normalized is "beginner" or "intermediate" or "advanced" ? normalized : null;
    }

    internal static string? NormalizeLanguage(string? language)
    {
        if (language is null) return null;
        var normalized = language.Trim().ToLowerInvariant();
        return normalized is "en" or "es" ? normalized : null;
    }

    public async Task<AcademyServiceResult<object>> GetLessonAsync(string userId, Guid lessonId, string lang, CancellationToken cancellationToken)
    {
        var lesson = await _store.GetPublishedLessonAsync(lessonId, cancellationToken);
        if (lesson is null) return AcademyServiceResult<object>.Fail(404, "Lesson not found.");
        var course = await _store.GetCourseByIdAsync(lesson.CourseId, cancellationToken);
        if (course is null || !course.IsPublished) return AcademyServiceResult<object>.Fail(404, "Lesson not found.");
        var progress = await _store.GetLessonProgressAsync(userId, lessonId, cancellationToken);
        var quizzes = await _store.GetQuizzesByLessonAsync(lessonId, cancellationToken);
        return AcademyServiceResult<object>.Success(new
        {
            id = lesson.Id,
            courseId = lesson.CourseId,
            courseSlug = course.Slug,
            title = Pick(lang, lesson.TitleEn, lesson.TitleEs),
            description = Pick(lang, lesson.DescriptionEn, lesson.DescriptionEs),
            durationSeconds = lesson.DurationSeconds,
            sortOrder = lesson.SortOrder,
            videoAvailable = !string.IsNullOrWhiteSpace(lesson.VideoObjectKey),
            isCompleted = progress?.IsCompleted ?? false,
            positionSeconds = progress?.PositionSeconds ?? 0,
            watchedSeconds = progress?.WatchedSeconds ?? 0,
            quizzes = quizzes.Where(q => q.IsPublished).Select(q => new { id = q.Id, title = Pick(lang, q.TitleEn, q.TitleEs), passPercent = q.PassPercent })
        });
    }

    public async Task<AcademyServiceResult<object>> GetVideoUrlAsync(string userId, Guid lessonId, CancellationToken cancellationToken)
    {
        var lesson = await _store.GetPublishedLessonAsync(lessonId, cancellationToken);
        if (lesson is null) return AcademyServiceResult<object>.Fail(404, "Lesson not found.");
        var course = await _store.GetCourseByIdAsync(lesson.CourseId, cancellationToken);
        if (course is null || !course.IsPublished) return AcademyServiceResult<object>.Fail(404, "Lesson not found.");
        if (string.IsNullOrWhiteSpace(lesson.VideoObjectKey))
            return AcademyServiceResult<object>.Success(new { videoAvailable = false, url = (string?)null, expiresAtUtc = (DateTimeOffset?)null });

        try
        {
            var url = await _videoStorage.CreatePlaybackUrlAsync(lesson.VideoObjectKey!, cancellationToken);
            return AcademyServiceResult<object>.Success(new { videoAvailable = true, url = url.Url, expiresAtUtc = url.ExpiresAtUtc });
        }
        catch (VideoStorageNotConfiguredException)
        {
            return AcademyServiceResult<object>.Fail(503, "Video storage is not configured.");
        }
    }

    public async Task<AcademyServiceResult<object>> UpdateProgressAsync(string userId, Guid lessonId, int? positionSeconds, int? watchedSecondsDelta, bool? complete, CancellationToken cancellationToken)
    {
        var lesson = await _store.GetPublishedLessonAsync(lessonId, cancellationToken);
        if (lesson is null) return AcademyServiceResult<object>.Fail(404, "Lesson not found.");
        var course = await _store.GetCourseByIdAsync(lesson.CourseId, cancellationToken);
        if (course is null || !course.IsPublished) return AcademyServiceResult<object>.Fail(404, "Lesson not found.");
        if (positionSeconds is < 0 || positionSeconds > MaxPositionSeconds) return AcademyServiceResult<object>.Fail(400, "Invalid positionSeconds.");
        if (watchedSecondsDelta is < 0 || watchedSecondsDelta > MaxPositionSeconds) return AcademyServiceResult<object>.Fail(400, "Invalid watchedSecondsDelta.");

        var now = _clock.GetUtcNow().UtcDateTime;
        var progress = await _store.GetLessonProgressAsync(userId, lessonId, cancellationToken) ?? new AcademyLessonProgress
        {
            UserId = userId,
            LessonId = lessonId
        };

        if (positionSeconds.HasValue) progress.PositionSeconds = positionSeconds.Value;
        if (watchedSecondsDelta.HasValue) progress.WatchedSeconds = Math.Min(MaxPositionSeconds, progress.WatchedSeconds + watchedSecondsDelta.Value);
        progress.LastWatchedAtUtc = now;

        var hasVideo = !string.IsNullOrWhiteSpace(lesson.VideoObjectKey);
        var watchedEnough = !hasVideo || (lesson.DurationSeconds > 0 && progress.WatchedSeconds >= Math.Ceiling(lesson.DurationSeconds * 0.9));
        var manualCompleteAllowed = !hasVideo;

        if (complete == true && hasVideo && !watchedEnough)
            return AcademyServiceResult<object>.Fail(400, "Lesson cannot be completed before 90% watched.");

        var shouldComplete = (complete == true && (watchedEnough || manualCompleteAllowed)) || (hasVideo && watchedEnough);
        if (shouldComplete && !progress.IsCompleted)
        {
            progress.IsCompleted = true;
            progress.CompletedAtUtc = now;
        }

        await _store.UpsertLessonProgressAsync(progress, cancellationToken);
        await _store.SaveChangesAsync(cancellationToken);

        if (progress.IsCompleted)
        {
            await AwardPointsOnceAsync(userId, _options.LessonPoints, "lesson_completed", $"lesson:{lessonId}", now, cancellationToken);
            await TryIssueCertificateAsync(userId, course.Id, now, cancellationToken);
        }

        return AcademyServiceResult<object>.Success(new
        {
            lessonId,
            positionSeconds = progress.PositionSeconds,
            watchedSeconds = progress.WatchedSeconds,
            isCompleted = progress.IsCompleted,
            completedAtUtc = progress.CompletedAtUtc
        });
    }

    public async Task<AcademyServiceResult<object>> GetQuizAsync(string userId, Guid quizId, string lang, CancellationToken cancellationToken)
    {
        var quiz = await _store.GetQuizAsync(quizId, cancellationToken);
        if (quiz is null || !quiz.IsPublished) return AcademyServiceResult<object>.Fail(404, "Quiz not found.");
        if (!await CanAccessQuizAsync(quiz, cancellationToken)) return AcademyServiceResult<object>.Fail(404, "Quiz not found.");
        var questions = await _store.GetQuestionsAsync(quizId, cancellationToken);
        var attempts = await _store.GetQuizAttemptsAsync(userId, quizId, cancellationToken);
        return AcademyServiceResult<object>.Success(new
        {
            id = quiz.Id,
            courseId = quiz.CourseId,
            lessonId = quiz.LessonId,
            title = Pick(lang, quiz.TitleEn, quiz.TitleEs),
            passPercent = quiz.PassPercent,
            attemptCount = attempts.Count,
            questions = questions.OrderBy(q => q.SortOrder).Select(q => new
            {
                id = q.Id,
                text = Pick(lang, q.TextEn, q.TextEs),
                options = DeserializeOptions(q.OptionsJson, lang),
                sortOrder = q.SortOrder
            })
        });
    }

    public async Task<AcademyServiceResult<object>> SubmitQuizAsync(string userId, Guid quizId, IReadOnlyDictionary<Guid, int> answers, CancellationToken cancellationToken)
    {
        var quiz = await _store.GetQuizAsync(quizId, cancellationToken);
        if (quiz is null || !quiz.IsPublished) return AcademyServiceResult<object>.Fail(404, "Quiz not found.");
        if (!await CanAccessQuizAsync(quiz, cancellationToken)) return AcademyServiceResult<object>.Fail(404, "Quiz not found.");
        var questions = await _store.GetQuestionsAsync(quizId, cancellationToken);
        if (questions.Count == 0) return AcademyServiceResult<object>.Fail(400, "Quiz has no questions.");

        var correct = 0;
        foreach (var q in questions)
        {
            if (answers.TryGetValue(q.Id, out var selected) && selected == q.CorrectOptionIndex) correct++;
        }
        var score = (int)Math.Round(correct * 100.0 / questions.Count, MidpointRounding.AwayFromZero);
        var passed = score >= quiz.PassPercent;
        var now = _clock.GetUtcNow().UtcDateTime;
        var attemptNumber = await _store.CountQuizAttemptsAsync(userId, quizId, cancellationToken) + 1;
        var attempt = new AcademyQuizAttempt
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            QuizId = quizId,
            ScorePercent = score,
            Passed = passed,
            AttemptNumber = attemptNumber,
            SubmittedAtUtc = now
        };
        await _store.AddQuizAttemptAsync(attempt, cancellationToken);
        await _store.SaveChangesAsync(cancellationToken);

        if (passed)
        {
            await AwardPointsOnceAsync(userId, _options.QuizPassPoints, "quiz_passed", $"quiz-pass:{quizId}", now, cancellationToken);
            if (attemptNumber == 1)
                await AwardPointsOnceAsync(userId, 0, "quiz_first_try_marker", $"quiz-first-try:{quizId}", now, cancellationToken); // marker for mission
            var courseId = quiz.CourseId ?? await GetCourseIdForLessonQuizAsync(quiz, cancellationToken);
            if (courseId.HasValue) await TryIssueCertificateAsync(userId, courseId.Value, now, cancellationToken);
        }

        return AcademyServiceResult<object>.Success(new
        {
            quizId,
            scorePercent = score,
            passed,
            attemptNumber,
            passPercent = quiz.PassPercent
        });
    }

    public async Task<object> GetHomeAsync(string userId, string lang, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var courses = await _store.GetPublishedCoursesAsync(cancellationToken);
        var allLessons = new List<AcademyLesson>();
        foreach (var c in courses) allLessons.AddRange(await _store.GetPublishedLessonsByCourseAsync(c.Id, cancellationToken));
        var allProgress = await _store.GetProgressForUserAsync(userId, allLessons.Select(l => l.Id), cancellationToken);
        var progressByLesson = allProgress.ToDictionary(p => p.LessonId);
        var points = await _store.GetPointsAsync(userId, cancellationToken);

        var completedCourses = 0;
        foreach (var c in courses)
        {
            var lessons = allLessons.Where(l => l.CourseId == c.Id).ToList();
            if (lessons.Count > 0 && lessons.All(l => progressByLesson.TryGetValue(l.Id, out var p) && p.IsCompleted)) completedCourses++;
        }

        var lastProgress = allProgress.OrderByDescending(p => p.LastWatchedAtUtc).FirstOrDefault();
        object? continueLearning = null;
        if (lastProgress is not null)
        {
            var lesson = allLessons.FirstOrDefault(l => l.Id == lastProgress.LessonId);
            var course = lesson is null ? null : courses.FirstOrDefault(c => c.Id == lesson.CourseId);
            if (lesson is not null && course is not null && !lastProgress.IsCompleted)
            {
                continueLearning = new { courseSlug = course.Slug, courseTitle = Pick(lang, course.TitleEn, course.TitleEs), lessonId = lesson.Id, lessonTitle = Pick(lang, lesson.TitleEn, lesson.TitleEs), positionSeconds = lastProgress.PositionSeconds };
            }
        }
        if (continueLearning is null)
        {
            var courseOrder = courses.Select((c,i)=> new {c.Id, i}).ToDictionary(x=>x.Id,x=>x.i);
            var next = allLessons.OrderBy(l => courseOrder.TryGetValue(l.CourseId, out var idx) ? idx : int.MaxValue).ThenBy(l => l.SortOrder)
                .FirstOrDefault(l => !progressByLesson.TryGetValue(l.Id, out var p) || !p.IsCompleted);
            if (next is not null)
            {
                var course = courses.First(c => c.Id == next.CourseId);
                continueLearning = new { courseSlug = course.Slug, courseTitle = Pick(lang, course.TitleEn, course.TitleEs), lessonId = next.Id, lessonTitle = Pick(lang, next.TitleEn, next.TitleEs), positionSeconds = progressByLesson.TryGetValue(next.Id, out var p) ? p.PositionSeconds : 0 };
            }
        }

        var activeDays = allProgress
            .Select(p => DateOnly.FromDateTime(DateTime.SpecifyKind(p.LastWatchedAtUtc, DateTimeKind.Utc)))
            .Distinct()
            .ToHashSet();
        var streak = ComputeStreak(activeDays, today);

        var pointsToday = points.Where(p => DateOnly.FromDateTime(DateTime.SpecifyKind(p.OccurredAtUtc, DateTimeKind.Utc)) == today).Sum(p => p.Points);
        var last14 = Enumerable.Range(0, 14).Select(i => today.AddDays(-13 + i)).Select(day => new
        {
            date = day.ToString("yyyy-MM-dd"),
            points = points.Where(p => DateOnly.FromDateTime(DateTime.SpecifyKind(p.OccurredAtUtc, DateTimeKind.Utc)) == day).Sum(p => p.Points),
            goal = _options.DailyGoalPoints
        }).ToList();

        return new
        {
            continueLearning,
            streakDays = streak,
            pointsTotal = points.Sum(p => p.Points),
            pointsToday,
            dailyGoalPoints = _options.DailyGoalPoints,
            coursesCompleted = completedCourses,
            coursesTotal = courses.Count,
            pointsLast14Days = last14
        };
    }

    public async Task<object> GetMissionsAsync(string userId, string lang, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var claims = await _store.GetMissionClaimsAsync(userId, cancellationToken);
        var progress = await _store.GetProgressForUserAsync(userId, (await GetAllPublishedLessonIdsAsync(cancellationToken)), cancellationToken);
        var attempts = await _store.GetQuizAttemptsForUserAsync(userId, cancellationToken);
        var completedToday = progress.Count(p => p.IsCompleted && p.CompletedAtUtc.HasValue && DateOnly.FromDateTime(DateTime.SpecifyKind(p.CompletedAtUtc.Value, DateTimeKind.Utc)) == today);
        var activeDays = progress.Select(p => DateOnly.FromDateTime(DateTime.SpecifyKind(p.LastWatchedAtUtc, DateTimeKind.Utc))).Distinct().ToHashSet();
        var streak = ComputeStreak(activeDays, today);
        var hasFirstTryPass = attempts.Any(a => a.Passed && a.AttemptNumber == 1);

        var list = new List<object>();
        foreach (var def in AcademyMissionCatalog.All)
        {
            var periodKey = def.Period == AcademyMissionPeriod.Daily ? today.ToString("yyyy-MM-dd") : "all-time";
            var claimed = claims.Any(c => c.MissionCode == def.Code && c.PeriodKey == periodKey);
            var (eligible, current, target) = def.Code switch
            {
                "complete-lesson-today" => (completedToday >= 1, Math.Min(completedToday, 1), 1),
                "complete-3-lessons-today" => (completedToday >= 3, Math.Min(completedToday, 3), 3),
                "pass-quiz-first-try" => (hasFirstTryPass, hasFirstTryPass ? 1 : 0, 1),
                "study-5-days-streak" => (streak >= 5, Math.Min(streak, 5), 5),
                _ => (false, 0, 1)
            };
            list.Add(new
            {
                code = def.Code,
                title = Pick(lang, def.TitleEn, def.TitleEs),
                description = Pick(lang, def.DescriptionEn, def.DescriptionEs),
                points = def.Points,
                period = def.Period.ToString().ToLowerInvariant(),
                periodKey,
                eligible,
                claimed,
                progress = current,
                target
            });
        }
        return list;
    }

    public async Task<AcademyServiceResult<object>> ClaimMissionAsync(string userId, string code, CancellationToken cancellationToken)
    {
        var def = AcademyMissionCatalog.All.FirstOrDefault(m => string.Equals(m.Code, code, StringComparison.OrdinalIgnoreCase));
        if (def is null) return AcademyServiceResult<object>.Fail(404, "Mission not found.");
        var missions = (IEnumerable<object>)await GetMissionsAsync(userId, "en", cancellationToken);
        // evaluate directly
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var periodKey = def.Period == AcademyMissionPeriod.Daily ? today.ToString("yyyy-MM-dd") : "all-time";
        if (await _store.HasMissionClaimAsync(userId, def.Code, periodKey, cancellationToken))
            return AcademyServiceResult<object>.Fail(409, "Mission already claimed.");

        var progress = await _store.GetProgressForUserAsync(userId, await GetAllPublishedLessonIdsAsync(cancellationToken), cancellationToken);
        var attempts = await _store.GetQuizAttemptsForUserAsync(userId, cancellationToken);
        var completedToday = progress.Count(p => p.IsCompleted && p.CompletedAtUtc.HasValue && DateOnly.FromDateTime(DateTime.SpecifyKind(p.CompletedAtUtc.Value, DateTimeKind.Utc)) == today);
        var streak = ComputeStreak(progress.Select(p => DateOnly.FromDateTime(DateTime.SpecifyKind(p.LastWatchedAtUtc, DateTimeKind.Utc))).Distinct().ToHashSet(), today);
        var hasFirstTryPass = attempts.Any(a => a.Passed && a.AttemptNumber == 1);
        var eligible = def.Code switch
        {
            "complete-lesson-today" => completedToday >= 1,
            "complete-3-lessons-today" => completedToday >= 3,
            "pass-quiz-first-try" => hasFirstTryPass,
            "study-5-days-streak" => streak >= 5,
            _ => false
        };
        if (!eligible) return AcademyServiceResult<object>.Fail(400, "Mission conditions are not met.");

        var claim = new AcademyMissionClaim { Id = Guid.NewGuid(), UserId = userId, MissionCode = def.Code, PeriodKey = periodKey, ClaimedAtUtc = now };
        await _store.AddMissionClaimAsync(claim, cancellationToken);
        await _store.SaveChangesAsync(cancellationToken);
        await AwardPointsOnceAsync(userId, def.Points, $"mission:{def.Code}", $"mission:{def.Code}:{periodKey}", now, cancellationToken);

        return AcademyServiceResult<object>.Success(new { code = def.Code, periodKey, claimed = true, points = def.Points });
    }

    public async Task<IReadOnlyList<object>> GetCertificatesAsync(string userId, CancellationToken cancellationToken)
    {
        var certs = await _store.GetCertificatesAsync(userId, cancellationToken);
        var list = new List<object>();
        foreach (var cert in certs)
        {
            var course = await _store.GetCourseByIdAsync(cert.CourseId, cancellationToken);
            list.Add(new { id = cert.Id, publicCode = cert.PublicCode, courseId = cert.CourseId, courseSlug = course?.Slug, courseTitle = course?.TitleEn, issuedAtUtc = cert.IssuedAtUtc });
        }
        return list;
    }

    public async Task<AcademyServiceResult<object>> GetCertificateByCodeAsync(string code, CancellationToken cancellationToken)
    {
        var cert = await _store.GetCertificateByCodeAsync(code.Trim(), cancellationToken);
        if (cert is null) return AcademyServiceResult<object>.Fail(404, "Certificate not found.");
        var course = await _store.GetCourseByIdAsync(cert.CourseId, cancellationToken);
        var fullName = await _store.GetUserFullNameAsync(cert.UserId, cancellationToken);
        return AcademyServiceResult<object>.Success(new
        {
            courseTitle = course?.TitleEn,
            issuedAtUtc = cert.IssuedAtUtc,
            initials = Initials(fullName)
        });
    }

    public async Task<AcademyServiceResult<AcademyCertificatePdfFile>> GetCertificatePdfAsync(string userId, string code, string lang, CancellationToken cancellationToken)
    {
        var cert = await _store.GetCertificateByCodeAsync(code.Trim(), cancellationToken);
        if (cert is null || !string.Equals(cert.UserId, userId, StringComparison.Ordinal))
            return AcademyServiceResult<AcademyCertificatePdfFile>.Fail(404, "Certificate not found.");
        var course = await _store.GetCourseByIdAsync(cert.CourseId, cancellationToken);
        if (course is null) return AcademyServiceResult<AcademyCertificatePdfFile>.Fail(404, "Certificate not found.");
        var learnerName = await _store.GetUserFullNameAsync(userId, cancellationToken) ?? "Tradingclub Learner";
        var verificationUrl = AcademyCertificatePdf.BuildVerificationUrl(_options.PublicWebBaseUrl, cert.PublicCode);
        var pdf = AcademyCertificatePdf.Generate(new AcademyCertificatePdfModel(
            learnerName,
            Pick(lang, course.TitleEn, course.TitleEs),
            cert.IssuedAtUtc,
            cert.PublicCode,
            verificationUrl));
        var slug = SafeFileNamePart(course.Slug);
        return AcademyServiceResult<AcademyCertificatePdfFile>.Success(new AcademyCertificatePdfFile(pdf, $"tradingclub-certificate-{slug}.pdf"));
    }

    private static string SafeFileNamePart(string value)
    {
        var safe = new string(value.ToLowerInvariant().Where(ch => char.IsLetterOrDigit(ch) || ch == '-').ToArray()).Trim('-');
        return string.IsNullOrWhiteSpace(safe) ? "course" : safe;
    }

    internal static string Initials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return "TC";
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }

    private async Task<bool> CanAccessQuizAsync(AcademyQuiz quiz, CancellationToken cancellationToken)
    {
        if (quiz.CourseId.HasValue)
        {
            var course = await _store.GetCourseByIdAsync(quiz.CourseId.Value, cancellationToken);
            return course is not null && course.IsPublished;
        }
        if (quiz.LessonId.HasValue)
        {
            var lesson = await _store.GetLessonAsync(quiz.LessonId.Value, cancellationToken);
            if (lesson is null || !lesson.IsPublished) return false;
            var course = await _store.GetCourseByIdAsync(lesson.CourseId, cancellationToken);
            return course is not null && course.IsPublished;
        }
        return false;
    }

    private async Task<Guid?> GetCourseIdForLessonQuizAsync(AcademyQuiz quiz, CancellationToken cancellationToken)
    {
        if (quiz.CourseId.HasValue) return quiz.CourseId;
        if (!quiz.LessonId.HasValue) return null;
        var lesson = await _store.GetLessonAsync(quiz.LessonId.Value, cancellationToken);
        return lesson?.CourseId;
    }

    private async Task TryIssueCertificateAsync(string userId, Guid courseId, DateTime now, CancellationToken cancellationToken)
    {
        var existing = await _store.GetCertificateAsync(userId, courseId, cancellationToken);
        if (existing is not null) return;
        var course = await _store.GetCourseByIdAsync(courseId, cancellationToken);
        if (course is null || !course.IsPublished) return;
        var lessons = await _store.GetPublishedLessonsByCourseAsync(courseId, cancellationToken);
        if (lessons.Count == 0) return;
        var progress = await _store.GetProgressForUserAsync(userId, lessons.Select(l => l.Id), cancellationToken);
        if (lessons.Any(l => !progress.Any(p => p.LessonId == l.Id && p.IsCompleted))) return;

        var quizzes = await _store.GetQuizzesByCourseAsync(courseId, cancellationToken);
        foreach (var quiz in quizzes.Where(q => q.IsPublished))
        {
            var attempts = await _store.GetQuizAttemptsAsync(userId, quiz.Id, cancellationToken);
            if (!attempts.Any(a => a.Passed)) return;
        }

        var cert = new AcademyCertificate
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CourseId = courseId,
            IssuedAtUtc = now,
            PublicCode = GenerateCertificateCode()
        };
        await _store.AddCertificateAsync(cert, cancellationToken);
        await _store.SaveChangesAsync(cancellationToken);
    }

    private async Task AwardPointsOnceAsync(string userId, int points, string reason, string sourceKey, DateTime occurredAtUtc, CancellationToken cancellationToken)
    {
        if (await _store.HasPointsSourceAsync(userId, sourceKey, cancellationToken)) return;
        await _store.AddPointsAsync(new AcademyPointsLedgerEntry
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Points = points,
            Reason = reason,
            SourceKey = sourceKey,
            OccurredAtUtc = occurredAtUtc
        }, cancellationToken);
        await _store.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<Guid>> GetAllPublishedLessonIdsAsync(CancellationToken cancellationToken)
    {
        var courses = await _store.GetPublishedCoursesAsync(cancellationToken);
        var ids = new List<Guid>();
        foreach (var c in courses)
        {
            var lessons = await _store.GetPublishedLessonsByCourseAsync(c.Id, cancellationToken);
            ids.AddRange(lessons.Select(l => l.Id));
        }
        return ids;
    }

    public static int ComputeStreak(HashSet<DateOnly> activeDays, DateOnly today)
    {
        var cursor = activeDays.Contains(today) ? today : today.AddDays(-1);
        if (!activeDays.Contains(cursor)) return 0;
        var streak = 0;
        while (activeDays.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }
        return streak;
    }

    internal static string Pick(string lang, string en, string es)
        => string.Equals(lang, "es", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(es) ? es : en;

    private static IReadOnlyList<string> DeserializeOptions(string json, string lang)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return Array.Empty<string>();
            var list = new List<string>();
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String) { list.Add(item.GetString() ?? ""); continue; }
                if (item.ValueKind == JsonValueKind.Object)
                {
                    var en = item.TryGetProperty("en", out var enEl) ? enEl.GetString() ?? "" : "";
                    var es = item.TryGetProperty("es", out var esEl) ? esEl.GetString() ?? "" : en;
                    list.Add(Pick(lang, en, es));
                    continue;
                }
                list.Add(item.ToString());
            }
            return list;
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    internal static string GenerateCertificateCode()
        => Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
}


