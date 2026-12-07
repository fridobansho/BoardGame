namespace BoardGame.Library.Implementations.Mancala
{
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Mancala (Kalah).</summary>
    public sealed class MancalaPlugin : GamePluginBase
    {
        public override string GameType => "mancala";
        public override string DisplayName => "Mancala";

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("kalah")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard (4 Stones)", "Classic Kalah: 4 stones per pit, most in store wins."),
            new GameVariantDefinition("quick", "Quick (3 Stones)", "Faster match with 3 stones per pit."),
            new GameVariantDefinition("misere", "Misère", "Fewest stones in your store at the end wins!")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            return (options.Variant, new Board(MancalaLogic.PitCountPerSide, 2), new MancalaLogic
            {
                InitialStonesPerPit = options.Variant == "quick" ? 3 : 4,
                IsMisere = options.Variant == "misere"
            });
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) => new SmartMancalaPlayer(name);

        public override string GetInvalidMoveMessage(string variant) => "Select a non-empty pit on your own side.";
    }
}
