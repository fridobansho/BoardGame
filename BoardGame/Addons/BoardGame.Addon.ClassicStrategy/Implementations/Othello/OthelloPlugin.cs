namespace BoardGame.Library.Implementations.Othello
{
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Othello (Reversi).</summary>
    public sealed class OthelloPlugin : GamePluginBase
    {
        public override string GameType => "othello";
        public override string DisplayName => "Othello";
        public override string ShortName => "Othello";
        public override string Icon => "⚪";
        public override string CategoryId => "strategy";
        public override string CategoryLabel => "Strategy & Capture";
        public override string CategoryIcon => "♟️";
        public override string PackId => "classic-strategy";
        public override string PackName => "Classic Strategy Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 8;
        public override int DefaultHeight => 8;

        public override string RulesSummary => "⚪ OTHELLO (REVERSI):\nOutflank opponent discs horizontally, vertically, or diagonally to flip them to your color.";

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("reversi")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Classic (Most)", "Player with the most discs when no moves remain wins."),
            new GameVariantDefinition("reversed", "Anti-Reversi", "Reverse Othello: fewest discs at the end wins!")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            return (options.Variant, new Board(8, 8), new OthelloLogic
            {
                FewerDiscsWins = options.Variant == "reversed"
            });
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) => new SmartOthelloPlayer(name);
    }
}
