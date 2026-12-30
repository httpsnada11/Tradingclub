using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace MyBackend.Startup;

public static class StartupConfigurationGuard
{
    private const string ProviderKeySuffix = ":Provider";
    private const string MockProvider = "Mock";
    private const string ConnectionStringPasswordPlaceholder = "Password=password";
    private const string ConnectionStringGenericPlaceholder = "YOUR_";
    private const string JwtKeyPlaceholderMarker = "CHANGE_ME";
    private const string DefaultSeedAdminPassword = "Admin12345!";
    private const string AcademyStorageProviderKey = "Academy:VideoStorage:Provider";
    private const string MockVideoStorageProvider = "Mock";

    private static readonly string[] KnownProviderSettings =
    [
        "Calendar:Provider",
        "News:Provider"
    ];

    private static readonly string[] RequiredSettings =
    [
        "ConnectionStrings:DefaultConnection",
        "News:Finnhub:ApiKey"
    ];

    public static void Validate(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (!environment.IsProduction() && !environment.IsStaging())
        {
            return;
        }

        var errors = new List<string>();

        foreach (var setting in ProviderSettings(configuration))
        {
            var provider = configuration[setting]?.Trim();
            if (string.IsNullOrEmpty(provider))
            {
                errors.Add($"{setting} must name a real provider (the default is '{MockProvider}').");
            }
            else if (string.Equals(provider, MockProvider, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{setting} is set to the '{MockProvider}' provider.");
            }
        }

        foreach (var setting in RequiredSettings)
        {
            if (string.IsNullOrWhiteSpace(configuration[setting]))
            {
                errors.Add($"{setting} is required but is empty.");
            }
        }

        var academyStorageProvider = configuration[AcademyStorageProviderKey]?.Trim();
        if (string.Equals(academyStorageProvider, "S3Compatible", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(configuration["Academy:VideoStorage:Endpoint"])) errors.Add("Academy:VideoStorage:Endpoint is required when Academy:VideoStorage:Provider is S3Compatible.");
            if (string.IsNullOrWhiteSpace(configuration["Academy:VideoStorage:Bucket"])) errors.Add("Academy:VideoStorage:Bucket is required when Academy:VideoStorage:Provider is S3Compatible.");
            if (string.IsNullOrWhiteSpace(configuration["Academy:VideoStorage:Region"])) errors.Add("Academy:VideoStorage:Region is required when Academy:VideoStorage:Provider is S3Compatible.");
            if (string.IsNullOrWhiteSpace(configuration["Academy:VideoStorage:AccessKey"])) errors.Add("Academy:VideoStorage:AccessKey is required when Academy:VideoStorage:Provider is S3Compatible.");
            if (string.IsNullOrWhiteSpace(configuration["Academy:VideoStorage:SecretKey"])) errors.Add("Academy:VideoStorage:SecretKey is required when Academy:VideoStorage:Provider is S3Compatible.");
        }
        else if (string.Equals(academyStorageProvider, "LocalDisk", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("Academy:VideoStorage:Provider must not be LocalDisk in Production/Staging.");
        }

        var calendarProvider = configuration["Calendar:Provider"]?.Trim();
        if (string.Equals(calendarProvider, "MetaQuotes", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(configuration["Calendar:Ingest:ApiKey"]))
            {
                errors.Add("Calendar:Ingest:ApiKey is required when Calendar:Provider is MetaQuotes.");
            }

            var serverTimeZone = configuration["Calendar:ServerTimeZone"]?.Trim();
            if (string.IsNullOrWhiteSpace(serverTimeZone))
            {
                errors.Add("Calendar:ServerTimeZone is required when Calendar:Provider is MetaQuotes (no DST rule is assumed).");
            }
            else
            {
                try
                {
                    ResolveTimeZone(serverTimeZone);
                }
                catch (TimeZoneNotFoundException)
                {
                    errors.Add("Calendar:ServerTimeZone must be a valid IANA or Windows time zone ID.");
                }
                catch (InvalidTimeZoneException)
                {
                    errors.Add("Calendar:ServerTimeZone must be a valid IANA or Windows time zone ID.");
                }
            }

            var shiftRaw = configuration["Calendar:ServerTimeZoneShiftHours"]?.Trim();
            if (string.IsNullOrWhiteSpace(shiftRaw) || !int.TryParse(shiftRaw, out var shiftHours) || shiftHours < -14 || shiftHours > 14)
            {
                errors.Add("Calendar:ServerTimeZoneShiftHours is required when Calendar:Provider is MetaQuotes and must be an integer between -14 and 14.");
            }
        }

        var connectionString = configuration["ConnectionStrings:DefaultConnection"];
        if (!string.IsNullOrWhiteSpace(connectionString)
            && (connectionString.Contains(ConnectionStringPasswordPlaceholder, StringComparison.OrdinalIgnoreCase)
                || connectionString.Contains(ConnectionStringGenericPlaceholder, StringComparison.OrdinalIgnoreCase)))
        {
            errors.Add("ConnectionStrings:DefaultConnection contains a placeholder value.");
        }

        var jwtKey = configuration["Jwt:Key"]?.Trim();
        if (string.IsNullOrEmpty(jwtKey))
        {
            errors.Add("Jwt:Key is required but is empty.");
        }
        else if (jwtKey.Contains(JwtKeyPlaceholderMarker, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("Jwt:Key is set to a committed default placeholder.");
        }

        var seedAdminPassword = configuration["SeedAdmin:Password"];
        if (string.IsNullOrWhiteSpace(seedAdminPassword)
            || string.Equals(seedAdminPassword.Trim(), DefaultSeedAdminPassword, StringComparison.Ordinal))
        {
            errors.Add("SeedAdmin:Password is empty or set to the committed default.");
        }

        if (errors.Count == 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Refusing to start in the {environment.EnvironmentName} environment. " +
            "The following settings must be fixed (values are intentionally not shown): " +
            string.Join(" ", errors));
    }

    private static IEnumerable<string> ProviderSettings(IConfiguration configuration)
    {
        var settings = new SortedSet<string>(KnownProviderSettings, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in configuration.AsEnumerable())
        {
            if (value is not null
                && key.EndsWith(ProviderKeySuffix, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(key, AcademyStorageProviderKey, StringComparison.OrdinalIgnoreCase))
            {
                settings.Add(key);
            }
        }

        return settings;
    }

    public static TimeZoneInfo ResolveTimeZone(string value)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(value);
        }
        catch (TimeZoneNotFoundException) when (OperatingSystem.IsWindows()
            && TimeZoneInfo.TryConvertIanaIdToWindowsId(value, out var windowsId))
        {
            return TimeZoneInfo.FindSystemTimeZoneById(windowsId);
        }
        catch (TimeZoneNotFoundException) when (!OperatingSystem.IsWindows()
            && TimeZoneInfo.TryConvertWindowsIdToIanaId(value, out var ianaId))
        {
            return TimeZoneInfo.FindSystemTimeZoneById(ianaId);
        }
    }
}
