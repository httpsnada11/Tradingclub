using MyBackend.Modules.Academy.Domain;

namespace MyBackend.Modules.Academy.Application;

public sealed record CourseProgressSnapshot(int CompletedLessons, int TotalLessons, bool IsCompleted);

public sealed class AcademyNotFoundException : Exception { }
public sealed class AcademyValidationException : Exception
{
    public AcademyValidationException(string message) : base(message) { }
}

public interface IAcademyStore
{
    Task<IReadOnlyList<AcademyCourse>> GetPublishedCoursesAsync(CancellationToken cancellationToken);
    Task<AcademyCourse?> GetCourseBySlugAsync(string slug, CancellationToken cancellationToken);
    Task<AcademyCourse?> GetCourseByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyCourse>> GetAllCoursesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyLesson>> GetPublishedLessonsByCourseAsync(Guid courseId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyLesson>> GetLessonsByCourseAsync(Guid courseId, CancellationToken cancellationToken);
    Task<AcademyLesson?> GetLessonAsync(Guid lessonId, CancellationToken cancellationToken);
    Task<AcademyLesson?> GetPublishedLessonAsync(Guid lessonId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyLessonProgress>> GetProgressForUserAsync(string userId, IEnumerable<Guid> lessonIds, CancellationToken cancellationToken);
    Task<AcademyLessonProgress?> GetLessonProgressAsync(string userId, Guid lessonId, CancellationToken cancellationToken);
    Task UpsertLessonProgressAsync(AcademyLessonProgress progress, CancellationToken cancellationToken);

    Task<IReadOnlyList<AcademyQuiz>> GetQuizzesByCourseAsync(Guid courseId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyQuiz>> GetQuizzesByLessonAsync(Guid lessonId, CancellationToken cancellationToken);
    Task<AcademyQuiz?> GetQuizAsync(Guid quizId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyQuestion>> GetQuestionsAsync(Guid quizId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyQuizAttempt>> GetQuizAttemptsAsync(string userId, Guid quizId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyQuizAttempt>> GetQuizAttemptsForUserAsync(string userId, CancellationToken cancellationToken);
    Task<int> CountQuizAttemptsAsync(string userId, Guid quizId, CancellationToken cancellationToken);
    Task AddQuizAttemptAsync(AcademyQuizAttempt attempt, CancellationToken cancellationToken);

    Task<bool> HasPointsSourceAsync(string userId, string sourceKey, CancellationToken cancellationToken);
    Task AddPointsAsync(AcademyPointsLedgerEntry entry, CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyPointsLedgerEntry>> GetPointsAsync(string userId, CancellationToken cancellationToken);

    Task<bool> HasMissionClaimAsync(string userId, string missionCode, string periodKey, CancellationToken cancellationToken);
    Task AddMissionClaimAsync(AcademyMissionClaim claim, CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyMissionClaim>> GetMissionClaimsAsync(string userId, CancellationToken cancellationToken);

    Task<AcademyCertificate?> GetCertificateAsync(string userId, Guid courseId, CancellationToken cancellationToken);
    Task<AcademyCertificate?> GetCertificateByCodeAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<AcademyCertificate>> GetCertificatesAsync(string userId, CancellationToken cancellationToken);
    Task AddCertificateAsync(AcademyCertificate certificate, CancellationToken cancellationToken);

    Task AddCourseAsync(AcademyCourse course, CancellationToken cancellationToken);
    Task UpdateCourseAsync(AcademyCourse course, CancellationToken cancellationToken);
    Task AddLessonAsync(AcademyLesson lesson, CancellationToken cancellationToken);
    Task UpdateLessonAsync(AcademyLesson lesson, CancellationToken cancellationToken);
    Task AddQuizAsync(AcademyQuiz quiz, CancellationToken cancellationToken);
    Task UpdateQuizAsync(AcademyQuiz quiz, CancellationToken cancellationToken);
    Task AddQuestionAsync(AcademyQuestion question, CancellationToken cancellationToken);
    Task UpdateQuestionAsync(AcademyQuestion question, CancellationToken cancellationToken);
    Task<AcademyQuestion?> GetQuestionAsync(Guid id, CancellationToken cancellationToken);
    Task DeleteQuestionAsync(Guid id, CancellationToken cancellationToken);
    Task DeleteQuestionsByQuizAsync(Guid quizId, CancellationToken cancellationToken);
    Task DeleteLessonAsync(Guid id, CancellationToken cancellationToken);
    Task DeleteCourseAsync(Guid id, CancellationToken cancellationToken);
    Task ReorderCoursesAsync(IReadOnlyList<Guid> orderedIds, CancellationToken cancellationToken);
    Task ReorderLessonsAsync(Guid courseId, IReadOnlyList<Guid> orderedIds, CancellationToken cancellationToken);
    Task<bool> HasLessonLearnerActivityAsync(Guid lessonId, CancellationToken cancellationToken);
    Task<bool> HasCourseLearnerActivityAsync(Guid courseId, CancellationToken cancellationToken);
    Task<string?> GetUserFullNameAsync(string userId, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
