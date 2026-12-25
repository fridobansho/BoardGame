namespace BoardGame.Tests.Implementations.TerritoryTile
{
    using System.Linq;
    using BoardGame.Addon.TerritoryTile.Implementations.Dominoes;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class DominoesLogicShould
    {
        [Test]
        public void RejectMovesBeforeInitializeAndSubtypeMovesAndPostWin()
        {
            var uninit = new DominoesLogic(seed: 3);
            var board = new Board(15, 3);
            var p1 = new SimplePlayer("Alice");
            var p2 = new SimplePlayer("Bob");
            uninit.MapPieces(new[] { p1, p2 });
            uninit.IsValidMove(board, p1, new Location(0, 0)).ShouldBeFalse();

            uninit.InitializeBoard(board);
            uninit.Hands[0].Count.ShouldBe(7);
            uninit.Hands[1].Count.ShouldBe(7);
            uninit.IsValidMove(board, p1, new PieceMove(0, 0, 1, 0)).ShouldBeFalse();

            // Play legal opening move
            var legal = uninit.GetLegalMoves(board, p1);
            legal.Count.ShouldBeGreaterThan(0);
            var loc = (Location)legal[0];
            uninit.ApplyMove(board, p1, loc).ShouldBeTrue();
            uninit.Hands[0].Count.ShouldBe(6);
            uninit.LeftEnd.ShouldBeGreaterThanOrEqualTo(0);
            uninit.RightEnd.ShouldBeGreaterThanOrEqualTo(0);

            // Empty P1 hand via state import -> P1 wins, further moves blocked
            var state = uninit.ExportCustomState(new[] { p1, p2 });
            state["p1Hand"] = "[]";
            uninit.ImportCustomState(new[] { p1, p2 }, state);
            uninit.GetWinners(board, new[] { p1, p2 }).Single().ShouldBe(p1);
            uninit.IsValidMove(board, p2, new Location(-1, 0)).ShouldBeFalse();
        }

        [Test]
        public void SmartDominoesPlayerAndPluginProvideLegalMovesForBothPlayers()
        {
            var logic = new DominoesLogic(seed: 9);
            var board = new Board(15, 3);
            var ai = new SmartDominoesPlayer("DomBot", logic);
            var p2 = new SimplePlayer("Bob");
            logic.MapPieces(new IPlayer[] { ai, p2 });
            logic.InitializeBoard(board);

            var move = ai.GetMove(board);
            logic.IsValidMove(board, ai, move).ShouldBeTrue();
            logic.ApplyMove(board, ai, move).ShouldBeTrue();

            var plugin = new DominoesPlugin();
            var hint = plugin.GetHint(board, logic, p2);
            hint.ShouldNotBeNull();
            logic.IsValidMove(board, p2, new Location(hint.X!.Value, hint.Y!.Value)).ShouldBeTrue();
        }
    }
}
