using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MyBackend.Modules.News.Application;
using MyBackend.Modules.News.Domain.Ports;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.News.Api.Customer;

public static class CustomerNewsEndpoints
{
    public static IEndpointRouteBuilder MapCustomerNewsApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/news")
            .WithTags("News (customer)")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly)
            .RequireRateLimiting(NewsRateLimit.PolicyName);

        group.MapGet("/items", GetItems).WithName("GetNewsItems");
        group.MapGet("/categories", GetCategories).WithName("GetNewsCategories");
        group.MapGet("/new-count", GetNewCount).WithName("GetNewsNewCount");
        group.MapGet("/saved", GetSaved).WithName("GetSavedNews");
        group.MapPut("/saved/{itemId:guid}", SaveItem).WithName("SaveNewsItem");
        group.MapDelete("/saved/{itemId:guid}", UnsaveItem).WithName("UnsaveNewsItem");

        return app;
    }

    private static async Task<IResult> GetItems(
        [AsParameters] FeedQuery query,
        INewsService news,
        IOptions<NewsOptions> options,
        ICurrentUser currentUser,
        CancellationToken cancellationToken)
    {
        var errors = NewsValidation.ValidateFeed(query.Q, query.Limit, query.Lang, query.Cursor);
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        var limit = Math.Clamp(query.Limit, 1, Math.Min(NewsValidation.MaxLimit, options.Value.MaxPageSize));
        var page = await news.GetFeedAsync(
            new NewsPageQuery(query.Category?.Trim().ToLowerInvariant(), query.Q?.Trim(), query.Cursor, limit, NewsValidation.NormalizeLang(query.Lang)),
            currentUser.UserId,
            cancellationToken);

        return Results.Ok(ToDto(page, options.Value));
    }

    private static async Task<IResult> GetCategories(INewsService news, CancellationToken cancellationToken)
    {
        var categories = await news.GetCategoriesAsync(cancellationToken);
        var dtos = categories.Select(c => new NewsCategoryDto(c, $"news.category.{c}")).ToList();
        return Results.Ok(dtos);
    }

    private static async Task<IResult> GetNewCount([AsParameters] NewCountQuery query, INewsService news, CancellationToken cancellationToken)
    {
        if (!NewsValidation.TryParseSince(query.Since, out var since))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["since"] = ["since must be a valid ISO-8601 timestamp."] });

        var count = await news.GetNewCountAsync(since.ToUniversalTime(), cancellationToken);
        return Results.Ok(new NewsNewCountResponse(count));
    }

    private static async Task<IResult> GetSaved(
        [AsParameters] SavedQuery query,
        INewsService news,
        IOptions<NewsOptions> options,
        ICurrentUser currentUser,
        CancellationToken cancellationToken)
    {
        var errors = NewsValidation.ValidateFeed(query.Q, query.Limit, query.Lang, query.Cursor);
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        var limit = Math.Clamp(query.Limit, 1, Math.Min(NewsValidation.MaxLimit, options.Value.MaxPageSize));
        var page = await news.GetSavedAsync(currentUser.UserId, query.Cursor, limit, NewsValidation.NormalizeLang(query.Lang), query.Q?.Trim(), cancellationToken);
        return Results.Ok(ToDto(page, options.Value));
    }

    private static async Task<IResult> SaveItem(Guid itemId, INewsService news, ICurrentUser currentUser, CancellationToken cancellationToken)
    {
        var ok = await news.SaveAsync(currentUser.UserId, itemId, cancellationToken);
        return ok ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> UnsaveItem(Guid itemId, INewsService news, ICurrentUser currentUser, CancellationToken cancellationToken)
    {
        var ok = await news.UnsaveAsync(currentUser.UserId, itemId, cancellationToken);
        return ok ? Results.NoContent() : Results.NotFound();
    }

    private static NewsFeedResponseDto ToDto(NewsFeedResponse page, NewsOptions options)
    {
        var items = page.Items.Select(i => new NewsItemResponse(
            i.Id,
            i.SourceName,
            i.SourceHandle,
            i.SourceAvatarUrl,
            i.Title,
            i.TitleEn,
            i.TitleEs,
            i.Summary,
            i.Url,
            FilterImage(i.ImageUrl, options),
            i.PublishedAtUtc,
            i.Category,
            i.Tickers,
            i.Saved)).ToList();
        return new NewsFeedResponseDto(items, page.NextCursor);
    }

    private static string? FilterImage(string? imageUrl, NewsOptions options)
    {
        if (!options.ShowImages) return null;
        if (string.IsNullOrWhiteSpace(imageUrl)) return null;
        return NewsUrl.IsSafeHttpsUrl(imageUrl) ? imageUrl : null;
    }
}
