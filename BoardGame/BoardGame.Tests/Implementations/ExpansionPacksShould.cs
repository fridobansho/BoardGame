namespace BoardGame.Tests.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using BoardGame.Addon.CardGames.Implementations;
    using BoardGame.Addon.CardGames.Implementations.FreeCell;
    using BoardGame.Addon.CardGames.Implementations.Klondike;
    using BoardGame.Addon.CardGames.Implementations.Memory;
    using BoardGame.Addon.Deduction.Implementations.Battleship;
    using BoardGame.Addon.Deduction.Implementations.Mastermind;
    using BoardGame.Addon.RaceDice.Implementations.Backgammon;
    using BoardGame.Addon.RaceDice.Implementations.Ludo;
    using BoardGame.Addon.TerritoryTile.Implementations.Dominoes;
    using BoardGame.Addon.TerritoryTile.Implementations.DotsAndBoxes;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;
    using BoardGame.Web.Models;
    using BoardGame.Web.Services;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class ExpansionPacksShould
    {
        private static SessionManager CreateIsolatedSm()
        {
            string dbPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"bg-exp-{Guid.NewGuid():N}.db");
            return new SessionManager(dbPath);
        }

        [Test]
        public void PlayBackgammonLegalMoveAndSessionRoundTrip()
        {
            using var sm = CreateIsolatedSm();
            var session = sm.CreateSession("backgammon", "pass-and-play", "smart", "Alice", "Bob");
            var logic = (BackgammonLogic)session.GameLogic;
            var legal = logic.GetLegalMoves(session.Board, session.Players[0]);
            legal.Count.ShouldBeGreaterThan(0);

            var pm = (PieceMove)legal[0];
            var (ok, err) = session.MakeMove(pm.FromX, pm.FromY, session.Player1Token, pm.ToX, pm.ToY);
            ok.ShouldBeTrue(err);
            session.MoveCount.ShouldBe(1);
            session.ToDto().ExtraState.ShouldContainKey("points");
        }

        [Test]
        public void PlayLudoEntryAndSessionRoundTrip()
        {
            using var sm = CreateIsolatedSm();
            var session = sm.CreateSession("ludo", "vs-ai", "smart", "Alice", null);
            var logic = (LudoLogic)session.GameLogic;
            var legal = logic.GetLegalMoves(session.Board, session.Players[0]);
            legal.Count.ShouldBeGreaterThan(0);

            var loc = (Location)legal[0];
            var (ok, err) = session.MakeMove(loc.X, loc.Y, session.Player1Token);
            ok.ShouldBeTrue(err);
            session.ToDto().ExtraState.ShouldContainKey("roll");
        }

        [Test]
        public void GenerateDeterministicDailyKlondikeAndFreeCellDealsAndScore()
        {
            var k1 = KlondikeLogic.CreateDaily(1);
            var k2 = KlondikeLogic.CreateDaily(1);
            var b1 = new Board(7, 1);
            var b2 = new Board(7, 1);
            var p = new IPlayer[] { new RandomAiPlayer("Solo", k1) };
            k1.MapPieces(p); k2.MapPieces(p);
            k1.InitializeBoard(b1); k2.InitializeBoard(b2);

            k1.Stock.ShouldBe(k2.Stock);
            k1.ApplyMove(b1, p[0], new Location(0, 0)).ShouldBeTrue();
            k1.Waste.Count.ShouldBe(1);

            var f1 = FreeCellLogic.CreateDaily();
            var f2 = FreeCellLogic.CreateDaily();
            var bf1 = new Board(8, 1);
            var bf2 = new Board(8, 1);
            f1.MapPieces(p); f2.MapPieces(p);
            f1.InitializeBoard(bf1); f2.InitializeBoard(bf2);
            f1.Tableau[0].ShouldBe(f2.Tableau[0]);
        }

        [Test]
        public void SupportMemoryMatchingExtraTurnAndScoring()
        {
            var logic = new MemoryLogic(seed: 42);
            var board = new Board(4, 4);
            var p1 = new RandomAiPlayer("Alice", logic);
            var p2 = new RandomAiPlayer("Bob", logic);
            var players = new IPlayer[] { p1, p2 };
            logic.MapPieces(players);
            logic.InitializeBoard(board);

            // Find a matching pair
            string firstCard = logic.HiddenCards[0];
            int secondIdx = Array.FindIndex(logic.HiddenCards, 1, c => c == firstCard);

            logic.ApplyMove(board, p1, new Location(0, 0)).ShouldBeTrue();
            logic.ShouldKeepTurn(board, p1, p2, out _).ShouldBeTrue();
            logic.ApplyMove(board, p1, new Location(secondIdx % 4, secondIdx / 4)).ShouldBeTrue();
            logic.GetScore(p1).ShouldBe(1);
            logic.ShouldKeepTurn(board, p1, p2, out _).ShouldBeTrue();
        }

        [Test]
        public void RedactBattleshipFleetsPerViewerInRoomMode()
        {
            using var sm = CreateIsolatedSm();
            var session = sm.CreateSession("battleship", "room", "smart", "Host", null);
            session.JoinRoomAsGuest("Guest", out var guestToken).ShouldBeTrue();

            var hostGrid = session.ToDto(session.Player1Token).Grid;
            var guestGrid = session.ToDto(guestToken).Grid;
            var specGrid = session.ToDto("spectator").Grid;

            // Host sees own ships ('S') on left 0..9, opponent ships on right 10..19 redacted to '~'
            hostGrid.SelectMany(r => r.Take(10)).ShouldContain("S");
            hostGrid.SelectMany(r => r.Skip(10)).ShouldNotContain("S");

            // Guest sees own ships ('S') on right 10..19, host ships on left 0..9 redacted to '~'
            guestGrid.SelectMany(r => r.Skip(10)).ShouldContain("S");
            guestGrid.SelectMany(r => r.Take(10)).ShouldNotContain("S");

            // Spectator sees no unhit ships on either side
            specGrid.SelectMany(r => r).ShouldNotContain("S");
        }

        [Test]
        public void EvaluateMastermindGuessesAndDotsAndBoxesAndDominoes()
        {
            using var sm = CreateIsolatedSm();

            // Mastermind daily
            var mm = sm.CreateSession("mastermind", "daily", "smart", "Solver", null);
            mm.Mode.ShouldBe("daily");
            var placements = new List<TilePlacementDto>
            {
                new(0, 0, "R"), new(1, 0, "G"), new(2, 0, "B"), new(3, 0, "Y")
            };
            var (mmOk, mmErr) = mm.MakeMove(0, 0, mm.Player1Token, placements: placements);
            mmOk.ShouldBeTrue(mmErr);
            mm.ToDto().ExtraState.ShouldContainKey("feedback");

            // Dots & Boxes box completion grants extra turn
            var dab = sm.CreateSession("dotsandboxes", "pass-and-play", "smart", "Alice", "Bob");
            dab.MakeMove(1, 0, dab.Player1Token).Success.ShouldBeTrue();
            dab.MakeMove(0, 1, dab.Player2Token).Success.ShouldBeTrue();
            dab.MakeMove(2, 1, dab.Player1Token).Success.ShouldBeTrue();
            dab.MakeMove(1, 2, dab.Player2Token).Success.ShouldBeTrue(); // Completes top-left box!
            dab.CurrentTurnIndex.ShouldBe(1); // Bob keeps turn!
            ((IScoredGameLogic)dab.GameLogic).GetScore(dab.Players[1]).ShouldBe(1);

            // Dominoes hand redaction in room mode
            var dom = sm.CreateSession("dominoes", "room", "smart", "Host", null);
            dom.JoinRoomAsGuest("Guest", out var domGuest).ShouldBeTrue();
            var hView = dom.ToDto(dom.Player1Token);
            hView.Player1Rack.ShouldNotBeNull();
            hView.Player2Rack.ShouldBeNull();
            var gView = dom.ToDto(domGuest);
            gView.Player1Rack.ShouldBeNull();
            gView.Player2Rack.ShouldNotBeNull();
        }
    }
}
