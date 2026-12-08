namespace BoardGame.Library.Interfaces
{
    using Enumerations;

    /// <summary>
    /// Optional capability for AI players that adapt their evaluation to an <see cref="AiStance"/>.
    /// </summary>
    public interface IStanceAwarePlayer : IPlayer
    {
        /// <summary>Gets or sets the strategic stance for move selection.</summary>
        AiStance Stance { get; set; }
    }
}
