namespace BoardGame.Tests.Implementations.TerritoryTile
{
    using System.Linq;
    using BoardGame.Addon.TerritoryTile.Implementations.DotsAndBoxes;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class DotsAndBoxesLogicShould
    {
        [Test]
        public void CompleteBoxKeepTurnRoundTripCustomStateAndHandleEmptyPlayers()
        {
            var logic = new DotsAndBoxesLogic();
            var board = new Board(3, 3); // 1x1 single box
            var p1 = new SimplePlayer("Alice");
            var p2 = new SimplePlayer("Bob");
            logic.MapPieces(new[] { p1, p2 });
            logic.InitializeBoard(board);

            // Empty players list returns empty without throwing
            logic.GetWinners(board, System.Array.Empty<IPlayer>()).ShouldBeEmpty();

            // Draw 3 edges of the single box
            logic.ApplyMove(board, p1, new Location(1, 0)).ShouldBeTrue();
            logic.ShouldKeepTurn(board, p1, p2, out _).ShouldBeFalse();
            logic.ApplyMove(board, p2, new Location(0, 1)).ShouldBeTrue();
            logic.ApplyMove(board, p1, new Location(2, 1)).ShouldBeTrue();
            logic.ApplyMove(board, p2, new Location(1, 2)).ShouldBeTrue();

            // Box claimed and game finished (no remaining moves -> ShouldKeepTurn false)
            logic.GetScore(p2).ShouldBe(1);
            logic.GetWinners(board, new[] { p1, p2 }).Single().ShouldBe(p2);
            logic.ShouldKeepTurn(board, p2, p1, out _).ShouldBeFalse();

            // ICustomStateGameLogic round-trip
            var exported = logic.ExportCustomState(new[] { p1, p2 });
            var restored = new DotsAndBoxesLogic();
            restored.MapPieces(new[] { p1, p2 });
            restored.ImportCustomState(new[] { p1, p2 }, exported);
            restored.GetScore(p2).ShouldBe(1);
            restored.GetScore(p1).ShouldBe(0);
        }
    }
}
