namespace BoardGame.Web.Services;

using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.RegularExpressions;
using BoardGame.Library.Implementations;
using BoardGame.Library.Interfaces;

public sealed class AddonsOptions
{
    public string Directory { get; set; } = "addons";
    public List<string> EnabledPacks { get; set; } = new();
    public List<string> DisabledPacks { get; set; } = new();
}

public sealed record AddonManifest(
    string Id,
    string Name,
    string Version,
    string? Description,
    string Assembly,
    bool EnabledByDefault = true,
    List<string>? Scripts = null,
    List<string>? Styles = null);

public sealed record LoadedAddonPack(
    string Id,
    string Name,
    string Version,
    string Description,
    string PackDirectory,
    IReadOnlyList<string> Scripts,
    IReadOnlyList<string> Styles,
    int PluginCount);

public sealed record CatalogCategoryDto(string Id, string Label, string Icon);

public sealed record CatalogVariantDto(string Id, string Label, string Description, string? Icon = null);

public sealed record CatalogGridOptionDto(string Label, int Width, int Height);

public sealed record CatalogGameDto(
    string Id,
    string Name,
    string ShortName,
    string Icon,
    string Category,
    string CategoryLabel,
    string CategoryIcon,
    string PackId,
    string PackName,
    bool IsBuiltIn,
    bool SupportsDaily,
    bool SupportsSolo,
    bool SupportsHeadToHead,
    bool SupportsAiVsAi,
    bool SupportsUndo,
    int DefaultWidth,
    int DefaultHeight,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<CatalogVariantDto> Variants,
    IReadOnlyList<CatalogGridOptionDto> GridOptions,
    string Rules);

public sealed record CatalogAddonDto(
    string Id,
    string Name,
    string Version,
    string Description,
    IReadOnlyList<string> Scripts,
    IReadOnlyList<string> Styles,
    int PluginCount);

public sealed record CatalogResponseDto(
    IReadOnlyList<CatalogCategoryDto> Categories,
    IReadOnlyList<CatalogGameDto> Games,
    IReadOnlyList<CatalogAddonDto> Addons);

