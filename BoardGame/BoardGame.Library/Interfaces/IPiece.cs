namespace BoardGame.Library.Interfaces
{
    /// <summary>
    /// Represents a board cell token or piece.
    /// </summary>
    public interface IPiece
    {
        /// <summary>Gets the string symbol or identifier of the piece.</summary>
        string Value { get; }
    }
}
