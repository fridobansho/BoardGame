namespace BoardGame.Library.Interfaces
{
    using System.Collections.Generic;

    /// <summary>
    /// Defines the rules, piece mapping, move validation, and win detection for a board game.
    /// </summary>
    public interface IGameLogic
    {
        /// <summary>Gets the mapping from players to their assigned pieces.</summary>
        IDictionary<IPlayer, IPiece> PlayerPieces { get; }

        /// <summary>Associates each player in <paramref name="players"/> with a game piece.</summary>
        void MapPieces(IEnumerable<IPlayer> players);

        /// <summary>Resets <paramref name="board"/> and internal rule state for a new game.</summary>
        void InitializeBoard(IBoard board);

        /// <summary>Determines whether placing a piece at <paramref name="location"/> is legal.</summary>
        bool IsValidMove(IBoard board, ILocation location);

        /// <summary>Applies <paramref name="player"/>'s move at <paramref name="location"/> to <paramref name="board"/>.</summary>
        bool ApplyMove(IBoard board, IPlayer player, ILocation location);

        /// <summary>Gets the <see cref="IPiece"/> assigned to <paramref name="player"/>.</summary>
        IPiece GetPiece(IPlayer player);

        /// <summary>Returns winning players, multiple players on a draw, or an empty sequence if the game continues.</summary>
        IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players);
    }
}
