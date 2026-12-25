namespace BoardGame.Library.Implementations.Sudoku
{
    using System.Collections.Generic;
    using Enumerations;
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
            string variant = options.Variant is "easy_puzzle" or "hard_puzzle" ? options.Variant : "standard";
            var board = new Board(SudokuLogic.DefaultSize, SudokuLogic.DefaultSize);
            bool isDaily = options.Mode == "daily";
            int emptyCount = variant switch
            {
                "easy_puzzle" => 28,
                "hard_puzzle" => 50,
                _ => isDaily ? 40 : (options.AiDifficulty == "easy" ? 32 : 42)
            };
            IGameLogic logic = isDaily
                ? SudokuLogic.CreateDaily(utcDate: null, emptyCells: emptyCount)
                : new SudokuLogic(seed: null, emptyCells: emptyCount);
            return (variant, board, logic);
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

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            if (board == null || gameLogic is not SudokuLogic sudoku) return null;

            int fallbackX = -1, fallbackY = -1, fallbackDigit = 0;

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (SudokuLogic.GetDigitAt(board, x, y) != 0) continue;

                    int solDigit = sudoku.GetSolutionAt(x, y);
                    int validCount = 0;
                    int onlyValidDigit = 0;
                    int firstValidDigit = 0;

                    for (int d = 1; d <= 9; d++)
                    {
                        if (sudoku.IsValidMove(board, player, new SudokuMove(x, y, d)))
                        {
                            validCount++;
                            if (firstValidDigit == 0) firstValidDigit = d;
                            onlyValidDigit = d;
                        }
                    }

                    if (validCount == 0) continue;

                    int preferredDigit = (solDigit >= 1 && solDigit <= 9 && sudoku.IsValidMove(board, player, new SudokuMove(x, y, solDigit)))
                        ? solDigit
                        : firstValidDigit;

                    if (fallbackX < 0)
                    {
                        fallbackX = x;
                        fallbackY = y;
                        fallbackDigit = preferredDigit;
                    }

                    if (validCount == 1)
                    {
                        return new GameHintResult(
                            X: x,
                            Y: y,
                            Digit: onlyValidDigit,
                            HintType: "solve",
                            Reason: $"Naked single: only {onlyValidDigit} fits at ({x}, {y}).",
                            Stance: stance);
                    }
                }
            }

            if (fallbackX >= 0)
            {
                return new GameHintResult(
                    X: fallbackX,
                    Y: fallbackY,
                    Digit: fallbackDigit,
                    HintType: "solve",
                    Reason: $"Next solvable cell: place {fallbackDigit} at ({fallbackX}, {fallbackY}).",
                    Stance: stance);
            }

            return null;
        }
    }
}
