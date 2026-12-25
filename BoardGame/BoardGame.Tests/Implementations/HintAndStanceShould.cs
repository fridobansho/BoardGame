namespace BoardGame.Tests.Implementations;

using System.IO;
using System.Linq;
using BoardGame.Library.Enumerations;
using BoardGame.Library.Implementations;
using BoardGame.Library.Interfaces;
using BoardGame.Web.Services;
using NUnit.Framework;
using Shouldly;

[TestFixture]
public class HintAndStanceShould
{
    private static SessionManager CreateIsolatedSessionManager(out string dbPath)
    {
        dbPath = Path.Combine(Path.GetTempPath(), $"boardgame_hint_test_{System.Guid.NewGuid():N}.db");
        return new SessionManager(dbPath);
    }

    [Test]
    public void ProvideHintsForAllRegisteredGames()
    {
        var plugins = GamePluginRegistry.Default.GetAllPlugins().ToList();
        plugins.Count.ShouldBe(24);

        foreach (var plugin in plugins)
        {
            var mode = plugin.IsSoloOnlyPuzzle ? "solo" : "pass-and-play";
            var session = new GameSession(plugin.GameType, mode, "smart", "Alice", "Bob");
            var (success, error, hint) = session.GetHint(session.Player1Token, "neutral");

            success.ShouldBeTrue($"Expected hint for {plugin.GameType}, got error: {error}");
            hint.ShouldNotBeNull($"Expected non-null hint for {plugin.GameType}");
            hint.Reason.ShouldNotBeNullOrWhiteSpace();
            session.HintsUsed.ShouldBeTrue();
            session.HintCount.ShouldBe(1);

            // Verify hint move legality against the session's active game logic
            var activePlayer = session.Players[session.CurrentTurnIndex];
            if (hint.IsPass)
            {
                if (session.GameLogic is IMoveGameLogic mgl && plugin.GameType != "klondike" && plugin.GameType != "spider")
                {
                    // Skip WordMove.Pass/Location(-1,0) check only if non-Location pass isn't applicable
                    if (plugin.GameType != "scrabble")
                        mgl.IsValidMove(session.Board, activePlayer, new Location(hint.X!.Value, hint.Y!.Value)).ShouldBeTrue($"Invalid pass hint for {plugin.GameType}");
                }
            }
            else if (hint.Placements is { Count: > 0 })
            {
                var wm = new BoardGame.Library.Implementations.WordMove(
                    hint.Placements.Select(p => new BoardGame.Library.Implementations.TilePlacement(p.X, p.Y, p.Letter[0])));
                ((BoardGame.Library.Interfaces.IMoveGameLogic)session.GameLogic).IsValidMove(session.Board, activePlayer, wm)
                    .ShouldBeTrue($"Invalid placement hint for {plugin.GameType}");
            }
            else if (hint.Digit.HasValue)
            {
                ((BoardGame.Library.Interfaces.IMoveGameLogic)session.GameLogic).IsValidMove(session.Board, activePlayer,
                    new BoardGame.Library.Implementations.SudokuMove(hint.X!.Value, hint.Y!.Value, hint.Digit.Value))
                    .ShouldBeTrue($"Invalid digit hint for {plugin.GameType}");
            }
            else if (hint.ToX.HasValue && hint.ToY.HasValue)
            {
                ((BoardGame.Library.Interfaces.IMoveGameLogic)session.GameLogic).IsValidMove(session.Board, activePlayer,
                    new BoardGame.Library.Implementations.PieceMove(hint.X!.Value, hint.Y!.Value, hint.ToX.Value, hint.ToY.Value))
                    .ShouldBeTrue($"Invalid piece move hint for {plugin.GameType}");
            }
            else if (plugin.GameType != "minesweeper" && plugin.GameType != "wordle")
            {
                if (session.GameLogic is BoardGame.Library.Interfaces.IMoveGameLogic mgl)
                    mgl.IsValidMove(session.Board, activePlayer, new BoardGame.Library.Implementations.Location(hint.X!.Value, hint.Y!.Value))
                        .ShouldBeTrue($"Invalid location hint ({hint.X},{hint.Y}) for {plugin.GameType}");
            }

            // Also verify P2 hint directly via plugin on head-to-head games
            if (!plugin.IsSoloOnlyPuzzle && session.Players.Count >= 2)
            {
                var p2Hint = plugin.GetHint(session.Board, session.GameLogic, session.Players[1], AiStance.Passive);
                p2Hint.ShouldNotBeNull($"Expected P2 hint for {plugin.GameType}");
            }
        }
    }

