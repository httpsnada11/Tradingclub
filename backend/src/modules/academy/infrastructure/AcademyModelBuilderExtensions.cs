using Microsoft.EntityFrameworkCore;
using MyBackend.Models;

namespace MyBackend.Modules.Academy.Infrastructure;

public static class AcademyModelBuilderExtensions
{
    public static ModelBuilder ApplyAcademyStorage(this ModelBuilder modelBuilder)
    {
        var course = modelBuilder.Entity<AcademyCourseRecord>();
        course.ToTable("academy_courses");
        course.HasKey(x => x.Id);
        course.Property(x => x.Id).HasColumnName("id");
        course.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(160).IsRequired();
        course.Property(x => x.TitleEn).HasColumnName("title_en").HasMaxLength(200).IsRequired();
        course.Property(x => x.TitleEs).HasColumnName("title_es").HasMaxLength(200).IsRequired();
        course.Property(x => x.DescriptionEn).HasColumnName("description_en").HasMaxLength(4000).IsRequired();
        course.Property(x => x.DescriptionEs).HasColumnName("description_es").HasMaxLength(4000).IsRequired();
        course.Property(x => x.CoverObjectKey).HasColumnName("cover_object_key").HasMaxLength(500);
        course.Property(x => x.Level).HasColumnName("level").HasMaxLength(20).IsRequired();
        course.Property(x => x.SortOrder).HasColumnName("sort_order");
        course.Property(x => x.IsPublished).HasColumnName("is_published");
        course.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        course.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        course.HasIndex(x => x.Slug).IsUnique();

        var lesson = modelBuilder.Entity<AcademyLessonRecord>();
        lesson.ToTable("academy_lessons");
        lesson.HasKey(x => x.Id);
        lesson.Property(x => x.Id).HasColumnName("id");
        lesson.Property(x => x.CourseId).HasColumnName("course_id");
        lesson.Property(x => x.TitleEn).HasColumnName("title_en").HasMaxLength(200).IsRequired();
        lesson.Property(x => x.TitleEs).HasColumnName("title_es").HasMaxLength(200).IsRequired();
        lesson.Property(x => x.DescriptionEn).HasColumnName("description_en").HasMaxLength(8000).IsRequired();
        lesson.Property(x => x.DescriptionEs).HasColumnName("description_es").HasMaxLength(8000).IsRequired();
        lesson.Property(x => x.VideoObjectKey).HasColumnName("video_object_key").HasMaxLength(500);
        lesson.Property(x => x.DurationSeconds).HasColumnName("duration_seconds");
        lesson.Property(x => x.SortOrder).HasColumnName("sort_order");
        lesson.Property(x => x.IsPublished).HasColumnName("is_published");
        lesson.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        lesson.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        lesson.HasIndex(x => new { x.CourseId, x.SortOrder });
        lesson.HasOne<AcademyCourseRecord>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Cascade);

