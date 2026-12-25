namespace BoardGame.Addon.RaceDice.Implementations.Ludo
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// 2-Player Ludo engine: 52-square cross track, 4 tokens per player, roll-6 entry &amp; bonus roll,
    /// safe star squares, opponent captures, and exact-roll finish.
    /// </summary>
    public class LudoLogic :
        IMoveGameLogic,
        ILegalMoveProvider,
        ITurnFlowGameLogic,
        IGameViewStateProvider,
        ICustomStateGameLogic,
        IPostMoveInfoProvider,
        IScoredGameLogic
    {
        public const int TokensPerPlayer = 4;
        public const int FinishProgress = 57;
        private static readonly HashSet<int> SafeSquares = new() { 0, 8, 13, 21, 26, 34, 39, 47 };

        private readonly int[][] _tokens = { new int[TokensPerPlayer], new int[TokensPerPlayer] };
        private int _currentRoll;
        private int _turnPlayerIndex;
        private bool _bonusTurn;
        private string _lastMoveMessage = string.Empty;
        private int _lastMoveX = -1;
        private int _lastMoveY = -1;
        private readonly Random _rng;
        private IPlayer[] _players = Array.Empty<IPlayer>();

        public LudoLogic(int? seed = null)
        {
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();
        public int CurrentRoll => _currentRoll;
        public int[][] Tokens => _tokens;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 2)
                throw new ArgumentException("Ludo requires 2 players.", nameof(players));

            _players = list.Take(2).ToArray();
            PlayerPieces = new Dictionary<IPlayer, IPiece>
            {
                [_players[0]] = new Piece("R"),
                [_players[1]] = new Piece("Y")
            };
        }

        public IPiece GetPiece(IPlayer player) =>
            PlayerPieces.TryGetValue(player, out var piece) ? piece : new Piece("R");

        public void InitializeBoard(IBoard board)
        {
            for (int p = 0; p < 2; p++)
                for (int t = 0; t < TokensPerPlayer; t++)
                    _tokens[p][t] = -1;

            _turnPlayerIndex = 0;
            _bonusTurn = false;
            _lastMoveMessage = string.Empty;
            _currentRoll = _rng.Next(1, 7);
            SyncBoardGrid(board);
        }

        public static int ToGlobalSquare(int playerIndex, int progress)
        {
            if (progress < 0 || progress > 50) return -1;
            return playerIndex == 0 ? progress : (progress + 26) % 52;
        }

        private int GetPlayerIndex(IPlayer player)
        {
            if (_players.Length >= 2 && ReferenceEquals(player, _players[1])) return 1;
            if (_players.Length >= 1 && ReferenceEquals(player, _players[0])) return 0;
            return PlayerPieces.TryGetValue(player, out var piece) && piece.Value == "Y" ? 1 : 0;
        }

        public bool CanMoveToken(int playerIndex, int tokenIndex, int roll)
        {
            if (tokenIndex < 0 || tokenIndex >= TokensPerPlayer) return false;
            int prog = _tokens[playerIndex][tokenIndex];
            if (prog == FinishProgress) return false;
            if (prog == -1) return roll == 6;
            return prog + roll <= FinishProgress;
        }

        public IReadOnlyList<IMove> GetLegalMoves(IBoard board, IPlayer player)
        {
            if (GetWinners(board, _players).Any()) return Array.Empty<IMove>();
            int pIdx = GetPlayerIndex(player);
            var moves = new List<IMove>();
            for (int t = 0; t < TokensPerPlayer; t++)
            {
                if (CanMoveToken(pIdx, t, _currentRoll))
                {
                    moves.Add(new Location(t, 0));
                }
            }
            if (moves.Count == 0)
            {
                // Pass move when no token can move on the current roll
                moves.Add(new Location(-1, 0));
            }
            return moves;
        }

        public bool IsValidMove(IBoard board, ILocation location)
        {
            var player = _players.Length > _turnPlayerIndex ? _players[_turnPlayerIndex] : null;
            return player != null && IsValidMove(board, player, location);
        }

        public bool IsValidMove(IBoard board, IPlayer player, IMove move)
        {
            if (IsPlayerWon(0) || IsPlayerWon(1)) return false;
            if (move is not Location loc || move is PieceMove || move is SudokuMove || move is WordMove) return false;
            int pIdx = GetPlayerIndex(player);
            if (loc.X == -1)
            {
                // Pass only valid when no token can move
                for (int t = 0; t < TokensPerPlayer; t++)
                    if (CanMoveToken(pIdx, t, _currentRoll)) return false;
                return true;
            }
            return CanMoveToken(pIdx, loc.X, _currentRoll);
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is not Location loc || !IsValidMove(board, player, loc))
                return false;

            int pIdx = GetPlayerIndex(player);
            int oppIdx = 1 - pIdx;
            _bonusTurn = false;

            if (loc.X == -1)
            {
                _lastMoveX = -1;
                _lastMoveY = 0;
                _lastMoveMessage = $"{player.Name} rolled {_currentRoll} (no legal move — pass)";
                SyncBoardGrid(board);
                return true;
            }

            _lastMoveX = loc.X;
            _lastMoveY = loc.Y;
            int tIdx = loc.X;
            int oldProg = _tokens[pIdx][tIdx];
            int newProg = oldProg == -1 ? 0 : oldProg + _currentRoll;
            _tokens[pIdx][tIdx] = newProg;

            bool captured = false;
            int globalSq = ToGlobalSquare(pIdx, newProg);
            if (globalSq >= 0 && !SafeSquares.Contains(globalSq))
            {
                for (int ot = 0; ot < TokensPerPlayer; ot++)
                {
                    if (ToGlobalSquare(oppIdx, _tokens[oppIdx][ot]) == globalSq)
                    {
                        _tokens[oppIdx][ot] = -1;
                        captured = true;
                    }
                }
            }

            bool finishedToken = newProg == FinishProgress;
            _bonusTurn = (_currentRoll == 6 || captured || finishedToken) && !IsPlayerWon(pIdx);

            string action = oldProg == -1 ? "entered token" : (finishedToken ? "finished token" : $"moved token #{tIdx + 1}");
            _lastMoveMessage = $"{player.Name} rolled {_currentRoll} and {action}" +
                (captured ? " — Captured!" : "") +
                (_bonusTurn ? " (Bonus Roll!)" : "");

            SyncBoardGrid(board);
            return true;
        }

        private bool IsPlayerWon(int pIdx) => _tokens[pIdx].All(p => p == FinishProgress);

        public bool ShouldKeepTurn(IBoard board, IPlayer activePlayer, IPlayer nextPlayer, out string turnMessage)
        {
            if (IsPlayerWon(0) || IsPlayerWon(1))
            {
                turnMessage = string.Empty;
                return false;
            }

            _currentRoll = _rng.Next(1, 7);
            if (_bonusTurn)
            {
                _turnPlayerIndex = GetPlayerIndex(activePlayer);
                turnMessage = $"{activePlayer.Name} gets a bonus roll: {_currentRoll}!";
                return true;
            }

            _turnPlayerIndex = GetPlayerIndex(nextPlayer);
            turnMessage = $"{nextPlayer.Name} rolled {_currentRoll}.";
            return false;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (IsPlayerWon(0) && list.Count >= 1) return new[] { list[0] };
            if (IsPlayerWon(1) && list.Count >= 2) return new[] { list[1] };
            return Array.Empty<IPlayer>();
        }

        public int GetScore(IPlayer player)
        {
            int pIdx = GetPlayerIndex(player);
            return _tokens[pIdx].Count(p => p == FinishProgress) * 100 + _tokens[pIdx].Where(p => p >= 0).Sum();
        }

        public void SetScore(IPlayer player, int score) { }

        public string GetLastMoveText(IPlayer player) => _lastMoveMessage;
        public (int? X, int? Y) GetLastMoveCoords(IPlayer player) => _lastMoveY >= 0 ? (_lastMoveX, _lastMoveY) : (null, null);

        public GameViewState GetViewState(IBoard board, IReadOnlyList<IPlayer> players, int currentTurnIndex, int? viewerPlayerIndex)
        {
            return new GameViewState(ExtraState: ExportCustomState(players));
        }

        public Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players)
        {
            return new Dictionary<string, string>
            {
                ["p1Tokens"] = JsonSerializer.Serialize(_tokens[0]),
                ["p2Tokens"] = JsonSerializer.Serialize(_tokens[1]),
                ["roll"] = _currentRoll.ToString(),
                ["turnIdx"] = _turnPlayerIndex.ToString(),
                ["bonus"] = _bonusTurn ? "1" : "0"
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("p1Tokens", out var p1Json))
            {
                var arr = JsonSerializer.Deserialize<int[]>(p1Json);
                if (arr is { Length: TokensPerPlayer }) Array.Copy(arr, _tokens[0], TokensPerPlayer);
            }
            if (state.TryGetValue("p2Tokens", out var p2Json))
            {
                var arr = JsonSerializer.Deserialize<int[]>(p2Json);
                if (arr is { Length: TokensPerPlayer }) Array.Copy(arr, _tokens[1], TokensPerPlayer);
            }
            if (state.TryGetValue("roll", out var rStr) && int.TryParse(rStr, out int r)) _currentRoll = r;
            if (state.TryGetValue("turnIdx", out var tStr) && int.TryParse(tStr, out int t)) _turnPlayerIndex = t;
            if (state.TryGetValue("bonus", out var bStr)) _bonusTurn = bStr == "1";
        }

        private void SyncBoardGrid(IBoard board)
        {
            for (int t = 0; t < Math.Min(TokensPerPlayer, board.Width); t++)
            {
                board.PieceAt(t, 0, new Piece(_tokens[0][t].ToString()));
                if (board.Height > 1)
                {
                    board.PieceAt(t, 1, new Piece(_tokens[1][t].ToString()));
                }
            }
        }
    }
}
