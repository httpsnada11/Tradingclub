namespace MyBackend.Shared.Modules;

/// <summary>
/// Central catalogue of modules. The composition root builds it once from each
/// module's public manifest, so modules never need to know about each other.
/// </summary>
public sealed class ModuleRegistry
{
    private readonly IReadOnlyList<ModuleManifest> _modules;

    public ModuleRegistry(IEnumerable<ModuleManifest> modules)
    {
        _modules = modules.OrderBy(module => module.Order).ToList();
    }

    public IReadOnlyList<ModuleManifest> All => _modules;

    public IReadOnlyList<ModuleManifest> Enabled =>
        _modules.Where(module => module.Enabled).ToList();

    public ModuleManifest? Find(string id) =>
        _modules.FirstOrDefault(module => string.Equals(module.Id, id, StringComparison.OrdinalIgnoreCase));
}
