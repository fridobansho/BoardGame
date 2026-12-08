namespace BoardGame.Addon.ClassicStrategy.Implementations.ChineseCheckers
{
    using System.Collections.Generic;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class ChineseCheckersPlugin : GamePluginBase
    {
        public override string GameType => "chinesecheckers";
        public override string DisplayName => "Chinese Checkers";
        public override string ShortName => "Ch. Checkers";
        public override string Icon => "⭐";
        public override string CategoryId => "strategy";
        public override string CategoryLabel => "Strategy & Capture";
        public override string CategoryIcon => "♟️";
        public override string PackId => "classic-strategy";
        public override string PackName => "Classic Strategy Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => ChineseCheckersLogic.GridSize;
        public override int DefaultHeight => ChineseCheckersLogic.GridSize;

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard", "Step 1 space or chain hops over adjacent marbles to fill the opposite star point."),
            new GameVariantDefinition("fast", "Fast (Super-Hops)", "Allow long-range symmetric jumps over marbles for rapid cross-board leaps.")
        };

        public override string RulesSummary => "⭐ CHINESE CHECKERS:\nRace all 10 of your marbles across the 6-pointed star into the opposite triangle. Chain hops over any marble!";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            string variant = options.Variant == "fast" ? "fast" : "standard";
            var logic = new ChineseCheckersLogic { IsFastVariant = variant == "fast" };
            return (variant, new Board(ChineseCheckersLogic.GridSize, ChineseCheckersLogic.GridSize), logic);
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) =>
            new SmartChineseCheckersPlayer(name);

        public override string GetInvalidMoveMessage(string variant) => "Invalid Chinese Checkers move.";

        public override bool TryParseMove(
            GameMoveInput input,
            IBoard board,
            IPlayer player,
            IGameLogic logic,
            out ParsedMoveResult result,
            out string error)
        {
            result = null;
            error = null;
            if (!input.ToX.HasValue || !input.ToY.HasValue)
            {
                error = "Select a marble and a destination hole.";
                return false;
            }
            var pm = new PieceMove(input.X, input.Y, input.ToX.Value, input.ToY.Value);
            result = new ParsedMoveResult(pm, pm.ToX, pm.ToY, $"{player.Name} moved ({pm.FromX},{pm.FromY})→({pm.ToX},{pm.ToY})");
            return true;
        }

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            if (board == null || gameLogic is not ChineseCheckersLogic cc) return null;
            var ai = new SmartChineseCheckersPlayer("Hint");
            if (ai.GetBestMove(board, cc, player) is PieceMove best)
            {
                return new GameHintResult(
                    X: best.FromX, Y: best.FromY,
                    ToX: best.ToX, ToY: best.ToY,
                    HintType: "tactical",
                    Reason: $"Advance marble from ({best.FromX},{best.FromY}) to ({best.ToX},{best.ToY}).",
                    Stance: stance);
            }
            return null;
        }
    }
}
