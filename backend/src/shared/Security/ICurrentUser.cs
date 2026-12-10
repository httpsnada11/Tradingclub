namespace MyBackend.Shared.Security;

public static class UserRoles
{
    public const string Customer = "customer";
    public const string Admin = "admin";
}

public static class UserAudiences
{
    public const string Customer = "customer";
    public const string Admin = "admin";
}

public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    string UserId { get; }
    string DisplayName { get; }
    string FirstName { get; }
    string Role { get; }
    string Audience { get; }
}

/// <summary>
/// Scoped, mutable representation of the caller. The auth middleware signs the
/// user in; application code only reads it.
/// </summary>
public sealed class CurrentUser : ICurrentUser
{
    public bool IsAuthenticated { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string Role { get; private set; } = UserRoles.Customer;
    public string Audience { get; private set; } = UserAudiences.Customer;

    public string FirstName
    {
        get
        {
            var name = DisplayName.Trim();
            if (name.Length == 0)
            {
                return "Trader";
            }

            var space = name.IndexOf(' ');
            return space > 0 ? name[..space] : name;
        }
    }

    public void SignIn(
        string userId,
        string displayName,
        string role = UserRoles.Customer,
        string? audience = null)
    {
        UserId = userId;
        DisplayName = displayName;
        Role = string.IsNullOrWhiteSpace(role) ? UserRoles.Customer : role.Trim();
        Audience = string.IsNullOrWhiteSpace(audience) ? Role : audience.Trim();
        IsAuthenticated = true;
    }
}
