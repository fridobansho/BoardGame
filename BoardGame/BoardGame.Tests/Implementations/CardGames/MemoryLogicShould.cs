namespace BoardGame.Tests.Implementations.CardGames
{
    using System;
    using System.Linq;
    using BoardGame.Addon.CardGames.Implementations.Memory;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class MemoryLogicShould
    {
        [Test]
        public void RejectOddCellBoardOnInitialize()
        {
            var logic = new MemoryLogic(seed: 1);
            var p1 = new SimplePlayer("Alice");
            logic.MapPieces(new[] { p1 });
            Should.Throw<ArgumentException>(() => logic.InitializeBoard(new Board(3, 3)));
        }

        [Test]
        public void ClearSecondPickOnMismatchRedactHiddenAndTrackLastCoords()
        {
            var logic = new MemoryLogic(seed: 42);
            var board = new Board(4, 4);
            var p1 = new SimplePlayer("Alice");
            var p2 = new SimplePlayer("Bob");
            logic.MapPieces(new[] { p1, p2 });
            logic.InitializeBoard(board);

            // Redacted view state must not expose "hidden"
            var view = logic.GetViewState(board, new[] { p1, p2 }, 0, 0);
            view.ExtraState.ContainsKey("hidden").ShouldBeFalse();
            view.ExtraState.ContainsKey("visible").ShouldBeTrue();

            // Find two non-matching cards
            string first = logic.HiddenCards[0];
            int mismatchIdx = Array.FindIndex(logic.HiddenCards, 1, c => c != first);
            mismatchIdx.ShouldBeGreaterThan(0);

            logic.ApplyMove(board, p1, new Location(0, 0)).ShouldBeTrue();
            logic.GetLastMoveCoords(p1).ShouldBe((0, 0));
            logic.ShouldKeepTurn(board, p1, p2, out _).ShouldBeTrue();

            logic.ApplyMove(board, p1, new Location(mismatchIdx % 4, mismatchIdx / 4)).ShouldBeTrue();
            logic.GetLastMoveCoords(p1).ShouldBe((mismatchIdx % 4, mismatchIdx / 4));
            logic.ShouldKeepTurn(board, p1, p2, out _).ShouldBeFalse();
            logic.FirstPick.ShouldBe(-1);

            var afterMismatch = logic.ExportCustomState(new[] { p1, p2 });
            afterMismatch["secondPick"].ShouldBe("-1");
        }

        [Test]
        public void SmartMemoryPlayerReturnsLegalMove()
        {
            var logic = new MemoryLogic(seed: 7);
            var board = new Board(4, 4);
            var ai = new SmartMemoryPlayer("MemBot", logic);
            var p2 = new SimplePlayer("Bob");
            logic.MapPieces(new IPlayer[] { ai, p2 });
            logic.InitializeBoard(board);

            var mv = ai.GetMove(board);
            mv.ShouldNotBeNull();
            logic.IsValidMove(board, ai, mv).ShouldBeTrue();
        }
    }
}
