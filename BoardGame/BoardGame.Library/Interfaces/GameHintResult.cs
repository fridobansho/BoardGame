namespace BoardGame.Library.Interfaces
{
    using System.Collections.Generic;
    using Enumerations;

    /// <summary>
    /// Represents a suggested next move or strategic hint for any game.
    /// </summary>
    public sealed record GameHintResult(
        int? X = null,
        int? Y = null,
        int? ToX = null,
        int? ToY = null,
        int? Digit = null,
        IReadOnlyList<GameTilePlacement> Placements = null,
        string SuggestedText = null,
        bool IsPass = false,
        string HintType = "best",
        string Reason = null,
        AiStance Stance = AiStance.Neutral);
}
