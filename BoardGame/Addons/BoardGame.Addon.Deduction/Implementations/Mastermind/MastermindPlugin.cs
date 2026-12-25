namespace BoardGame.Addon.Deduction.Implementations.Mastermind
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class MastermindPlugin : GamePluginBase
    {
        public override string GameType => "mastermind";
        public override string DisplayName => "Mastermind";
        public override string ShortName => "Mastermind";
        public override string Icon => "🔍";
        public override string CategoryId => "deduction";
        public override string CategoryLabel => "Deduction";
        public override string CategoryIcon => "🔍";
        public override string PackId => "deduction";
        public override string PackName => "Deduction Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 4;
        public override int DefaultHeight => 10;
        public override bool IsSoloOnlyPuzzle => true;
        public override bool SupportsUndo => false;
        public override bool IncrementGameNumberOnDailyReset => true;

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard (6 Colors)", "Crack the 4-peg secret code in 10 guesses.")
        };

        public override string RulesSummary => "🔍 MASTERMIND:\nGuess the 4-color secret code in 10 tries. ⚫ = right color & spot, ⚪ = right color, wrong spot.";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            IGameLogic logic = options.Mode == "daily" ? MastermindLogic.CreateDaily() : new MastermindLogic();
            return ("standard", new Board(4, 10), logic);
        }

        public override string GetInvalidMoveMessage(string variant) => "Select 4 color pegs for the current row.";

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
            if (input.Placements is not { Count: 4 })
            {
                error = "Submit 4 color pegs.";
                return false;
            }
            var list = input.Placements.Select(p => new TilePlacement(p.X, p.Y, char.ToUpperInvariant(p.Letter))).ToList();
            var wm = new WordMove(list);
            string code = new string(list.OrderBy(p => p.X).Select(p => p.Letter).ToArray());
            result = new ParsedMoveResult(wm, 0, list[0].Y, $"{player.Name} guessed {code}");
            return true;
        }

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            if (board == null || gameLogic is not MastermindLogic mm || mm.IsSolved || mm.CurrentRow >= MastermindLogic.MaxGuesses)
                return null;

            var colors = MastermindLogic.Colors;
            var history = new List<(string Guess, int Exact, int Color)>();
            for (int r = 0; r < mm.CurrentRow && r < mm.Feedback.Count; r++)
            {
                var chars = new char[MastermindLogic.CodeLength];
                for (int c = 0; c < MastermindLogic.CodeLength; c++)
                {
                    var cell = board.PieceAt(c, r)?.Value;
                    chars[c] = string.IsNullOrEmpty(cell) ? 'R' : cell[0];
                }
                history.Add((new string(chars), mm.Feedback[r][0], mm.Feedback[r][1]));
            }

            if (history.Count == 0)
            {
                const string opener = "RRGB";
                var openPlacements = opener.Select((ch, i) => new GameTilePlacement(i, mm.CurrentRow, ch)).ToList();
                return new GameHintResult(
                    X: 0,
                    Y: mm.CurrentRow,
                    Placements: openPlacements,
                    SuggestedText: opener,
                    HintType: "solve",
                    Reason: "Strong opening guess 'RRGB' (tests 3 colors with a pair).",
                    Stance: stance);
            }

            var candidates = new List<string>();
            for (int a = 0; a < colors.Length; a++)
            for (int b = 0; b < colors.Length; b++)
            for (int c = 0; c < colors.Length; c++)
            for (int d = 0; d < colors.Length; d++)
            {
                string cand = new string(new[] { colors[a], colors[b], colors[c], colors[d] });
                bool ok = true;
                foreach (var (g, ex, co) in history)
                {
                    if (!MatchesMastermind(cand, g, ex, co)) { ok = false; break; }
                }
                if (ok) candidates.Add(cand);
            }

            string best = candidates.Count > 0 ? candidates[0] : "RRGB";
            var placements = best.Select((ch, i) => new GameTilePlacement(i, mm.CurrentRow, ch)).ToList();
            return new GameHintResult(
                X: 0,
                Y: mm.CurrentRow,
                Placements: placements,
                SuggestedText: best,
                HintType: "solve",
                Reason: $"Try '{best}' ({candidates.Count} consistent code{(candidates.Count == 1 ? "" : "s")} remaining).",
                Stance: stance);
        }

        private static bool MatchesMastermind(string cand, string guess, int expectedExact, int expectedColor)
        {
            int exact = 0;
            Span<int> cRem = stackalloc int[26];
            Span<int> gRem = stackalloc int[26];
            for (int i = 0; i < MastermindLogic.CodeLength; i++)
            {
                if (cand[i] == guess[i]) exact++;
                else { cRem[cand[i] - 'A']++; gRem[guess[i] - 'A']++; }
            }
            if (exact != expectedExact) return false;
            int color = 0;
            for (int i = 0; i < 26; i++) color += Math.Min(cRem[i], gRem[i]);
            return color == expectedColor;
        }
    }
}
