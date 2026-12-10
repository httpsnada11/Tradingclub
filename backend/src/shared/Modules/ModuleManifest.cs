namespace MyBackend.Shared.Modules;

public static class ModuleLayout
{
    public const string AppShell = "app-shell";
    public const string AppShellImmersive = "app-shell-immersive";
    public const string Bare = "bare";
}

public sealed record ModuleManifest(
    string Id,
    string Route,
    string NameKey,
    string DescriptionKey,
    string Icon,
    string Layout,
    int Order,
    string? Entitlement = null,
    IReadOnlyList<string>? Permissions = null,
    bool Enabled = true);
