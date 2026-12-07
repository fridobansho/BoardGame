namespace BoardGame.Library.Implementations.Minesweeper
{
    using System;
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Minesweeper.</summary>
    public sealed class MinesweeperPlugin : GamePluginBase
    {
        public override string GameType => "minesweeper";
        public override string DisplayName => "Minesweeper";
        public override string ShortName => "Minesweeper";
        public override string Icon => "💣";
        public override string CategoryId => "puzzles";
        public override string CategoryLabel => "Word & Puzzles";
        public override string CategoryIcon => "🧩";
        public override string PackId => "classic-puzzles";
        public override string PackName => "Classic Puzzles & Board Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 9;
        public override int DefaultHeight => 9;
        public override bool IsSoloOnlyPuzzle => true;

        public override IReadOnlyList<GameGridOption> GridOptions { get; } = new[]
        {
            new GameGridOption("9×9 (10 Mines)", 9, 9),
            new GameGridOption("6×6 (5 Mines)", 6, 6),
            new GameGridOption("12×12 (22 Mines)", 12, 12)
        };

        public override string RulesSummary => "💣 MINESWEEPER:\nReveal all safe squares without detonating a mine. Right-click or toggle Flag mode to mark mines.";

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("mines")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard", "Classic mine density."),
            new GameVariantDefinition("easy_puzzle", "Easy Puzzle", "Fewer mines for a gentler sweep."),
            new GameVariantDefinition("hard_puzzle", "Hard Puzzle", "50% more mines for an intense sweep.")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            int width = options.CustomWidth is >= 6 and <= 12 ? options.CustomWidth.Value : MinesweeperLogic.DefaultSize;
            int height = options.CustomHeight is >= 6 and <= 12 ? options.CustomHeight.Value : width;
            int defaultMines = width <= 6 ? 5 : (width >= 12 ? 22 : MinesweeperLogic.DefaultMines);
            int mines = options.Variant == "hard_puzzle"
                ? (int)Math.Round(defaultMines * 1.5)
                : (options.Variant == "easy_puzzle" ? Math.Max(3, defaultMines / 2) : defaultMines);
            var board = new Board(width, height);
            var logic = options.Mode == "daily"
                ? new MinesweeperLogic(MinesweeperLogic.GetDailySeed(), mines)
                : new MinesweeperLogic(null, mines);
            return (options.Variant, board, logic);
        }

        public override bool TryParseMove(
            GameMoveInput input,
            IBoard board,
            IPlayer player,
            IGameLogic logic,
            out ParsedMoveResult result,
            out string error)
        {
            if (input.Digit.HasValue)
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
                if (input.Digit.Value != 1)
                {
                    error = "Use digit 1 to toggle a Minesweeper flag.";
                    return false;
                }

                var flagMove = new SudokuMove(input.X, input.Y, 1);
                result = new ParsedMoveResult(
                    flagMove,
                    input.X,
                    input.Y,
                    $"{player.Name} toggled flag at ({input.X}, {input.Y})",
                    IsNonTurnAction: true);
                return true;
            }

            return base.TryParseMove(input, board, player, logic, out result, out error);
        }
    }
}
