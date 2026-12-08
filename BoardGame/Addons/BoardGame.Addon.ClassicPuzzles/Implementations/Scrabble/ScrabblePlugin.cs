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
            var board = new Board(ScrabbleLogic.DefaultSize, ScrabbleLogic.DefaultSize);
            var logic = new ScrabbleLogic
            {
                IsShortBag = options.Variant == "blitz",
                DoubleBonuses = options.Variant == "double_bonus"
            };
            return (options.Variant, board, logic);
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

            var best = candidates[0];
            var placements = best.Move.Placements
                .Select(p => new GameTilePlacement(p.X, p.Y, p.Letter))
                .ToList();
            string word = new string(best.Move.Placements.OrderBy(p => p.X).ThenBy(p => p.Y).Select(p => p.Letter).ToArray());
            return new GameHintResult(
                X: placements[0].X,
                Y: placements[0].Y,
                Placements: placements,
                SuggestedText: word,
                HintType: stance == AiStance.CounterDraw ? "counter" : "best",
                Reason: $"Play '{word}' for ~{best.Score} pts.",
                Stance: stance);
        }
    }
}
