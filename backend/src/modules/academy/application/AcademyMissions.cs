namespace MyBackend.Modules.Academy.Application;

public enum AcademyMissionPeriod
{
    Daily,
    AllTime
}

public sealed record AcademyMissionDefinition(
    string Code,
    AcademyMissionPeriod Period,
    int Points,
    string TitleEn,
    string TitleEs,
    string DescriptionEn,
    string DescriptionEs);

public static class AcademyMissionCatalog
{
    public static readonly IReadOnlyList<AcademyMissionDefinition> All =
    [
        new("complete-lesson-today", AcademyMissionPeriod.Daily, 5,
            "Complete 1 lesson today", "Completa 1 leccion hoy",
            "Finish any lesson today (UTC).", "Termina cualquier leccion hoy (UTC)."),
        new("complete-3-lessons-today", AcademyMissionPeriod.Daily, 15,
            "Complete 3 lessons today", "Completa 3 lecciones hoy",
            "Finish three lessons today (UTC).", "Termina tres lecciones hoy (UTC)."),
        new("pass-quiz-first-try", AcademyMissionPeriod.AllTime, 15,
            "Pass a quiz on the first try", "Aprueba un quiz al primer intento",
            "Pass any published quiz on your first attempt.", "Aprueba cualquier quiz publicado en tu primer intento."),
        new("study-5-days-streak", AcademyMissionPeriod.AllTime, 25,
            "Study 5 days in a row", "Estudia 5 dias seguidos",
            "Reach a 5-day UTC study streak.", "Alcanza una racha de estudio de 5 dias UTC.")
    ];
}
