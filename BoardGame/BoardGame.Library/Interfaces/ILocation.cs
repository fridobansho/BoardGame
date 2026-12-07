namespace BoardGame.Library.Interfaces
{
    /// <summary>
    /// Represents a 2D coordinate move on an <see cref="IBoard"/>.
    /// </summary>
    public interface ILocation : IMove
    {
        /// <summary>Gets the zero-based column coordinate.</summary>
        int X { get; }

        /// <summary>Gets the zero-based row coordinate.</summary>
        int Y { get; }
    }
}
