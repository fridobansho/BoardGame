namespace BoardGame.Addon.CardGames.Implementations.Klondike
{
    using System.Collections.Generic;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class KlondikePlugin : GamePluginBase
    {
        public override string GameType => "klondike";
        public override string DisplayName => "Klondike Solitaire";
        public override string ShortName => "Klondike";
        public override string Icon => "🃏";
        public override string CategoryId => "card";
        public override string CategoryLabel => "Card Games";
        public override string CategoryIcon => "🃏";
        public override string PackId => "card-games";
        public override string PackName => "Card Games Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 7;
        public override int DefaultHeight => 1;
        public override bool IsSoloOnlyPuzzle => true;

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("solitaire")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("draw1", "Draw 1", "Turn 1 card at a time from the stock."),
            new GameVariantDefinition("draw3", "Draw 3", "Turn 3 cards at a time from the stock for a classic challenge.")
        };

        public override string RulesSummary => "🃏 KLONDIKE SOLITAIRE:\nBuild 4 suit foundations Ace→King. Stack tableau cards in alternating colors descending.";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            int drawCount = options.Variant == "draw3" ? 3 : 1;
            string normVariant = drawCount == 3 ? "draw3" : "draw1";
            IGameLogic logic = options.Mode == "daily"
                ? KlondikeLogic.CreateDaily(drawCount)
                : new KlondikeLogic(seed: null, drawCount: drawCount);
            return (normVariant, new Board(7, 1), logic);
        }

        public override string GetInvalidMoveMessage(string variant) => "Invalid card move.";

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
            if (input.ToX.HasValue)
            {
                var pm = new PieceMove(input.X, input.Y, input.ToX.Value, input.ToY ?? 0);
                result = new ParsedMoveResult(pm, pm.ToX, pm.ToY, $"{player.Name} moved card");
                return true;
            }
            var loc = new Location(input.X, input.Y);
            result = new ParsedMoveResult(loc, input.X, input.Y, $"{player.Name} drew from stock");
            return true;
        }
    }
}
