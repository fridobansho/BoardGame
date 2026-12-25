namespace BoardGame.Library.Implementations.Scrabble
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Enumerations;
    using Interfaces;

    /// <summary>Plugin definition for Scrabble.</summary>
    public sealed class ScrabblePlugin : GamePluginBase
    {
        public override string GameType => "scrabble";
        public override string DisplayName => "Scrabble";
        public override string ShortName => "Scrabble";
        public override string Icon => "🔤";
        public override string CategoryId => "puzzles";
        public override string CategoryLabel => "Word & Puzzles";
        public override string CategoryIcon => "🧩";
        public override string PackId => "classic-puzzles";
        public override string PackName => "Classic Puzzles & Board Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 15;
        public override int DefaultHeight => 15;
        public override bool ReinitializeOnGuestJoin => true;

        public override string RulesSummary => "🔤 SCRABBLE:\nPlace letter tiles on the board to form valid English words and score bonus multipliers!";

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard", "Classic 100-tile bag with standard board bonuses."),
            new GameVariantDefinition("blitz", "Blitz", "Shorter tile bag for faster matches."),
            new GameVariantDefinition("double_bonus", "Double Bonus", "Doubled letter and word bonus squares.")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            string variant = options.Variant is "blitz" or "double_bonus" ? options.Variant : "standard";
            var board = new Board(ScrabbleLogic.DefaultSize, ScrabbleLogic.DefaultSize);
            var logic = new ScrabbleLogic
            {
                IsShortBag = variant == "blitz",
                DoubleBonuses = variant == "double_bonus"
            };
            return (variant, board, logic);
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) => new SmartScrabblePlayer(name);

        public override string GetInvalidMoveMessage(string variant) =>
            "Invalid word placement. Check dictionary, center/connection, and rack tiles.";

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
            if (input.Digit.HasValue)
            {
                error = "Digit moves are only supported in Sudoku and Minesweeper.";
                return false;
            }
            if (input.IsPass)
            {
                result = new ParsedMoveResult(WordMove.Pass, null, null, $"{player.Name} passed their turn");
                return true;
            }
            if (input.Placements is not { Count: > 0 })
            {
                error = "Place at least one tile to form a valid word.";
                return false;
            }

            var tilePlacements = new List<TilePlacement>(input.Placements.Count);
            foreach (var p in input.Placements)
            {
                if (p.Letter == '\0' || char.IsWhiteSpace(p.Letter))
                {
                    error = "Invalid tile letter.";
                    return false;
                }
                tilePlacements.Add(new TilePlacement(p.X, p.Y, char.ToUpperInvariant(p.Letter)));
            }

            var wm = new WordMove(tilePlacements);
            result = new ParsedMoveResult(
                wm,
                wm.Placements[0].X,
                wm.Placements[0].Y,
                $"{player.Name} played {wm.Placements.Count} tile(s)");
            return true;
        }

        public override IMove SelectFallbackAiMove(
            IBoard board,
            IGameLogic gameLogic,
            IPlayer aiPlayer,
            Func<IPlayer, IMove, bool> isMoveValid) => WordMove.Pass;

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            if (board == null || gameLogic is not ScrabbleLogic scrabble) return null;
            var candidates = ScrabbleMoveGenerator.GenerateScoredCandidateMoves(board, scrabble, player, maxCandidates: 150);
            if (candidates.Count == 0)
            {
                return new GameHintResult(IsPass: true, HintType: "best", Reason: "No valid words available — pass your turn.", Stance: stance);
            }

            var best = candidates.OrderByDescending(c => c.Score).First();
            var placements = best.Move.Placements
                .Select(p => new GameTilePlacement(p.X, p.Y, p.Letter))
                .ToList();
            string word = BuildFormedWordText(board, best.Move.Placements);
            return new GameHintResult(
                X: placements[0].X,
                Y: placements[0].Y,
                Placements: placements,
                SuggestedText: word,
                HintType: stance == AiStance.CounterDraw ? "counter" : "best",
                Reason: $"Play '{word}' for ~{best.Score} pts.",
                Stance: stance);
        }

        private static string BuildFormedWordText(IBoard board, IReadOnlyList<TilePlacement> placements)
        {
            if (placements == null || placements.Count == 0) return string.Empty;
            var map = placements.ToDictionary(p => (p.X, p.Y), p => p.Letter);
            bool horiz = placements.Count == 1
                ? (board.CheckBounds(placements[0].X - 1, placements[0].Y) && board.PieceAt(placements[0].X - 1, placements[0].Y)?.Value != BlankPiece.BlankValue)
                  || (board.CheckBounds(placements[0].X + 1, placements[0].Y) && board.PieceAt(placements[0].X + 1, placements[0].Y)?.Value != BlankPiece.BlankValue)
                : placements.All(p => p.Y == placements[0].Y);
            int dx = horiz ? 1 : 0;
            int dy = horiz ? 0 : 1;
            int sx = placements[0].X;
            int sy = placements[0].Y;
            string GetLetter(int x, int y)
            {
                if (map.TryGetValue((x, y), out char c)) return c.ToString();
                if (!board.CheckBounds(x, y)) return null;
                var v = board.PieceAt(x, y)?.Value;
                return string.IsNullOrEmpty(v) || v == BlankPiece.BlankValue ? null : v;
            }
            while (GetLetter(sx - dx, sy - dy) != null) { sx -= dx; sy -= dy; }
            var sb = new System.Text.StringBuilder();
            for (int x = sx, y = sy; ; x += dx, y += dy)
            {
                var l = GetLetter(x, y);
                if (l == null) break;
                sb.Append(l);
            }
            return sb.ToString();
        }
    }
}
