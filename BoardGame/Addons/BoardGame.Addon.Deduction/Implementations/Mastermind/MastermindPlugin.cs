namespace BoardGame.Addon.Deduction.Implementations.Mastermind
{
    using System.Collections.Generic;
    using System.Linq;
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
    }
}
