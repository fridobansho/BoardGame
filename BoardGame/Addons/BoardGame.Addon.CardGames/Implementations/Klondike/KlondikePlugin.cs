namespace BoardGame.Addon.CardGames.Implementations.Klondike
{
    using System.Collections.Generic;
    using BoardGame.Library.Enumerations;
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

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            if (board == null || gameLogic is not KlondikeLogic kl) return null;

            // 1. Waste -> Foundation or Tableau -> Foundation
            for (int f = 0; f < 4; f++)
            {
                var wasteToFound = new PieceMove(1, 0, 2, f);
                if (kl.IsValidMove(board, player, wasteToFound))
                    return new GameHintResult(X: 1, Y: 0, ToX: 2, ToY: f, HintType: "solve", Reason: "Move Waste card to Foundation.", Stance: stance);

                for (int col = 0; col < 7; col++)
                {
                    var pile = kl.Tableau[col];
                    if (pile.Count == 0) continue;
                    var tabToFound = new PieceMove(3 + col, pile.Count - 1, 2, f);
                    if (kl.IsValidMove(board, player, tabToFound))
                        return new GameHintResult(X: 3 + col, Y: pile.Count - 1, ToX: 2, ToY: f, HintType: "solve", Reason: $"Move top card of column {col + 1} to Foundation.", Stance: stance);
                }
            }

            // 2. Tableau -> Tableau (prioritize revealing face-down cards)
            for (int col = 0; col < 7; col++)
            {
                var pile = kl.Tableau[col];
                if (pile.Count == 0) continue;
                for (int y = 0; y < pile.Count; y++)
                {
                    for (int dest = 0; dest < 7; dest++)
                    {
                        if (dest == col) continue;
                        if (y == 0 && kl.Tableau[dest].Count == 0) continue;
                        var pm = new PieceMove(3 + col, y, 3 + dest, 0);
                        if (kl.IsValidMove(board, player, pm))
                            return new GameHintResult(X: 3 + col, Y: y, ToX: 3 + dest, ToY: 0, HintType: "solve", Reason: $"Move card(s) from column {col + 1} to column {dest + 1}.", Stance: stance);
                    }
                }
            }

            // 3. Waste -> Tableau
            for (int dest = 0; dest < 7; dest++)
            {
                var pm = new PieceMove(1, 0, 3 + dest, 0);
                if (kl.IsValidMove(board, player, pm))
                    return new GameHintResult(X: 1, Y: 0, ToX: 3 + dest, ToY: 0, HintType: "solve", Reason: $"Play Waste card onto column {dest + 1}.", Stance: stance);
            }

            // 4. Draw from stock (only if stock or waste has cards)
            if (kl.IsValidMove(board, player, new Location(0, 0)))
            {
                return new GameHintResult(X: 0, Y: 0, HintType: "solve", Reason: "Draw from the Stock pile.", Stance: stance);
            }

            return null;
        }
    }
}
