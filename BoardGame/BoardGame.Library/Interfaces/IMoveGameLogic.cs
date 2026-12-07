namespace BoardGame.Library.Interfaces
{
    /// <summary>
    /// Extends <see cref="IGameLogic"/> with player-aware <see cref="IMove"/> validation and execution.
    /// </summary>
    public interface IMoveGameLogic : IGameLogic
    {
        /// <summary>Determines whether <paramref name="move"/> is legal for <paramref name="player"/> on <paramref name="board"/>.</summary>
        bool IsValidMove(IBoard board, IPlayer player, IMove move);

        /// <summary>Applies <paramref name="move"/> for <paramref name="player"/> on <paramref name="board"/>.</summary>
        bool ApplyMove(IBoard board, IPlayer player, IMove move);
    }
}
