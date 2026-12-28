using System.Text.Json.Serialization;

namespace MyBackend.Modules.Zoom.Domain;

public sealed record ZoomMeetingCreateRequest(
    [property: JsonPropertyName("topic")] string Topic,
    [property: JsonPropertyName("type")] int Type = 2,
    [property: JsonPropertyName("start_time")] string? StartTime = null,
    [property: JsonPropertyName("duration")] int Duration = 60,
    [property: JsonPropertyName("timezone")] string? Timezone = null,
    [property: JsonPropertyName("agenda")] string? Agenda = null);

public sealed record ZoomMeetingUpdateRequest
{
    [JsonPropertyName("topic")]
    public string? Topic { get; init; }

    [JsonPropertyName("type")]
    public int? Type { get; init; }

    [JsonPropertyName("start_time")]
    public string? StartTime { get; init; }

    [JsonPropertyName("duration")]
    public int? Duration { get; init; }

    [JsonPropertyName("timezone")]
    public string? Timezone { get; init; }

    [JsonPropertyName("agenda")]
    public string? Agenda { get; init; }

    [JsonIgnore]
    public bool HasValues =>
        Topic is not null
        || Type.HasValue
        || StartTime is not null
        || Duration.HasValue
        || Timezone is not null
        || Agenda is not null;
}

public sealed record ZoomMeetingDetails(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("uuid")] string? Uuid,
    [property: JsonPropertyName("topic")] string Topic,
    [property: JsonPropertyName("type")] int Type,
    [property: JsonPropertyName("start_time")] string? StartTime,
    [property: JsonPropertyName("duration")] int Duration,
    [property: JsonPropertyName("timezone")] string? Timezone,
    [property: JsonPropertyName("agenda")] string? Agenda,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("host_id")] string? HostId,
    [property: JsonPropertyName("created_at")] string? CreatedAtUtc,
    [property: JsonPropertyName("join_url")] string? JoinUrl,
    [property: JsonPropertyName("start_url")] string? StartUrl,
    [property: JsonPropertyName("password")] string? Password,
    [property: JsonPropertyName("encrypted_password")] string? EncryptedPassword);
