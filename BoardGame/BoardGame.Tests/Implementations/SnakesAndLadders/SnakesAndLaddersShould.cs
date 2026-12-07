namespace BoardGame.Tests.Implementations.SnakesAndLadders
{
    using System.Linq;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.SnakesAndLadders;
    using BoardGame.Library.Interfaces;
    using BoardGame.Web.Services;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class SnakesAndLaddersShould
    {
        [Test]
        public void MapBoustrophedonCoordinatesCorrectly()
        {
            SnakesAndLaddersLogic.SquareToCoords(1).ShouldBe((0, 9));
            SnakesAndLaddersLogic.SquareToCoords(10).ShouldBe((9, 9));
            SnakesAndLaddersLogic.SquareToCoords(11).ShouldBe((9, 8));
            SnakesAndLaddersLogic.SquareToCoords(20).ShouldBe((0, 8));
            SnakesAndLaddersLogic.SquareToCoords(100).ShouldBe((0, 0));

            SnakesAndLaddersLogic.CoordsToSquare(0, 9).ShouldBe(1);
            SnakesAndLaddersLogic.CoordsToSquare(9, 9).ShouldBe(10);
            SnakesAndLaddersLogic.CoordsToSquare(9, 8).ShouldBe(11);
            SnakesAndLaddersLogic.CoordsToSquare(0, 0).ShouldBe(100);
        }

        [Test]
        public void ClimbLadderAndSlideDownSnake()
        {
            var board = new Board(10, 10);
            var logic = new SnakesAndLaddersLogic(seed: 1);
            var p1 = new RandomAiPlayer("P1", logic);
            var p2 = new RandomAiPlayer("P2", logic);
            logic.MapPieces(new IPlayer[] { p1, p2 });
            logic.InitializeBoard(board);

            // Roll 4 -> lands on 4, climbs ladder to 25
            logic.ApplyRoll(board, p1, 4);
            logic.P1Pos.ShouldBe(25);
            logic.GetScore(p1).ShouldBe(25);

            // Roll 2 -> lands on 27, slides down snake to 5
            logic.ApplyRoll(board, p1, 2);
            logic.P1Pos.ShouldBe(5);
            board.PieceAt(4, 9).Value.ShouldBe("P1");
        }

        [Test]
        public void HandleStandardExactFinishAndBounceBackVariant()
        {
            var board = new Board(10, 10);
            var stdLogic = new SnakesAndLaddersLogic { Variant = "standard" };
            var p1 = new RandomAiPlayer("P1", stdLogic);
            var p2 = new RandomAiPlayer("P2", stdLogic);
            stdLogic.MapPieces(new IPlayer[] { p1, p2 });
            stdLogic.InitializeBoard(board);

            stdLogic.SetScore(p1, 98);
            stdLogic.ApplyRoll(board, p1, 5); // 98 + 5 = 103 > 100 -> stays at 98
            stdLogic.P1Pos.ShouldBe(98);

            var bounceLogic = new SnakesAndLaddersLogic { Variant = "bounce" };
            bounceLogic.MapPieces(new IPlayer[] { p1, p2 });
            bounceLogic.InitializeBoard(board);
            bounceLogic.SetScore(p1, 98);
            bounceLogic.ApplyRoll(board, p1, 5); // 98 + 5 = 103 -> bounces to 97
            bounceLogic.P1Pos.ShouldBe(97);

            bounceLogic.ApplyRoll(board, p1, 3); // 97 + 3 = 100 -> wins
            bounceLogic.P1Pos.ShouldBe(100);
            bounceLogic.GetWinners(board, new IPlayer[] { p1, p2 }).ShouldContain(p1);
        }

        [Test]
        public void GrantExtraTurnOnSixInRoll6Variant()
        {
            var board = new Board(10, 10);
            var logic = new SnakesAndLaddersLogic { Variant = "roll6" };
            var p1 = new RandomAiPlayer("P1", logic);
            var p2 = new RandomAiPlayer("P2", logic);
            logic.MapPieces(new IPlayer[] { p1, p2 });
            logic.InitializeBoard(board);

            logic.ApplyRoll(board, p1, 6);
            logic.ShouldKeepTurn(board, p1, p2, out var msg).ShouldBeTrue();
            msg.ShouldContain("6");

            logic.ApplyRoll(board, p1, 3);
            logic.ShouldKeepTurn(board, p1, p2, out _).ShouldBeFalse();
        }

        [Test]
        public void SupportGameSessionMovesAndUndo()
        {
            var session = new GameSession("snakesandladders", "pass-and-play", "smart", "Alice", "Bob", variant: "standard");
            var (ok, err) = session.MakeMove(0, 0, session.Player1Token);
            ok.ShouldBeTrue(err);
            session.MoveCount.ShouldBe(1);
            session.LastMoveText.ShouldContain("Alice: Rolled");

            var (undone, undoErr) = session.Undo(session.Player1Token);
            undone.ShouldBeTrue(undoErr);
            session.MoveCount.ShouldBe(0);
            session.ToDto().Player1GamePoints.ShouldBe(0);
        }
    }
}
