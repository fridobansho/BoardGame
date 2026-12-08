namespace BoardGame.Tests.Implementations;

using System.IO;
using System.Linq;
using BoardGame.Library.Enumerations;
using BoardGame.Library.Implementations;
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
        plugins.Count.ShouldBeGreaterThanOrEqualTo(21);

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
