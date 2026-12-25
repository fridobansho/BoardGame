namespace BoardGame.Tests.Implementations.RaceDice
{
    using System.Linq;
    using BoardGame.Addon.RaceDice.Implementations.Ludo;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class LudoLogicShould
    {
        [Test]
        public void RejectSubtypeMovesAndTrackLastCoordsAndWin()
        {
            var logic = new LudoLogic(seed: 10);
            var board = new Board(15, 15);
            var p1 = new SimplePlayer("Alice");
            var p2 = new SimplePlayer("Bob");
            logic.MapPieces(new[] { p1, p2 });
            logic.InitializeBoard(board);

            logic.IsValidMove(board, p1, new PieceMove(0, 0, 1, 0)).ShouldBeFalse();

            var legal = logic.GetLegalMoves(board, p1);
            legal.Count.ShouldBeGreaterThan(0);
            var loc = (Location)legal[0];
            logic.ApplyMove(board, p1, loc).ShouldBeTrue();
            var (lx, ly) = logic.GetLastMoveCoords(p1);
            lx.ShouldNotBeNull();
            ly.ShouldNotBeNull();

            // Place all 4 P1 tokens at FinishProgress -> P1 wins, further moves blocked
            for (int t = 0; t < LudoLogic.TokensPerPlayer; t++)
                logic.Tokens[0][t] = LudoLogic.FinishProgress;

            logic.GetWinners(board, new[] { p1, p2 }).Single().ShouldBe(p1);
            logic.IsValidMove(board, p1, new Location(-1, 0)).ShouldBeFalse();
            logic.GetLegalMoves(board, p1).ShouldBeEmpty();
        }

        [Test]
        public void SmartLudoPlayerAndPluginProvideLegalHints()
        {
            var logic = new LudoLogic(seed: 5);
            var board = new Board(15, 15);
            var ai = new SmartLudoPlayer("LudoBot", logic);
            var opp = new SimplePlayer("Opp");
            logic.MapPieces(new IPlayer[] { ai, opp });
            logic.InitializeBoard(board);

            var plugin = new LudoPlugin();
            foreach (var p in new IPlayer[] { ai, opp })
            {
                var hint = plugin.GetHint(board, logic, p, AiStance.Aggressive);
                hint.ShouldNotBeNull();
                logic.IsValidMove(board, p, new Location(hint.X!.Value, hint.Y!.Value)).ShouldBeTrue();
            }

            var unbound = new SmartLudoPlayer("Unbound", null);
            unbound.GetMove(board).X.ShouldBe(-1);
        }
    }
}
