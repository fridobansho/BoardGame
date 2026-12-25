namespace BoardGame.Tests.Implementations.CardGames
{
    using System.Collections.Generic;
    using System.Linq;
    using BoardGame.Addon.CardGames.Implementations;
    using BoardGame.Addon.CardGames.Implementations.Klondike;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class KlondikeLogicShould
    {
        [Test]
        public void CheckPieceMoveBeforeLocationSoInvalidPieceMoveDoesNotDrawStock()
        {
            var logic = new KlondikeLogic(seed: 7, drawCount: 1);
            var board = new Board(7, 1);
            var p1 = new SimplePlayer("Solo");
            logic.MapPieces(new[] { p1 });
            logic.InitializeBoard(board);

            int initialStock = logic.Stock.Count;
            // PieceMove inherits Location: invalid PieceMove must be rejected, NEVER treated as a stock draw!
            var invalidPieceMove = new PieceMove(3, 0, 2, 0);
            bool valid = logic.IsValidMove(board, p1, invalidPieceMove);
            bool applied = logic.ApplyMove(board, p1, invalidPieceMove);

            if (!valid)
            {
                applied.ShouldBeFalse();
                logic.Stock.Count.ShouldBe(initialStock);
                logic.Waste.Count.ShouldBe(0);
            }

            // Explicitly invalid source column (99) always fails even though it inherits Location
            var oobPieceMove = new PieceMove(99, 0, 2, 0);
            logic.IsValidMove(board, p1, oobPieceMove).ShouldBeFalse();
            logic.ApplyMove(board, p1, oobPieceMove).ShouldBeFalse();
            logic.Stock.Count.ShouldBe(initialStock);
        }

        [Test]
        public void SupportDraw1Draw3AndStockRecycle()
        {
            var draw1 = new KlondikeLogic(seed: 11, drawCount: 1);
            var b1 = new Board(7, 1);
            var p1 = new SimplePlayer("Solo");
            draw1.MapPieces(new[] { p1 });
            draw1.InitializeBoard(b1);

            draw1.Stock.Count.ShouldBe(24);
            draw1.ApplyMove(b1, p1, new Location(0, 0)).ShouldBeTrue();
            draw1.Stock.Count.ShouldBe(23);
            draw1.Waste.Count.ShouldBe(1);

            // Exhaust stock and recycle waste back to stock
            while (draw1.Stock.Count > 0)
                draw1.ApplyMove(b1, p1, new Location(0, 0)).ShouldBeTrue();
            draw1.Stock.Count.ShouldBe(0);
            draw1.Waste.Count.ShouldBe(24);
            draw1.ApplyMove(b1, p1, new Location(0, 0)).ShouldBeTrue();
            draw1.Stock.Count.ShouldBe(24);
            draw1.Waste.Count.ShouldBe(0);

            var draw3 = new KlondikeLogic(seed: 11, drawCount: 3);
            var b3 = new Board(7, 1);
            draw3.MapPieces(new[] { p1 });
            draw3.InitializeBoard(b3);
            draw3.ApplyMove(b3, p1, new Location(0, 0)).ShouldBeTrue();
            draw3.Waste.Count.ShouldBe(3);
            draw3.Stock.Count.ShouldBe(21);
        }

        [Test]
        public void RoundTripCustomStateDetectWinAndGuardEmptyStockHint()
        {
            var logic = new KlondikeLogic(seed: 5, drawCount: 1);
            var board = new Board(7, 1);
            var p1 = new SimplePlayer("Solo");
            logic.MapPieces(new[] { p1 });
            logic.InitializeBoard(board);

            // Round-trip state after drawing
            logic.ApplyMove(board, p1, new Location(0, 0)).ShouldBeTrue();
            var exported = logic.ExportCustomState(new[] { p1 });
            var restored = new KlondikeLogic(seed: 999, drawCount: 1);
            restored.MapPieces(new[] { p1 });
            restored.InitializeBoard(new Board(7, 1));
            restored.ImportCustomState(new[] { p1 }, exported);
            restored.Stock.ShouldBe(logic.Stock);
            restored.Waste.ShouldBe(logic.Waste);

            // Simulate complete foundations (win state)
            var wonState = new Dictionary<string, string>
            {
                ["stock"] = "[]",
                ["waste"] = "[]",
                ["foundations"] = System.Text.Json.JsonSerializer.Serialize(
                    Enumerable.Range(0, 4).Select(s => Enumerable.Range(1, 13).Select(r => CardDeck.EncodeCard(s, r, true)).ToList()).ToArray()),
                ["tableau"] = "[[],[],[],[],[],[],[]]",
                ["score"] = "520"
            };
            logic.ImportCustomState(new[] { p1 }, wonState);
            logic.GetWinners(board, new[] { p1 }).Single().ShouldBe(p1);

            // Empty stock/waste/tableau -> hint must be null (no bogus draw hint)
            var plugin = new KlondikePlugin();
            plugin.GetHint(board, logic, p1).ShouldBeNull();
        }
    }
}
