namespace BoardGame.Library.Interfaces
{
    using System.Collections.Generic;
    using Enumerations;

    /// <summary>
    /// Coordinates a board, players, and <see cref="IGameLogic"/> across turns.
    /// </summary>
    public interface IGame
    {
        /// <summary>Gets the game rules implementation.</summary>
        IGameLogic GameLogic { get; }

        /// <summary>Gets the current game lifecycle status.</summary>
        Status Status { get; }

        /// <summary>Gets the game board.</summary>
        IBoard Board { get; }

        /// <summary>Gets the participating players in turn order.</summary>
        IEnumerable<IPlayer> Players { get; }

        /// <summary>Executes one round of turns across all players.</summary>
        bool DoTurns();

        /// <summary>Returns winning players, or an empty sequence if the game is not finished.</summary>
        IEnumerable<IPlayer> GetWinners();
    }
}