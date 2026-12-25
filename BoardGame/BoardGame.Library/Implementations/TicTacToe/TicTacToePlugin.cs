namespace BoardGame.Library.Implementations.TicTacToe
{
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Tic-Tac-Toe and Gomoku.</summary>
    public sealed class TicTacToePlugin : GamePluginBase
    {
        public override string GameType => "tictactoe";
        public override string DisplayName => "Tic-Tac-Toe & Gomoku";
        public override string ShortName => "Tic-Tac-Toe & Gomoku";
        public override string Icon => "❌";
        public override string CategoryId => "alignment";
        public override string CategoryLabel => "Line & Connection";
        public override string CategoryIcon => "🎯";
        public override int DefaultWidth => 3;
        public override int DefaultHeight => 3;

        public override IReadOnlyList<GameGridOption> GridOptions { get; } = new[]
        {
            new GameGridOption("3×3 (Classic)", 3, 3),
            new GameGridOption("4×4 (4-in-a-Row)", 4, 4),
            new GameGridOption("5×5 (4-in-a-Row)", 5, 5),
            new GameGridOption("9×9 (Mini Gomoku)", 9, 9),
            new GameGridOption("15×15 (Gomoku)", 15, 15)
        };

        public override string RulesSummary => "❌⭕ TIC-TAC-TOE & GOMOKU:\nAlign 3 in a row on 3×3, 4 on 4×4/5×5, or 5 in a row on 9×9/15×15!";

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("ttt"),
            new GameAlias("tic-tac-toe"),
            new GameAlias("tic"),
            new GameAlias("gomoku", DefaultVariant: "gomoku", DefaultWidth: 15, DefaultHeight: 15),
            new GameAlias("five-in-a-row", DefaultVariant: "gomoku", DefaultWidth: 15, DefaultHeight: 15)
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Classic", "Align 3 (on 3x3), 4 (on 4x4/5x5), or 5 (on 9x9+) in a row to win."),
            new GameVariantDefinition("gomoku", "Gomoku (5-in-a-Row)", "Classic 5-in-a-row stone alignment."),
            new GameVariantDefinition("exact5", "Exact Line Only", "Exact target length wins; overlines of 6+ do not count."),
            new GameVariantDefinition("misere", "Misère", "Reverse rules: completing a line loses!")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            string variant = options.Variant is "gomoku" or "exact5" or "misere" ? options.Variant : "standard";
            int defaultSize = (variant == "gomoku" || variant == "exact5") ? 15 : 3;
            int size = options.CustomWidth is >= 3 and <= 19 ? options.CustomWidth.Value : defaultSize;
            var board = new Board(size, size);
            var logic = new TicTacToeLogic
            {
                TargetLength = ((variant == "gomoku" || variant == "exact5") && size >= 5) ? 5 : 0,
                ExactTargetOnly = variant == "exact5",
                IsMisere = variant == "misere"
            };
            return (variant, board, logic);
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic)
        {
            var ai = new MinimaxPlayer(name);
            if (gameLogic is TicTacToeLogic ttt)
            {
                ai.TargetLength = ttt.TargetLength;
                ai.ExactTargetOnly = ttt.ExactTargetOnly;
                ai.IsMisere = ttt.IsMisere;
            }
            return ai;
        }

        protected override IPlayer CreateHintAiPlayer(IGameLogic gameLogic, IPlayer player, Enumerations.AiStance stance)
        {
            var ai = (MinimaxPlayer)CreateSmartAiPlayer(player?.Name ?? "Hint", gameLogic);
            ai.Stance = stance;
            if (gameLogic is TicTacToeLogic ttt && player != null && ttt.PlayerPieces.TryGetValue(player, out var piece))
            {
                ai.AssignedPiece = piece;
            }
            return ai;
        }

        public override string NormalizeLegacyPieceValue(string rawGameType, string value)
        {
            if (string.Equals(rawGameType, "gomoku", System.StringComparison.OrdinalIgnoreCase))
            {
                if (value == "B") return "X";
                if (value == "W") return "O";
            }
            return value;
        }
    }
}
