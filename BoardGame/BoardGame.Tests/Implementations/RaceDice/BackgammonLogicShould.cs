namespace BoardGame.Tests.Implementations.RaceDice
{
    using System.Collections.Generic;
    using System.Linq;
    using BoardGame.Addon.RaceDice.Implementations.Backgammon;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class BackgammonLogicShould
    {
        [Test]
        public void SupportDoublesFourSubmovesBarReentryAndBearingOff()
        {
            var logic = new BackgammonLogic(seed: 1);
            var board = new Board(24, 2);
            var p1 = new SimplePlayer("White");
            var p2 = new SimplePlayer("Black");
            logic.MapPieces(new[] { p1, p2 });
            logic.InitializeBoard(board);

            // Doubles give 4 submoves
            var state = logic.ExportCustomState(new[] { p1, p2 });
            state["dice"] = "[3,3]";
            state["remainingDice"] = "[3,3,3,3]";
            logic.ImportCustomState(new[] { p1, p2 }, state);
            logic.RemainingDice.Count.ShouldBe(4);

            // Bar re-entry mandatory when checker on bar
            int[] barPts = new int[24];
            barPts[23] = -2;
            barPts[2] = 0; // open for P1 die 3 -> point 2
            state["points"] = System.Text.Json.JsonSerializer.Serialize(barPts);
            state["bar"] = "[1,0]";
            state["remainingDice"] = "[3]";
            logic.ImportCustomState(new[] { p1, p2 }, state);
            var barMoves = logic.GetLegalMoves(board, p1).Cast<PieceMove>().ToList();
            barMoves.ShouldAllBe(m => m.FromX == -1);
            logic.ApplyMove(board, p1, barMoves[0]).ShouldBeTrue();
            logic.Bar[0].ShouldBe(0);

            // Bearing off from home board wins on 15th checker
            int[] bearPts = new int[24];
            bearPts[21] = 1; // needs 3 to bear off to 24
            state["points"] = System.Text.Json.JsonSerializer.Serialize(bearPts);
            state["bar"] = "[0,0]";
            state["off"] = "[14,0]";
            state["dice"] = "[3,2]";
            state["remainingDice"] = "[3]";
            logic.ImportCustomState(new[] { p1, p2 }, state);
            var bearMoves = logic.GetLegalMoves(board, p1).Cast<PieceMove>().ToList();
            bearMoves.Any(m => m.ToX == 24).ShouldBeTrue();
            logic.ApplyMove(board, p1, bearMoves.First(m => m.ToX == 24)).ShouldBeTrue();
            logic.GetWinners(board, new[] { p1, p2 }).Single().ShouldBe(p1);
        }

        [Test]
        public void TerminateWithoutDeadlockWhenBothPlayersBlockedOnBar()
        {
            var logic = new BackgammonLogic(seed: 12);
            var board = new Board(24, 2);
            var p1 = new SimplePlayer("White");
            var p2 = new SimplePlayer("Black");
            logic.MapPieces(new[] { p1, p2 });
            logic.InitializeBoard(board);

            // Block points 0..5 with Black (2 each) and 18..23 with White (2 each); put both players on bar
            int[] pts = new int[24];
            for (int i = 0; i < 6; i++) pts[i] = -2;
            for (int i = 18; i < 24; i++) pts[i] = 2;

            var state = new Dictionary<string, string>
            {
                ["points"] = System.Text.Json.JsonSerializer.Serialize(pts),
                ["bar"] = "[1,1]",
                ["off"] = "[0,0]",
                ["dice"] = "[1,2]",
                ["remainingDice"] = "[]",
                ["turnIdx"] = "0"
            };
            logic.ImportCustomState(new[] { p1, p2 }, state);

            // Should return cleanly after bounded 20 retries instead of looping forever
            logic.ShouldKeepTurn(board, p1, p2, out var msg).ShouldBeFalse();
            msg.ShouldContain("no legal moves");
            logic.RemainingDice.ShouldBeEmpty();
        }

        [Test]
        public void SmartBackgammonPlayerPrioritizesHigherAdvancementForP2BarEntryAndPluginHintsWork()
        {
            var logic = new BackgammonLogic(seed: 5);
            var board = new Board(24, 2);
            var p1 = new SimplePlayer("White");
            var p2 = new SimplePlayer("Black");
            logic.MapPieces(new IPlayer[] { p1, p2 });
            logic.InitializeBoard(board);

            // P2 enters from bar (-1) with dice [1, 6] -> point 23 (adv=1) vs point 18 (adv=6); must prefer point 18!
            int[] pts = new int[24];
            pts[0] = 2; // keep game non-terminal
            var state = new Dictionary<string, string>
            {
                ["points"] = System.Text.Json.JsonSerializer.Serialize(pts),
                ["bar"] = "[0,1]",
                ["off"] = "[0,0]",
                ["dice"] = "[1,6]",
                ["remainingDice"] = "[1,6]",
                ["turnIdx"] = "1"
            };
            logic.ImportCustomState(new IPlayer[] { p1, p2 }, state);

            // BackgammonPlugin.GetHint binds P2 PlayerIndexOverride internally
            var plugin = new BackgammonPlugin();
            var hint = plugin.GetHint(board, logic, p2, AiStance.Aggressive);
            hint.ShouldNotBeNull();
            hint.X.ShouldBe(-1);
            hint.ToX.ShouldBe(18);
            logic.IsValidMove(board, p2, new PieceMove(hint.X!.Value, hint.Y!.Value, hint.ToX!.Value, hint.ToY!.Value)).ShouldBeTrue();
        }
    }
}
