namespace BoardGame.Addon.TerritoryTile.Implementations.Dominoes
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// Double-6 Dominoes engine with 7-tile hands, boneyard drawing, open chain tracking,
    /// hand redaction via <see cref="IGameViewStateProvider"/>, and pip scoring.
    /// </summary>
    public class DominoesLogic :
        IMoveGameLogic,
        ILegalMoveProvider,
        IScoredGameLogic,
        IGameViewStateProvider,
        ICustomStateGameLogic,
        IPostMoveInfoProvider
    {
        private readonly List<string> _boneyard = new();
        private readonly List<string>[] _hands = { new(), new() };
        private readonly List<string> _chain = new();
        private int _leftEnd = -1;
        private int _rightEnd = -1;
        private int _consecutivePasses;
        private bool _initialized;
        private readonly int? _seed;
        private string _lastMoveMessage = string.Empty;
        private int _lastMoveX = -1;
        private int _lastMoveY = -1;
        private IPlayer[] _players = Array.Empty<IPlayer>();

        public DominoesLogic(int? seed = null)
        {
            _seed = seed;
        }

        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();
        public IReadOnlyList<string>[] Hands => _hands;
        public int LeftEnd => _leftEnd;
        public int RightEnd => _rightEnd;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 2)
                throw new ArgumentException("Dominoes requires 2 players.", nameof(players));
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
            _boneyard.Clear();
            _hands[0].Clear();
            _hands[1].Clear();
            _chain.Clear();
            _leftEnd = -1;
            _rightEnd = -1;
            _consecutivePasses = 0;
            _initialized = true;
            _lastMoveMessage = string.Empty;
            _lastMoveX = -1;
            _lastMoveY = -1;

            var tiles = new List<string>(28);
            for (int a = 0; a <= 6; a++)
                for (int b = a; b <= 6; b++)
                    tiles.Add($"{a}-{b}");

            var rng = _seed.HasValue ? new Random(_seed.Value) : new Random();
            for (int i = tiles.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (tiles[i], tiles[j]) = (tiles[j], tiles[i]);
            }

            for (int i = 0; i < 7; i++) _hands[0].Add(tiles[i]);
            for (int i = 7; i < 14; i++) _hands[1].Add(tiles[i]);
            for (int i = 14; i < tiles.Count; i++) _boneyard.Add(tiles[i]);

            SyncBoardGrid(board);
        }

        private static (int A, int B) ParseTile(string tile)
        {
            var parts = tile.Split('-');
            return (int.Parse(parts[0]), int.Parse(parts[1]));
        }

        private int GetPlayerIndex(IPlayer player)
        {
            if (_players.Length >= 2 && ReferenceEquals(player, _players[1])) return 1;
            return 0;
        }

        private bool CanPlayTileOnEnd(string tile, int end)
        {
            if (_chain.Count == 0) return true;
            var (a, b) = ParseTile(tile);
            int target = end == 0 ? _leftEnd : _rightEnd;
            return a == target || b == target;
        }

        public IReadOnlyList<IMove> GetLegalMoves(IBoard board, IPlayer player)
        {
            if (GetWinners(board, _players).Any()) return Array.Empty<IMove>();
            int pIdx = GetPlayerIndex(player);
            var moves = new List<IMove>();

            for (int i = 0; i < _hands[pIdx].Count; i++)
            {
                string tile = _hands[pIdx][i];
                if (_chain.Count == 0)
                {
                    moves.Add(new Location(i, 0));
                }
                else
                {
                    if (CanPlayTileOnEnd(tile, 0)) moves.Add(new Location(i, 0));
                    if (_leftEnd != _rightEnd && CanPlayTileOnEnd(tile, 1)) moves.Add(new Location(i, 1));
                }
            }

            if (moves.Count == 0)
            {
                moves.Add(new Location(-1, 0)); // Draw or Pass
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
            if (!_initialized || GetWinners(board, _players).Any()) return false;
            if (move is not Location loc || move is PieceMove || move is SudokuMove || move is WordMove) return false;
            int pIdx = GetPlayerIndex(player);
            if (loc.X == -1)
            {
                // Valid only if player has no playable tile
                return !_hands[pIdx].Any(t => CanPlayTileOnEnd(t, 0) || CanPlayTileOnEnd(t, 1));
            }
            if (loc.X < 0 || loc.X >= _hands[pIdx].Count || loc.Y is not (0 or 1)) return false;
            return CanPlayTileOnEnd(_hands[pIdx][loc.X], loc.Y);
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is not Location loc || !IsValidMove(board, player, loc))
                return false;

            int pIdx = GetPlayerIndex(player);
            _lastMoveX = loc.X;
            _lastMoveY = loc.Y;
            if (loc.X == -1)
            {
                if (_boneyard.Count > 0)
                {
                    string drawn = _boneyard[^1];
                    _boneyard.RemoveAt(_boneyard.Count - 1);
                    _hands[pIdx].Add(drawn);
                    _consecutivePasses = 0;
                    _lastMoveMessage = $"{player.Name} drew from boneyard";
                }
                else
                {
                    _consecutivePasses++;
                    _lastMoveMessage = $"{player.Name} passed";
                }
                SyncBoardGrid(board);
                return true;
            }

            string tile = _hands[pIdx][loc.X];
            _hands[pIdx].RemoveAt(loc.X);
            var (a, b) = ParseTile(tile);

            if (_chain.Count == 0)
            {
                _chain.Add(tile);
                _leftEnd = a;
                _rightEnd = b;
            }
            else if (loc.Y == 0)
            {
                if (b == _leftEnd) { _chain.Insert(0, $"{a}-{b}"); _leftEnd = a; }
                else { _chain.Insert(0, $"{b}-{a}"); _leftEnd = b; }
            }
            else
            {
                if (a == _rightEnd) { _chain.Add($"{a}-{b}"); _rightEnd = b; }
                else { _chain.Add($"{b}-{a}"); _rightEnd = a; }
            }

            _consecutivePasses = 0;
            _lastMoveMessage = $"{player.Name} played [{tile}]";
            SyncBoardGrid(board);
            return true;
        }

        private static int PipSum(IEnumerable<string> hand) =>
            hand.Sum(t => { var (a, b) = ParseTile(t); return a + b; });

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            if (!_initialized) return Array.Empty<IPlayer>();
            var list = players.ToList();
            if (list.Count < 1) return Array.Empty<IPlayer>();
            if (_hands[0].Count == 0) return new[] { list[0] };
            if (_hands[1].Count == 0 && list.Count >= 2) return new[] { list[1] };
            if (_consecutivePasses >= 2 && list.Count >= 2)
            {
                int p1Pips = PipSum(_hands[0]);
                int p2Pips = PipSum(_hands[1]);
                if (p1Pips < p2Pips) return new[] { list[0] };
                if (p2Pips < p1Pips) return new[] { list[1] };
                return new[] { list[0], list[1] };
            }
            return Array.Empty<IPlayer>();
        }

        public int GetScore(IPlayer player)
        {
            int pIdx = GetPlayerIndex(player);
            int opp = 1 - pIdx;
            if (_hands[pIdx].Count == 0) return PipSum(_hands[opp]);
            return Math.Max(0, 50 - PipSum(_hands[pIdx]));
        }

        public void SetScore(IPlayer player, int score) { }
        public string GetLastMoveText(IPlayer player) => _lastMoveMessage;
        public (int? X, int? Y) GetLastMoveCoords(IPlayer player) => _lastMoveY >= 0 ? (_lastMoveX, _lastMoveY) : (null, null);

        public GameViewState GetViewState(IBoard board, IReadOnlyList<IPlayer> players, int currentTurnIndex, int? viewerPlayerIndex)
        {
            IReadOnlyList<string> p1 = viewerPlayerIndex is null or 0 ? _hands[0].ToArray() : null;
            IReadOnlyList<string> p2 = viewerPlayerIndex is null or 1 ? _hands[1].ToArray() : null;
            IReadOnlyList<string> cur = viewerPlayerIndex == null ? _hands[currentTurnIndex].ToArray()
                : (viewerPlayerIndex is 0 or 1 ? _hands[viewerPlayerIndex.Value].ToArray() : null);

            var extra = new Dictionary<string, string>
            {
                ["chain"] = JsonSerializer.Serialize(_chain),
                ["leftEnd"] = _leftEnd.ToString(),
                ["rightEnd"] = _rightEnd.ToString(),
                ["p1Count"] = _hands[0].Count.ToString(),
                ["p2Count"] = _hands[1].Count.ToString()
            };

            return new GameViewState(
                CurrentPlayerRack: cur,
                Player1Rack: p1,
                Player2Rack: p2,
                TileBagCount: _boneyard.Count,
                ExtraState: extra);
        }

        public Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players)
        {
            return new Dictionary<string, string>
            {
                ["boneyard"] = JsonSerializer.Serialize(_boneyard),
                ["p1Hand"] = JsonSerializer.Serialize(_hands[0]),
                ["p2Hand"] = JsonSerializer.Serialize(_hands[1]),
                ["chain"] = JsonSerializer.Serialize(_chain),
                ["leftEnd"] = _leftEnd.ToString(),
                ["rightEnd"] = _rightEnd.ToString(),
                ["passes"] = _consecutivePasses.ToString()
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("boneyard", out var by)) { _boneyard.Clear(); _boneyard.AddRange(JsonSerializer.Deserialize<List<string>>(by) ?? new()); }
            if (state.TryGetValue("p1Hand", out var h1)) { _hands[0].Clear(); _hands[0].AddRange(JsonSerializer.Deserialize<List<string>>(h1) ?? new()); }
            if (state.TryGetValue("p2Hand", out var h2)) { _hands[1].Clear(); _hands[1].AddRange(JsonSerializer.Deserialize<List<string>>(h2) ?? new()); }
            if (state.TryGetValue("chain", out var ch)) { _chain.Clear(); _chain.AddRange(JsonSerializer.Deserialize<List<string>>(ch) ?? new()); }
            if (state.TryGetValue("leftEnd", out var l) && int.TryParse(l, out int le)) _leftEnd = le;
            if (state.TryGetValue("rightEnd", out var r) && int.TryParse(r, out int re)) _rightEnd = re;
            if (state.TryGetValue("passes", out var ps) && int.TryParse(ps, out int p)) _consecutivePasses = p;
        }

        private void SyncBoardGrid(IBoard board)
        {
            for (int x = 0; x < board.Width; x++)
            {
                board.PieceAt(x, 0, x < _chain.Count ? new Piece(_chain[x]) : BlankPiece.Blank);
            }
        }
    }
}
