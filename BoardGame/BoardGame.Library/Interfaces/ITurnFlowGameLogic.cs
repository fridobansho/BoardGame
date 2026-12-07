namespace BoardGame.Library.Interfaces
{
    /// <summary>
    /// Optional capability interface for <see cref="IGameLogic"/> implementations that control
    /// extra turns or forced opponent passes.
    /// </summary>
    public interface ITurnFlowGameLogic : IGameLogic
    {
        /// <summary>
        /// Determines whether <paramref name="activePlayer"/> retains the turn after moving.
        /// </summary>
        bool ShouldKeepTurn(IBoard board, IPlayer activePlayer, IPlayer nextPlayer, out string turnMessage);
    }
}
