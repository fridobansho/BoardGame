namespace BoardGame.Library.Interfaces
{
    using System.Collections.Generic;

    /// <summary>
    /// Auxiliary view state exposed to UI/API layers without coupling to concrete game logic types.
    /// </summary>
    public sealed record GameViewState(
        IReadOnlyList<string> CurrentPlayerRack = null,
        IReadOnlyList<string> Player1Rack = null,
        IReadOnlyList<string> Player2Rack = null,
        int TileBagCount = 0,
        string[][] BonusGrid = null,
        string[][] RedactedGrid = null,
        IReadOnlyDictionary<string, string> ExtraState = null);

    /// <summary>
    /// Optional capability interface for <see cref="IGameLogic"/> implementations that expose
    /// extra view state (such as racks, tile bags, or bonus grids).
    /// </summary>
    public interface IGameViewStateProvider : IGameLogic
    {
        /// <summary>
        /// Builds auxiliary view state. <paramref name="viewerPlayerIndex"/> is 0, 1, -1 (spectator),
        /// or <see langword="null"/> when unredacted local view is requested.
        /// </summary>
        GameViewState GetViewState(IBoard board, IReadOnlyList<IPlayer> players, int currentTurnIndex, int? viewerPlayerIndex);
    }
}
