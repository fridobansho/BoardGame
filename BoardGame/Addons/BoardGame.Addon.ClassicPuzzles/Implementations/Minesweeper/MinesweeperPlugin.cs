namespace BoardGame.Library.Implementations.Minesweeper
{
    using System;
    using System.Collections.Generic;
    using Enumerations;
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
            string variant = options.Variant is "easy_puzzle" or "hard_puzzle" ? options.Variant : "standard";
            int width = options.CustomWidth is >= 6 and <= 12 ? options.CustomWidth.Value : MinesweeperLogic.DefaultSize;
            int height = options.CustomHeight is >= 6 and <= 12 ? options.CustomHeight.Value : width;
            int defaultMines = width <= 6 ? 5 : (width >= 12 ? 22 : MinesweeperLogic.DefaultMines);
            int mines = variant == "hard_puzzle"
                ? (int)Math.Round(defaultMines * 1.5)
                : (variant == "easy_puzzle" ? Math.Max(3, defaultMines / 2) : defaultMines);
            var board = new Board(width, height);
            int salt = width * 10000 + height * 100 + mines;
            var logic = options.Mode == "daily"
                ? new MinesweeperLogic(MinesweeperLogic.GetDailySeed(null, salt), mines)
                : new MinesweeperLogic(null, mines);
            return (variant, board, logic);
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

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            if (board == null) return null;
            var ms = gameLogic as MinesweeperLogic;
            if (ms != null && (ms.IsExploded || ms.IsWon)) return null;

            bool anyRevealed = false;
            int bestGuessX = -1, bestGuessY = -1;
            double bestRisk = 2.0;

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    string v = board.PieceAt(x, y)?.Value ?? "H";
                    if (v != "H" && v != "F") anyRevealed = true;
                    if (v.Length == 1 && v[0] >= '1' && v[0] <= '8')
                    {
                        int clue = v[0] - '0';
                        int flagged = 0;
                        var hidden = new List<(int X, int Y)>();
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (dx == 0 && dy == 0) continue;
                                int nx = x + dx, ny = y + dy;
                                if (!board.CheckBounds(nx, ny)) continue;
                                string nv = board.PieceAt(nx, ny)?.Value ?? "H";
                                if (nv == "F") flagged++;
                                else if (nv == "H") hidden.Add((nx, ny));
                            }
                        }

                        if (hidden.Count > 0)
                        {
                            if (flagged == clue)
                            {
                                // Guard against a misplaced user flag causing a mine to be suggested as safe
                                if (ms != null && ms.IsMineAt(hidden[0].X, hidden[0].Y))
                                {
                                    return new GameHintResult(
                                        X: x,
                                        Y: y,
                                        HintType: "warning",
                                        Reason: $"Check your flags around ({x}, {y}) — at least one flag appears misplaced.",
                                        Stance: stance);
                                }
                                return new GameHintResult(
                                    X: hidden[0].X,
                                    Y: hidden[0].Y,
                                    HintType: "solve",
                                    Reason: $"Guaranteed safe cell at ({hidden[0].X}, {hidden[0].Y}) — all {clue} adjacent mines are flagged.",
                                    Stance: stance);
                            }
                            if (flagged + hidden.Count == clue)
                            {
                                return new GameHintResult(
                                    X: hidden[0].X,
                                    Y: hidden[0].Y,
                                    Digit: 1,
                                    HintType: "solve",
                                    Reason: $"Guaranteed mine at ({hidden[0].X}, {hidden[0].Y}) — flag it!",
                                    Stance: stance);
                            }

                            double risk = (double)(clue - flagged) / hidden.Count;
                            if (risk < bestRisk)
                            {
                                bestRisk = risk;
                                bestGuessX = hidden[0].X;
                                bestGuessY = hidden[0].Y;
                            }
                        }
                    }
                }
            }

            if (!anyRevealed)
            {
                int cx = board.Width / 2;
                int cy = board.Height / 2;
                return new GameHintResult(X: cx, Y: cy, HintType: "solve", Reason: $"First click is always safe — start near the center ({cx}, {cy}).", Stance: stance);
            }

            if (bestGuessX >= 0)
            {
                return new GameHintResult(
                    X: bestGuessX,
                    Y: bestGuessY,
                    HintType: "solve",
                    Reason: $"Lowest-risk frontier cell at ({bestGuessX}, {bestGuessY}) (~{(int)Math.Round(bestRisk * 100)}% mine chance).",
                    Stance: stance);
            }

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if ((board.PieceAt(x, y)?.Value ?? "H") == "H")
                    {
                        return new GameHintResult(X: x, Y: y, HintType: "solve", Reason: $"Explore unrevealed cell ({x}, {y}).", Stance: stance);
                    }
                }
            }

            return null;
        }
    }
}
