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
        public override string PackId => "core";
        public override string PackName => "Core Pack";
        public override bool IsBuiltIn => true;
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
            string variant = options.Variant == "reversed" ? "reversed" : "standard";
            return (variant, new Board(8, 8), new OthelloLogic
            {
                FewerDiscsWins = variant == "reversed"
            });
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic)
        {
            var ai = new SmartOthelloPlayer(name);
            if (gameLogic is OthelloLogic ol)
            {
                ai.FewerDiscsWins = ol.FewerDiscsWins;
            }
            return ai;
        }

        protected override IPlayer CreateHintAiPlayer(IGameLogic gameLogic, IPlayer player, Enumerations.AiStance stance)
        {
            var ai = (SmartOthelloPlayer)CreateSmartAiPlayer(player?.Name ?? "Hint", gameLogic);
            ai.Stance = stance;
            if (gameLogic is OthelloLogic ol && player != null && ol.PlayerPieces.TryGetValue(player, out var piece))
            {
                ai.AssignedSymbol = piece.Value;
            }
            return ai;
        }
    }
}
