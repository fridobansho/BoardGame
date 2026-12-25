namespace BoardGame.Web.Services;

using System.Globalization;
using System.Security.Cryptography;
using BoardGame.Library.Enumerations;
using BoardGame.Library.Implementations;
using BoardGame.Library.Implementations.Search;
using BoardGame.Library.Interfaces;
using BoardGame.Web.Models;

public class GameSession
{
    private readonly object _lock = new();
    private readonly IGamePlugin _plugin;

    public string Id { get; private set; } = Guid.NewGuid().ToString("N");
    public string RoomCode { get; }
    public string GameType { get; }
    public string Mode { get; }
    public string AiDifficulty { get; }
    public string AiStance { get; }
    public bool HintsEnabled { get; }
    public bool HintsUsed { get; private set; }
    public int HintCount { get; private set; }
    public string Variant { get; }

    public IBoard Board { get; }
    public IGameLogic GameLogic { get; }
    public List<IPlayer> Players { get; } = new();

    public string Player1Token { get; private set; } = Guid.NewGuid().ToString("N");
    public string Player2Token { get; private set; } = Guid.NewGuid().ToString("N");

    public int CurrentTurnIndex { get; private set; } = 0;
    public string Status { get; private set; } = "InProgress";
    public string? Winner { get; private set; }
    public string? LastMoveText { get; private set; }
    public int? LastMoveX { get; private set; }
    public int? LastMoveY { get; private set; }
    public int MoveCount { get; private set; } = 0;

    public int SpectatorCount { get; private set; } = 0;
    public int Player1Score { get; private set; } = 0;
    public int Player2Score { get; private set; } = 0;
    public int DrawScore { get; private set; } = 0;
    public int GameNumber { get; private set; } = 1;
    public int StartingPlayerIndex { get; private set; } = 0;

    public int TimerSeconds { get; } = 0;
    public DateTime? TurnExpiresAt { get; private set; }
    public int Player1Predictions { get; private set; } = 0;
    public int Player2Predictions { get; private set; } = 0;
    public List<MoveStepDto> MoveHistory { get; } = new();

    public event Action? OnStateChanged;
    public event Action<string>? OnReaction;
    public event Action<string, string>? OnChat;
    public event Action<int, int>? OnPrediction;

    public bool IsPublic { get; set; } = true;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime GameStartedAt { get; private set; } = DateTime.UtcNow;
    public string PuzzleDate { get; private set; } = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;
    private bool _guestJoined;

    private readonly Stack<GameSnapshot> _history = new();

    private record GameSnapshot(
        string[][] Grid,
        int CurrentTurnIndex,
        int MoveCount,
        string Status,
        string? Winner,
        string? LastMoveText,
        int? LastMoveX,
        int? LastMoveY,
        int P1GamePoints = 0,
        int P2GamePoints = 0,
        Dictionary<string, string>? CustomState = null,
        string Variant = "standard",
        int Player1Score = 0,
        int Player2Score = 0,
        int DrawScore = 0
    );

    public record PersistedSession(
        string Id,
        string RoomCode,
        string GameType,
        string Mode,
        string AiDifficulty,
        string Player1Name,
        string Player2Name,
        string Player1Token,
        string Player2Token,
        int Width,
        int Height,
        string[][] Grid,
        int CurrentTurnIndex,
        string Status,
        string? Winner,
        string? LastMoveText,
        int? LastMoveX,
        int? LastMoveY,
        int MoveCount,
        int Player1Score,
        int Player2Score,
        int DrawScore,
        int GameNumber,
        int StartingPlayerIndex,
        int TimerSeconds,
        DateTime? TurnExpiresAt,
        int Player1Predictions,
        int Player2Predictions,
        bool IsPublic,
        DateTime CreatedAt,
        List<MoveStepDto> MoveHistory,
        int P1GamePoints = 0,
        int P2GamePoints = 0,
        string Variant = "standard",
        Dictionary<string, string>? CustomState = null,
        DateTime? UpdatedAt = null,
        string AiStance = "neutral",
        bool HintsEnabled = true,
        bool HintsUsed = false,
        int HintCount = 0,
        DateTime? GameStartedAt = null,
        string? PuzzleDate = null,
        bool GuestJoined = false
    );

    public PersistedSession ExportPersistedState()
    {
        lock (_lock)
        {
            var grid = new string[Board.Height][];
            for (int y = 0; y < Board.Height; y++)
            {
                grid[y] = new string[Board.Width];
                for (int x = 0; x < Board.Width; x++)
                {
                    grid[y][x] = Board.PieceAt(x, y).Value;
                }
            }

            int p1GamePts = 0;
            int p2GamePts = 0;
            if (GameLogic is IScoredGameLogic scored)
            {
                p1GamePts = scored.GetScore(Players[0]);
                p2GamePts = scored.GetScore(Players[1]);
            }

            Dictionary<string, string>? customState = (GameLogic as ICustomStateGameLogic)?.ExportCustomState(Players);

            return new PersistedSession(
                Id,
                RoomCode,
                GameType,
                Mode,
                AiDifficulty,
                Players[0].Name,
                Players[1].Name,
                Player1Token,
                Player2Token,
                Board.Width,
                Board.Height,
                grid,
                CurrentTurnIndex,
                Status,
                Winner,
                LastMoveText,
                LastMoveX,
                LastMoveY,
                MoveCount,
                Player1Score,
                Player2Score,
                DrawScore,
                GameNumber,
                StartingPlayerIndex,
                TimerSeconds,
                TurnExpiresAt,
                Player1Predictions,
                Player2Predictions,
                IsPublic,
                CreatedAt,
                MoveHistory.ToList(),
                p1GamePts,
                p2GamePts,
                Variant,
                customState,
                UpdatedAt,
                AiStance,
                HintsEnabled,
                HintsUsed,
                HintCount,
                GameStartedAt,
                PuzzleDate,
                _guestJoined
            );
        }
    }

