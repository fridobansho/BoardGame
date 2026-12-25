namespace BoardGame.Web.Services;

using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using BoardGame.Library.Implementations;
using BoardGame.Library.Interfaces;
using BoardGame.Web.Models;
using Microsoft.Data.Sqlite;

public class SessionManager : IDisposable
{
    private readonly ConcurrentDictionary<string, GameSession> _sessions = new();
    private readonly ConcurrentDictionary<string, string> _roomCodeToSessionId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Timer _timerCheck;
    private readonly string _connectionString;
    private readonly object _dbLock = new();
    private bool _disposed;
    private int _evictionCounter;

    public event Action<string, GameSession, string>? OnPlayerSessionChanged;

    public SessionManager(string? dbPath = null)
    {
        dbPath ??= Path.Combine(AppContext.BaseDirectory, "boardgame.db");
        _connectionString = $"Data Source={dbPath}";
        InitializeDatabase();
        LoadSessions();

        _timerCheck = new Timer(_ => OnTimerTick(), null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);
    }

    private void OnTimerTick()
    {
        if (_disposed) return;
        try
        {
            foreach (var session in _sessions.Values)
            {
                if (session.Status == "InProgress" && session.TimerSeconds > 0)
                {
                    try { session.CheckTimerExpired(); }
                    catch (Exception ex) { Console.Error.WriteLine($"[SessionManager] Timer error on {session.Id}: {ex.Message}"); }
                }
            }

            if (++_evictionCounter >= 300)
            {
                _evictionCounter = 0;
                EvictStaleSessions();
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[SessionManager] Timer loop error: {ex.Message}");
        }
        finally
        {
            if (!_disposed)
            {
                try { _timerCheck.Change(TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan); }
                catch (ObjectDisposedException) { }
            }
        }
    }

    private void EvictStaleSessions()
    {
        var cutoff = DateTime.UtcNow.AddHours(-24);
        foreach (var kvp in _sessions.ToArray())
        {
            if (kvp.Value.UpdatedAt < cutoff)
            {
                if (_sessions.TryRemove(kvp.Key, out var removed))
                {
                    if (_roomCodeToSessionId.TryGetValue(removed.RoomCode, out var mapped) && mapped == removed.Id)
                    {
                        _roomCodeToSessionId.TryRemove(removed.RoomCode, out _);
                    }
                }
            }
        }
    }

    public GameSession CreateSession(
        string? gameType,
        string? mode,
        string? aiDifficulty,
        string? p1Name,
        string? p2Name,
        bool isPublic = true,
        int? customWidth = null,
        int? customHeight = null,
        int? timerSeconds = null,
        string? variant = "standard",
        string? aiStance = "neutral",
        bool hintsEnabled = true
    )
    {
        string roomCode = GameSession.GenerateRoomCode();
        for (int attempt = 0; attempt < 25 && _roomCodeToSessionId.ContainsKey(roomCode); attempt++)
        {
            roomCode = GameSession.GenerateRoomCode();
        }

        var session = new GameSession(
            gameType,
            mode,
            aiDifficulty,
            p1Name,
            p2Name,
            customRoomCode: roomCode,
            isPublic: isPublic,
            customWidth: customWidth,
            customHeight: customHeight,
            timerSeconds: timerSeconds,
            variant: variant,
            aiStance: aiStance,
            hintsEnabled: hintsEnabled
        );
        _sessions[session.Id] = session;
        _roomCodeToSessionId[session.RoomCode] = session.Id;
        session.OnStateChanged += () => SaveSession(session);
        SaveSession(session);

        // Do not broadcast Wi-Fi room tokens or generic Solo/Daily placeholders via name-based events
        if (session.Mode != "room")
        {
            if (session.Players.Count > 0 && session.Players[0] is WebHumanPlayer p1)
            {
                NotifyPlayerSessionChanged(p1.Name, session, session.Player1Token);
            }
            if (session.Players.Count > 1 && session.Players[1] is WebHumanPlayer p2 &&
                session.Mode != "solo" && session.Mode != "daily")
            {
                var p1NameTrimmed = (session.Players[0] as WebHumanPlayer)?.Name?.Trim();
                if (!string.Equals(p1NameTrimmed, p2.Name?.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    NotifyPlayerSessionChanged(p2.Name, session, session.Player2Token);
                }
            }
        }

        return session;
    }

    public void NotifyPlayerSessionChanged(string? playerName, GameSession session, string playerToken)
    {
        if (string.IsNullOrWhiteSpace(playerName)) return;
        string trimmed = playerName.Trim();
        if (string.Equals(trimmed, "Solo", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Daily Challenge", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        var handler = OnPlayerSessionChanged;
        if (handler == null) return;
        foreach (Action<string, GameSession, string> sub in handler.GetInvocationList())
        {
            try { sub(trimmed, session, playerToken); } catch { }
        }
    }

    private void InitializeDatabase()
    {
        lock (_dbLock)
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                PRAGMA journal_mode=WAL;
                PRAGMA synchronous=NORMAL;
                PRAGMA busy_timeout=5000;
                CREATE TABLE IF NOT EXISTS sessions (
                    id TEXT PRIMARY KEY,
                    room_code TEXT NOT NULL,
                    data TEXT NOT NULL,
                    updated_at TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS leaderboard (
                    entry_key TEXT PRIMARY KEY,
                    game_type TEXT NOT NULL,
                    mode TEXT NOT NULL,
                    player_name TEXT NOT NULL,
                    score INTEGER NOT NULL,
                    duration_seconds INTEGER NOT NULL,
                    moves INTEGER NOT NULL,
                    puzzle_date TEXT NOT NULL,
                    created_at TEXT NOT NULL
                );
                CREATE INDEX IF NOT EXISTS idx_leaderboard_game_mode ON leaderboard (game_type, mode, score DESC, duration_seconds ASC);
                CREATE INDEX IF NOT EXISTS idx_leaderboard_player_nocase ON leaderboard (player_name COLLATE NOCASE);
                """;
            cmd.ExecuteNonQuery();
        }
    }

    private void LoadSessions()
    {
        lock (_dbLock)
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT data FROM sessions ORDER BY updated_at ASC;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                try
                {
                    var json = reader.GetString(0);
                    var state = JsonSerializer.Deserialize<GameSession.PersistedSession>(json);
                    if (state != null)
                    {
                        var session = GameSession.FromPersistedState(state);
                        _sessions[session.Id] = session;
                        _roomCodeToSessionId[session.RoomCode] = session.Id;
                        session.OnStateChanged += () => SaveSession(session);
                    }
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"[SessionManager] Skipping corrupted session row: {ex.Message}");
                }
            }
        }
    }

    private void SaveSession(GameSession session)
    {
        try
        {
            lock (_dbLock)
            {
                var persisted = session.ExportPersistedState();
                var json = JsonSerializer.Serialize(persisted);
                using var conn = new SqliteConnection(_connectionString);
                conn.Open();
                using var pragma = conn.CreateCommand();
                pragma.CommandText = "PRAGMA busy_timeout=5000;";
                pragma.ExecuteNonQuery();

                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO sessions (id, room_code, data, updated_at)
                    VALUES ($id, $roomCode, $data, $updatedAt)
                    ON CONFLICT(id) DO UPDATE SET
                        room_code = excluded.room_code,
                        data = excluded.data,
                        updated_at = excluded.updated_at;
                    """;
                cmd.Parameters.AddWithValue("$id", session.Id);
                cmd.Parameters.AddWithValue("$roomCode", session.RoomCode);
                cmd.Parameters.AddWithValue("$data", json);
                cmd.Parameters.AddWithValue("$updatedAt", DateTime.UtcNow.ToString("O"));
                cmd.ExecuteNonQuery();

                if (session.Status == "Finished" && !string.IsNullOrWhiteSpace(session.Winner) && !session.HintsUsed)
                {
                    RecordLeaderboardEntryInternal(conn, session);
                }
                else if (session.Status == "InProgress" && session.Mode != "daily")
                {
                    // Remove any stale leaderboard row if a winning move was undone back to InProgress
                    using var delCmd = conn.CreateCommand();
                    delCmd.CommandText = "DELETE FROM leaderboard WHERE entry_key = $entryKey;";
                    delCmd.Parameters.AddWithValue("$entryKey", $"{session.Id}_g{session.GameNumber}");
                    delCmd.ExecuteNonQuery();
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[SessionManager] Failed to persist session {session.Id}: {ex.Message}");
        }
    }

    private static void RecordLeaderboardEntryInternal(SqliteConnection conn, GameSession session)
    {
        if (session.Mode == "ai-vs-ai") return;
        IPlayer? winnerPlayer = session.WinnerPlayerIndex is >= 0 and < 2 && session.WinnerPlayerIndex.Value < session.Players.Count
            ? session.Players[session.WinnerPlayerIndex.Value]
            : session.Players.FirstOrDefault(p => string.Equals(p.Name, session.Winner, StringComparison.Ordinal));
        // Only record human winners on the leaderboard (exclude AI bots and Solo/Daily Challenge placeholders)
        if (winnerPlayer is not WebHumanPlayer) return;
        if (session.Mode is "solo" or "daily" && session.WinnerPlayerIndex == 1) return;

        string playerName = winnerPlayer.Name;
        int durationSeconds = Math.Max(1, (int)Math.Round((DateTime.UtcNow - session.GameStartedAt).TotalSeconds));
        int score = CalculateWinnerScore(session, winnerPlayer);
        string puzzleDate = session.PuzzleDate;

        string entryKey = $"{session.Id}_g{session.GameNumber}";
        if (session.Mode == "daily")
        {
            if (session.GameNumber > 1)
            {
                return;
            }
            entryKey = $"daily_{session.GameType}_{puzzleDate}_{playerName.Trim().ToLowerInvariant()}";
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO leaderboard (
                entry_key, game_type, mode, player_name, score, duration_seconds, moves, puzzle_date, created_at
            )
            VALUES (
                $entryKey, $gameType, $mode, $playerName, $score, $durationSeconds, $moves, $puzzleDate, $createdAt
            );
            """;
        cmd.Parameters.AddWithValue("$entryKey", entryKey);
        cmd.Parameters.AddWithValue("$gameType", session.GameType);
        cmd.Parameters.AddWithValue("$mode", session.Mode);
        cmd.Parameters.AddWithValue("$playerName", playerName);
        cmd.Parameters.AddWithValue("$score", score);
        cmd.Parameters.AddWithValue("$durationSeconds", durationSeconds);
        cmd.Parameters.AddWithValue("$moves", session.MoveCount);
        cmd.Parameters.AddWithValue("$puzzleDate", puzzleDate);
        cmd.Parameters.AddWithValue("$createdAt", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    private static int CalculateWinnerScore(GameSession session, IPlayer? winnerPlayer)
    {
        winnerPlayer ??= session.Players.FirstOrDefault(p => string.Equals(p.Name, session.Winner, StringComparison.Ordinal));
        if (session.GameLogic is IScoredGameLogic scored && winnerPlayer != null)
        {
            return scored.GetScore(winnerPlayer);
        }

        if (session.GameType == "othello" && winnerPlayer != null)
        {
            string sym = session.GameLogic.GetPiece(winnerPlayer).Value;
            int count = 0;
            for (int x = 0; x < session.Board.Width; x++)
            {
                for (int y = 0; y < session.Board.Height; y++)
                {
                    if (session.Board.PieceAt(x, y)?.Value == sym)
                    {
                        count++;
                    }
                }
            }
            return count * 10;
        }

        return Math.Max(10, 200 - session.MoveCount * 2);
    }

    private static string NormalizeGameTypeFilter(string gameType)
    {
        string raw = gameType.Trim().ToLowerInvariant();
        return GamePluginRegistry.Default.TryGetPlugin(raw, out var plugin) ? plugin.GameType : raw;
    }

    public List<LeaderboardEntryDto> GetLeaderboard(string? gameType = null, string? mode = null, int limit = 25)
    {
        var list = new List<LeaderboardEntryDto>();
        bool filterGame = !string.IsNullOrWhiteSpace(gameType) && !string.Equals(gameType, "all", StringComparison.OrdinalIgnoreCase);
        bool filterMode = !string.IsNullOrWhiteSpace(mode) && !string.Equals(mode, "all", StringComparison.OrdinalIgnoreCase);
        string? normalizedGame = filterGame ? NormalizeGameTypeFilter(gameType!) : null;

        string whereClause = "";
        if (filterGame && filterMode)
        {
            whereClause = "WHERE game_type = $gameType AND mode = $mode";
        }
        else if (filterGame)
        {
            whereClause = "WHERE game_type = $gameType";
        }
        else if (filterMode)
        {
            whereClause = "WHERE mode = $mode";
        }

        bool isPuzzleOrder = string.Equals(mode, "daily", StringComparison.OrdinalIgnoreCase)
            || normalizedGame is "sudoku" or "wordle" or "minesweeper" or "mastermind" or "klondike" or "freecell" or "spider" or "mahjong";

        string orderClause = isPuzzleOrder
            ? "ORDER BY score DESC, duration_seconds ASC, moves ASC"
            : "ORDER BY score DESC, duration_seconds ASC, created_at DESC";

        lock (_dbLock)
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"""
                SELECT player_name, game_type, mode, score, duration_seconds, moves, puzzle_date, created_at
                FROM leaderboard
                {whereClause}
                {orderClause}
                LIMIT $limit;
                """;
            if (filterGame) cmd.Parameters.AddWithValue("$gameType", normalizedGame!);
            if (filterMode) cmd.Parameters.AddWithValue("$mode", mode!.Trim().ToLowerInvariant());
            cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100));

            using var reader = cmd.ExecuteReader();
            int rank = 1;
            while (reader.Read())
            {
                string createdRaw = reader.GetString(7);
                list.Add(new LeaderboardEntryDto(
                    Rank: rank++,
                    PlayerName: reader.GetString(0),
                    GameType: reader.GetString(1),
                    Mode: reader.GetString(2),
                    Score: reader.GetInt32(3),
                    DurationSeconds: reader.GetInt32(4),
                    Moves: reader.GetInt32(5),
                    PuzzleDate: reader.GetString(6),
                    TimeAgo: FormatTimeAgo(createdRaw)
                ));
            }
        }

        return list;
    }

    public List<PlayerStandingDto> GetPlayerStandings(string? gameType = null, int limit = 15)
    {
        var list = new List<PlayerStandingDto>();
        bool filterGame = !string.IsNullOrWhiteSpace(gameType) && !string.Equals(gameType, "all", StringComparison.OrdinalIgnoreCase);
        string? normalizedGame = filterGame ? NormalizeGameTypeFilter(gameType!) : null;
        string whereClause = filterGame ? "WHERE game_type = $gameType" : "";

        lock (_dbLock)
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"""
                SELECT MIN(player_name),
                       COUNT(*) AS wins,
                       MAX(score) AS best_score,
                       SUM(score) AS total_score,
                       MIN(duration_seconds) AS fastest_sec
                FROM leaderboard
                {whereClause}
                GROUP BY player_name COLLATE NOCASE
                ORDER BY wins DESC, total_score DESC, fastest_sec ASC
                LIMIT $limit;
                """;
            if (filterGame) cmd.Parameters.AddWithValue("$gameType", normalizedGame!);
            cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 50));

            using var reader = cmd.ExecuteReader();
            int rank = 1;
            while (reader.Read())
            {
                int wins = reader.GetInt32(1);
                list.Add(new PlayerStandingDto(
                    Rank: rank++,
                    PlayerName: reader.GetString(0),
                    Wins: wins,
                    GamesPlayed: wins,
                    BestScore: reader.GetInt32(2),
                    TotalScore: reader.GetInt32(3),
                    FastestWinSeconds: reader.GetInt32(4)
                ));
            }
        }

        return list;
    }

    private static string FormatTimeAgo(string isoDate)
    {
        if (!DateTime.TryParse(isoDate, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
        {
            return "recently";
        }
        var span = DateTime.UtcNow - dt.ToUniversalTime();
        if (span.TotalSeconds < 60) return "just now";
        if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes}m ago";
        if (span.TotalHours < 24) return $"{(int)span.TotalHours}h ago";
        return $"{(int)span.TotalDays}d ago";
    }

    public IEnumerable<RoomSummaryDto> GetAvailableRooms()
    {
        return _sessions.Values
            .Where(s => s.IsPublic && (DateTime.UtcNow - s.CreatedAt).TotalHours < 2)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => s.ToSummaryDto())
            .ToList();
    }

    public GameSession? GetSession(string id)
    {
        _sessions.TryGetValue(id, out var session);
        return session;
    }

    public GameSession? GetSessionByRoomCode(string? roomCode)
    {
        if (string.IsNullOrWhiteSpace(roomCode)) return null;
        if (_roomCodeToSessionId.TryGetValue(roomCode.Trim(), out var sessionId))
        {
            return GetSession(sessionId);
        }
        return null;
    }

    public (GameSession Session, string PlayerToken)? GetLatestSessionForPlayer(string? playerName)
    {
        if (string.IsNullOrWhiteSpace(playerName)) return null;
        string cleanName = playerName.Trim();

        var match = _sessions.Values
            .Select(s => (Session: s, Token: s.GetTokenForPlayerName(cleanName)))
            .Where(x => x.Token != null)
            .OrderByDescending(x => x.Session.UpdatedAt)
            .ThenByDescending(x => x.Session.CreatedAt)
            .FirstOrDefault();

        if (match.Session == null || match.Token == null) return null;
        return (match.Session, match.Token);
    }

    public void Dispose()
    {
        _disposed = true;
        _timerCheck.Dispose();
    }
}
