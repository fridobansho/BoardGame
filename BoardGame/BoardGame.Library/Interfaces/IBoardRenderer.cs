namespace BoardGame.Library.Interfaces
{
    /// <summary>
    /// Renders an <see cref="IBoard"/> to an output target or string representation.
    /// </summary>
    public interface IBoardRenderer
    {
        /// <summary>Renders <paramref name="board"/> to the configured output.</summary>
        void Render(IBoard board);

        /// <summary>Returns a string representation of <paramref name="board"/>.</summary>
        string RenderToString(IBoard board);
    }
}