    public static GameSession FromPersistedState(PersistedSession state)
    {
        string p1Raw = state.Player1Name ?? "Player 1";
        if (string.Equals(state.Mode, "ai-vs-ai", StringComparison.OrdinalIgnoreCase) &&
            p1Raw.EndsWith(" (Bot 1)", StringComparison.Ordinal))
        {
            p1Raw = p1Raw[..^" (Bot 1)".Length];
        }

        var session = new GameSession(
            state.GameType,
            state.Mode,
            state.AiDifficulty,
            p1Raw,
            state.Player2Name,
            customRoomCode: state.RoomCode,
            isPublic: state.IsPublic,
            customWidth: state.Width,
            customHeight: state.Height,
            timerSeconds: state.TimerSeconds,
            variant: state.Variant,
            aiStance: state.AiStance,
            hintsEnabled: state.HintsEnabled
        );

        session.Id = state.Id;
        session.HintsUsed = state.HintsUsed;
        session.HintCount = state.HintCount;
        session.Player1Token = state.Player1Token;
        session.Player2Token = state.Player2Token;
        if (session.Players.Count > 0 && session.Players[0] is WebHumanPlayer hp1) hp1.Token = state.Player1Token;
        if (session.Players.Count > 1 && session.Players[1] is WebHumanPlayer hp2) hp2.Token = state.Player2Token;
        session.CurrentTurnIndex = Math.Clamp(state.CurrentTurnIndex, 0, Math.Max(0, session.Players.Count - 1));
        session.Status = state.Status;
        session.Winner = state.Winner;
        session.LastMoveText = state.LastMoveText;
        session.LastMoveX = state.LastMoveX;
        session.LastMoveY = state.LastMoveY;
        session.MoveCount = state.MoveCount;
        session.Player1Score = state.Player1Score;
        session.Player2Score = state.Player2Score;
        session.DrawScore = state.DrawScore;
        session.GameNumber = Math.Max(1, state.GameNumber);
        session.StartingPlayerIndex = Math.Clamp(state.StartingPlayerIndex, 0, 1);
        session.TurnExpiresAt = state.TurnExpiresAt;
        session.Player1Predictions = state.Player1Predictions;
        session.Player2Predictions = state.Player2Predictions;
        session.CreatedAt = state.CreatedAt;
        session.GameStartedAt = state.GameStartedAt ?? state.CreatedAt;
        session.PuzzleDate = !string.IsNullOrWhiteSpace(state.PuzzleDate)
            ? state.PuzzleDate
            : state.CreatedAt.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        session.UpdatedAt = state.UpdatedAt ?? state.CreatedAt;
        session._guestJoined = state.GuestJoined || (state.Mode == "room" && state.Status != "WaitingForPlayer");
        if (state.MoveHistory != null && state.MoveHistory.Count > 0)
        {
            session.MoveHistory.Clear();
            session.MoveHistory.AddRange(state.MoveHistory);
        }

        if (state.Grid != null)
        {
            for (int y = 0; y < state.Height && y < session.Board.Height && y < state.Grid.Length; y++)
            {
                var row = state.Grid[y];
                if (row == null) continue;
                for (int x = 0; x < state.Width && x < session.Board.Width && x < row.Length; x++)
                {
                    var val = session._plugin.NormalizeLegacyPieceValue(state.GameType, row[x]);
                    session.Board.PieceAt(x, y, session._plugin.ResolvePiece(val));
                }
            }
        }

        if (session.GameLogic is IScoredGameLogic scored)
        {
            scored.SetScore(session.Players[0], state.P1GamePoints);
            scored.SetScore(session.Players[1], state.P2GamePoints);
        }

        if (session.GameLogic is ICustomStateGameLogic customLogic && state.CustomState is { Count: > 0 })
        {
            customLogic.ImportCustomState(session.Players, state.CustomState);
        }

        return session;
    }

    public GameSession(
        string? gameType,
        string? mode,
        string? aiDifficulty,
        string? p1Name,
        string? p2Name,
        string? customRoomCode = null,
        bool isPublic = true,
        int? customWidth = null,
        int? customHeight = null,
        int? timerSeconds = null,
        string? variant = "standard",
        string? aiStance = "neutral",
        bool hintsEnabled = true
    )
    {
        string normalizedMode = (!string.IsNullOrWhiteSpace(mode) ? mode : "pass-and-play").Trim().ToLowerInvariant();
        Mode = normalizedMode is "pass-and-play" or "vs-ai" or "room" or "ai-vs-ai" or "solo" or "daily"
            ? normalizedMode
            : "pass-and-play";
        AiDifficulty = (!string.IsNullOrWhiteSpace(aiDifficulty) ? aiDifficulty : "smart").ToLowerInvariant();
        var parsedStance = AlphaBetaSearcher.ParseStance(aiStance);
        AiStance = AlphaBetaSearcher.FormatStance(parsedStance);
        HintsEnabled = hintsEnabled;
        Variant = (!string.IsNullOrWhiteSpace(variant) ? variant.Trim().ToLowerInvariant() : "standard");
        RoomCode = customRoomCode ?? GenerateRoomCode();
        IsPublic = isPublic;
        TimerSeconds = timerSeconds.HasValue && timerSeconds.Value > 0 ? timerSeconds.Value : 0;

        (GameType, Variant, Board, GameLogic) = GameFactory.CreateGame(
            gameType,
            Mode,
            AiDifficulty,
            Variant,
            customWidth,
            customHeight
        );
        _plugin = GamePluginRegistry.Default.GetRequiredPlugin(GameType);

        if (GameFactory.IsSoloOnlyPuzzle(GameType) && Mode != "daily" && Mode != "solo")
        {
            Mode = "solo";
        }
        else if ((Mode == "solo" && !_plugin.SupportsSolo) || (Mode == "daily" && !_plugin.SupportsDaily))
        {
            Mode = _plugin.SupportsHeadToHead ? "vs-ai" : "solo";
        }

        static string ClampName(string? raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            var trimmed = raw.Trim();
            return trimmed.Length > 40 ? trimmed[..40] : trimmed;
        }

        string player1Name = ClampName(p1Name, "Player 1");
        string player2Fallback = Mode == "vs-ai" ? (AiDifficulty == "smart" ? "AI (Smart)" : "AI (Easy)") :
            (Mode == "ai-vs-ai" ? "AI Bot 2" :
            (Mode == "daily" ? "Daily Challenge" :
            (Mode == "solo" ? "Solo" : "Player 2")));
        string player2Name = ClampName(p2Name, player2Fallback);

        IPlayer p1 = Mode == "ai-vs-ai"
            ? GameFactory.CreateAiPlayer(GameType, AiDifficulty, $"{player1Name} (Bot 1)", GameLogic, parsedStance)
            : new WebHumanPlayer(player1Name, Player1Token);
        IPlayer p2 = (Mode == "vs-ai" || Mode == "ai-vs-ai")
            ? GameFactory.CreateAiPlayer(GameType, AiDifficulty, player2Name, GameLogic, parsedStance)
            : new WebHumanPlayer(player2Name, Player2Token);

        Players.Add(p1);
        Players.Add(p2);

        GameLogic.MapPieces(Players);
        GameLogic.InitializeBoard(Board);

        RecordInitialHistory();

        if (Mode == "room")
        {
            Status = "WaitingForPlayer";
        }
        else
        {
            ResetTurnTimer();
        }
    }

