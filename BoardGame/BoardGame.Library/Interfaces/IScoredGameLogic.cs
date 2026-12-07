namespace BoardGame.Library.Interfaces
{
    /// <summary>
    /// Extends <see cref="IGameLogic"/> for games that track per-player numeric scores.
    /// </summary>
    public interface IScoredGameLogic : IGameLogic
    {
        /// <summary>Gets the current score for <paramref name="player"/>.</summary>
        int GetScore(IPlayer player);

        /// <summary>Sets the score for <paramref name="player"/>.</summary>
        void SetScore(IPlayer player, int score);
    }
}
