using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using MyBackend.Startup;
using Xunit;

namespace MyBackend.Tests;

public sealed class StartupConfigurationGuardTests
{
    private const string CalendarKey = "calendar-ingest-secret";
    private const string FinnhubKey = "finnhub-secret";
    private const string DatabasePassword = "db-secret";
    private const string JwtKey = "PRODUCTION_TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM";
    private const string SeedAdminPassword = "S3cure-Admin-Pass!";

    [Fact]
    public void Production_rejects_mock_calendar_provider()
    {
        var settings = ValidProductionSettings();
        settings["Calendar:Provider"] = "Mock";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Calendar:Provider", exception.Message);
    }

    [Fact]
    public void Production_rejects_mock_news_provider()
    {
        var settings = ValidProductionSettings();
        settings["News:Provider"] = "Mock";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("News:Provider", exception.Message);
    }

    [Fact]
    public void Production_rejects_mock_provider_from_any_other_module()
    {
        var settings = ValidProductionSettings();
        settings["MarketData:Provider"] = "Mock";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("MarketData:Provider", exception.Message);
    }

    [Fact]
    public void Production_rejects_missing_provider_setting()
    {
        var settings = ValidProductionSettings();
        settings.Remove("Calendar:Provider");

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Calendar:Provider", exception.Message);
    }

    [Fact]
    public void Production_rejects_empty_news_finnhub_api_key()
    {
        var settings = ValidProductionSettings();
        settings["News:Finnhub:ApiKey"] = "";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("News:Finnhub:ApiKey", exception.Message);
    }

    [Fact]
    public void Production_rejects_empty_calendar_ingest_api_key()
    {
        var settings = ValidProductionSettings();
        settings["Calendar:Ingest:ApiKey"] = "   ";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Calendar:Ingest:ApiKey", exception.Message);
        Assert.Contains("MetaQuotes", exception.Message);
        Assert.DoesNotContain(CalendarKey, exception.Message);
    }

    [Fact]
    public void Production_rejects_missing_calendar_ingest_api_key_when_metaquotes()
    {
        var settings = ValidProductionSettings();
        settings.Remove("Calendar:Ingest:ApiKey");

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Calendar:Ingest:ApiKey", exception.Message);
    }

    [Fact]
    public void Production_allows_missing_calendar_ingest_api_key_when_not_metaquotes()
    {
        var settings = ValidProductionSettings();
        settings["Calendar:Provider"] = "SomeOtherProvider";
        settings.Remove("Calendar:Ingest:ApiKey");
        settings.Remove("Calendar:ServerTimeZone");

        StartupConfigurationGuard.Validate(Config(settings), Env("Production"));
    }

    [Fact]
    public void Production_rejects_missing_server_timezone_when_metaquotes()
    {
        var settings = ValidProductionSettings();
        settings.Remove("Calendar:ServerTimeZone");

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Calendar:ServerTimeZone", exception.Message);
    }

    [Fact]
    public void Production_rejects_invalid_server_timezone_when_metaquotes()
    {
        var settings = ValidProductionSettings();
        settings["Calendar:ServerTimeZone"] = "Not/A-Real-Timezone";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Calendar:ServerTimeZone", exception.Message);
    }

    [Fact]
    public void Production_rejects_missing_connection_string()
    {
        var settings = ValidProductionSettings();
        settings.Remove("ConnectionStrings:DefaultConnection");

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("ConnectionStrings:DefaultConnection", exception.Message);
    }

    [Fact]
    public void Production_rejects_empty_connection_string()
    {
        var settings = ValidProductionSettings();
        settings["ConnectionStrings:DefaultConnection"] = "";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("ConnectionStrings:DefaultConnection", exception.Message);
    }

    [Fact]
    public void Staging_rejects_mock_provider()
    {
        var settings = ValidProductionSettings();
        settings["News:Provider"] = "Mock";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Staging")));

        Assert.Contains("News:Provider", exception.Message);
    }

    [Fact]
    public void Production_rejects_connection_string_with_default_password()
    {
        var settings = ValidProductionSettings();
        settings["ConnectionStrings:DefaultConnection"] =
            "Host=db;Database=tradingclub;Username=app;Password=password";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("ConnectionStrings:DefaultConnection", exception.Message);
    }

    [Fact]
    public void Production_rejects_connection_string_with_your_placeholder()
    {
        var settings = ValidProductionSettings();
        settings["ConnectionStrings:DefaultConnection"] =
            "Host=db;Database=tradingclub;Username=app;Password=YOUR_DB_PASSWORD";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("ConnectionStrings:DefaultConnection", exception.Message);
    }

    [Fact]
    public void Production_rejects_empty_jwt_key()
    {
        var settings = ValidProductionSettings();
        settings["Jwt:Key"] = "";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Jwt:Key", exception.Message);
    }

    [Fact]
    public void Production_rejects_default_jwt_key()
    {
        var settings = ValidProductionSettings();
        settings["Jwt:Key"] = "CHANGE_ME_TESTNET_SECRET_KEY_32_CHARS_MIN";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Jwt:Key", exception.Message);
    }

    [Fact]
    public void Production_rejects_default_seed_admin_password()
    {
        var settings = ValidProductionSettings();
        settings["SeedAdmin:Password"] = "Admin12345!";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("SeedAdmin:Password", exception.Message);
    }

    [Fact]
    public void Staging_rejects_default_seed_admin_password()
    {
        var settings = ValidProductionSettings();
        settings["SeedAdmin:Password"] = "Admin12345!";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Staging")));

        Assert.Contains("SeedAdmin:Password", exception.Message);
    }