    [Test]
    public void RejectHintsWhenDisabledOrOutOfTurnInRoom()
    {
        var disabled = new GameSession("connect4", "pass-and-play", "smart", "Alice", "Bob", hintsEnabled: false);
        var (ok1, err1, _) = disabled.GetHint(disabled.Player1Token);
        ok1.ShouldBeFalse();
        err1.ShouldContain("disabled");

        var room = new GameSession("tictactoe", "room", "smart", "Alice", "Bob", hintsEnabled: true);
        room.JoinRoomAsGuest("Bob", out var p2Token).ShouldBeTrue();

        // Player 1's turn: P2 token should be rejected
        var (ok2, err2, _) = room.GetHint(p2Token, "counter");
        ok2.ShouldBeFalse();
        err2.ShouldContain("Not your turn");

        // Player 1's turn: P1 token succeeds
        var (ok3, _, hint3) = room.GetHint(room.Player1Token, "counter");
        ok3.ShouldBeTrue();
        hint3.ShouldNotBeNull();
        hint3.Stance.ShouldBe("counter");
    }

    [Test]
    public void ExcludeHintedGamesFromLeaderboard()
    {
        var sm = CreateIsolatedSessionManager(out var dbPath);
        try
        {
            // 1. Hinted game finishes -> should NOT appear on leaderboard
            var hinted = sm.CreateSession("tictactoe", "pass-and-play", "smart", "HintUser", "Bob", hintsEnabled: true);
            hinted.GetHint(hinted.Player1Token, "neutral").Success.ShouldBeTrue();
            hinted.MakeMove(0, 0, hinted.Player1Token).Success.ShouldBeTrue();
            hinted.MakeMove(0, 1, hinted.Player2Token).Success.ShouldBeTrue();
            hinted.MakeMove(1, 0, hinted.Player1Token).Success.ShouldBeTrue();
            hinted.MakeMove(1, 1, hinted.Player2Token).Success.ShouldBeTrue();
            hinted.MakeMove(2, 0, hinted.Player1Token).Success.ShouldBeTrue();
            hinted.Status.ShouldBe("Finished");

            sm.GetLeaderboard("tictactoe", "pass-and-play")
                .Any(e => e.PlayerName == "HintUser")
                .ShouldBeFalse();

            // 2. Non-hinted game finishes -> SHOULD appear on leaderboard
            var clean = sm.CreateSession("tictactoe", "pass-and-play", "smart", "CleanUser", "Bob", hintsEnabled: true);
            clean.MakeMove(0, 0, clean.Player1Token).Success.ShouldBeTrue();
            clean.MakeMove(0, 1, clean.Player2Token).Success.ShouldBeTrue();
            clean.MakeMove(1, 0, clean.Player1Token).Success.ShouldBeTrue();
            clean.MakeMove(1, 1, clean.Player2Token).Success.ShouldBeTrue();
            clean.MakeMove(2, 0, clean.Player1Token).Success.ShouldBeTrue();
            clean.Status.ShouldBe("Finished");

            sm.GetLeaderboard("tictactoe", "pass-and-play")
                .Any(e => e.PlayerName == "CleanUser")
                .ShouldBeTrue();
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
