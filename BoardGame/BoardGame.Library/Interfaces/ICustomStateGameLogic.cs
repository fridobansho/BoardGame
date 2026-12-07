namespace BoardGame.Library.Interfaces
{
    using System.Collections.Generic;

    /// <summary>
    /// Capability interface for <see cref="IGameLogic"/> implementations with auxiliary state beyond the grid.
    /// </summary>
    public interface ICustomStateGameLogic : IGameLogic
    {
        /// <summary>Exports auxiliary rule state (such as racks, tile bags, or revealed masks) as key-value strings.</summary>
        Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players);

        /// <summary>Restores auxiliary rule state from a previously exported dictionary.</summary>
        void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state);
    }
}
