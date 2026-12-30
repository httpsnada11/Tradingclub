namespace MyBackend.Modules.Academy;

public sealed class AcademyOptions
{
    public const string SectionName = "Academy";

    public int DailyGoalPoints { get; set; } = 30;
    public int LessonPoints { get; set; } = 10;
    public int QuizPassPoints { get; set; } = 20;
    public bool SeedDevelopmentData { get; set; } = true;
    public int CertificateRateLimitPerMinute { get; set; } = 30;
    public string PublicWebBaseUrl { get; set; } = "http://localhost:4200";

    public VideoStorageOptions VideoStorage { get; set; } = new();
}

public sealed class VideoStorageOptions
{
    public const string LocalProvider = "LocalDisk";
    public const string S3Provider = "S3Compatible";
    public const string MockProvider = "Mock";

    public string Provider { get; set; } = MockProvider;
    public string LocalRoot { get; set; } = ".academy-media";
    public string PlaybackTokenKey { get; set; } = "DEV_ONLY_ACADEMY_PLAYBACK_TOKEN_KEY_CHANGE_ME_32";
    public int PlaybackUrlTtlSeconds { get; set; } = 300;
    public int UploadUrlTtlSeconds { get; set; } = 900;
    public long MaxUploadBytes { get; set; } = 524288000;

    public string Endpoint { get; set; } = string.Empty;
    public string Bucket { get; set; } = string.Empty;
    public string Region { get; set; } = "us-east-1";
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public bool ForcePathStyle { get; set; } = true;
    public string PublicBaseUrl { get; set; } = string.Empty;
}