    private void RecordInitialHistory()
    {
        MoveHistory.Add(new MoveStepDto(
            MoveNumber: 0,
            PlayerName: "Game Start",
            X: null,
            Y: null,
            Grid: CloneGrid(Board),
            LastMoveText: "Game started"
        ));
    }

    public static string GenerateRoomCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<byte> bytes = stackalloc byte[4];
        RandomNumberGenerator.Fill(bytes);
        var result = new char[4];
        for (int i = 0; i < 4; i++)
        {
            result[i] = chars[bytes[i] % chars.Length];
        }
        return new string(result);
    }

    private void ResetTurnTimer()
    {
        if (TimerSeconds > 0 && Status == "InProgress")
        {
            TurnExpiresAt = DateTime.UtcNow.AddSeconds(TimerSeconds);
        }
        else
        {
            TurnExpiresAt = null;
        }
    }

    // Legacy piece resolution is now handled by IGamePlugin.ResolvePiece.

    public bool CheckTimerExpired()
    {
        bool expired;
        lock (_lock)
        {
            expired = CheckTimerExpiredInternal();
        }
        if (expired)
        {
            NotifyChanged();
        }
        return expired;
    }

    private bool CheckTimerExpiredInternal()
    {
        if (TimerSeconds > 0 && Status == "InProgress" && TurnExpiresAt.HasValue && DateTime.UtcNow > TurnExpiresAt.Value)
        {
            if (Mode == "solo" || Mode == "daily")
            {
                Status = "Draw";
                Winner = null;
                LastMoveText = "Time expired!";
                DrawScore++;
                TurnExpiresAt = null;
                UpdatedAt = DateTime.UtcNow;
                return true;
            }
            var timedOutPlayer = Players[CurrentTurnIndex];
            var otherPlayer = Players[1 - CurrentTurnIndex];
            Status = "Finished";
            Winner = otherPlayer.Name;
            LastMoveText = $"{timedOutPlayer.Name} ran out of time! {otherPlayer.Name} wins.";
            if (1 - CurrentTurnIndex == 0) Player1Score++; else Player2Score++;
            TurnExpiresAt = null;
            UpdatedAt = DateTime.UtcNow;
            return true;
        }
        return false;
    }

    public bool JoinRoomAsGuest(string guestName, out string playerToken)
    {
        lock (_lock)
        {
            if (Mode != "room")
            {
                playerToken = string.Empty;
                return false;
            }

            if (_guestJoined || Status != "WaitingForPlayer")
            {
                playerToken = string.Empty;
                return false;
            }

            string cleanName = !string.IsNullOrWhiteSpace(guestName) ? guestName.Trim() : "Player 2";
            if (cleanName.Length > 40) cleanName = cleanName[..40];
            if (Players[1] is WebHumanPlayer existingGuest)
            {
                existingGuest.Name = cleanName;
            }
            else
            {
                Players[1] = new WebHumanPlayer(cleanName, Player2Token);
                GameLogic.PlayerPieces.Clear();
                GameLogic.MapPieces(Players);
            }
            if (_plugin.ReinitializeOnGuestJoin && MoveCount == 0)
            {
                GameLogic.InitializeBoard(Board);
                MoveHistory.Clear();
                RecordInitialHistory();
            }
            _guestJoined = true;
            Status = "InProgress";
            GameStartedAt = DateTime.UtcNow;
            playerToken = Player2Token;
            ResetTurnTimer();
            UpdatedAt = DateTime.UtcNow;
        }
        NotifyChanged();
        return true;
    }

    private bool IsMoveValidForLogic(IPlayer player, IMove move)
    {
        return GameLogic is IMoveGameLogic moveLogic
            ? moveLogic.IsValidMove(Board, player, move)
            : GameLogic.IsValidMove(Board, (ILocation)move);
    }

    private bool ApplyMoveToLogic(IPlayer player, IMove move)
    {
        return GameLogic is IMoveGameLogic moveLogic
            ? moveLogic.ApplyMove(Board, player, move)
            : GameLogic.ApplyMove(Board, player, (ILocation)move);
    }

    public (bool Success, string? Error) MakeMove(
        int x,
        int y,
        string? playerToken = null,
        int? toX = null,
        int? toY = null,
        List<TilePlacementDto>? placements = null,
        bool isPass = false,
        int? digit = null)
    {
        bool shouldNotify;
        (bool Success, string? Error) result;
        lock (_lock)
        {
            result = MakeMoveInternal(x, y, playerToken, toX, toY, placements, isPass, digit, out shouldNotify);
        }
        if (shouldNotify)
        {
            NotifyChanged();
        }
        return result;
    }

    private (bool Success, string? Error) MakeMoveInternal(
        int x,
        int y,
        string? playerToken,
        int? toX,
        int? toY,
        List<TilePlacementDto>? placements,
        bool isPass,
        int? digit,
        out bool shouldNotify)
    {
        shouldNotify = CheckTimerExpiredInternal();

        if (Status == "WaitingForPlayer")
        {
            return (false, "Waiting for Player 2 to join the room.");
        }

        if (Status != "InProgress")
        {
            return (false, "Game is already over.");
        }

        var currentPlayer = Players[CurrentTurnIndex];

        // Reject moves from spectators
        if (string.Equals(playerToken, "spectator", StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Spectators cannot make moves.");
        }

        // Enforce player tokens
        if (Mode == "room")
        {
            var expectedToken = CurrentTurnIndex == 0 ? Player1Token : Player2Token;
            if (!string.Equals(playerToken, expectedToken, StringComparison.Ordinal))
            {
                return (false, "It is not your turn!");
            }
        }
        else if (Mode == "vs-ai")
        {
            if (CurrentTurnIndex == 1) return (false, "It is the AI's turn.");
            if (!string.IsNullOrEmpty(playerToken) && !string.Equals(playerToken, Player1Token, StringComparison.Ordinal))
            {
                return (false, "Spectators cannot make moves.");
            }
        }
        else if (Mode == "ai-vs-ai")
        {
            return (false, "AI vs AI exhibition is running automatically.");
        }
        else if (Mode == "pass-and-play" || Mode == "daily" || Mode == "solo")
        {
            if (!string.IsNullOrEmpty(playerToken) &&
                !string.Equals(playerToken, Player1Token, StringComparison.Ordinal) &&
                !string.Equals(playerToken, Player2Token, StringComparison.Ordinal))
            {
                return (false, "Spectators cannot make moves.");
            }
        }

        if (placements is { Count: > 20 })
        {
            return (false, "Too many tile placements.");
        }

        var convertedPlacements = placements?
            .Where(p => p != null && !string.IsNullOrWhiteSpace(p.Letter) && p.Letter.Trim().Length == 1)
            .Select(p => new GameTilePlacement(p.X, p.Y, char.ToUpperInvariant(p.Letter.Trim()[0])))
            .ToList();

        if (placements is { Count: > 0 } && (convertedPlacements == null || convertedPlacements.Count != placements.Count))
        {
            return (false, "Invalid tile letter.");
        }

        var moveInput = new GameMoveInput(x, y, toX, toY, convertedPlacements, isPass, digit);
        if (!_plugin.TryParseMove(moveInput, Board, currentPlayer, GameLogic, out var parsed, out var parseError) || parsed == null)
        {
            return (false, parseError ?? _plugin.GetInvalidMoveMessage(Variant));
        }

        if (parsed.IsNonTurnAction)
        {
            if (!IsMoveValidForLogic(currentPlayer, parsed.Move))
            {
                return (false, _plugin.GetInvalidMoveMessage(Variant));
            }
            ApplyMoveToLogic(currentPlayer, parsed.Move);
            LastMoveText = parsed.MoveText;
            LastMoveX = parsed.DisplayX;
            LastMoveY = parsed.DisplayY;
            UpdatedAt = DateTime.UtcNow;
            shouldNotify = true;
            return (true, null);
        }

        IMove move = parsed.Move;
        int? actualX = parsed.DisplayX;
        int? actualY = parsed.DisplayY;
        string moveText = parsed.MoveText;

        if (!IsMoveValidForLogic(currentPlayer, move))
        {
            return (false, _plugin.GetInvalidMoveMessage(Variant));
        }

        SaveSnapshot();

        ApplyMoveToLogic(currentPlayer, move);
        MoveCount++;
        if (GameLogic is IPostMoveInfoProvider postInfo)
        {
            LastMoveText = postInfo.GetLastMoveText(currentPlayer);
            var (px, py) = postInfo.GetLastMoveCoords(currentPlayer);
            LastMoveX = px;
            LastMoveY = py;
        }
        else
        {
            LastMoveText = moveText;
            LastMoveX = actualX;
            LastMoveY = actualY;
        }

        var stepIndex = MoveHistory.Count;
        MoveHistory.Add(new MoveStepDto(
            MoveNumber: MoveCount,
            PlayerName: currentPlayer.Name,
            X: LastMoveX,
            Y: LastMoveY,
            Grid: CloneGrid(Board),
            LastMoveText: LastMoveText
        ));

        CheckGameState(currentPlayer);

        AdvanceTurn(currentPlayer, allowSinglePlayerKeepTurn: true);

        MoveHistory[stepIndex] = MoveHistory[stepIndex] with { LastMoveText = LastMoveText };

        if (Status == "InProgress" && Mode == "vs-ai" && CurrentTurnIndex == 1)
        {
            int guard = 0;
            while (Status == "InProgress" && CurrentTurnIndex == 1 && guard++ < 20)
            {
                if (!ExecuteAiMove(1)) break;
            }
        }

        UpdatedAt = DateTime.UtcNow;
        shouldNotify = true;
        return (true, null);
    }

    private void AdvanceTurn(IPlayer activePlayer, bool allowSinglePlayerKeepTurn)
    {
        if (Status == "InProgress")
        {
            bool keepTurn = allowSinglePlayerKeepTurn && (Mode == "daily" || Mode == "solo");

            if (!keepTurn && GameLogic is ITurnFlowGameLogic turnFlow)
            {
                var nextPlayer = Players[1 - CurrentTurnIndex];
                if (turnFlow.ShouldKeepTurn(Board, activePlayer, nextPlayer, out var turnMessage))
                {
                    keepTurn = true;
                    if (!string.IsNullOrEmpty(turnMessage))
                    {
                        LastMoveText = $"{LastMoveText} ({turnMessage})";
                    }
                }
            }

            if (!keepTurn)
            {
                CurrentTurnIndex = 1 - CurrentTurnIndex;
            }
            ResetTurnTimer();
        }
        else
        {
            TurnExpiresAt = null;
        }
    }

    public (bool Success, string? Error) StepAiMove()
    {
        bool shouldNotify = false;
        lock (_lock)
        {
            shouldNotify = CheckTimerExpiredInternal();
            if (Mode != "ai-vs-ai")
            {
                return (false, "AI step is only available in AI vs AI mode.");
            }
            if (Status != "InProgress")
            {
                if (shouldNotify) { }
                else return (false, "Game is already over.");
            }
            else if (!ExecuteAiMove(CurrentTurnIndex))
            {
                return (false, "AI has no legal moves available.");
            }
            UpdatedAt = DateTime.UtcNow;
            shouldNotify = true;
        }
        if (shouldNotify) NotifyChanged();
        return (true, null);
    }

    private bool ExecuteAiMove(int playerIndex = 1)
    {
        var aiPlayer = Players[playerIndex];
        IMove? aiMove = aiPlayer.GetMove(Board);

        if (aiMove != null && IsMoveValidForLogic(aiPlayer, aiMove))
        {
            RecordAndApplyAiMove(aiPlayer, aiMove);
            return true;
        }

        var fallbackMove = GameFactory.SelectFallbackAiMove(GameType, Board, GameLogic, aiPlayer, IsMoveValidForLogic);
        if (fallbackMove != null && IsMoveValidForLogic(aiPlayer, fallbackMove))
        {
            RecordAndApplyAiMove(aiPlayer, fallbackMove);
            return true;
        }
        return false;
    }

    private void RecordAndApplyAiMove(IPlayer aiPlayer, IMove move)
    {
        int? aiX = null;
        int? aiY = null;
        string moveText;

        if (move is PieceMove pm)
        {
            var resolved = GameLogic is IResolvedMoveGameLogic resolver && resolver.ResolveMove(Board, aiPlayer, pm) is PieceMove r
                ? r
                : pm;
            aiX = resolved.ToX;
            aiY = resolved.ToY;
            moveText = $"{aiPlayer.Name} moved ({pm.FromX}, {pm.FromY}) to ({resolved.ToX}, {resolved.ToY})";
        }
        else if (move is WordMove wm)
        {
            if (wm.IsPass)
            {
                moveText = $"{aiPlayer.Name} passed their turn";
            }
            else
            {
                aiX = wm.Placements.Count > 0 ? wm.Placements[0].X : null;
                aiY = wm.Placements.Count > 0 ? wm.Placements[0].Y : null;
                moveText = $"{aiPlayer.Name} played {wm.Placements.Count} tile(s)";
            }
        }
        else if (move is SudokuMove sm)
        {
            aiX = sm.X;
            aiY = sm.Y;
            moveText = $"{aiPlayer.Name} placed {sm.Digit} at ({sm.X}, {sm.Y})";
        }
        else if (move is ILocation loc)
        {
            var resolvedLoc = GameLogic is IResolvedMoveGameLogic resolver && resolver.ResolveMove(Board, aiPlayer, loc) is ILocation r
                ? r
                : loc;
            aiX = resolvedLoc.X;
            aiY = resolvedLoc.Y;
            moveText = $"{aiPlayer.Name} played at ({resolvedLoc.X}, {resolvedLoc.Y})";
        }
        else
        {
            moveText = $"{aiPlayer.Name} moved";
        }

        SaveSnapshot();

        ApplyMoveToLogic(aiPlayer, move);
        MoveCount++;
        if (GameLogic is IPostMoveInfoProvider postInfo)
        {
            LastMoveText = postInfo.GetLastMoveText(aiPlayer);
            var (px, py) = postInfo.GetLastMoveCoords(aiPlayer);
            LastMoveX = px;
            LastMoveY = py;
        }
        else
        {
            LastMoveText = moveText;
            LastMoveX = aiX;
            LastMoveY = aiY;
        }

        var stepIndex = MoveHistory.Count;
        MoveHistory.Add(new MoveStepDto(
            MoveNumber: MoveCount,
            PlayerName: aiPlayer.Name,
            X: LastMoveX,
            Y: LastMoveY,
            Grid: CloneGrid(Board),
            LastMoveText: LastMoveText
        ));

        CheckGameState(aiPlayer);

        AdvanceTurn(aiPlayer, allowSinglePlayerKeepTurn: false);

        MoveHistory[stepIndex] = MoveHistory[stepIndex] with { LastMoveText = LastMoveText };
    }

    private void SaveSnapshot()
    {
        string[][] gridCopy = CloneGrid(Board);

        int p1Pts = 0;
        int p2Pts = 0;
        if (GameLogic is IScoredGameLogic scored)
        {
            p1Pts = scored.GetScore(Players[0]);
            p2Pts = scored.GetScore(Players[1]);
        }
        Dictionary<string, string>? customState = (GameLogic as ICustomStateGameLogic)?.ExportCustomState(Players);

        _history.Push(new GameSnapshot(
            Grid: gridCopy,
            CurrentTurnIndex: CurrentTurnIndex,
            MoveCount: MoveCount,
            Status: Status,
            Winner: Winner,
            LastMoveText: LastMoveText,
            LastMoveX: LastMoveX,
            LastMoveY: LastMoveY,
            P1GamePoints: p1Pts,
            P2GamePoints: p2Pts,
            CustomState: customState,
            Variant: Variant,
            Player1Score: Player1Score,
            Player2Score: Player2Score,
            DrawScore: DrawScore
        ));
    }

    private static string[][] CloneGrid(IBoard board)
    {
        string[][] gridCopy = new string[board.Height][];
        for (int y = 0; y < board.Height; y++)
        {
            gridCopy[y] = new string[board.Width];
            for (int x = 0; x < board.Width; x++)
            {
                gridCopy[y][x] = board.PieceAt(x, y)?.Value ?? BlankPiece.BlankValue;
            }
        }
        return gridCopy;
    }

    private void RestoreSnapshot(GameSnapshot snapshot)
    {
        CurrentTurnIndex = snapshot.CurrentTurnIndex;
        MoveCount = snapshot.MoveCount;
        Status = snapshot.Status;
        Winner = snapshot.Winner;
        LastMoveText = snapshot.LastMoveText;
        LastMoveX = snapshot.LastMoveX;
        LastMoveY = snapshot.LastMoveY;
        Player1Score = snapshot.Player1Score;
        Player2Score = snapshot.Player2Score;
        DrawScore = snapshot.DrawScore;

        for (int y = 0; y < Board.Height; y++)
        {
            for (int x = 0; x < Board.Width; x++)
            {
                string val = snapshot.Grid[y][x];
                Board.PieceAt(x, y, _plugin.ResolvePiece(val));
            }
        }

        if (GameLogic is IScoredGameLogic scored)
        {
            scored.SetScore(Players[0], snapshot.P1GamePoints);
            scored.SetScore(Players[1], snapshot.P2GamePoints);
        }

        if (GameLogic is ICustomStateGameLogic customLogic && snapshot.CustomState is { Count: > 0 })
        {
            customLogic.ImportCustomState(Players, snapshot.CustomState);
        }
    }

    public (bool Success, string? Error) Undo(string? playerToken = null)
    {
        lock (_lock)
        {
            if (!_plugin.SupportsUndo)
            {
                return (false, $"Undo is not allowed in {_plugin.DisplayName}.");
            }

            if (Mode != "pass-and-play" && Mode != "vs-ai" && Mode != "daily" && Mode != "solo")
            {
                return (false, "Undo is only supported in Pass & Play, vs AI, and Solo/Daily modes.");
            }

            if (Status == "WaitingForPlayer")
            {
                return (false, "Game has not started yet.");
            }

            if (_history.Count == 0)
            {
                return (false, "No moves to undo.");
            }

            if (string.Equals(playerToken, "spectator", StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Spectators cannot undo moves.");
            }

            if (!string.IsNullOrEmpty(playerToken) &&
                !string.Equals(playerToken, Player1Token, StringComparison.Ordinal) &&
                !string.Equals(playerToken, Player2Token, StringComparison.Ordinal))
            {
                return (false, "Invalid player token.");
            }

            if (Mode == "vs-ai")
            {
                // Pop back to the most recent snapshot where it was the human's turn (index 0)
                var popped = new List<GameSnapshot>();
                GameSnapshot? target = null;
                while (_history.Count > 0)
                {
                    var snap = _history.Pop();
                    popped.Add(snap);
                    if (snap.CurrentTurnIndex == 0)
                    {
                        target = snap;
                        break;
                    }
                }
                if (target == null)
                {
                    // Restore stack unchanged if AI made the only opening move
                    for (int i = popped.Count - 1; i >= 0; i--) _history.Push(popped[i]);
                    return (false, "No moves to undo.");
                }
                for (int i = 0; i < popped.Count && MoveHistory.Count > 1; i++)
                {
                    MoveHistory.RemoveAt(MoveHistory.Count - 1);
                }
                RestoreSnapshot(target);
            }
            else
            {
                var snapshot = _history.Pop();
                if (MoveHistory.Count > 1) MoveHistory.RemoveAt(MoveHistory.Count - 1);
                RestoreSnapshot(snapshot);
            }

            ResetTurnTimer();
            UpdatedAt = DateTime.UtcNow;
        }
        NotifyChanged();
        return (true, null);
    }

    public void SendReaction(string emoji)
    {
        if (string.IsNullOrWhiteSpace(emoji)) return;
        string clean = emoji.Trim();
        if (clean.Length > 16) clean = clean[..16];
        var handler = OnReaction;
        if (handler == null) return;
        foreach (Action<string> sub in handler.GetInvocationList())
        {
            try { sub(clean); } catch { }
        }
    }

    public void SendChat(string sender, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        string cleanSender = string.IsNullOrWhiteSpace(sender) ? "Player" : sender.Trim();
        if (cleanSender.Length > 40) cleanSender = cleanSender[..40];
        string cleanText = text.Trim();
        if (cleanText.Length > 80) cleanText = cleanText[..80];
        var handler = OnChat;
        if (handler == null) return;
        foreach (Action<string, string> sub in handler.GetInvocationList())
        {
            try { sub(cleanSender, cleanText); } catch { }
        }
    }

    public void AddPrediction(int playerIndex)
    {
        int p1Pred = 0;
        int p2Pred = 0;
        bool updated = false;
        lock (_lock)
        {
            if (MoveCount > 6) return;
            if (playerIndex == 0) { Player1Predictions++; updated = true; }
            else if (playerIndex == 1) { Player2Predictions++; updated = true; }
            p1Pred = Player1Predictions;
            p2Pred = Player2Predictions;
        }
        if (!updated) return;
        var handler = OnPrediction;
        if (handler != null)
        {
            foreach (Action<int, int> sub in handler.GetInvocationList())
            {
                try { sub(p1Pred, p2Pred); } catch { }
            }
        }
        NotifyChanged();
    }

    public void IncrementSpectators()
    {
        lock (_lock)
        {
            SpectatorCount++;
        }
        NotifyChanged();
    }

    public void DecrementSpectators()
    {
        bool changed = false;
        lock (_lock)
        {
            if (SpectatorCount > 0)
            {
                SpectatorCount--;
                changed = true;
            }
        }
        if (changed) NotifyChanged();
    }

    private void CheckGameState(IPlayer lastPlayer)
    {
        if (GameLogic is ITerminalStateGameLogic preTerminal &&
            preTerminal.TryGetTerminalState(Board, Players, out var preOutcome) &&
            preOutcome.PrecedesWinCheck &&
            preOutcome.IsDraw)
        {
            Winner = null;
            Status = "Draw";
            if (!string.IsNullOrEmpty(preOutcome.Message))
            {
                LastMoveText = preOutcome.Message;
            }
            DrawScore++;
            TurnExpiresAt = null;
            return;
        }

        var winners = GameLogic.GetWinners(Board, Players).ToList();
        if (winners.Count == 1 && (Mode == "daily" || Mode == "solo"))
        {
            Winner = Players[0].Name;
            WinnerPlayerIndex = 0;
            Status = "Finished";
            Player1Score++;
            TurnExpiresAt = null;
            return;
        }

        if (winners.Count == 1)
        {
            var winnerPlayer = winners[0];
            Winner = winnerPlayer.Name;
            Status = "Finished";
            if (ReferenceEquals(winnerPlayer, Players[0])) { WinnerPlayerIndex = 0; Player1Score++; }
            else if (ReferenceEquals(winnerPlayer, Players[1])) { WinnerPlayerIndex = 1; Player2Score++; }
            TurnExpiresAt = null;
            return;
        }

        if (GameLogic is ITerminalStateGameLogic terminal &&
            terminal.TryGetTerminalState(Board, Players, out var outcome) &&
            outcome.IsDraw)
        {
            Winner = null;
            Status = "Draw";
            if (!string.IsNullOrEmpty(outcome.Message))
            {
                LastMoveText = outcome.Message;
            }
            DrawScore++;
            TurnExpiresAt = null;
            return;
        }

        if (winners.Count > 1)
        {
            Winner = null;
            Status = "Draw";
            DrawScore++;
            TurnExpiresAt = null;
        }
    }

    public int? WinnerPlayerIndex { get; private set; }

    public bool IsAuthorizedToReset(string? playerToken)
    {
        if (string.Equals(playerToken, "spectator", StringComparison.OrdinalIgnoreCase)) return false;
        if (Mode == "room")
        {
            return !string.IsNullOrEmpty(playerToken) &&
                   (string.Equals(playerToken, Player1Token, StringComparison.Ordinal) ||
                    string.Equals(playerToken, Player2Token, StringComparison.Ordinal));
        }
        if (!string.IsNullOrEmpty(playerToken))
        {
            return string.Equals(playerToken, Player1Token, StringComparison.Ordinal) ||
                   string.Equals(playerToken, Player2Token, StringComparison.Ordinal);
        }
        return true;
    }

    public void Reset(bool isRematch = false)
    {
        lock (_lock)
        {
            ResetInternal(isRematch);
        }
        NotifyChanged();
    }

    private void ResetInternal(bool isRematch)
    {
        for (int x = 0; x < Board.Width; x++)
        {
            for (int y = 0; y < Board.Height; y++)
            {
                Board.PieceAt(x, y, BlankPiece.Blank);
            }
        }
        GameLogic.MapPieces(Players);
        GameLogic.InitializeBoard(Board);
        if (isRematch)
        {
            GameNumber++;
            StartingPlayerIndex = (Mode == "daily" || Mode == "solo") ? 0 : (GameNumber - 1) % 2;
        }
        else if (_plugin.IncrementGameNumberOnDailyReset && Mode == "daily" && (MoveCount > 0 || Status != "InProgress"))
        {
            GameNumber++;
            StartingPlayerIndex = 0;
        }
        CurrentTurnIndex = StartingPlayerIndex;
        MoveCount = 0;
        Winner = null;
        WinnerPlayerIndex = null;
        LastMoveText = null;
        LastMoveX = null;
        LastMoveY = null;
        Player1Predictions = 0;
        Player2Predictions = 0;
        HintsUsed = false;
        HintCount = 0;
        GameStartedAt = DateTime.UtcNow;
        _history.Clear();
        MoveHistory.Clear();
        RecordInitialHistory();

        Status = Mode == "room" && !_guestJoined ? "WaitingForPlayer" : "InProgress";

        ResetTurnTimer();

        if (Mode == "vs-ai" && CurrentTurnIndex == 1)
        {
            int guard = 0;
            while (Status == "InProgress" && CurrentTurnIndex == 1 && guard++ < 20)
            {
                if (!ExecuteAiMove(1)) break;
            }
        }

        UpdatedAt = DateTime.UtcNow;
    }

    public string? GetTokenForPlayerName(string? playerName)
    {
        if (string.IsNullOrWhiteSpace(playerName)) return null;
        // Never leak Wi-Fi room playerTokens via unauthenticated name lookup
        if (Mode == "room") return null;
        string cleanName = playerName.Trim();
        if (string.Equals(cleanName, "Solo", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(cleanName, "Daily Challenge", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        lock (_lock)
        {
            if (Players.Count > 0 && Players[0] is WebHumanPlayer p1 &&
                string.Equals(p1.Name?.Trim(), cleanName, StringComparison.OrdinalIgnoreCase))
            {
                return Player1Token;
            }
            if (Mode != "solo" && Mode != "daily" &&
                Players.Count > 1 && Players[1] is WebHumanPlayer p2 &&
                string.Equals(p2.Name?.Trim(), cleanName, StringComparison.OrdinalIgnoreCase))
            {
                return Player2Token;
            }
            return null;
        }
    }

    public void ResetSeries()
    {
        lock (_lock)
        {
            Player1Score = 0;
            Player2Score = 0;
            DrawScore = 0;
            GameNumber = 1;
            StartingPlayerIndex = 0;
            ResetInternal(isRematch: false);
        }
        NotifyChanged();
    }

    public SessionStateDto ToDto(string? viewerToken = null)
    {
        lock (_lock)
        {
            string[][] grid = CloneGrid(Board);
            var currentTurnPlayer = Players[CurrentTurnIndex].Name;
            bool isAiTurn = (Mode == "vs-ai" && CurrentTurnIndex == 1) || Mode == "ai-vs-ai";

            int? timeRemaining = null;
            if (TimerSeconds > 0 && Status == "InProgress" && TurnExpiresAt.HasValue)
            {
                timeRemaining = Math.Max(0, (int)Math.Ceiling((TurnExpiresAt.Value - DateTime.UtcNow).TotalSeconds));
            }

            int p1GamePoints = 0;
            int p2GamePoints = 0;
            List<string>? currentPlayerRack = null;
            List<string>? p1Rack = null;
            List<string>? p2Rack = null;
            int tileBagCount = 0;
            string[][]? bonusGrid = null;
            Dictionary<string, string>? extraState = null;

            if (GameLogic is IScoredGameLogic scored)
            {
                p1GamePoints = scored.GetScore(Players[0]);
                p2GamePoints = scored.GetScore(Players[1]);
            }

            if (GameLogic is IGameViewStateProvider viewProvider)
            {
                int? viewerIndex = null;
                if (Mode == "room")
                {
                    // Fail closed: anonymous/spectator callers see redacted view (-1), never both hands
                    viewerIndex = !string.IsNullOrEmpty(viewerToken)
                        ? (viewerToken == Player1Token ? 0 : (viewerToken == Player2Token ? 1 : -1))
                        : -1;
                }
                else if (Mode == "vs-ai" || Mode == "solo" || Mode == "daily")
                {
                    viewerIndex = 0;
                }
                var viewState = viewProvider.GetViewState(Board, Players, CurrentTurnIndex, viewerIndex);
                currentPlayerRack = viewState.CurrentPlayerRack?.ToList();
                p1Rack = viewState.Player1Rack?.ToList();
                p2Rack = viewState.Player2Rack?.ToList();
                tileBagCount = viewState.TileBagCount;
                bonusGrid = viewState.BonusGrid;
                if (viewState.RedactedGrid != null)
                {
                    grid = viewState.RedactedGrid;
                }
                if (viewState.ExtraState != null)
                {
                    extraState = new Dictionary<string, string>(viewState.ExtraState);
                }
            }

            return new SessionStateDto(
                Id: Id,
                RoomCode: RoomCode,
                GameType: GameType,
                Mode: Mode,
                Width: Board.Width,
                Height: Board.Height,
                Grid: grid,
                Status: Status,
                CurrentTurnPlayer: currentTurnPlayer,
                CurrentTurnIndex: CurrentTurnIndex,
                Winner: Winner,
                LastMoveText: LastMoveText,
                MoveCount: MoveCount,
                Player1Name: Players[0].Name,
                Player2Name: Players[1].Name,
                IsAiTurn: isAiTurn,
                LastMoveX: LastMoveX,
                LastMoveY: LastMoveY,
                SpectatorCount: SpectatorCount,
                Player1Score: Player1Score,
                Player2Score: Player2Score,
                DrawScore: DrawScore,
                GameNumber: GameNumber,
                CanUndo: _plugin.SupportsUndo && (Mode == "pass-and-play" || Mode == "vs-ai" || Mode == "daily" || Mode == "solo") && _history.Count > 0 && Status == "InProgress",
                TimerSeconds: TimerSeconds,
                TurnTimeRemaining: timeRemaining,
                Player1Predictions: Player1Predictions,
                Player2Predictions: Player2Predictions,
                MoveHistory: new List<MoveStepDto>(MoveHistory),
                Player1GamePoints: p1GamePoints,
                Player2GamePoints: p2GamePoints,
                CurrentPlayerRack: currentPlayerRack,
                Player1Rack: p1Rack,
                Player2Rack: p2Rack,
                TileBagCount: tileBagCount,
                BonusGrid: bonusGrid,
                Variant: Variant,
                ExtraState: extraState,
                AiStance: AiStance,
                HintsEnabled: HintsEnabled,
                HintsUsed: HintsUsed,
                HintCount: HintCount
            );
        }
    }

    public RoomSummaryDto ToSummaryDto()
    {
        lock (_lock)
        {
            var span = DateTime.UtcNow - CreatedAt;
            string timeAgo = span.TotalSeconds < 60 ? "just now" :
                             span.TotalMinutes < 60 ? $"{(int)span.TotalMinutes}m ago" :
                             $"{(int)span.TotalHours}h ago";

            bool canJoin = Mode == "room" && Status == "WaitingForPlayer";
            bool canSpectate = Status == "InProgress" || Status == "WaitingForPlayer" || Status == "Finished" || Status == "Draw";

            return new RoomSummaryDto(
                RoomCode: RoomCode,
                SessionId: Id,
                GameType: GameType,
                Mode: Mode,
                HostName: Players.Count > 0 ? Players[0].Name : "Host",
                Status: Status,
                CanJoin: canJoin,
                CanSpectate: canSpectate,
                CreatedAt: CreatedAt,
                TimeAgo: timeAgo,
                HintsEnabled: HintsEnabled
            );
        }
    }

    public (bool Success, string? Error, HintResponseDto? Hint) GetHint(string? playerToken, string? stanceOverride = null)
    {
        HintResponseDto? dto = null;
        bool expired = false;
        lock (_lock)
        {
            expired = CheckTimerExpiredInternal();
            if (!expired)
            {
                if (!HintsEnabled)
                {
                    return (false, "Hints are disabled for this game.", null);
                }
                if (Status == "WaitingForPlayer")
                {
                    return (false, "Waiting for Player 2 to join the room.", null);
                }
                if (Status != "InProgress")
                {
                    return (false, "Game is already over.", null);
                }
                if (string.Equals(playerToken, "spectator", StringComparison.OrdinalIgnoreCase))
                {
                    return (false, "Spectators cannot request hints.", null);
                }
                if (Mode == "ai-vs-ai" || (Mode == "vs-ai" && CurrentTurnIndex == 1))
                {
                    return (false, "Wait for your turn before requesting a hint.", null);
                }
                if (Mode == "room")
                {
                    string expectedToken = CurrentTurnIndex == 0 ? Player1Token : Player2Token;
                    if (string.IsNullOrWhiteSpace(playerToken) || playerToken != expectedToken)
                    {
                        return (false, "Not your turn!", null);
                    }
                }
                else if (!string.IsNullOrEmpty(playerToken) &&
                         !string.Equals(playerToken, Player1Token, StringComparison.Ordinal) &&
                         !string.Equals(playerToken, Player2Token, StringComparison.Ordinal))
                {
                    return (false, "Invalid player token.", null);
                }

                var effectiveStance = !string.IsNullOrWhiteSpace(stanceOverride)
                    ? AlphaBetaSearcher.ParseStance(stanceOverride)
                    : AlphaBetaSearcher.ParseStance(AiStance);
                var currentPlayer = Players[CurrentTurnIndex];
                var result = _plugin.GetHint(Board, GameLogic, currentPlayer, effectiveStance);
                if (result == null)
                {
                    return (false, "No hint available for the current board state.", null);
                }

                HintsUsed = true;
                HintCount++;
                UpdatedAt = DateTime.UtcNow;

                dto = new HintResponseDto(
                    X: result.X,
                    Y: result.Y,
                    ToX: result.ToX,
                    ToY: result.ToY,
                    Digit: result.Digit,
                    Placements: result.Placements?.Select(p => new TilePlacementDto(p.X, p.Y, p.Letter.ToString())).ToList(),
                    SuggestedText: result.SuggestedText,
                    IsPass: result.IsPass,
                    HintType: result.HintType,
                    Reason: result.Reason ?? "Suggested move.",
                    Stance: AlphaBetaSearcher.FormatStance(result.Stance)
                );
            }
        }
        // Always notify outside _lock to prevent AB-BA deadlock with SessionManager._dbLock
        NotifyChanged();
        if (expired)
        {
            return (false, "Game is already over.", null);
        }
        return (true, null, dto);
    }

    private void NotifyChanged()
    {
        var handler = OnStateChanged;
        if (handler == null) return;
        foreach (Action sub in handler.GetInvocationList())
        {
            try { sub(); } catch { }
        }
    }
}

public class WebHumanPlayer : IPlayer
{
    public string Name { get; set; }
    public string Token { get; internal set; }

    public WebHumanPlayer(string name, string? token = null)
    {
        Name = name;
        Token = token ?? Guid.NewGuid().ToString("N");
    }

    public ILocation GetMove(IBoard board) => new Location(0, 0);
}