    [Theory]
    [InlineData("Production", false)]
    [InlineData("Staging", true)]
    [InlineData("Development", true)]
    [InlineData("Testing", false)]
    public void Seed_admin_is_only_created_outside_production_and_testing(
        string environmentName,
        bool expected)
    {
        Assert.Equal(expected, SeedAdminPolicy.ShouldSeed(Env(environmentName)));
    }

    [Fact]
    public void Production_accepts_real_providers_and_required_keys()
    {
        StartupConfigurationGuard.Validate(Config(ValidProductionSettings()), Env("Production"));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void Development_and_testing_keep_mock_as_default(string environmentName)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Calendar:Provider"] = "Mock",
            ["News:Provider"] = "Mock"
        };

        StartupConfigurationGuard.Validate(Config(settings), Env(environmentName));
    }

    [Fact]
    public void Production_allows_default_or_mock_academy_video_storage_provider()
    {
        var settings = ValidProductionSettings();
        StartupConfigurationGuard.Validate(Config(settings), Env("Production"));

        settings["Academy:VideoStorage:Provider"] = "Mock";
        StartupConfigurationGuard.Validate(Config(settings), Env("Production"));

        settings["Academy:VideoStorage:Provider"] = "";
        StartupConfigurationGuard.Validate(Config(settings), Env("Staging"));
    }

    [Fact]
    public void Production_requires_s3_settings_when_academy_video_storage_is_s3()
    {
        var settings = ValidProductionSettings();
        settings["Academy:VideoStorage:Provider"] = "S3Compatible";

        var missingAll = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));
        Assert.Contains("Academy:VideoStorage:Endpoint", missingAll.Message);
        Assert.Contains("Academy:VideoStorage:Bucket", missingAll.Message);
        Assert.Contains("Academy:VideoStorage:Region", missingAll.Message);
        Assert.Contains("Academy:VideoStorage:AccessKey", missingAll.Message);
        Assert.Contains("Academy:VideoStorage:SecretKey", missingAll.Message);

        settings["Academy:VideoStorage:Endpoint"] = "https://s3.example.test";
        settings["Academy:VideoStorage:Bucket"] = "academy-media";
        settings["Academy:VideoStorage:Region"] = "us-east-1";
        settings["Academy:VideoStorage:AccessKey"] = "test-access";
        settings["Academy:VideoStorage:SecretKey"] = "test-secret";
        StartupConfigurationGuard.Validate(Config(settings), Env("Production"));

        settings.Remove("Academy:VideoStorage:Region");
        var missingRegion = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));
        Assert.Contains("Academy:VideoStorage:Region", missingRegion.Message);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Production_and_staging_reject_local_academy_video_storage(string environmentName)
    {
        var settings = ValidProductionSettings();
        settings["Academy:VideoStorage:Provider"] = "LocalDisk";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env(environmentName)));

        Assert.Contains("Academy:VideoStorage:Provider", exception.Message);
        Assert.Contains("LocalDisk", exception.Message);
    }

    [Fact]
    public void Error_message_never_contains_setting_values()
    {
        var settings = ValidProductionSettings();
        settings["Calendar:Provider"] = "Mock";
        settings["ConnectionStrings:DefaultConnection"] =
            "Host=db;Database=tradingclub;Username=app;Password=password";
        settings["Jwt:Key"] = "CHANGE_ME_TESTNET_SECRET_KEY_32_CHARS_MIN";
        settings["SeedAdmin:Password"] = "Admin12345!";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Calendar:Provider", exception.Message);
        Assert.Contains("ConnectionStrings:DefaultConnection", exception.Message);
        Assert.Contains("Jwt:Key", exception.Message);
        Assert.Contains("SeedAdmin:Password", exception.Message);
        Assert.DoesNotContain(CalendarKey, exception.Message);
        Assert.DoesNotContain(FinnhubKey, exception.Message);
        Assert.DoesNotContain(DatabasePassword, exception.Message);
        Assert.DoesNotContain("CHANGE_ME", exception.Message);
        Assert.DoesNotContain("Admin12345!", exception.Message);
        Assert.DoesNotContain("YOUR_", exception.Message);
        Assert.DoesNotContain("Password=password", exception.Message);
    }

    [Fact]
    public void Production_rejects_missing_server_timezone_shift_when_metaquotes()
    {
        var settings = ValidProductionSettings();
        settings.Remove("Calendar:ServerTimeZoneShiftHours");

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Calendar:ServerTimeZoneShiftHours", exception.Message);
    }

    [Fact]
    public void Production_rejects_invalid_server_timezone_shift_when_metaquotes()
    {
        var settings = ValidProductionSettings();
        settings["Calendar:ServerTimeZoneShiftHours"] = "abc";

        var exception = Assert.Throws<InvalidOperationException>(
            () => StartupConfigurationGuard.Validate(Config(settings), Env("Production")));

        Assert.Contains("Calendar:ServerTimeZoneShiftHours", exception.Message);
    }

    private static Dictionary<string, string?> ValidProductionSettings() => new()
    {
        ["Calendar:Provider"] = "MetaQuotes",
        ["Calendar:ServerTimeZone"] = "America/New_York",
        ["Calendar:ServerTimeZoneShiftHours"] = "7",
        ["News:Provider"] = "Finnhub",
        ["Calendar:Ingest:ApiKey"] = CalendarKey,
        ["News:Finnhub:ApiKey"] = FinnhubKey,
        ["Jwt:Key"] = JwtKey,
        ["SeedAdmin:Password"] = SeedAdminPassword,
        ["ConnectionStrings:DefaultConnection"] =
            $"Host=db;Database=tradingclub;Username=app;Password={DatabasePassword}"
    };

    private static IConfiguration Config(Dictionary<string, string?> settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

    private static IHostEnvironment Env(string environmentName) => new TestHostEnvironment(environmentName);

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "MyBackend.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
