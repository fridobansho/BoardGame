namespace BoardGame.Tests.Implementations.Deduction
{
    using System.Linq;
    using BoardGame.Addon.Deduction.Implementations.Battleship;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using BoardGame.Web.Services;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class BattleshipLogicShould
    {
        [Test]
        public void Place17ShipCellsPerFleetAndRejectPostWinAndSubtypeMoves()
        {
            var logic = new BattleshipLogic(seed: 77);
            var board = new Board(20, 10);
            var p1 = new SimplePlayer("Host");
            var p2 = new SimplePlayer("Guest");
            logic.MapPieces(new[] { p1, p2 });
            logic.InitializeBoard(board);

            logic.Fleets[0].Count(v => v == 1).ShouldBe(17);
            logic.Fleets[1].Count(v => v == 1).ShouldBe(17);

            // Subtype move rejected
            logic.IsValidMove(board, p1, new PieceMove(0, 0, 1, 1)).ShouldBeFalse();

            // Sink all 17 cells of P2's fleet
            int[] p2Ships = logic.Fleets[1]
                .Select((v, idx) => (v, idx))
                .Where(t => t.v == 1)
                .Select(t => t.idx)
                .ToArray();
            p2Ships.Length.ShouldBe(17);

            foreach (int idx in p2Ships)
            {
                int x = idx % 10;
                int y = idx / 10;
                logic.ApplyMove(board, p1, new Location(x, y)).ShouldBeTrue();
                logic.GetLastMoveCoords(p1).ShouldBe((x, y));
            }

            logic.GetWinners(board, new[] { p1, p2 }).Single().ShouldBe(p1);
            logic.IsValidMove(board, p1, new Location(0, 0)).ShouldBeFalse();
            logic.GetLegalMoves(board, p1).ShouldBeEmpty();
        }

        [Test]
        public void ExposeOwnFleetInVsAiRedactAnonymousRoomAndProvideBothPlayerHints()
        {
            var dbPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"bg-bs-{System.Guid.NewGuid():N}.db");
            using var sm = new SessionManager(dbPath);

            var vsAi = sm.CreateSession("battleship", "vs-ai", "smart", "Alice", null);
            var vsAiGrid = vsAi.ToDto(vsAi.Player1Token).Grid;
            vsAiGrid.SelectMany(r => r.Take(10)).ShouldContain("S");
            vsAiGrid.SelectMany(r => r.Skip(10)).ShouldNotContain("S");

            var room = sm.CreateSession("battleship", "room", "smart", "Host", null);
            room.JoinRoomAsGuest("Guest", out var guestToken).ShouldBeTrue();
            // Anonymous caller in room fails closed (sees NO unhit ships)
            room.ToDto().Grid.SelectMany(r => r).ShouldNotContain("S");

            var plugin = new BattleshipPlugin();
            var logic = (BattleshipLogic)room.GameLogic;
            var h1 = plugin.GetHint(room.Board, logic, room.Players[0]);
            var h2 = plugin.GetHint(room.Board, logic, room.Players[1]);
            h1.ShouldNotBeNull();
            h2.ShouldNotBeNull();
            logic.IsValidMove(room.Board, room.Players[0], new Location(h1.X!.Value, h1.Y!.Value)).ShouldBeTrue();
            logic.IsValidMove(room.Board, room.Players[1], new Location(h2.X!.Value, h2.Y!.Value)).ShouldBeTrue();
        }

        [Test]
        public void SmartBattleshipPlayerReturnsLegalShotAndHandlesFullBoard()
        {
            var logic = new BattleshipLogic(seed: 12);
            var board = new Board(20, 10);
            var ai = new SmartBattleshipPlayer("Admiral", logic);
            var opp = new SimplePlayer("Opp");
            logic.MapPieces(new IPlayer[] { ai, opp });
            logic.InitializeBoard(board);

            var shot = ai.GetMove(board);
            logic.IsValidMove(board, ai, shot).ShouldBeTrue();

            var unbound = new SmartBattleshipPlayer("Unbound", null);
            unbound.GetMove(board).X.ShouldBe(-1);
        }
    }
}