public sealed class AddonCatalogService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public string? AddonsDirectory { get; }
    public IReadOnlyList<LoadedAddonPack> LoadedPacks { get; }

    public AddonCatalogService(string? addonsDirectory, IReadOnlyList<LoadedAddonPack> loadedPacks)
    {
        AddonsDirectory = addonsDirectory;
        LoadedPacks = loadedPacks;
    }

    public static string? ResolveAddonsDirectory(string contentRoot, string? configuredDir)
    {
        string dirName = string.IsNullOrWhiteSpace(configuredDir) ? "addons" : configuredDir;
        if (Path.IsPathRooted(dirName))
        {
            return Directory.Exists(dirName) ? Path.GetFullPath(dirName) : null;
        }

        var candidates = new[]
        {
            Path.Combine(contentRoot, dirName),
            Path.Combine(Directory.GetCurrentDirectory(), dirName),
            Path.Combine(contentRoot, "..", dirName),
            Path.Combine(contentRoot, "..", "..", dirName),
            Path.Combine(AppContext.BaseDirectory, dirName),
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", dirName)
        };

        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate) &&
                Directory.GetDirectories(candidate).Any(d => File.Exists(Path.Combine(d, "addon.manifest.json"))))
            {
                return Path.GetFullPath(candidate);
            }
        }

        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    private static readonly Regex ValidAddonIdRegex = new("^[a-z0-9-]+$", RegexOptions.Compiled);

    private static bool IsSafeRelativePath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return false;
        if (Path.IsPathRooted(relativePath)) return false;
        if (relativePath.Contains('\\') || relativePath.Contains('\0')) return false;
        var segments = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length > 0 && segments.All(s => s != ".." && s != ".");
    }

    public static AddonCatalogService LoadFromDirectory(
        GamePluginRegistry registry,
        string? addonsDir,
        AddonsOptions? options = null)
    {
        options ??= new AddonsOptions();
        var loaded = new List<LoadedAddonPack>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(addonsDir) || !Directory.Exists(addonsDir))
        {
            return new AddonCatalogService(addonsDir, loaded);
        }

        var enabledSet = new HashSet<string>(options.EnabledPacks ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var disabledSet = new HashSet<string>(options.DisabledPacks ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);

        foreach (var packDir in Directory.GetDirectories(addonsDir).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
        {
            string manifestPath = Path.Combine(packDir, "addon.manifest.json");
            if (!File.Exists(manifestPath)) continue;

            AddonManifest? manifest;
            try
            {
                manifest = JsonSerializer.Deserialize<AddonManifest>(File.ReadAllText(manifestPath), JsonOpts);
            }
            catch
            {
                continue;
            }

            if (manifest == null ||
                string.IsNullOrWhiteSpace(manifest.Id) ||
                !ValidAddonIdRegex.IsMatch(manifest.Id) ||
                string.IsNullOrWhiteSpace(manifest.Name) ||
                string.IsNullOrWhiteSpace(manifest.Assembly) ||
                !IsSafeRelativePath(manifest.Assembly))
            {
                continue;
            }

            if (!seenIds.Add(manifest.Id)) continue;
            if (disabledSet.Contains(manifest.Id)) continue;
            if (enabledSet.Count > 0 && !enabledSet.Contains(manifest.Id)) continue;
            if (enabledSet.Count == 0 && !manifest.EnabledByDefault) continue;

            string fullPackDir = Path.GetFullPath(packDir);
            string fullAsmPath = Path.GetFullPath(Path.Combine(fullPackDir, manifest.Assembly));
            if (!fullAsmPath.StartsWith(fullPackDir + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                continue;
            }
            if (!File.Exists(fullAsmPath)) continue;

            int count;
            try
            {
                string asmSimpleName = Path.GetFileNameWithoutExtension(fullAsmPath);
                Assembly? asm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a =>
                        string.Equals(a.GetName().Name, asmSimpleName, StringComparison.OrdinalIgnoreCase) &&
                        (a.IsDynamic || string.IsNullOrEmpty(a.Location) || string.Equals(Path.GetFullPath(a.Location), fullAsmPath, StringComparison.Ordinal)));

                asm ??= AssemblyLoadContext.Default.LoadFromAssemblyPath(fullAsmPath);
                count = registry.RegisterFromAssembly(asm, new GamePackMetadata(manifest.Id, manifest.Name, IsBuiltIn: false));
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[AddonLoader] Failed to load addon '{manifest.Id}': {ex.Message}");
                continue;
            }

            var scripts = (manifest.Scripts ?? new List<string>())
                .Where(IsSafeRelativePath)
                .Select(s => $"/addons/{manifest.Id}/{s.TrimStart('/')}")
                .ToArray();
            var styles = (manifest.Styles ?? new List<string>())
                .Where(IsSafeRelativePath)
                .Select(s => $"/addons/{manifest.Id}/{s.TrimStart('/')}")
                .ToArray();

            loaded.Add(new LoadedAddonPack(
                manifest.Id,
                manifest.Name,
                manifest.Version ?? "1.0.0",
                manifest.Description ?? string.Empty,
                fullPackDir,
                scripts,
                styles,
                count));
        }

        return new AddonCatalogService(addonsDir, loaded);
    }

    public CatalogResponseDto BuildCatalog(GamePluginRegistry registry)
    {
        var categories = registry.GetCategories()
            .Select(c => new CatalogCategoryDto(c.Id, c.Label, c.Icon))
            .ToArray();

        var games = registry.GetAllPlugins()
            .Select(p =>
            {
                var pack = registry.GetPackMetadata(p.GameType);
                return new CatalogGameDto(
                    Id: p.GameType,
                    Name: p.DisplayName,
                    ShortName: p.ShortName,
                    Icon: p.Icon,
                    Category: p.CategoryId,
                    CategoryLabel: p.CategoryLabel,
                    CategoryIcon: p.CategoryIcon,
                    PackId: pack.PackId,
                    PackName: pack.PackName,
                    IsBuiltIn: pack.IsBuiltIn,
                    SupportsDaily: p.SupportsDaily,
                    SupportsSolo: p.SupportsSolo,
                    SupportsHeadToHead: p.SupportsHeadToHead,
                    SupportsAiVsAi: p.SupportsAiVsAi,
                    SupportsUndo: p.SupportsUndo,
                    DefaultWidth: p.DefaultWidth,
                    DefaultHeight: p.DefaultHeight,
                    Aliases: p.Aliases.Select(a => a.Alias).ToArray(),
                    Variants: p.Variants.Select(v => new CatalogVariantDto(v.Id, v.Label, v.Description, v.Icon)).ToArray(),
                    GridOptions: p.GridOptions.Select(g => new CatalogGridOptionDto(g.Label, g.Width, g.Height)).ToArray(),
                    Rules: p.RulesSummary);
            })
            .ToArray();

        var addons = LoadedPacks
            .Select(a => new CatalogAddonDto(a.Id, a.Name, a.Version, a.Description, a.Scripts, a.Styles, a.PluginCount))
            .ToArray();

        return new CatalogResponseDto(categories, games, addons);
    }
}
