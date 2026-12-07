namespace BoardGame.Library.Interfaces
{
    /// <summary>
    /// Represents a human or AI participant capable of choosing moves.
    /// </summary>
    public interface IPlayer
    {
        /// <summary>Gets the display name of the player.</summary>
        string Name { get; }

        /// <summary>Selects the next move given the current <paramref name="board"/> state.</summary>
        ILocation GetMove(IBoard board);
    }
}
