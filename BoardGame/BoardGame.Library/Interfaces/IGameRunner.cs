namespace BoardGame.Library.Interfaces
{
    using System.Collections.Generic;

    /// <summary>
    /// Drives an <see cref="IGame"/> to completion.
    /// </summary>
    public interface IGameRunner
    {
        /// <summary>Gets the game instance executed by this runner.</summary>
        IGame Game { get; }
        
        /// <summary>Runs the game loop until completion and returns the winners.</summary>
        IEnumerable<IPlayer> RunGame();
    }
}
