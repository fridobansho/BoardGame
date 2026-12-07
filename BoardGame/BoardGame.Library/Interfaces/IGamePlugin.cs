namespace BoardGame.Library.Interfaces
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Maps an alias or sub-game identifier to a canonical plugin, optional variant, and default dimensions.
    /// </summary>
    public sealed record GameAlias(string Alias, string DefaultVariant = null, int? DefaultWidth = null, int? DefaultHeight = null);

    /// <summary>
    /// Describes a playable rule variant supported by a game plugin.
    /// </summary>
    public sealed record GameVariantDefinition(string Id, string Label, string Description);

    /// <summary>
    /// Options passed when instantiating a game board and logic via <see cref="IGamePlugin"/>.
    /// </summary>
    public sealed record GameCreationOptions(string Mode, string AiDifficulty, string Variant, int? CustomWidth = null, int? CustomHeight = null);

    /// <summary>
    /// Represents a single letter placement in tile-based games.
    /// </summary>
    public sealed record GameTilePlacement(int X, int Y, char Letter);

    /// <summary>
    /// Normalized move input from UI/API callers before plugin-specific parsing.
    /// </summary>
    public sealed record GameMoveInput(
        int X,
        int Y,
        int? ToX = null,
        int? ToY = null,
        IReadOnlyList<GameTilePlacement> Placements = null,
        bool IsPass = false,
        int? Digit = null);

    /// <summary>
    /// Result of parsing a <see cref="GameMoveInput"/> into an <see cref="IMove"/> and display metadata.
    /// </summary>
    public sealed record ParsedMoveResult(
        IMove Move,
        int? DisplayX,
        int? DisplayY,
        string MoveText,
        bool IsNonTurnAction = false);

    /// <summary>
    /// Self-contained plugin contract describing a game's metadata, variants, factories, and session policies.
    /// </summary>
    public interface IGamePlugin
    {
        /// <summary>Gets the canonical game identifier (e.g., <c>"connect4"</c>).</summary>
        string GameType { get; }

        /// <summary>Gets the human-readable display name.</summary>
        string DisplayName { get; }

        /// <summary>Gets whether the game is a solo/daily-only puzzle.</summary>
        bool IsSoloOnlyPuzzle { get; }

        /// <summary>Gets whether undo is permitted for this game.</summary>
        bool SupportsUndo { get; }

        /// <summary>Gets whether resetting a daily puzzle increments the game counter.</summary>
        bool IncrementGameNumberOnDailyReset { get; }

        /// <summary>Gets whether joining a room as guest should re-initialize the board when no moves have been made.</summary>
        bool ReinitializeOnGuestJoin { get; }

        /// <summary>Gets aliases that resolve to this plugin.</summary>
        IReadOnlyList<GameAlias> Aliases { get; }

        /// <summary>Gets supported rule variants.</summary>
        IReadOnlyList<GameVariantDefinition> Variants { get; }

        /// <summary>Creates a normalized variant, board, and game logic instance.</summary>
        (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options);

        /// <summary>Creates a smart AI player for this game, or <see langword="null"/> to use the default random AI.</summary>
        IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic);

        /// <summary>Resolves a serialized piece symbol into an <see cref="IPiece"/>.</summary>
        IPiece ResolvePiece(string value);

        /// <summary>Normalizes legacy serialized piece symbols when restoring saved sessions.</summary>
        string NormalizeLegacyPieceValue(string rawGameType, string value);

        /// <summary>Returns a user-facing error message for an invalid move.</summary>
        string GetInvalidMoveMessage(string variant);

        /// <summary>Parses a generic <see cref="GameMoveInput"/> into a game-specific <see cref="IMove"/>.</summary>
        bool TryParseMove(GameMoveInput input, IBoard board, IPlayer player, IGameLogic logic, out ParsedMoveResult result, out string error);

        /// <summary>Selects a fallback AI move if the primary AI player did not produce a valid move.</summary>
        IMove SelectFallbackAiMove(IBoard board, IGameLogic gameLogic, IPlayer aiPlayer, Func<IPlayer, IMove, bool> isMoveValid);
    }
}
