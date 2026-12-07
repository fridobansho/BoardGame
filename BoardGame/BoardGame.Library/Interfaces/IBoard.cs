namespace BoardGame.Library.Interfaces
{
    /// <summary>
    /// Represents a 2D grid of <see cref="IPiece"/> cells.
    /// </summary>
    public interface IBoard
    {
        /// <summary>Gets the number of rows on the board.</summary>
        int Height { get; }

        /// <summary>Gets the number of columns on the board.</summary>
        int Width { get; }

        /// <summary>Gets the piece at the specified <paramref name="location"/>.</summary>
        IPiece PieceAt(ILocation location);

        /// <summary>Gets the piece at coordinates (<paramref name="x"/>, <paramref name="y"/>).</summary>
        IPiece PieceAt(int x, int y);

        /// <summary>Places <paramref name="piece"/> at coordinates (<paramref name="x"/>, <paramref name="y"/>).</summary>
        void PieceAt(int x, int y, IPiece piece);

        /// <summary>Places <paramref name="piece"/> at the specified <paramref name="location"/>.</summary>
        void PieceAt(ILocation location, IPiece piece);

        /// <summary>Returns <c>true</c> if (<paramref name="x"/>, <paramref name="y"/>) is within board bounds.</summary>
        bool CheckBounds(int x, int y);
    }
}
