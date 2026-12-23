using System.Text.Json;
using Microsoft.Extensions.Options;
using MyBackend.Modules.Calendar.Application;

namespace MyBackend.Modules.Calendar.Api.Ingest;

public static class CalendarIngestEndpoints
{
    public static IEndpointRouteBuilder MapCalendarIngestApi(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/calendar/ingest")
            .WithTags("Calendar (ingest)")
            .RequireRateLimiting(CalendarIngestRateLimit.PolicyName);

        group.MapPost("", Ingest)
            .WithName("IngestCalendarEvents")
            .Accepts<CalendarIngestRequest>("application/json");

        return app;
    }

    private static async Task<IResult> Ingest(
        HttpContext context,
        ICalendarIngestService ingest,
        IOptions<CalendarOptions> calendarOptions,
        CancellationToken cancellationToken)
    {
        CalendarIngestRequest? request;
        try
        {
            request = await JsonSerializer.DeserializeAsync<CalendarIngestRequest>(
                context.Request.Body,
                JsonOptions,
                cancellationToken);
        }
        catch (JsonException)
        {
            return Results.Problem(
                title: "Invalid JSON body.",
                detail: "The request body must be valid JSON matching the calendar ingest contract.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request?.Events is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["events"] = ["events is required and may be empty."],
            });
        }

        var maxBatchSize = Math.Max(1, calendarOptions.Value.Ingest.MaxBatchSize);
        if (request.Events.Count > maxBatchSize)
        {
            return Results.Problem(
                title: "Calendar batch is too large.",
                detail: $"A batch may contain at most {maxBatchSize} events.",
                statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        var inputs = request.Events
            .Select(item => item.ToInput(request.LastChangeId))
            .ToList();

        var result = await ingest.IngestAsync(inputs, request.LastChangeId, request.TerminalConnected, cancellationToken);
        return Results.Ok(CalendarIngestResponse.From(result));
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}
