using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MyBackend.Data;
using MyBackend.Modules.Academy.Api;
using MyBackend.Modules.Academy.Api.Admin;
using MyBackend.Modules.Academy.Api.Customer;
using MyBackend.Modules.Academy.Application;
using MyBackend.Modules.Academy.Infrastructure;
using MyBackend.Shared.Modules;

namespace MyBackend.Modules.Academy;

public static class AcademyModule
{
    public const string Id = "academy";

    public static ModuleManifest Manifest { get; } = new(
        Id,
        "/academy",
        "module.academy.name",
        "module.academy.description",
        "graduation-cap",
        ModuleLayout.AppShell,
        Order: 18,
        Enabled: true);

    public static IServiceCollection AddAcademyModule(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddOptions<AcademyOptions>();
        if (configuration is not null)
            services.Configure<AcademyOptions>(configuration.GetSection(AcademyOptions.SectionName));

        var options = new AcademyOptions();
        configuration?.GetSection(AcademyOptions.SectionName).Bind(options);

        services.AddScoped<IAcademyStore, EfAcademyStore>();
        services.AddScoped<AcademyService>();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<AcademyOptions>>().Value);
        services.AddAcademyRateLimiting(options.CertificateRateLimitPerMinute);

        var provider = options.VideoStorage.Provider?.Trim();
        if (string.Equals(provider, VideoStorageOptions.S3Provider, StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IVideoStorage>(sp =>
            {
                var o = sp.GetRequiredService<IOptions<AcademyOptions>>().Value;
                return new S3VideoStorage(o.VideoStorage, sp.GetRequiredService<ILogger<S3VideoStorage>>());
            });
        }
        else if (string.Equals(provider, VideoStorageOptions.LocalProvider, StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IVideoStorage>(sp =>
            {
                var o = sp.GetRequiredService<IOptions<AcademyOptions>>().Value;
                var env = sp.GetRequiredService<IHostEnvironment>();
                return new LocalDiskVideoStorage(o.VideoStorage, sp.GetRequiredService<ILogger<LocalDiskVideoStorage>>(), env.ContentRootPath);
            });
        }
        else
        {
            services.AddSingleton<IVideoStorage, DisabledVideoStorage>();
        }

        services.AddHostedService<AcademySeedHostedService>();
        return services;
    }

    public static IEndpointRouteBuilder MapAcademyModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerAcademyApi();
        app.MapAdminAcademyApi();
        app.MapAcademyLocalVideoApi();
        return app;
    }
}

