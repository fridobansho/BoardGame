namespace BoardGame.Library.Implementations
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Checkers;
    using ConnectFour;
    using Interfaces;
    using Othello;
    using Sudoku;
    using TicTacToe;

    /// <summary>
    /// Thread-safe registry for <see cref="IGamePlugin"/> instances, pack metadata, and alias resolution.
    /// </summary>
    public sealed class GamePluginRegistry
    {
        private readonly ConcurrentDictionary<string, IGamePlugin> _plugins = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, (IGamePlugin Plugin, GameAlias Alias)> _aliases = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, GamePackMetadata> _packMetadata = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _registrationOrder = new();
        private readonly object _orderLock = new();

        public static GamePluginRegistry Default { get; } = CreateCoreRegistry();

        /// <summary>Creates a fresh registry containing only the built-in core games.</summary>
        public static GamePluginRegistry CreateCoreRegistry()
        {
            var registry = new GamePluginRegistry();
            registry.Register(new ConnectFourPlugin());
            registry.Register(new TicTacToePlugin());
            registry.Register(new OthelloPlugin());
            registry.Register(new CheckersPlugin());
            registry.Register(new SudokuPlugin());
            return registry;
        }

        public void Register(IGamePlugin plugin, GamePackMetadata packOverride = null)
        {
            if (plugin == null) throw new ArgumentNullException(nameof(plugin));
            lock (_orderLock)
            {
                // Remove stale aliases from any previous plugin registered under the same GameType
                if (_plugins.TryGetValue(plugin.GameType, out var existing))
                {
                    foreach (var kvp in _aliases.ToArray())
                    {
                        if (string.Equals(kvp.Value.Plugin.GameType, existing.GameType, StringComparison.OrdinalIgnoreCase))
                        {
                            _aliases.TryRemove(kvp.Key, out _);
                        }
                    }
                }

                _plugins[plugin.GameType] = plugin;
                _packMetadata[plugin.GameType] = packOverride ?? new GamePackMetadata(plugin.PackId, plugin.PackName, plugin.IsBuiltIn);
                if (!_registrationOrder.Contains(plugin.GameType, StringComparer.OrdinalIgnoreCase))
                {
                    _registrationOrder.Add(plugin.GameType);
                }
                if (plugin.Aliases != null)
                {
                    foreach (var alias in plugin.Aliases)
                    {
                        if (alias != null && !string.IsNullOrWhiteSpace(alias.Alias))
                        {
                            _aliases[alias.Alias] = (plugin, alias);
                        }
                    }
                }
            }
        }

        public int RegisterFromAssembly(Assembly assembly) => RegisterFromAssembly(assembly, packOverride: null);

        public int RegisterFromAssembly(Assembly assembly, GamePackMetadata packOverride)
        {
            if (assembly == null) throw new ArgumentNullException(nameof(assembly));
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray()!;
            }

            int count = 0;
            foreach (var type in types)
            {
                if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition || !typeof(IGamePlugin).IsAssignableFrom(type))
                {
                    continue;
                }
                if (type.GetConstructor(Type.EmptyTypes) == null)
                {
                    continue;
                }
                if (Activator.CreateInstance(type) is IGamePlugin plugin)
                {
                    Register(plugin, packOverride);
                    count++;
                }
            }
            return count;
        }

        public GamePackMetadata GetPackMetadata(string gameType)
        {
            if (!string.IsNullOrWhiteSpace(gameType) && _packMetadata.TryGetValue(gameType.Trim(), out var meta))
            {
                return meta;
            }
            if (TryGetPlugin(gameType, out var plugin))
            {
                if (_packMetadata.TryGetValue(plugin.GameType, out var resolvedMeta))
                {
                    return resolvedMeta;
                }
                return new GamePackMetadata(plugin.PackId, plugin.PackName, plugin.IsBuiltIn);
            }
            return new GamePackMetadata("core", "Core Pack", true);
        }

        public IReadOnlyList<GameCategoryDefinition> GetCategories()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<GameCategoryDefinition>();
            foreach (var plugin in GetAllPlugins())
            {
                if (seen.Add(plugin.CategoryId))
                {
                    result.Add(new GameCategoryDefinition(plugin.CategoryId, plugin.CategoryLabel, plugin.CategoryIcon));
                }
            }
            return result;
        }

        public bool TryGetPlugin(string gameType, out IGamePlugin plugin)
        {
            plugin = null;
            if (string.IsNullOrWhiteSpace(gameType)) return false;
            string key = gameType.Trim();
            if (_plugins.TryGetValue(key, out plugin)) return true;
            if (_aliases.TryGetValue(key, out var entry))
            {
                plugin = entry.Plugin;
                return true;
            }
            return false;
        }

        public IGamePlugin GetRequiredPlugin(string gameType)
        {
            if (TryGetPlugin(gameType, out var plugin))
            {
                return plugin;
            }
            throw new KeyNotFoundException($"No game plugin registered for '{gameType}'.");
        }

        public IReadOnlyCollection<IGamePlugin> GetAllPlugins()
        {
            lock (_orderLock)
            {
                return _registrationOrder
                    .Select(id => _plugins.TryGetValue(id, out var p) ? p : null)
                    .Where(p => p != null)
                    .ToArray()!;
            }
        }

        public (IGamePlugin Plugin, string Variant, int? CustomWidth, int? CustomHeight) Resolve(
            string rawGameType,
            string variant,
            int? customWidth,
            int? customHeight)
        {
            string rawKey = (!string.IsNullOrWhiteSpace(rawGameType) ? rawGameType : "connect4").Trim().ToLowerInvariant();
            string normVariant = !string.IsNullOrWhiteSpace(variant) ? variant.Trim().ToLowerInvariant() : "standard";

            if (_plugins.TryGetValue(rawKey, out var directPlugin))
            {
                return (directPlugin, normVariant, customWidth, customHeight);
            }

            if (_aliases.TryGetValue(rawKey, out var aliasEntry))
            {
                var alias = aliasEntry.Alias;
                if (!string.IsNullOrEmpty(alias.DefaultVariant))
                {
                    if (alias.Alias is "nim" or "breakthrough" or "bt")
                    {
                        string misereVariant = $"{alias.DefaultVariant}_misere";
                        normVariant = (normVariant == "misere" || normVariant == misereVariant)
                            ? misereVariant
                            : alias.DefaultVariant;
                    }
                    else if (normVariant == "standard")
                    {
                        normVariant = alias.DefaultVariant;
                    }
                }
                customWidth ??= alias.DefaultWidth;
                customHeight ??= alias.DefaultHeight;
                return (aliasEntry.Plugin, normVariant, customWidth, customHeight);
            }

            if (_plugins.TryGetValue("tictactoe", out var ttt))
            {
                return (ttt, normVariant, customWidth, customHeight);
            }
            var first = _plugins.Values.FirstOrDefault()
                ?? throw new InvalidOperationException("No game plugins are registered in GamePluginRegistry.");
            return (first, normVariant, customWidth, customHeight);
        }
    }
}