        var progress = modelBuilder.Entity<AcademyLessonProgressRecord>();
        progress.ToTable("academy_lesson_progress");
        progress.HasKey(x => new { x.UserId, x.LessonId });
        progress.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100);
        progress.Property(x => x.LessonId).HasColumnName("lesson_id");
        progress.Property(x => x.PositionSeconds).HasColumnName("position_seconds");
        progress.Property(x => x.WatchedSeconds).HasColumnName("watched_seconds");
        progress.Property(x => x.IsCompleted).HasColumnName("is_completed");
        progress.Property(x => x.CompletedAtUtc).HasColumnName("completed_at_utc");
        progress.Property(x => x.LastWatchedAtUtc).HasColumnName("last_watched_at_utc");
        progress.HasIndex(x => x.UserId);
        progress.HasOne<AcademyLessonRecord>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Cascade);

        var quiz = modelBuilder.Entity<AcademyQuizRecord>();
        quiz.ToTable("academy_quizzes");
        quiz.HasKey(x => x.Id);
        quiz.Property(x => x.Id).HasColumnName("id");
        quiz.Property(x => x.CourseId).HasColumnName("course_id");
        quiz.Property(x => x.LessonId).HasColumnName("lesson_id");
        quiz.Property(x => x.TitleEn).HasColumnName("title_en").HasMaxLength(200).IsRequired();
        quiz.Property(x => x.TitleEs).HasColumnName("title_es").HasMaxLength(200).IsRequired();
        quiz.Property(x => x.PassPercent).HasColumnName("pass_percent");
        quiz.Property(x => x.IsPublished).HasColumnName("is_published");
        quiz.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        quiz.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        quiz.HasIndex(x => x.CourseId);
        quiz.HasIndex(x => x.LessonId);

        var question = modelBuilder.Entity<AcademyQuestionRecord>();
        question.ToTable("academy_questions");
        question.HasKey(x => x.Id);
        question.Property(x => x.Id).HasColumnName("id");
        question.Property(x => x.QuizId).HasColumnName("quiz_id");
        question.Property(x => x.TextEn).HasColumnName("text_en").HasMaxLength(1000).IsRequired();
        question.Property(x => x.TextEs).HasColumnName("text_es").HasMaxLength(1000).IsRequired();
        question.Property(x => x.OptionsJson).HasColumnName("options_json").HasColumnType("jsonb").IsRequired();
        question.Property(x => x.CorrectOptionIndex).HasColumnName("correct_option_index");
        question.Property(x => x.ExplanationEn).HasColumnName("explanation_en").HasMaxLength(2000);
        question.Property(x => x.ExplanationEs).HasColumnName("explanation_es").HasMaxLength(2000);
        question.Property(x => x.SortOrder).HasColumnName("sort_order");
        question.HasIndex(x => new { x.QuizId, x.SortOrder });
        question.HasOne<AcademyQuizRecord>().WithMany().HasForeignKey(x => x.QuizId).OnDelete(DeleteBehavior.Cascade);

        var attempt = modelBuilder.Entity<AcademyQuizAttemptRecord>();
        attempt.ToTable("academy_quiz_attempts");
        attempt.HasKey(x => x.Id);
        attempt.Property(x => x.Id).HasColumnName("id");
        attempt.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
        attempt.Property(x => x.QuizId).HasColumnName("quiz_id");
        attempt.Property(x => x.ScorePercent).HasColumnName("score_percent");
        attempt.Property(x => x.Passed).HasColumnName("passed");
        attempt.Property(x => x.AttemptNumber).HasColumnName("attempt_number");
        attempt.Property(x => x.SubmittedAtUtc).HasColumnName("submitted_at_utc");
        attempt.HasIndex(x => new { x.UserId, x.QuizId, x.AttemptNumber });

        var points = modelBuilder.Entity<AcademyPointsLedgerRecord>();
        points.ToTable("academy_points_ledger");
        points.HasKey(x => x.Id);
        points.Property(x => x.Id).HasColumnName("id");
        points.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
        points.Property(x => x.Points).HasColumnName("points");
        points.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(100).IsRequired();
        points.Property(x => x.SourceKey).HasColumnName("source_key").HasMaxLength(200).IsRequired();
        points.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
        points.HasIndex(x => new { x.UserId, x.SourceKey }).IsUnique();
        points.HasIndex(x => new { x.UserId, x.OccurredAtUtc });

        var claim = modelBuilder.Entity<AcademyMissionClaimRecord>();
        claim.ToTable("academy_mission_claims");
        claim.HasKey(x => x.Id);
        claim.Property(x => x.Id).HasColumnName("id");
        claim.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
        claim.Property(x => x.MissionCode).HasColumnName("mission_code").HasMaxLength(100).IsRequired();
        claim.Property(x => x.PeriodKey).HasColumnName("period_key").HasMaxLength(40).IsRequired();
        claim.Property(x => x.ClaimedAtUtc).HasColumnName("claimed_at_utc");
        claim.HasIndex(x => new { x.UserId, x.MissionCode, x.PeriodKey }).IsUnique();

        var cert = modelBuilder.Entity<AcademyCertificateRecord>();
        cert.ToTable("academy_certificates");
        cert.HasKey(x => x.Id);
        cert.Property(x => x.Id).HasColumnName("id");
        cert.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
        cert.Property(x => x.CourseId).HasColumnName("course_id");
        cert.Property(x => x.IssuedAtUtc).HasColumnName("issued_at_utc");
        cert.Property(x => x.PublicCode).HasColumnName("public_code").HasMaxLength(40).IsRequired();
        cert.HasIndex(x => x.PublicCode).IsUnique();
        cert.HasIndex(x => new { x.UserId, x.CourseId }).IsUnique();
        cert.HasOne<AcademyCourseRecord>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Cascade);

        return modelBuilder;
    }
}
