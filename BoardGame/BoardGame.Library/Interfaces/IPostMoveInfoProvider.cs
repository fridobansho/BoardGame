namespace BoardGame.Library.Interfaces
{
    /// <summary>
    /// Optional capability interface for <see cref="IGameLogic"/> implementations whose
    /// move outcome text or landing coordinates are determined during <c>ApplyMove</c>
    /// (such as dice rolls or random events).
    /// </summary>
    public interface IPostMoveInfoProvider : IGameLogic
    {
        /// <summary>Returns the human-readable summary of the just-applied move.</summary>
        string GetLastMoveText(IPlayer player);

        /// <summary>Returns the board coordinates to highlight for the just-applied move.</summary>
        (int? X, int? Y) GetLastMoveCoords(IPlayer player);
    }
}
