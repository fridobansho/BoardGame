namespace BoardGame.Addon.Deduction.Implementations.Battleship
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// 10x10 Battleship engine with randomized fleet placement, hit/miss tracking,
    /// and server-side fleet redaction via <see cref="IGameViewStateProvider"/>.
    /// </summary>
    public class BattleshipLogic :
        IMoveGameLogic,
        ILegalMoveProvider,
        IScoredGameLogic,
        IGameViewStateProvider,
        ICustomStateGameLogic,
        IPostMoveInfoProvider
    {
        public const int GridSize = 10;
        private static readonly int[] ShipLengths = { 5, 4, 3, 3, 2 };

        // 0 = empty, 1 = ship, 2 = miss, 3 = hit
        private readonly int[][] _fleets = { new int[100], new int[100] };
        private readonly int[] _hitsScored = new int[2];
        private readonly int _totalShipCells = ShipLengths.Sum();
        private readonly Random _rng;
        private string _lastMoveMessage = string.Empty;
        private int _lastMoveX = -1;
        private int _lastMoveY = -1;
        private IPlayer[] _players = Array.Empty<IPlayer>();

        public BattleshipLogic(int? seed = null)
        {
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();
        public int[][] Fleets => _fleets;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 2)
                throw new ArgumentException("Battleship requires 2 players.", nameof(players));
            _players = list.Take(2).ToArray();
            PlayerPieces = new Dictionary<IPlayer, IPiece>
            {
                [_players[0]] = WhitePiece.White,
                [_players[1]] = BlackPiece.Black
            };
        }

        public IPiece GetPiece(IPlayer player) =>
            PlayerPieces.TryGetValue(player, out var piece) ? piece : WhitePiece.White;

        public void InitializeBoard(IBoard board)
        {
            for (int p = 0; p < 2; p++)
            {
                Array.Clear(_fleets[p], 0, 100);
                PlaceFleetRandomly(_fleets[p]);
                _hitsScored[p] = 0;
            }
            _lastMoveMessage = string.Empty;
            SyncBoardGrid(board);
        }

        private void PlaceFleetRandomly(int[] grid)
        {
            foreach (int len in ShipLengths)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    bool horiz = _rng.Next(2) == 0;
                    int x = _rng.Next(horiz ? GridSize - len + 1 : GridSize);
                    int y = _rng.Next(horiz ? GridSize : GridSize - len + 1);
                    bool ok = true;
                    for (int i = 0; i < len; i++)
                    {
                        int cx = horiz ? x + i : x;
                        int cy = horiz ? y : y + i;
                        if (grid[cy * GridSize + cx] != 0) { ok = false; break; }
                    }
                    if (!ok) continue;
                    for (int i = 0; i < len; i++)
                    {
                        int cx = horiz ? x + i : x;
                        int cy = horiz ? y : y + i;
                        grid[cy * GridSize + cx] = 1;
                    }
                    placed = true;
                    break;
                }

                // Deterministic scan fallback so every ship is guaranteed to be placed
                if (!placed)
                {
                    for (int y = 0; y < GridSize && !placed; y++)
                    {
                        for (int x = 0; x < GridSize && !placed; x++)
                        {
                            foreach (bool horiz in new[] { true, false })
                            {
                                if (horiz && x + len > GridSize) continue;
                                if (!horiz && y + len > GridSize) continue;
                                bool ok = true;
                                for (int i = 0; i < len; i++)
                                {
                                    int cx = horiz ? x + i : x;
                                    int cy = horiz ? y : y + i;
                                    if (grid[cy * GridSize + cx] != 0) { ok = false; break; }
                                }
                                if (!ok) continue;
                                for (int i = 0; i < len; i++)
                                {
                                    int cx = horiz ? x + i : x;
                                    int cy = horiz ? y : y + i;
                                    grid[cy * GridSize + cx] = 1;
                                }
                                placed = true;
                                break;
                            }
                        }
                    }
                }
            }
        }

        private int GetPlayerIndex(IPlayer player)
        {
            if (_players.Length >= 2 && ReferenceEquals(player, _players[1])) return 1;
            if (_players.Length >= 1 && ReferenceEquals(player, _players[0])) return 0;
            return PlayerPieces.TryGetValue(player, out var p) && p.Value == "B" ? 1 : 0;
        }

        public IReadOnlyList<IMove> GetLegalMoves(IBoard board, IPlayer player)
        {
            if (GetWinners(board, _players).Any()) return Array.Empty<IMove>();
            int opp = 1 - GetPlayerIndex(player);
            var moves = new List<IMove>();
            for (int y = 0; y < GridSize; y++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    int v = _fleets[opp][y * GridSize + x];
                    if (v == 0 || v == 1) moves.Add(new Location(x, y));
                }
            }
            return moves;
        }

        public bool IsValidMove(IBoard board, ILocation location)
        {
            var p = _players.Length > 0 ? _players[0] : null;
            return p != null && IsValidMove(board, p, location);
        }

        public bool IsValidMove(IBoard board, IPlayer player, IMove move)
        {
            if (_hitsScored[0] >= _totalShipCells || _hitsScored[1] >= _totalShipCells) return false;
            if (move is not Location loc || move is PieceMove || move is SudokuMove || move is WordMove) return false;
            if (loc.X < 0 || loc.X >= GridSize || loc.Y < 0 || loc.Y >= GridSize) return false;
            int opp = 1 - GetPlayerIndex(player);
            int v = _fleets[opp][loc.Y * GridSize + loc.X];
            return v == 0 || v == 1;
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is not Location loc || !IsValidMove(board, player, loc))
                return false;

            int pIdx = GetPlayerIndex(player);
            int opp = 1 - pIdx;
            int idx = loc.Y * GridSize + loc.X;
            bool hit = _fleets[opp][idx] == 1;
            _fleets[opp][idx] = hit ? 3 : 2;
            if (hit) _hitsScored[pIdx]++;

            _lastMoveX = loc.X;
            _lastMoveY = loc.Y;
            _lastMoveMessage = $"{player.Name} fired at ({loc.X + 1}, {loc.Y + 1}) — {(hit ? "HIT!" : "Miss")}";
            SyncBoardGrid(board);
            return true;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (_hitsScored[0] >= _totalShipCells && list.Count >= 1) return new[] { list[0] };
            if (_hitsScored[1] >= _totalShipCells && list.Count >= 2) return new[] { list[1] };
            return Array.Empty<IPlayer>();
        }

        public int GetScore(IPlayer player) => _hitsScored[GetPlayerIndex(player)] * 10;
        public void SetScore(IPlayer player, int score) => _hitsScored[GetPlayerIndex(player)] = score / 10;
        public string GetLastMoveText(IPlayer player) => _lastMoveMessage;
        public (int? X, int? Y) GetLastMoveCoords(IPlayer player) => _lastMoveX >= 0 ? (_lastMoveX, _lastMoveY) : (null, null);

        public GameViewState GetViewState(IBoard board, IReadOnlyList<IPlayer> players, int currentTurnIndex, int? viewerPlayerIndex)
        {
            // Build redacted 20x10 dual-fleet grid (left 0..9 = P1 fleet, right 10..19 = P2 fleet)
            var redacted = new string[GridSize][];
            for (int y = 0; y < GridSize; y++)
            {
                redacted[y] = new string[GridSize * 2];
                for (int x = 0; x < GridSize; x++)
                {
                    int v1 = _fleets[0][y * GridSize + x];
                    int v2 = _fleets[1][y * GridSize + x];

                    redacted[y][x] = FormatCell(v1, showOwnShips: viewerPlayerIndex == 0);
                    redacted[y][GridSize + x] = FormatCell(v2, showOwnShips: viewerPlayerIndex == 1);
                }
            }

            var extra = new Dictionary<string, string>
            {
                ["p1Hits"] = _hitsScored[0].ToString(),
                ["p2Hits"] = _hitsScored[1].ToString(),
                ["totalShipCells"] = _totalShipCells.ToString()
            };

            return new GameViewState(RedactedGrid: redacted, ExtraState: extra);
        }

        private static string FormatCell(int state, bool showOwnShips) => state switch
        {
            3 => "X",
            2 => "O",
            1 => showOwnShips ? "S" : "~",
            _ => "~"
        };

        public Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players)
        {
            return new Dictionary<string, string>
            {
                ["p1Fleet"] = JsonSerializer.Serialize(_fleets[0]),
                ["p2Fleet"] = JsonSerializer.Serialize(_fleets[1]),
                ["hits"] = JsonSerializer.Serialize(_hitsScored)
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("p1Fleet", out var f1))
            {
                var arr = JsonSerializer.Deserialize<int[]>(f1);
                if (arr is { Length: 100 }) Array.Copy(arr, _fleets[0], 100);
            }
            if (state.TryGetValue("p2Fleet", out var f2))
            {
                var arr = JsonSerializer.Deserialize<int[]>(f2);
                if (arr is { Length: 100 }) Array.Copy(arr, _fleets[1], 100);
            }
            if (state.TryGetValue("hits", out var hJson))
            {
                var arr = JsonSerializer.Deserialize<int[]>(hJson);
                if (arr is { Length: 2 }) Array.Copy(arr, _hitsScored, 2);
            }
        }

        private void SyncBoardGrid(IBoard board)
        {
            for (int y = 0; y < Math.Min(GridSize, board.Height); y++)
            {
                for (int x = 0; x < Math.Min(GridSize, board.Width); x++)
                {
                    board.PieceAt(x, y, new Piece(FormatCell(_fleets[0][y * GridSize + x], showOwnShips: false)));
                    if (board.Width >= GridSize * 2)
                    {
                        board.PieceAt(GridSize + x, y, new Piece(FormatCell(_fleets[1][y * GridSize + x], showOwnShips: false)));
                    }
                }
            }
        }
    }
}
