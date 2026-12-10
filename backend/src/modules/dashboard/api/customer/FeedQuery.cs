namespace MyBackend.Modules.Dashboard.Api.Customer;

/// <summary>
/// Bound from the query string. Validation happens explicitly in the endpoint so
/// the API returns consistent RFC 7807 problem details.
/// </summary>
public sealed record FeedQuery(int Page = 1, int PageSize = 10);

