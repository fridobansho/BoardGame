namespace BoardGame.Addon.CardGames.Implementations.FreeCell
{
    using System.Collections.Generic;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class FreeCellPlugin : GamePluginBase
    {
        public override string GameType => "freecell";
        public override string DisplayName => "FreeCell";
        public override string ShortName => "FreeCell";
        public override string Icon => "♠️";
        public override string CategoryId => "card";
        public override string CategoryLabel => "Card Games";
        public override string CategoryIcon => "🃏";
        public override string PackId => "card-games";
        public override string PackName => "Card Games Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 8;
        public override int DefaultHeight => 1;
        public override bool IsSoloOnlyPuzzle => true;

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard", "Classic 8-column FreeCell with 4 free cells and 4 suit foundations.")
        };

        public override string RulesSummary => "♠️ FREECELL:\nUse the 4 free cells to temporarily hold cards while building all 4 suit foundations Ace→King.";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            IGameLogic logic = options.Mode == "daily" ? FreeCellLogic.CreateDaily() : new FreeCellLogic();
            return ("standard", new Board(8, 1), logic);
        }

        public override string GetInvalidMoveMessage(string variant) => "Invalid FreeCell move.";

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
            if (!input.ToX.HasValue)
            {
                error = "Select a card and a destination.";
                return false;
            }
            var pm = new PieceMove(input.X, input.Y, input.ToX.Value, input.ToY ?? 0);
            result = new ParsedMoveResult(pm, pm.ToX, pm.ToY, $"{player.Name} moved card");
            return true;
        }
    }
}
