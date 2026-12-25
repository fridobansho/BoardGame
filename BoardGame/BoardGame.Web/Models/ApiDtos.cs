namespace BoardGame.Web.Models;

public record CreateSessionRequest(
    string? GameType,       // "connect4", "tictactoe", "chomp"
    string? Mode,           // "pass-and-play", "vs-ai", "room"
    string? AiDifficulty,  // "easy", "smart"
    string? Player1Name,
    string? Player2Name,
    bool? IsPublic = true,
    int? CustomWidth = null,
    int? CustomHeight = null,
    int? TimerSeconds = 0,
    string? Variant = "standard",
    string? AiStance = "neutral",
    bool? HintsEnabled = true
);

public record RoomSummaryDto(
    string RoomCode,
    string SessionId,
    string GameType,
    string Mode,
    string HostName,
    string Status,
    bool CanJoin,
    bool CanSpectate,
    DateTime CreatedAt,
    string TimeAgo,
    bool HintsEnabled = true
);

public record TilePlacementDto(
    int X,
    int Y,
    string Letter
);

public record MoveRequest(
    int X,
    int Y,
    string? PlayerToken,
    int? ToX = null,
    int? ToY = null,
    List<TilePlacementDto>? Placements = null,
    bool? IsPass = false,
    int? Digit = null
);

public record LeaderboardEntryDto(
    int Rank,
    string PlayerName,
    string GameType,
    string Mode,
    int Score,
    int DurationSeconds,
    int Moves,
    string PuzzleDate,
    string TimeAgo
);

public record PlayerStandingDto(
    int Rank,
    string PlayerName,
    int Wins,
    int GamesPlayed,
    int BestScore,
    int TotalScore,
    int FastestWinSeconds
);

public record JoinRoomRequest(
    string? RoomCode,
    string? PlayerName
);

public record ResetRequest(
    bool? IsRematch = false,
    string? PlayerToken = null
);

public record ReactionRequest(
    string Emoji
);

public record UndoRequest(
    string? PlayerToken
);

public record HintRequest(
    string? PlayerToken,
    string? Stance = null
);

public record HintResponseDto(
    int? X,
    int? Y,
    int? ToX,
    int? ToY,
    int? Digit,
    List<TilePlacementDto>? Placements,
    string? SuggestedText,
    bool IsPass,
    string HintType,
    string Reason,
    string Stance
);

public record ChatRequest(
    string Text,
    string? Sender
);

public record PredictionRequest(
    int PlayerIndex // 0 for Player 1, 1 for Player 2
);

public record MoveStepDto(
    int MoveNumber,
    string PlayerName,
    int? X,
    int? Y,
    string[][] Grid,
    string? LastMoveText
);

public record SessionStateDto(
    string Id,
    string RoomCode,
    string GameType,
    string Mode,
    int Width,
    int Height,
    string[][] Grid,
    string Status,          // "WaitingForPlayer", "InProgress", "Finished", "Draw"
    string CurrentTurnPlayer, // Name of player whose turn it is
    int CurrentTurnIndex,   // 0 for Player 1, 1 for Player 2
    string? Winner,
    string? LastMoveText,
    int MoveCount,
    string Player1Name,
    string Player2Name,
    bool IsAiTurn,
    int? LastMoveX = null,
    int? LastMoveY = null,
    int SpectatorCount = 0,
    int Player1Score = 0,
    int Player2Score = 0,
    int DrawScore = 0,
    int GameNumber = 1,
    bool CanUndo = false,
    int TimerSeconds = 0,
    int? TurnTimeRemaining = null,
    int Player1Predictions = 0,
    int Player2Predictions = 0,
    List<MoveStepDto>? MoveHistory = null,
    int Player1GamePoints = 0,
    int Player2GamePoints = 0,
    List<string>? CurrentPlayerRack = null,
    List<string>? Player1Rack = null,
    List<string>? Player2Rack = null,
    int TileBagCount = 0,
    string[][]? BonusGrid = null,
    string Variant = "standard",
    Dictionary<string, string>? ExtraState = null,
    string AiStance = "neutral",
    bool HintsEnabled = true,
    bool HintsUsed = false,
    int HintCount = 0
);
