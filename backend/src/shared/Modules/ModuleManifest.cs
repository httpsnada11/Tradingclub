namespace MyBackend.Shared.Modules;

public static class ModuleLayout
{
    public const string AppShell = "app-shell";
    public const string Bare = "bare";
}

public sealed record ModuleManifest(
    string Id,
    string Name,
    string Icon,
    string Route,
    string Layout,
    IReadOnlyList<string> RequiredPermissions,
    bool Enabled = true,
    string? Description = null);
