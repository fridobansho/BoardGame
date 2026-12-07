namespace BoardGame.Library.Implementations.Mancala
{
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Mancala (Kalah).</summary>
    public sealed class MancalaPlugin : GamePluginBase
    {
        public override string GameType => "mancala";
        public override string DisplayName => "Mancala";
        public override string ShortName => "Mancala";
        public override string Icon => "🫘";
        public override string CategoryId => "strategy";
        public override string CategoryLabel => "Strategy & Capture";
        public override string CategoryIcon => "♟️";
        public override string PackId => "classic-strategy";
        public override string PackName => "Classic Strategy Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 6;
        public override int DefaultHeight => 2;

        public override string RulesSummary => "🫘 MANCALA (KALAH):\nSow stones counter-clockwise. Land in your store for an extra turn or an empty pit to capture!";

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
