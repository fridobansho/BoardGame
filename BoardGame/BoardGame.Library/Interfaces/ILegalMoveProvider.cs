namespace BoardGame.Library.Interfaces
{
    using System.Collections.Generic;

    /// <summary>
    /// Optional capability interface for <see cref="IGameLogic"/> implementations that can enumerate
    /// all legal moves for a given player and board state.
    /// </summary>
    public interface ILegalMoveProvider : IGameLogic
    {
        /// <summary>
        /// Returns all legal moves currently available to <paramref name="player"/> on <paramref name="board"/>.
        /// </summary>
        /// <param name="board">The current game board.</param>
        /// <param name="player">The player whose legal moves are requested.</param>
        /// <returns>A read-only list of valid moves.</returns>
        IReadOnlyList<IMove> GetLegalMoves(IBoard board, IPlayer player);
    }
}
