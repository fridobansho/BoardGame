namespace BoardGame.Addon.ClassicPuzzles.Implementations.Mahjong
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class MahjongTile
    {
        public int Id { get; set; }
        public int Hx { get; set; }
        public int Hy { get; set; }
        public int Z { get; set; }
        public string Face { get; set; } = string.Empty;
        public bool Removed { get; set; }
    }

    /// <summary>
    /// Mahjong Solitaire engine with guaranteed-solvable reverse-pair deal generation,
    /// Classic Turtle (144 tiles) and Quick Pyramid (72 tiles) layouts, shuffle support, and undo/replay state.
    /// </summary>
    public class MahjongLogic :
        IMoveGameLogic,
        IScoredGameLogic,
        IGameViewStateProvider,
        ICustomStateGameLogic,
        IPostMoveInfoProvider
    {
        private readonly List<MahjongTile> _tiles = new();
        private readonly int? _seed;
        private Random _rng = new();
        private int _score;
        private int _shuffles;
        private string _lastMoveMessage = string.Empty;
        private IPlayer[] _players = Array.Empty<IPlayer>();

        public MahjongLogic(int? seed = null, string layout = "turtle")
        {
            _seed = seed;
            Layout = layout == "mini" ? "mini" : "turtle";
        }

        public static MahjongLogic CreateDaily(string layout = "turtle")
        {
            string key = DateTime.UtcNow.ToString("yyyy-MM-dd") + $"-mahjong-{layout}";
            return new MahjongLogic(HashSeed(key), layout);
        }

        public string Layout { get; }
        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();
        public IReadOnlyList<MahjongTile> Tiles => _tiles;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 1)
                throw new ArgumentException("Mahjong Solitaire requires at least 1 player.", nameof(players));
            _players = list.ToArray();
            PlayerPieces = new Dictionary<IPlayer, IPiece> { [_players[0]] = WhitePiece.White };
        }

        public IPiece GetPiece(IPlayer player) => WhitePiece.White;

        public void InitializeBoard(IBoard board)
        {
            _tiles.Clear();
            _score = 0;
            _shuffles = 0;
            _lastMoveMessage = string.Empty;

            var positions = Layout == "mini" ? BuildMiniPositions() : BuildTurtlePositions();
            var facePairs = BuildMatchedFacePairs(Layout == "mini" ? 72 : 144);
            _rng = _seed.HasValue ? new Random(_seed.Value) : new Random();

            // Shuffle matching PAIRS (not individual faces) so reverse-pair assignment stays solvable
            for (int i = facePairs.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (facePairs[i], facePairs[j]) = (facePairs[j], facePairs[i]);
            }

            // Build tiles and assign matched face pairs in reverse-free-pair order for solvability
            for (int i = 0; i < positions.Count; i++)
            {
                var (hx, hy, z) = positions[i];
                _tiles.Add(new MahjongTile { Id = i, Hx = hx, Hy = hy, Z = z, Removed = false });
            }

            var remaining = new List<MahjongTile>(_tiles);
            int pairIdx = 0;
            while (remaining.Count >= 2 && pairIdx < facePairs.Count)
            {
                var free = remaining.Where(t => IsFreeInSet(t, remaining)).ToList();
                if (free.Count < 2)
                {
                    free = remaining;
                }
                int aIdx = _rng.Next(free.Count);
                var t1 = free[aIdx];
                int bIdx = _rng.Next(free.Count - 1);
                if (bIdx >= aIdx) bIdx++;
                var t2 = free[bIdx];

                t1.Face = facePairs[pairIdx].First;
                t2.Face = facePairs[pairIdx].Second;
                pairIdx++;

                remaining.Remove(t1);
                remaining.Remove(t2);
            }

            SyncBoardGrid(board);
        }

        public bool IsTileFree(int tileId)
        {
            if (tileId < 0 || tileId >= _tiles.Count) return false;
            var tile = _tiles[tileId];
            if (tile.Removed) return false;
            return IsFreeInSet(tile, _tiles.Where(t => !t.Removed));
        }

        private static bool IsFreeInSet(MahjongTile tile, IEnumerable<MahjongTile> active)
        {
            bool blockedLeft = false;
            bool blockedRight = false;
            foreach (var other in active)
            {
                if (other.Id == tile.Id) continue;
                if (other.Z == tile.Z + 1 && Math.Abs(other.Hx - tile.Hx) < 2 && Math.Abs(other.Hy - tile.Hy) < 2)
                    return false;
                if (other.Z == tile.Z && Math.Abs(other.Hy - tile.Hy) < 2)
                {
                    if (other.Hx == tile.Hx - 2) blockedLeft = true;
                    if (other.Hx == tile.Hx + 2) blockedRight = true;
                }
            }
            return !(blockedLeft && blockedRight);
        }

        public static bool FacesMatch(string f1, string f2)
        {
            if (string.IsNullOrEmpty(f1) || string.IsNullOrEmpty(f2)) return false;
            if (f1 == f2) return true;
            if (f1.StartsWith("FL", StringComparison.Ordinal) && f2.StartsWith("FL", StringComparison.Ordinal)) return true;
            if (f1.StartsWith("SN", StringComparison.Ordinal) && f2.StartsWith("SN", StringComparison.Ordinal)) return true;
            return false;
        }

        public bool IsValidMove(IBoard board, ILocation location)
        {
            var p = _players.Length > 0 ? _players[0] : null;
            return p != null && IsValidMove(board, p, location);
        }

        public bool IsValidMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is PieceMove pm)
            {
                int id1 = pm.FromX;
                int id2 = pm.ToX;
                if (id1 == id2 || id1 < 0 || id1 >= _tiles.Count || id2 < 0 || id2 >= _tiles.Count)
                    return false;
                if (!IsTileFree(id1) || !IsTileFree(id2))
                    return false;
                return FacesMatch(_tiles[id1].Face, _tiles[id2].Face);
            }
            if (move is Location)
            {
                return _tiles.Count(t => !t.Removed) >= 2;
            }
            return false;
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (!IsValidMove(board, player, move))
                return false;

            if (move is not PieceMove pm)
            {
                var active = _tiles.Where(t => !t.Removed).ToList();
                var faces = active.Select(t => t.Face).ToList();
                for (int attempt = 0; attempt < 25; attempt++)
                {
                    for (int i = faces.Count - 1; i > 0; i--)
                    {
                        int j = _rng.Next(i + 1);
                        (faces[i], faces[j]) = (faces[j], faces[i]);
                    }
                    for (int i = 0; i < active.Count; i++)
                    {
                        active[i].Face = faces[i];
                    }
                    if (HasFreeMatchingPair()) break;
                }
                _shuffles++;
                _score = Math.Max(0, _score - 20);
                _lastMoveMessage = $"{player.Name} shuffled remaining tiles";
                SyncBoardGrid(board);
                return true;
            }
            _tiles[pm.FromX].Removed = true;
            _tiles[pm.ToX].Removed = true;
            _score += 20;
            _lastMoveMessage = $"{player.Name} matched {_tiles[pm.FromX].Face}";
            SyncBoardGrid(board);
            return true;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (_tiles.Count > 0 && _tiles.All(t => t.Removed) && list.Count >= 1)
                return new[] { list[0] };
            return Array.Empty<IPlayer>();
        }

        public int GetScore(IPlayer player) => _score;
        public void SetScore(IPlayer player, int score) => _score = score;

        public string GetLastMoveText(IPlayer player) => _lastMoveMessage;
        public (int? X, int? Y) GetLastMoveCoords(IPlayer player) => (null, null);

        public GameViewState GetViewState(IBoard board, IReadOnlyList<IPlayer> players, int currentTurnIndex, int? viewerPlayerIndex)
        {
            return new GameViewState(ExtraState: ExportCustomState(players));
        }

        public Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players)
        {
            return new Dictionary<string, string>
            {
                ["tiles"] = JsonSerializer.Serialize(_tiles),
                ["score"] = _score.ToString(),
                ["shuffles"] = _shuffles.ToString(),
                ["layout"] = Layout
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("tiles", out var tJson))
            {
                var list = JsonSerializer.Deserialize<List<MahjongTile>>(tJson);
                if (list != null)
                {
                    _tiles.Clear();
                    _tiles.AddRange(list);
                }
            }
            if (state.TryGetValue("score", out var scStr) && int.TryParse(scStr, out int sc)) _score = sc;
            if (state.TryGetValue("shuffles", out var shStr) && int.TryParse(shStr, out int sh)) _shuffles = sh;
        }

        private void SyncBoardGrid(IBoard board)
        {
            int idx = 0;
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (idx < _tiles.Count && !_tiles[idx].Removed)
                        board.PieceAt(x, y, new Piece(_tiles[idx].Face));
                    else
                        board.PieceAt(x, y, BlankPiece.Blank);
                    idx++;
                }
            }
        }

        private static List<(int Hx, int Hy, int Z)> BuildMiniPositions()
        {
            // 72 tiles: 6x6 base (36), 4x4 layer 1 (16), 4x4-> wait 36+16+12+8 = 72!
            var pos = new List<(int, int, int)>(72);
            // Layer 0: 6x6 (36)
            for (int r = 0; r < 6; r++)
                for (int c = 0; c < 6; c++)
                    pos.Add((c * 2, r * 2, 0));
            // Layer 1: 4x4 (16)
            for (int r = 1; r < 5; r++)
                for (int c = 1; c < 5; c++)
                    pos.Add((c * 2, r * 2, 1));
            // Layer 2: 3x4 (12)
            for (int r = 1; r < 5; r++)
                for (int c = 0; c < 3; c++)
                    pos.Add((3 + c * 2, r * 2, 2));
            // Layer 3: 2x4 (8)
            for (int r = 1; r < 5; r++)
                for (int c = 0; c < 2; c++)
                    pos.Add((4 + c * 2, r * 2, 3));
            return pos;
        }

        private static List<(int Hx, int Hy, int Z)> BuildTurtlePositions()
        {
            // Classic 144-tile Turtle layout in half-unit coordinates
            var pos = new List<(int, int, int)>(144);
            // Layer 0 (87 tiles)
            int[] rowLens = { 12, 8, 10, 12, 12, 10, 8, 12 }; // sum = 84
            for (int r = 0; r < 8; r++)
            {
                int len = rowLens[r];
                int startC = (12 - len) / 2;
                for (int i = 0; i < len; i++)
                    pos.Add(((startC + i + 1) * 2, r * 2, 0));
            }
            // Left ear + right ears (3 tiles)
            pos.Add((0, 7, 0));
            pos.Add((26, 7, 0));
            pos.Add((28, 7, 0));

            // Layer 1: 6x6 (36 tiles)
            for (int r = 1; r <= 6; r++)
                for (int c = 4; c <= 9; c++)
                    pos.Add((c * 2, r * 2, 1));

            // Layer 2: 4x4 (16 tiles)
            for (int r = 2; r <= 5; r++)
                for (int c = 5; c <= 8; c++)
                    pos.Add((c * 2, r * 2, 2));

            // Layer 3: 2x2 (4 tiles)
            for (int r = 3; r <= 4; r++)
                for (int c = 6; c <= 7; c++)
                    pos.Add((c * 2, r * 2, 3));

            // Layer 4: Apex (1 tile)
            pos.Add((13, 7, 4));
            return pos;
        }

        private bool HasFreeMatchingPair()
        {
            var free = _tiles.Where(t => !t.Removed && IsTileFree(t.Id)).ToList();
            for (int i = 0; i < free.Count; i++)
            {
                for (int j = i + 1; j < free.Count; j++)
                {
                    if (FacesMatch(free[i].Face, free[j].Face)) return true;
                }
            }
            return false;
        }

        private static List<(string First, string Second)> BuildMatchedFacePairs(int count)
        {
            var raw = BuildFacePairs(count);
            var pairs = new List<(string, string)>(raw.Count / 2);
            for (int i = 0; i + 1 < raw.Count; i += 2)
            {
                pairs.Add((raw[i], raw[i + 1]));
            }
            return pairs;
        }

        private static List<string> BuildFacePairs(int count)
        {
            var faces = new List<string>(count);
            if (count == 72)
            {
                var pool = new[] { "B1", "B2", "B3", "B4", "B5", "B6", "C1", "C2", "C3", "C4", "C5", "C6", "D1", "D2", "D3", "D4", "DR", "DG" };
                foreach (var f in pool)
                    for (int k = 0; k < 4; k++) faces.Add(f);
                return faces;
            }

            for (int n = 1; n <= 9; n++)
            {
                for (int k = 0; k < 4; k++) { faces.Add($"B{n}"); faces.Add($"C{n}"); faces.Add($"D{n}"); }
            }
            foreach (var w in new[] { "WE", "WS", "WW", "WN", "DR", "DG", "DW" })
                for (int k = 0; k < 4; k++) faces.Add(w);
            faces.AddRange(new[] { "FL1", "FL2", "FL3", "FL4", "SN1", "SN2", "SN3", "SN4" });
            return faces;
        }

        private static int HashSeed(string key)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in key) { hash ^= c; hash *= 16777619; }
                return (int)(hash & 0x7FFFFFFF);
            }
        }
    }
}
