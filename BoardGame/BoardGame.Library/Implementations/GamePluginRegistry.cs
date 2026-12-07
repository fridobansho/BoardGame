namespace BoardGame.Library.Implementations
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Checkers;
    using Chomp;
    using ConnectFour;
    using Hex;
    using Interfaces;
    using Mancala;
    using Minesweeper;
    using Othello;
    using Scrabble;
    using SnakesAndLadders;
    using Sudoku;
    using TicTacToe;
    using Wordle;

    /// <summary>
    /// Thread-safe registry for <see cref="IGamePlugin"/> instances and alias resolution.
    /// </summary>
    public sealed class GamePluginRegistry
    {
        private readonly ConcurrentDictionary<string, IGamePlugin> _plugins = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, (IGamePlugin Plugin, GameAlias Alias)> _aliases = new(StringComparer.OrdinalIgnoreCase);

        public static GamePluginRegistry Default { get; } = CreateDefaultRegistry();

        private static GamePluginRegistry CreateDefaultRegistry()
        {
            var registry = new GamePluginRegistry();
            registry.Register(new ConnectFourPlugin());
            registry.Register(new TicTacToePlugin());
            registry.Register(new ChompPlugin());
            registry.Register(new OthelloPlugin());
            registry.Register(new HexPlugin());
            registry.Register(new CheckersPlugin());
            registry.Register(new ScrabblePlugin());
            registry.Register(new SudokuPlugin());
            registry.Register(new MancalaPlugin());
            registry.Register(new WordlePlugin());
            registry.Register(new MinesweeperPlugin());
            registry.Register(new SnakesAndLaddersPlugin());
            return registry;
        }

        public void Register(IGamePlugin plugin)
        {
            if (plugin == null) throw new ArgumentNullException(nameof(plugin));
            _plugins[plugin.GameType] = plugin;
            foreach (var alias in plugin.Aliases)
            {
                _aliases[alias.Alias] = (plugin, alias);
            }
        }

        public int RegisterFromAssembly(Assembly assembly)
        {
            if (assembly == null) throw new ArgumentNullException(nameof(assembly));
            int count = 0;
            foreach (var type in assembly.GetTypes())
            {
                if (type.IsAbstract || type.IsInterface || !typeof(IGamePlugin).IsAssignableFrom(type))
                {
                    continue;
                }
                if (Activator.CreateInstance(type) is IGamePlugin plugin)
                {
                    Register(plugin);
                    count++;
                }
            }
            return count;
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

        public IReadOnlyCollection<IGamePlugin> GetAllPlugins() => _plugins.Values.ToArray();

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

            return (_plugins["tictactoe"], normVariant, customWidth, customHeight);
        }
    }
}
