namespace MyBackend.Modules.News.Api.Customer;

public sealed record NewsCategoryDto(string Id, string LabelKey);

public sealed record NewsItemResponse(
    string Id,
    string SourceName,
    string SourceHandle,
    string? SourceAvatarUrl,
    string Title,
    string TitleEn,
    string? TitleEs,
    string? Summary,
    string Url,
    string? ImageUrl,
    DateTimeOffset PublishedAtUtc,
    string Category,
    IReadOnlyList<string> Tickers,
    bool Saved);

public sealed record NewsFeedResponseDto(IReadOnlyList<NewsItemResponse> Items, string? NextCursor);

public sealed record NewsNewCountResponse(int Count);

public sealed record FeedQuery(string? Category, string? Q, string? Cursor, int Limit = 20, string Lang = "en");
public sealed record NewCountQuery(string? Since);
public sealed record SavedQuery(string? Cursor, int Limit = 20, string Lang = "en", string? Q = null);
