namespace BoardGame.Library.Enumerations
{
    /// <summary>
    /// Represents the lifecycle state of an <see cref="Interfaces.IGame"/>.
    /// </summary>
    public enum Status
    {
        /// <summary>The game has not yet been initialized.</summary>
        Uninitialised,
        /// <summary>The game is actively accepting turns.</summary>
        InProgress,
        /// <summary>The game has reached a terminal win or draw state.</summary>
        Finished
    }
}