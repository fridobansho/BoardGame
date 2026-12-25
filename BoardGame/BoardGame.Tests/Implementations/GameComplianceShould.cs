namespace BoardGame.Tests.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using BoardGame.Web.Services;
    using NUnit.Framework;
    using Shouldly;

    /// <summary>
    /// OpenSpiel/Ludii-inspired simulation compliance tests verifying that every game
    /// completes randomized legal playouts without exceptions or deadlocks, resets cleanly,
    /// and respects board/session invariants.
    /// </summary>
    [TestFixture]
    public class GameComplianceShould
    {
        [TestCase("connect4", "standard")]
        [TestCase("tictactoe", "standard")]
        [TestCase("chomp", "standard")]
        [TestCase("chomp", "nim")]
        [TestCase("othello", "standard")]
        [TestCase("hex", "standard")]
        [TestCase("checkers", "standard")]
        [TestCase("checkers", "breakthrough")]
        [TestCase("mancala", "standard")]
        [TestCase("scrabble", "blitz")]
        [TestCase("snakesandladders", "standard")]
        [TestCase("snakesandladders", "bounce")]
        [TestCase("snakesandladders", "roll6")]
        [TestCase("backgammon", "standard")]
        [TestCase("ludo", "standard")]
        [TestCase("memory", "standard")]
        [TestCase("battleship", "standard")]
        [TestCase("dotsandboxes", "standard")]
        [TestCase("dominoes", "standard")]
        [TestCase("chinesecheckers", "standard")]
        [TestCase("chinesecheckers", "fast")]
        [TestCase("connect4", "connect5")]
        [TestCase("tictactoe", "gomoku")]
        [TestCase("othello", "reversed")]
        [TestCase("hex", "misere")]
        [TestCase("mancala", "quick")]
        [TestCase("checkers", "casual")]
        public void CompleteRandomizedAiVsAiPlayoutWithoutExceptions(string gameType, string variant)
        {
            var (_, _, board, logic) = GameFactory.CreateGame(gameType, "vs-ai", "easy", variant);
            var p1 = new RandomAiPlayer("Bot 1", logic);
            var p2 = new RandomAiPlayer("Bot 2", logic);
            var players = new IPlayer[] { p1, p2 };

            logic.MapPieces(players);
            logic.InitializeBoard(board);

            int maxPlies = gameType == "checkers" ? 160 : 120;
            int plies = 0;
            int turnIdx = 0;
            while (plies < maxPlies && !logic.GetWinners(board, players).Any())
            {
                var current = players[turnIdx];
                var next = players[1 - turnIdx];
                var move = current.GetMove(board);
                bool moved = false;

                if (logic is IMoveGameLogic moveLogic)
                {
                    if (moveLogic.IsValidMove(board, current, move))
                    {
                        moved = moveLogic.ApplyMove(board, current, move);
                    }
                }
                else if (logic.IsValidMove(board, move))
                {
                    moved = logic.ApplyMove(board, current, move);
                }

                if (moved && logic is ITurnFlowGameLogic flow && flow.ShouldKeepTurn(board, current, next, out _))
                {
                    // Keep turnIdx unchanged when turn-flow requests extra turn
                }
                else
                {
                    turnIdx = 1 - turnIdx;
                }

                plies++;
            }

            // Re-initializing the board must produce a clean, non-terminal starting state.
            logic.InitializeBoard(board);
            if (gameType != "scrabble")
            {
                logic.GetWinners(board, players).ShouldBeEmpty();
            }
        }

        [TestCase("sudoku", "standard")]
        [TestCase("wordle", "standard")]
        [TestCase("minesweeper", "easy_puzzle")]
        [TestCase("klondike", "draw1")]
        [TestCase("spider", "1suit")]
        [TestCase("freecell", "standard")]
        [TestCase("mahjong", "mini")]
        [TestCase("mastermind", "standard")]
        public void InitializeAndResetSoloPuzzlesCleanly(string gameType, string variant)
        {
            var (_, _, board, logic) = GameFactory.CreateGame(gameType, "solo", "smart", variant);
            var solo = new SimplePlayer("Solo");
            var players = (gameType == "wordle" || gameType == "minesweeper")
                ? new IPlayer[] { solo, new SimplePlayer("Dummy") }
                : new IPlayer[] { solo };
            logic.MapPieces(players);
            logic.InitializeBoard(board);
            logic.GetWinners(board, players).ShouldBeEmpty();

            // Re-initialize resets cleanly
            logic.InitializeBoard(board);
            logic.GetWinners(board, players).ShouldBeEmpty();
        }

        [Test]
        public void RejectNonPositiveBoardDimensionsAndNullPieces()
        {
            Should.Throw<ArgumentOutOfRangeException>(() => new Board(0, 3));
            Should.Throw<ArgumentOutOfRangeException>(() => new Board(3, -1));

            var board = new Board(3, 3);
            Should.Throw<ArgumentNullException>(() => board.PieceAt(0, 0, null!));
        }

        [Test]
        public void RedactOpponentScrabbleRackInRoomModeWhenViewerTokenIsProvided()
        {
            string dbPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"bg-test-{Guid.NewGuid():N}.db");
            using var sm = new SessionManager(dbPath);
            var session = sm.CreateSession("scrabble", "room", "easy", "Host", null);

            session.JoinRoomAsGuest("Guest", out var guestToken).ShouldBeTrue();

            var hostView = session.ToDto(session.Player1Token);
            hostView.Player1Rack.ShouldNotBeNull();
            hostView.Player2Rack.ShouldBeNull();

            var guestView = session.ToDto(guestToken);
            guestView.Player1Rack.ShouldBeNull();
            guestView.Player2Rack.ShouldNotBeNull();

            var spectatorView = session.ToDto("spectator");
            spectatorView.Player1Rack.ShouldBeNull();
            spectatorView.Player2Rack.ShouldBeNull();
        }
    }
}
