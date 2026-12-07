namespace BoardGame.Library.Interfaces
{
    using System.Collections.Generic;

    /// <summary>
    /// Represents a non-win terminal outcome (such as a draw or puzzle loss).
    /// </summary>
    public readonly record struct GameTerminalOutcome(bool IsDraw, string Message = null, bool PrecedesWinCheck = false);

    /// <summary>
    /// Optional capability interface for <see cref="IGameLogic"/> implementations that detect
    /// game-specific draws or puzzle loss states.
    /// </summary>
    public interface ITerminalStateGameLogic : IGameLogic
    {
        /// <summary>
        /// Checks whether the game has reached a non-win terminal state (draw or puzzle loss).
        /// </summary>
        bool TryGetTerminalState(IBoard board, IEnumerable<IPlayer> players, out GameTerminalOutcome outcome);
    }
}
