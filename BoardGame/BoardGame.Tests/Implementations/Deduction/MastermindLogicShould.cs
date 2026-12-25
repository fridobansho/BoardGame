namespace BoardGame.Tests.Implementations.Deduction
{
    using System.Collections.Generic;
    using System.Linq;
    using BoardGame.Addon.Deduction.Implementations.Mastermind;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using BoardGame.Web.Models;
    using BoardGame.Web.Services;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class MastermindLogicShould
    {
        private static WordMove MakeGuess(int row, string code)
        {
            var list = new List<TilePlacement>();
            for (int i = 0; i < 4; i++)
                list.Add(new TilePlacement(i, row, code[i]));
            return new WordMove(list);
        }

        [Test]
        public void ComputeDuplicateColorFeedbackAccurately()
        {
            var logic = new MastermindLogic(seed: 1);
            var board = new Board(4, 10);
            var p1 = new SimplePlayer("Solver");
            logic.MapPieces(new[] { p1 });
            logic.InitializeBoard(board);

            // Force secret with duplicates via ImportCustomState: R R G B
            var state = logic.ExportCustomState(new[] { p1 });
            state["secret"] = "RRGB";
            logic.ImportCustomState(new[] { p1 }, state);

            // Guess R G R R -> 1 exact (pos 0 R), 2 color-only (pos 1 G, one of pos 2/3 R matches pos 1 R)
            logic.ApplyMove(board, p1, MakeGuess(0, "RGRR")).ShouldBeTrue();
            logic.Feedback[0].ShouldBe(new[] { 1, 2 });

            // Exact win on row 1
            logic.ApplyMove(board, p1, MakeGuess(1, "RRGB")).ShouldBeTrue();
            logic.Feedback[1].ShouldBe(new[] { 4, 0 });
            logic.IsSolved.ShouldBeTrue();
            logic.GetWinners(board, new[] { p1 }).Single().ShouldBe(p1);
            logic.GetScore(p1).ShouldBeGreaterThan(0);
        }

        [Test]
        public void EndInDrawAfterTenWrongGuessesAndBlockUndoAndRedactSecret()
        {
            var dbPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"bg-mm-{System.Guid.NewGuid():N}.db");
            using var sm = new SessionManager(dbPath);
            var session = sm.CreateSession("mastermind", "solo", "smart", "Solver", null);

            // Redact secret in DTO view
            var dto = session.ToDto(session.Player1Token);
            dto.ExtraState.ShouldNotBeNull();
            dto.ExtraState.TryGetValue("secret", out var secretVal).ShouldBeTrue();
            string.IsNullOrEmpty(secretVal).ShouldBeTrue();
            dto.CanUndo.ShouldBeFalse();

            var mm = (MastermindLogic)session.GameLogic;
            var exported = mm.ExportCustomState(session.Players);
            exported["secret"] = "YYYY";
            mm.ImportCustomState(session.Players, exported);

            // 10 wrong guesses -> Draw (not Finished win)
            for (int row = 0; row < 10; row++)
            {
                var placements = new List<TilePlacementDto>
                {
                    new(0, row, "R"), new(1, row, "R"), new(2, row, "R"), new(3, row, "R")
                };
                var (ok, err) = session.MakeMove(0, row, session.Player1Token, placements: placements);
                ok.ShouldBeTrue(err);
            }

            session.Status.ShouldBe("Draw");
            session.TryGetHintSafe(out _).ShouldBeFalse();

            var plugin = new MastermindPlugin();
            plugin.IncrementGameNumberOnDailyReset.ShouldBeTrue();
            plugin.SupportsUndo.ShouldBeFalse();
        }
    }

    internal static class MastermindSessionExtensions
    {
        public static bool TryGetHintSafe(this GameSession session, out HintResponseDto hint)
        {
            var res = session.GetHint(session.Player1Token);
            hint = res.Hint;
            return res.Success && hint != null;
        }
    }
}
