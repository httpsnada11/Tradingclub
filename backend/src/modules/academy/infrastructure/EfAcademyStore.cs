using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Academy.Domain;
using MyBackend.Modules.Academy.Application;

namespace MyBackend.Modules.Academy.Infrastructure;

public sealed class EfAcademyStore(IDbContextFactory<AppDbContext> factory) : IAcademyStore
{
    public async Task<IReadOnlyList<AcademyCourse>> GetPublishedCoursesAsync(CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyCourseRecord>().AsNoTracking().Where(c => c.IsPublished).OrderBy(c => c.SortOrder).ThenBy(c => c.TitleEn).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<AcademyCourse?> GetCourseBySlugAsync(string slug, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.Set<AcademyCourseRecord>().AsNoTracking().FirstOrDefaultAsync(c => c.Slug == slug, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<AcademyCourse?> GetCourseByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.Set<AcademyCourseRecord>().AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<AcademyCourse>> GetAllCoursesAsync(CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyCourseRecord>().AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.TitleEn).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<IReadOnlyList<AcademyLesson>> GetPublishedLessonsByCourseAsync(Guid courseId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyLessonRecord>().AsNoTracking().Where(l => l.CourseId == courseId && l.IsPublished).OrderBy(l => l.SortOrder).ThenBy(l => l.TitleEn).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<IReadOnlyList<AcademyLesson>> GetLessonsByCourseAsync(Guid courseId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyLessonRecord>().AsNoTracking().Where(l => l.CourseId == courseId).OrderBy(l => l.SortOrder).ThenBy(l => l.TitleEn).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<AcademyLesson?> GetLessonAsync(Guid lessonId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.Set<AcademyLessonRecord>().AsNoTracking().FirstOrDefaultAsync(l => l.Id == lessonId, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<AcademyLesson?> GetPublishedLessonAsync(Guid lessonId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.Set<AcademyLessonRecord>().AsNoTracking().FirstOrDefaultAsync(l => l.Id == lessonId && l.IsPublished, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<AcademyLessonProgress>> GetProgressForUserAsync(string userId, IEnumerable<Guid> lessonIds, CancellationToken cancellationToken)
    {
        var ids = lessonIds.Distinct().ToArray();
        if (ids.Length == 0) return Array.Empty<AcademyLessonProgress>();
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyLessonProgressRecord>().AsNoTracking().Where(p => p.UserId == userId && ids.Contains(p.LessonId)).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<AcademyLessonProgress?> GetLessonProgressAsync(string userId, Guid lessonId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.Set<AcademyLessonProgressRecord>().AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId && p.LessonId == lessonId, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task UpsertLessonProgressAsync(AcademyLessonProgress progress, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.Set<AcademyLessonProgressRecord>().FirstOrDefaultAsync(p => p.UserId == progress.UserId && p.LessonId == progress.LessonId, cancellationToken);
        if (row is null)
        {
            row = new AcademyLessonProgressRecord { UserId = progress.UserId, LessonId = progress.LessonId };
            db.Set<AcademyLessonProgressRecord>().Add(row);
        }
        row.PositionSeconds = progress.PositionSeconds;
        row.WatchedSeconds = progress.WatchedSeconds;
        row.IsCompleted = progress.IsCompleted;
        row.CompletedAtUtc = progress.CompletedAtUtc;
        row.LastWatchedAtUtc = progress.LastWatchedAtUtc;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AcademyQuiz>> GetQuizzesByCourseAsync(Guid courseId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyQuizRecord>().AsNoTracking().Where(q => q.CourseId == courseId).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<IReadOnlyList<AcademyQuiz>> GetQuizzesByLessonAsync(Guid lessonId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyQuizRecord>().AsNoTracking().Where(q => q.LessonId == lessonId).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<AcademyQuiz?> GetQuizAsync(Guid quizId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.Set<AcademyQuizRecord>().AsNoTracking().FirstOrDefaultAsync(q => q.Id == quizId, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<AcademyQuestion>> GetQuestionsAsync(Guid quizId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyQuestionRecord>().AsNoTracking().Where(q => q.QuizId == quizId).OrderBy(q => q.SortOrder).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<IReadOnlyList<AcademyQuizAttempt>> GetQuizAttemptsAsync(string userId, Guid quizId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyQuizAttemptRecord>().AsNoTracking().Where(a => a.UserId == userId && a.QuizId == quizId).OrderBy(a => a.AttemptNumber).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<IReadOnlyList<AcademyQuizAttempt>> GetQuizAttemptsForUserAsync(string userId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyQuizAttemptRecord>().AsNoTracking().Where(a => a.UserId == userId).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<int> CountQuizAttemptsAsync(string userId, Guid quizId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        return await db.Set<AcademyQuizAttemptRecord>().CountAsync(a => a.UserId == userId && a.QuizId == quizId, cancellationToken);
    }

    public async Task AddQuizAttemptAsync(AcademyQuizAttempt attempt, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        db.Set<AcademyQuizAttemptRecord>().Add(ToRecord(attempt));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> HasPointsSourceAsync(string userId, string sourceKey, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        return await db.Set<AcademyPointsLedgerRecord>().AsNoTracking().AnyAsync(p => p.UserId == userId && p.SourceKey == sourceKey, cancellationToken);
    }

    public async Task AddPointsAsync(AcademyPointsLedgerEntry entry, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        if (await db.Set<AcademyPointsLedgerRecord>().AnyAsync(p => p.UserId == entry.UserId && p.SourceKey == entry.SourceKey, cancellationToken))
            return;
        db.Set<AcademyPointsLedgerRecord>().Add(ToRecord(entry));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException) { /* unique constraint race: ignore duplicate award */ }
    }

    public async Task<IReadOnlyList<AcademyPointsLedgerEntry>> GetPointsAsync(string userId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyPointsLedgerRecord>().AsNoTracking().Where(p => p.UserId == userId).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<bool> HasMissionClaimAsync(string userId, string missionCode, string periodKey, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        return await db.Set<AcademyMissionClaimRecord>().AsNoTracking().AnyAsync(m => m.UserId == userId && m.MissionCode == missionCode && m.PeriodKey == periodKey, cancellationToken);
    }

    public async Task AddMissionClaimAsync(AcademyMissionClaim claim, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        if (await db.Set<AcademyMissionClaimRecord>().AnyAsync(m => m.UserId == claim.UserId && m.MissionCode == claim.MissionCode && m.PeriodKey == claim.PeriodKey, cancellationToken))
            throw new InvalidOperationException("Mission already claimed.");
        db.Set<AcademyMissionClaimRecord>().Add(ToRecord(claim));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AcademyMissionClaim>> GetMissionClaimsAsync(string userId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyMissionClaimRecord>().AsNoTracking().Where(m => m.UserId == userId).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task<AcademyCertificate?> GetCertificateAsync(string userId, Guid courseId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.Set<AcademyCertificateRecord>().AsNoTracking().FirstOrDefaultAsync(c => c.UserId == userId && c.CourseId == courseId, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<AcademyCertificate?> GetCertificateByCodeAsync(string code, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.Set<AcademyCertificateRecord>().AsNoTracking().FirstOrDefaultAsync(c => c.PublicCode == code, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<AcademyCertificate>> GetCertificatesAsync(string userId, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.Set<AcademyCertificateRecord>().AsNoTracking().Where(c => c.UserId == userId).OrderByDescending(c => c.IssuedAtUtc).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToList();
    }

    public async Task AddCertificateAsync(AcademyCertificate certificate, CancellationToken cancellationToken)
    {
        await using var db = factory.CreateDbContext();
        if (await db.Set<AcademyCertificateRecord>().AnyAsync(c => c.UserId == certificate.UserId && c.CourseId == certificate.CourseId, cancellationToken))
            return;
        db.Set<AcademyCertificateRecord>().Add(ToRecord(certificate));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException) { /* unique constraint race: ignore */ }
    }

    public async Task AddCourseAsync(AcademyCourse course, CancellationToken cancellationToken)
    { await using var db = factory.CreateDbContext(); db.Set<AcademyCourseRecord>().Add(ToRecord(course)); await db.SaveChangesAsync(cancellationToken); }
    public async Task UpdateCourseAsync(AcademyCourse course, CancellationToken cancellationToken)
    { await using var db = factory.CreateDbContext(); db.Set<AcademyCourseRecord>().Update(ToRecord(course)); await db.SaveChangesAsync(cancellationToken); }
    public async Task AddLessonAsync(AcademyLesson lesson, CancellationToken cancellationToken)
    { await using var db = factory.CreateDbContext(); db.Set<AcademyLessonRecord>().Add(ToRecord(lesson)); await db.SaveChangesAsync(cancellationToken); }
    public async Task UpdateLessonAsync(AcademyLesson lesson, CancellationToken cancellationToken)
    { await using var db = factory.CreateDbContext(); db.Set<AcademyLessonRecord>().Update(ToRecord(lesson)); await db.SaveChangesAsync(cancellationToken); }
    public async Task AddQuizAsync(AcademyQuiz quiz, CancellationToken cancellationToken)
    { await using var db = factory.CreateDbContext(); db.Set<AcademyQuizRecord>().Add(ToRecord(quiz)); await db.SaveChangesAsync(cancellationToken); }
    public async Task UpdateQuizAsync(AcademyQuiz quiz, CancellationToken cancellationToken)
    { await using var db = factory.CreateDbContext(); db.Set<AcademyQuizRecord>().Update(ToRecord(quiz)); await db.SaveChangesAsync(cancellationToken); }
    public async Task AddQuestionAsync(AcademyQuestion question, CancellationToken cancellationToken)
    { await using var db = factory.CreateDbContext(); db.Set<AcademyQuestionRecord>().Add(ToRecord(question)); await db.SaveChangesAsync(cancellationToken); }
    public async Task UpdateQuestionAsync(AcademyQuestion question, CancellationToken cancellationToken)
    { await using var db = factory.CreateDbContext(); db.Set<AcademyQuestionRecord>().Update(ToRecord(question)); await db.SaveChangesAsync(cancellationToken); }
    public async Task DeleteQuestionsByQuizAsync(Guid quizId, CancellationToken cancellationToken)
    { await using var db = factory.CreateDbContext(); var rows = await db.Set<AcademyQuestionRecord>().Where(q => q.QuizId == quizId).ToListAsync(cancellationToken); db.RemoveRange(rows); await db.SaveChangesAsync(cancellationToken); }
    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static AcademyCourse ToDomain(AcademyCourseRecord r) => new() { Id = r.Id, Slug = r.Slug, TitleEn = r.TitleEn, TitleEs = r.TitleEs, DescriptionEn = r.DescriptionEn, DescriptionEs = r.DescriptionEs, CoverObjectKey = r.CoverObjectKey, Level = r.Level, SortOrder = r.SortOrder, IsPublished = r.IsPublished, CreatedAtUtc = r.CreatedAtUtc, UpdatedAtUtc = r.UpdatedAtUtc };
    private static AcademyLesson ToDomain(AcademyLessonRecord r) => new() { Id = r.Id, CourseId = r.CourseId, TitleEn = r.TitleEn, TitleEs = r.TitleEs, DescriptionEn = r.DescriptionEn, DescriptionEs = r.DescriptionEs, VideoObjectKey = r.VideoObjectKey, DurationSeconds = r.DurationSeconds, SortOrder = r.SortOrder, IsPublished = r.IsPublished, CreatedAtUtc = r.CreatedAtUtc, UpdatedAtUtc = r.UpdatedAtUtc };
    private static AcademyLessonProgress ToDomain(AcademyLessonProgressRecord r) => new() { UserId = r.UserId, LessonId = r.LessonId, PositionSeconds = r.PositionSeconds, WatchedSeconds = r.WatchedSeconds, IsCompleted = r.IsCompleted, CompletedAtUtc = r.CompletedAtUtc, LastWatchedAtUtc = r.LastWatchedAtUtc };
    private static AcademyQuiz ToDomain(AcademyQuizRecord r) => new() { Id = r.Id, CourseId = r.CourseId, LessonId = r.LessonId, TitleEn = r.TitleEn, TitleEs = r.TitleEs, PassPercent = r.PassPercent, IsPublished = r.IsPublished, CreatedAtUtc = r.CreatedAtUtc, UpdatedAtUtc = r.UpdatedAtUtc };
    private static AcademyQuestion ToDomain(AcademyQuestionRecord r) => new() { Id = r.Id, QuizId = r.QuizId, TextEn = r.TextEn, TextEs = r.TextEs, OptionsJson = r.OptionsJson, CorrectOptionIndex = r.CorrectOptionIndex, ExplanationEn = r.ExplanationEn, ExplanationEs = r.ExplanationEs, SortOrder = r.SortOrder };
    private static AcademyQuizAttempt ToDomain(AcademyQuizAttemptRecord r) => new() { Id = r.Id, UserId = r.UserId, QuizId = r.QuizId, ScorePercent = r.ScorePercent, Passed = r.Passed, AttemptNumber = r.AttemptNumber, SubmittedAtUtc = r.SubmittedAtUtc };
    private static AcademyPointsLedgerEntry ToDomain(AcademyPointsLedgerRecord r) => new() { Id = r.Id, UserId = r.UserId, Points = r.Points, Reason = r.Reason, SourceKey = r.SourceKey, OccurredAtUtc = r.OccurredAtUtc };
    private static AcademyMissionClaim ToDomain(AcademyMissionClaimRecord r) => new() { Id = r.Id, UserId = r.UserId, MissionCode = r.MissionCode, PeriodKey = r.PeriodKey, ClaimedAtUtc = r.ClaimedAtUtc };
    private static AcademyCertificate ToDomain(AcademyCertificateRecord r) => new() { Id = r.Id, UserId = r.UserId, CourseId = r.CourseId, IssuedAtUtc = r.IssuedAtUtc, PublicCode = r.PublicCode };

    private static AcademyCourseRecord ToRecord(AcademyCourse v) => new() { Id = v.Id, Slug = v.Slug, TitleEn = v.TitleEn, TitleEs = v.TitleEs, DescriptionEn = v.DescriptionEn, DescriptionEs = v.DescriptionEs, CoverObjectKey = v.CoverObjectKey, Level = v.Level, SortOrder = v.SortOrder, IsPublished = v.IsPublished, CreatedAtUtc = v.CreatedAtUtc, UpdatedAtUtc = v.UpdatedAtUtc };
    private static AcademyLessonRecord ToRecord(AcademyLesson v) => new() { Id = v.Id, CourseId = v.CourseId, TitleEn = v.TitleEn, TitleEs = v.TitleEs, DescriptionEn = v.DescriptionEn, DescriptionEs = v.DescriptionEs, VideoObjectKey = v.VideoObjectKey, DurationSeconds = v.DurationSeconds, SortOrder = v.SortOrder, IsPublished = v.IsPublished, CreatedAtUtc = v.CreatedAtUtc, UpdatedAtUtc = v.UpdatedAtUtc };
    private static AcademyQuizAttemptRecord ToRecord(AcademyQuizAttempt v) => new() { Id = v.Id, UserId = v.UserId, QuizId = v.QuizId, ScorePercent = v.ScorePercent, Passed = v.Passed, AttemptNumber = v.AttemptNumber, SubmittedAtUtc = v.SubmittedAtUtc };
    private static AcademyPointsLedgerRecord ToRecord(AcademyPointsLedgerEntry v) => new() { Id = v.Id, UserId = v.UserId, Points = v.Points, Reason = v.Reason, SourceKey = v.SourceKey, OccurredAtUtc = v.OccurredAtUtc };
    private static AcademyMissionClaimRecord ToRecord(AcademyMissionClaim v) => new() { Id = v.Id, UserId = v.UserId, MissionCode = v.MissionCode, PeriodKey = v.PeriodKey, ClaimedAtUtc = v.ClaimedAtUtc };
    private static AcademyCertificateRecord ToRecord(AcademyCertificate v) => new() { Id = v.Id, UserId = v.UserId, CourseId = v.CourseId, IssuedAtUtc = v.IssuedAtUtc, PublicCode = v.PublicCode };
    private static AcademyQuizRecord ToRecord(AcademyQuiz v) => new() { Id = v.Id, CourseId = v.CourseId, LessonId = v.LessonId, TitleEn = v.TitleEn, TitleEs = v.TitleEs, PassPercent = v.PassPercent, IsPublished = v.IsPublished, CreatedAtUtc = v.CreatedAtUtc, UpdatedAtUtc = v.UpdatedAtUtc };
    private static AcademyQuestionRecord ToRecord(AcademyQuestion v) => new() { Id = v.Id, QuizId = v.QuizId, TextEn = v.TextEn, TextEs = v.TextEs, OptionsJson = v.OptionsJson, CorrectOptionIndex = v.CorrectOptionIndex, ExplanationEn = v.ExplanationEn, ExplanationEs = v.ExplanationEs, SortOrder = v.SortOrder };
}
