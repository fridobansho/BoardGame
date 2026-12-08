namespace BoardGame.Addon.CardGames.Implementations.FreeCell
{
    using System.Collections.Generic;
    using BoardGame.Library.Enumerations;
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

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            if (board == null || gameLogic is not FreeCellLogic fc) return null;

            // 1. Check moves to Foundation (toX == 2)
            for (int fcIdx = 0; fcIdx < 4; fcIdx++)
            {
                if (string.IsNullOrEmpty(fc.FreeCells[fcIdx])) continue;
                for (int f = 0; f < 4; f++)
                {
                    var pm = new PieceMove(1, fcIdx, 2, f);
                    if (fc.IsValidMove(board, player, pm))
                        return new GameHintResult(X: 1, Y: fcIdx, ToX: 2, ToY: f, HintType: "solve", Reason: "Move FreeCell card to Foundation.", Stance: stance);
                }
            }
            for (int col = 0; col < 8; col++)
            {
                var pile = fc.Tableau[col];
                if (pile.Count == 0) continue;
                int topY = pile.Count - 1;
                for (int f = 0; f < 4; f++)
                {
                    var pm = new PieceMove(3 + col, topY, 2, f);
                    if (fc.IsValidMove(board, player, pm))
                        return new GameHintResult(X: 3 + col, Y: topY, ToX: 2, ToY: f, HintType: "solve", Reason: $"Move top card from column {col + 1} to Foundation.", Stance: stance);
                }
            }

            // 2. Check FreeCell -> Tableau
            for (int fcIdx = 0; fcIdx < 4; fcIdx++)
            {
                if (string.IsNullOrEmpty(fc.FreeCells[fcIdx])) continue;
                for (int dest = 0; dest < 8; dest++)
                {
                    if (fc.Tableau[dest].Count == 0) continue;
                    var pm = new PieceMove(1, fcIdx, 3 + dest, 0);
                    if (fc.IsValidMove(board, player, pm))
                        return new GameHintResult(X: 1, Y: fcIdx, ToX: 3 + dest, ToY: 0, HintType: "solve", Reason: $"Place FreeCell card onto column {dest + 1}.", Stance: stance);
                }
            }

            // 3. Check Tableau -> Tableau
            for (int col = 0; col < 8; col++)
            {
                var pile = fc.Tableau[col];
                if (pile.Count == 0) continue;
                for (int startY = 0; startY < pile.Count; startY++)
                {
                    for (int dest = 0; dest < 8; dest++)
                    {
                        if (dest == col) continue;
                        if (startY == 0 && fc.Tableau[dest].Count == 0) continue; // avoid pointless empty-to-empty move
                        var pm = new PieceMove(3 + col, startY, 3 + dest, 0);
                        if (fc.IsValidMove(board, player, pm))
                            return new GameHintResult(X: 3 + col, Y: startY, ToX: 3 + dest, ToY: 0, HintType: "solve", Reason: $"Move stack from column {col + 1} to column {dest + 1}.", Stance: stance);
                    }
                }
            }

            // 4. Move top card to FreeCell if available
            for (int fcIdx = 0; fcIdx < 4; fcIdx++)
            {
                if (!string.IsNullOrEmpty(fc.FreeCells[fcIdx])) continue;
                for (int col = 0; col < 8; col++)
                {
                    if (fc.Tableau[col].Count <= 1) continue;
                    var pm = new PieceMove(3 + col, fc.Tableau[col].Count - 1, 1, fcIdx);
                    if (fc.IsValidMove(board, player, pm))
                        return new GameHintResult(X: 3 + col, Y: fc.Tableau[col].Count - 1, ToX: 1, ToY: fcIdx, HintType: "solve", Reason: $"Park top card of column {col + 1} in FreeCell {fcIdx + 1}.", Stance: stance);
                }
            }

            return null;
        }
    }
}
