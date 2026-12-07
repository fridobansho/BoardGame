namespace BoardGame.Library.Implementations.Sudoku
{
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Sudoku.</summary>
    public sealed class SudokuPlugin : GamePluginBase
    {
        public override string GameType => "sudoku";
        public override string DisplayName => "Sudoku";
        public override string ShortName => "Sudoku";
        public override string Icon => "🔢";
        public override string CategoryId => "puzzles";
        public override string CategoryLabel => "Word & Puzzles";
        public override string CategoryIcon => "🧩";
        public override int DefaultWidth => 9;
        public override int DefaultHeight => 9;
        public override bool IsSoloOnlyPuzzle => true;

        public override string RulesSummary => "🔢 SUDOKU:\nFill every 9×9 row, column, and 3×3 box with digits 1-9 without repeats.";

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard", "Balanced 9x9 Sudoku puzzle."),
            new GameVariantDefinition("easy_puzzle", "Easy Puzzle", "More pre-filled clues for a relaxed solve."),
            new GameVariantDefinition("hard_puzzle", "Hard Puzzle", "Fewer clues for a challenging solve.")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            var board = new Board(SudokuLogic.DefaultSize, SudokuLogic.DefaultSize);
            bool isDaily = options.Mode == "daily";
            int emptyCount = options.Variant switch
            {
                "easy_puzzle" => 28,
                "hard_puzzle" => 50,
                _ => isDaily ? 40 : (options.AiDifficulty == "easy" ? 32 : 42)
            };
            IGameLogic logic = isDaily
                ? SudokuLogic.CreateDaily()
                : new SudokuLogic(seed: null, emptyCells: emptyCount);
            return (options.Variant, board, logic);
        }

        public override string GetInvalidMoveMessage(string variant) =>
            "Invalid digit placement. Conflicts with row/column/box or breaks solvability.";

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

            if (input.ToX.HasValue || input.ToY.HasValue)
            {
                error = "Two-square piece moves are only valid in Checkers / Breakthrough.";
                return false;
            }
            if (input.IsPass)
            {
                error = "Passing is only supported in Scrabble.";
                return false;
            }
            if (input.Placements is { Count: > 0 })
            {
                error = "Tile placements are only valid in Scrabble and Wordle.";
                return false;
            }
            if (!input.Digit.HasValue || input.Digit.Value < 1 || input.Digit.Value > 9)
            {
                error = "Select a number from 1 to 9.";
                return false;
            }

            var move = new SudokuMove(input.X, input.Y, input.Digit.Value);
            result = new ParsedMoveResult(move, input.X, input.Y, $"{player.Name} placed {input.Digit.Value} at ({input.X}, {input.Y})");
            return true;
        }
    }
}
