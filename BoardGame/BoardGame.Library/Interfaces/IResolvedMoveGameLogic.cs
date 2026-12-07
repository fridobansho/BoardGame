namespace BoardGame.Library.Interfaces
{
    /// <summary>
    /// Optional capability interface for <see cref="IGameLogic"/> implementations that normalize
    /// or resolve a player's move (such as Checkers jump paths or Connect Four gravity landing rows).
    /// </summary>
    public interface IResolvedMoveGameLogic : IGameLogic
    {
        /// <summary>
        /// Resolves <paramref name="move"/> against <paramref name="board"/> for <paramref name="player"/>.
        /// </summary>
        IMove ResolveMove(IBoard board, IPlayer player, IMove move);
    }
}
