namespace BoardGame.Library.Implementations.Wordle
{
    using System.Collections.Generic;
    using System.Linq;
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
            var board = new Board(WordleLogic.WordLength, WordleLogic.MaxGuesses);
            var logic = options.Mode == "daily" ? WordleLogic.CreateDaily() : new WordleLogic();
            logic.AllowAnyLetters = options.Variant == "any_word";
            return (options.Variant, board, logic);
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
    }
}