internal sealed class AcademySeedHostedService(IServiceProvider services, IHostEnvironment env, IOptions<AcademyOptions> options, ILogger<AcademySeedHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!env.IsDevelopment() || !options.Value.SeedDevelopmentData) return;
        using var scope = services.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (await db.Set<AcademyCourseRecord>().AnyAsync(cancellationToken)) return;

        var now = DateTime.UtcNow;
        var courses = new[]
        {
            SeedCourse("trading-foundations", "Trading Foundations", "Fundamentos de trading", "Learn the core market concepts step by step.", "Aprende los conceptos basicos del mercado paso a paso.", "beginner", 1, now),
            SeedCourse("risk-and-discipline", "Risk and Discipline", "Riesgo y disciplina", "Build habits for consistent decision making.", "Construye habitos para tomar decisiones consistentes.", "intermediate", 2, now),
            SeedCourse("platform-walkthrough", "Platform Walkthrough", "Recorrido por la plataforma", "Understand the key tools available in the platform.", "Conoce las herramientas clave disponibles en la plataforma.", "beginner", 3, now)
        };
        db.Set<AcademyCourseRecord>().AddRange(courses);

        var lessons = new List<AcademyLessonRecord>();
        lessons.AddRange(SeedLessons(courses[0].Id, now, new[] {
            ("Market basics", "Bases del mercado", "What markets are and how prices move.", "Que son los mercados y como se mueven los precios."),
            ("Orders and execution", "Ordenes y ejecucion", "How orders work and what execution means.", "Como funcionan las ordenes y que significa la ejecucion."),
            ("Reading a chart", "Leer un grafico", "Simple chart reading building blocks.", "Bloques basicos para leer graficos.")
        }));
        lessons.AddRange(SeedLessons(courses[1].Id, now, new[] {
            ("Position sizing", "Tamano de posicion", "Why size matters more than being right.", "Por que el tamano importa mas que acertar."),
            ("Risk limits", "Limites de riesgo", "Set daily and per-trade limits.", "Define limites diarios y por operacion."),
            ("Trading journal", "Diario de trading", "Track decisions and improve.", "Registra decisiones y mejora."),
            ("Emotional control", "Control emocional", "Simple routines to stay disciplined.", "Rutinas simples para mantener la disciplina.")
        }));
        lessons.AddRange(SeedLessons(courses[2].Id, now, new[] {
            ("Dashboard overview", "Vista del panel", "A quick tour of the main dashboard.", "Un recorrido rapido por el panel principal."),
            ("News and calendar", "Noticias y calendario", "Where to find market context.", "Donde encontrar contexto de mercado."),
            ("Your learning path", "Tu ruta de aprendizaje", "How to use Academy and track progress.", "Como usar Academy y seguir tu progreso.")
        }));
        db.Set<AcademyLessonRecord>().AddRange(lessons);

        var quiz = new AcademyQuizRecord
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            CourseId = courses[0].Id,
            TitleEn = "Foundations check",
            TitleEs = "Comprobacion de fundamentos",
            PassPercent = 70,
            IsPublished = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Set<AcademyQuizRecord>().Add(quiz);
        db.Set<AcademyQuestionRecord>().AddRange(
            new AcademyQuestionRecord { Id = Guid.Parse("11111111-1111-1111-1111-111111111112"), QuizId = quiz.Id, SortOrder = 1, TextEn = "What moves a market price?", TextEs = "Que mueve el precio de un mercado?", OptionsJson = "[{\"en\":\"Only luck\",\"es\":\"Solo suerte\"},{\"en\":\"Buying and selling pressure\",\"es\":\"Presion de compra y venta\"},{\"en\":\"The chart color\",\"es\":\"El color del grafico\"}]", CorrectOptionIndex = 1, ExplanationEn = "Prices change when buyers and sellers agree on new levels.", ExplanationEs = "Los precios cambian cuando compradores y vendedores acuerdan nuevos niveles." },
            new AcademyQuestionRecord { Id = Guid.Parse("11111111-1111-1111-1111-111111111113"), QuizId = quiz.Id, SortOrder = 2, TextEn = "Why use a trading plan?", TextEs = "Por que usar un plan de trading?", OptionsJson = "[{\"en\":\"To make decisions consistent\",\"es\":\"Para hacer decisiones consistentes\"},{\"en\":\"To avoid all losses forever\",\"es\":\"Para evitar perdidas para siempre\"},{\"en\":\"To trade randomly\",\"es\":\"Para operar al azar\"}]", CorrectOptionIndex = 0, ExplanationEn = "A plan helps you act consistently.", ExplanationEs = "Un plan te ayuda a actuar con consistencia." }
        );

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded academy development data.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static AcademyCourseRecord SeedCourse(string slug, string en, string es, string den, string des, string level, int order, DateTime now)
        => new() { Id = Guid.NewGuid(), Slug = slug, TitleEn = en, TitleEs = es, DescriptionEn = den, DescriptionEs = des, Level = level, SortOrder = order, IsPublished = true, CreatedAtUtc = now, UpdatedAtUtc = now };

    private static IEnumerable<AcademyLessonRecord> SeedLessons(Guid courseId, DateTime now, IEnumerable<(string en, string es, string den, string des)> items)
    {
        var order = 1;
        foreach (var item in items)
        {
            yield return new AcademyLessonRecord
            {
                Id = Guid.NewGuid(),
                CourseId = courseId,
                TitleEn = item.en,
                TitleEs = item.es,
                DescriptionEn = item.den,
                DescriptionEs = item.des,
                SortOrder = order++,
                DurationSeconds = 480 + order * 120,
                IsPublished = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
        }
    }
}
