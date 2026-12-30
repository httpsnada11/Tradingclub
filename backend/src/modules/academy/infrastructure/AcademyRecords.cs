namespace MyBackend.Modules.Academy.Infrastructure;

public sealed class AcademyCourseRecord
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string TitleEs { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public string DescriptionEs { get; set; } = string.Empty;
    public string? CoverObjectKey { get; set; }
    public string Level { get; set; } = "beginner";
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class AcademyLessonRecord
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string TitleEs { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public string DescriptionEs { get; set; } = string.Empty;
    public string? VideoObjectKey { get; set; }
    public int DurationSeconds { get; set; }
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class AcademyLessonProgressRecord
{
    public string UserId { get; set; } = string.Empty;
    public Guid LessonId { get; set; }
    public int PositionSeconds { get; set; }
    public int WatchedSeconds { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime LastWatchedAtUtc { get; set; }
}

public sealed class AcademyQuizRecord
{
    public Guid Id { get; set; }
    public Guid? CourseId { get; set; }
    public Guid? LessonId { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string TitleEs { get; set; } = string.Empty;
    public int PassPercent { get; set; }
    public bool IsPublished { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class AcademyQuestionRecord
{
    public Guid Id { get; set; }
    public Guid QuizId { get; set; }
    public string TextEn { get; set; } = string.Empty;
    public string TextEs { get; set; } = string.Empty;
    public string OptionsJson { get; set; } = "[]";
    public int CorrectOptionIndex { get; set; }
    public string? ExplanationEn { get; set; }
    public string? ExplanationEs { get; set; }
    public int SortOrder { get; set; }
}

public sealed class AcademyQuizAttemptRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid QuizId { get; set; }
    public int ScorePercent { get; set; }
    public bool Passed { get; set; }
    public int AttemptNumber { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
}

public sealed class AcademyPointsLedgerRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int Points { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string SourceKey { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; }
}

public sealed class AcademyMissionClaimRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string MissionCode { get; set; } = string.Empty;
    public string PeriodKey { get; set; } = string.Empty;
    public DateTime ClaimedAtUtc { get; set; }
}

public sealed class AcademyCertificateRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid CourseId { get; set; }
    public DateTime IssuedAtUtc { get; set; }
    public string PublicCode { get; set; } = string.Empty;
}
