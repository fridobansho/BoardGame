namespace BoardGame.Library.Implementations.Wordle
{
    using System.Collections.Generic;
    using System.Linq;
    using Enumerations;
    using Interfaces;

    /// <summary>Plugin definition for Wordle.</summary>
    public sealed class WordlePlugin : GamePluginBase
    {
        public override string GameType => "wordle";
        public override string DisplayName => "Wordle";
        public override string ShortName => "Wordle";
        public override string Icon => "🟩";
        public override string CategoryId => "puzzles";
        public override string CategoryLabel => "Word & Puzzles";
        public override string CategoryIcon => "🧩";
        public override string PackId => "classic-puzzles";
        public override string PackName => "Classic Puzzles & Board Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 5;
        public override int DefaultHeight => 6;
        public override bool IsSoloOnlyPuzzle => true;
        public override bool SupportsUndo => false;
        public override bool IncrementGameNumberOnDailyReset => true;

        public override string RulesSummary => "🟩 WORDLE:\nGuess the 5-letter secret word in 6 tries. Green = right spot, Yellow = wrong spot.";

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("wordguess")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard", "Guess the 5-letter English word in 6 tries."),
            new GameVariantDefinition("any_word", "Any 5 Letters", "Allow any 5-letter A-Z combination as a guess.")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            string variant = options.Variant == "any_word" ? "any_word" : "standard";
            var board = new Board(WordleLogic.WordLength, WordleLogic.MaxGuesses);
            var logic = options.Mode == "daily" ? WordleLogic.CreateDaily() : new WordleLogic();
            logic.AllowAnyLetters = variant == "any_word";
            return (variant, board, logic);
        }

        public override string GetInvalidMoveMessage(string variant) =>
            variant == "any_word"
                ? "Enter any 5 letters (A-Z)."
                : "Not in word list. Enter a valid 5-letter English word.";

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
            if (input.Digit.HasValue)
            {
                error = "Digit moves are only supported in Sudoku and Minesweeper.";
                return false;
            }
            if (input.Placements is not { Count: > 0 })
            {
                error = "Submit a 5-letter word.";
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
            string guessedWord = new string(wm.Placements.OrderBy(p => p.X).Select(p => p.Letter).ToArray());
            result = new ParsedMoveResult(
                wm,
                wm.Placements[0].X,
                wm.Placements[0].Y,
                $"{player.Name} guessed {guessedWord}");
            return true;
        }

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            if (board == null) return null;
            if (gameLogic is WordleLogic wl && wl.IsSolved) return null;

            int nextRow = 0;
            var constraints = new List<(string Guess, string Feedback)>();
            for (int y = 0; y < board.Height; y++)
            {
                var gChars = new char[5];
                var fChars = new char[5];
                bool rowFilled = true;
                for (int x = 0; x < 5; x++)
                {
                    string v = board.PieceAt(x, y)?.Value;
                    if (string.IsNullOrEmpty(v) || v.Length < 2)
                    {
                        rowFilled = false;
                        break;
                    }
                    fChars[x] = v[0];
                    gChars[x] = v[1];
                }
                if (rowFilled)
                {
                    constraints.Add((new string(gChars), new string(fChars)));
                    nextRow = y + 1;
                }
                else
                {
                    break;
                }
            }

            if (nextRow >= board.Height) return null;

            var candidates = new List<string>();
            foreach (var word in WordleDictionary.AnswerWords)
            {
                bool ok = true;
                foreach (var (guess, fb) in constraints)
                {
                    if (!MatchesWordleFeedback(word, guess, fb)) { ok = false; break; }
                }
                if (ok) candidates.Add(word);
            }

            if (candidates.Count == 0)
            {
                return new GameHintResult(SuggestedText: "CRANE", HintType: "solve", Reason: "No exact dictionary match; try 'CRANE' to gather clues.", Stance: stance);
            }

            // Score candidates by unique letter frequency across remaining candidates
            var freq = new int[26];
            foreach (var w in candidates)
            {
                for (int i = 0; i < 5; i++) freq[w[i] - 'A']++;
            }

            string bestWord = candidates[0];
            int bestScore = -1;
            foreach (var w in candidates)
            {
                int mask = 0;
                int s = 0;
                for (int i = 0; i < 5; i++)
                {
                    int idx = w[i] - 'A';
                    if ((mask & (1 << idx)) == 0)
                    {
                        mask |= (1 << idx);
                        s += freq[idx];
                    }
                }
                if (s > bestScore) { bestScore = s; bestWord = w; }
            }

            var placements = new List<GameTilePlacement>(5);
            for (int i = 0; i < 5; i++) placements.Add(new GameTilePlacement(i, nextRow, bestWord[i]));

            return new GameHintResult(
                X: 0,
                Y: nextRow,
                Placements: placements,
                SuggestedText: bestWord,
                HintType: "solve",
                Reason: $"Try '{bestWord}' ({candidates.Count} possible answer{(candidates.Count == 1 ? "" : "s")} remaining).",
                Stance: stance);
        }

        private static bool MatchesWordleFeedback(string candidate, string guess, string feedback)
        {
            var remaining = new int[26];
            for (int i = 0; i < 5; i++)
            {
                if (feedback[i] == 'G')
                {
                    if (candidate[i] != guess[i]) return false;
                }
                else
                {
                    if (candidate[i] == guess[i]) return false;
                    remaining[candidate[i] - 'A']++;
                }
            }
            for (int i = 0; i < 5; i++)
            {
                if (feedback[i] == 'Y')
                {
                    int idx = guess[i] - 'A';
                    if (remaining[idx] <= 0) return false;
                    remaining[idx]--;
                }
            }
            for (int i = 0; i < 5; i++)
            {
                if (feedback[i] == 'B')
                {
                    if (remaining[guess[i] - 'A'] > 0) return false;
                }
            }
            return true;
        }
    }
}
