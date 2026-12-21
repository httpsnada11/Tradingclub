using System.Text;
using System.Text.Json;

namespace MyBackend.Modules.News.Application;

internal static class NewsCursor
{
    private sealed record Payload(long Ticks, Guid Id);

    public static string Encode(DateTimeOffset publishedAtUtc, Guid id)
    {
        var json = JsonSerializer.Serialize(new Payload(publishedAtUtc.UtcTicks, id));
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }

    public static bool TryDecode(string? cursor, out DateTimeOffset publishedAtUtc, out Guid id)
    {
        publishedAtUtc = default;
        id = default;
        if (string.IsNullOrWhiteSpace(cursor)) return false;
        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(cursor));
            var payload = JsonSerializer.Deserialize<Payload>(json);
            if (payload is null || payload.Id == Guid.Empty) return false;
            publishedAtUtc = new DateTimeOffset(payload.Ticks, TimeSpan.Zero);
            id = payload.Id;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
