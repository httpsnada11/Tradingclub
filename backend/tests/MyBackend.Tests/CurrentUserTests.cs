using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public class CurrentUserTests
{
    [Fact]
    public void SignIn_defaults_to_the_customer_role_and_audience()
    {
        var user = new CurrentUser();

        user.SignIn("user-1", "Jordan Avery");

        Assert.Equal(UserRoles.Customer, user.Role);
        Assert.Equal(UserAudiences.Customer, user.Audience);
        Assert.True(user.IsAuthenticated);
    }

    [Fact]
    public void SignIn_preserves_explicit_role_and_audience()
    {
        var user = new CurrentUser();

        user.SignIn("admin-1", "Ops User", UserRoles.Admin, UserAudiences.Admin);

        Assert.Equal(UserRoles.Admin, user.Role);
        Assert.Equal(UserAudiences.Admin, user.Audience);
    }

    [Fact]
    public void SignIn_defaults_audience_to_the_role_when_omitted()
    {
        var user = new CurrentUser();

        user.SignIn("admin-1", "Ops User", UserRoles.Admin);

        Assert.Equal(UserAudiences.Admin, user.Audience);
    }

    [Fact]
    public void SignIn_falls_back_to_customer_when_role_is_blank()
    {
        var user = new CurrentUser();

        user.SignIn("user-1", "Jordan Avery", "  ");

        Assert.Equal(UserRoles.Customer, user.Role);
        Assert.Equal(UserAudiences.Customer, user.Audience);
    }
}
