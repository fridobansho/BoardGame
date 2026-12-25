namespace BoardGame.Addon.ClassicStrategy.Implementations.ChineseCheckers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// Chinese Checkers engine on a 121-hole 6-pointed star mapped to a 17x17 axial grid,
    /// supporting Standard single-hop chains and Fast long-range symmetric jumps.
    /// </summary>
    public class ChineseCheckersLogic : IMoveGameLogic, ILegalMoveProvider
    {
        public const int GridSize = 17;
        private const int Offset = 8;

        public static readonly (int dq, int dr)[] Directions =
        {
            (1, 0), (-1, 0), (0, 1), (0, -1), (1, -1), (-1, 1)
        };

        private IPlayer[] _players = Array.Empty<IPlayer>();

        private bool _isFastVariant;
        public bool IsFastVariant
        {
            get => _isFastVariant;
            set
            {
                _isFastVariant = value;
                foreach (var kvp in PlayerPieces)
                {
                    if (kvp.Key is SmartChineseCheckersPlayer ai)
                    {
                        ai.IsFastVariant = value;
                    }
                }
            }
        }
        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();

        public static bool IsStarCell(int x, int y)
        {
            int q = x - Offset;
            int r = y - Offset;
            int s = -q - r;
            int inBounds = (Math.Abs(q) <= 4 ? 1 : 0) + (Math.Abs(r) <= 4 ? 1 : 0) + (Math.Abs(s) <= 4 ? 1 : 0);
            return inBounds >= 2;
        }

        public static bool IsSouthTriangle(int x, int y) => IsStarCell(x, y) && (y - Offset) >= 5;
        public static bool IsNorthTriangle(int x, int y) => IsStarCell(x, y) && (y - Offset) <= -5;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count != 2)
                throw new ArgumentOutOfRangeException(nameof(players), "Chinese Checkers requires 2 players.");
            _players = list.ToArray();
            PlayerPieces = new Dictionary<IPlayer, IPiece>
            {
                [_players[0]] = BlackPiece.Black,
                [_players[1]] = WhitePiece.White
            };
            foreach (var kvp in PlayerPieces)
            {
                if (kvp.Key is SmartChineseCheckersPlayer ai)
                {
                    ai.AssignedSymbol = kvp.Value.Value;
                    ai.IsFastVariant = IsFastVariant;
                }
            }
        }

        public IPiece GetPiece(IPlayer player)
        {
            if (player != null && PlayerPieces.TryGetValue(player, out var piece))
                return piece;
            return BlankPiece.Blank;
        }

        public void InitializeBoard(IBoard board)
        {
            if (board == null) return;
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (IsSouthTriangle(x, y))
                        board.PieceAt(x, y, BlackPiece.Black);
                    else if (IsNorthTriangle(x, y))
                        board.PieceAt(x, y, WhitePiece.White);
                    else
                        board.PieceAt(x, y, BlankPiece.Blank);
                }
            }
        }

        public bool IsValidMove(IBoard board, ILocation location) => false;

        public bool IsValidMove(IBoard board, IPlayer player, IMove move)
        {
            if (board == null || player == null || move is not PieceMove pm) return false;
            if (!PlayerPieces.TryGetValue(player, out var piece)) return false;
            if (!IsStarCell(pm.FromX, pm.FromY) || !IsStarCell(pm.ToX, pm.ToY)) return false;
            if (pm.FromX == pm.ToX && pm.FromY == pm.ToY) return false;
            if (board.PieceAt(pm.FromX, pm.FromY).Value != piece.Value) return false;
            if (board.PieceAt(pm.ToX, pm.ToY).Value != BlankPiece.BlankValue) return false;

            var reachable = GetReachableDestinations(board, pm.FromX, pm.FromY);
            return reachable.Contains((pm.ToX, pm.ToY));
        }

        public HashSet<(int x, int y)> GetReachableDestinations(IBoard board, int fromX, int fromY)
        {
            var dests = new HashSet<(int x, int y)>();
            if (!IsStarCell(fromX, fromY)) return dests;

            // 1. Adjacent step moves
            foreach (var (dq, dr) in Directions)
            {
                int nx = fromX + dq;
                int ny = fromY + dr;
                if (InBounds(board, nx, ny) && IsStarCell(nx, ny) && board.PieceAt(nx, ny).Value == BlankPiece.BlankValue)
                {
                    dests.Add((nx, ny));
                }
            }

            // 2. Multi-hop chain (BFS)
            var visited = new HashSet<(int x, int y)> { (fromX, fromY) };
            var queue = new Queue<(int x, int y)>();
            queue.Enqueue((fromX, fromY));

            while (queue.Count > 0)
            {
                var (cx, cy) = queue.Dequeue();
                bool IsOccupied(int x, int y) =>
                    !(x == fromX && y == fromY) && board.PieceAt(x, y).Value != BlankPiece.BlankValue;

                foreach (var (dq, dr) in Directions)
                {
                    if (!IsFastVariant)
                    {
                        int mx = cx + dq;
                        int my = cy + dr;
                        int jx = cx + dq * 2;
                        int jy = cy + dr * 2;
                        if (InBounds(board, jx, jy) && IsStarCell(mx, my) && IsStarCell(jx, jy)
                            && IsOccupied(mx, my)
                            && !IsOccupied(jx, jy)
                            && visited.Add((jx, jy)))
                        {
                            dests.Add((jx, jy));
                            queue.Enqueue((jx, jy));
                        }
                    }
                    else
                    {
                        // Long-range symmetric super-hop
                        int dist = 1;
                        while (true)
                        {
                            int mx = cx + dq * dist;
                            int my = cy + dr * dist;
                            if (!InBounds(board, mx, my) || !IsStarCell(mx, my)) break;
                            if (IsOccupied(mx, my))
                            {
                                bool clearAfter = true;
                                for (int k = 1; k < dist; k++)
                                {
                                    int tx = mx + dq * k;
                                    int ty = my + dr * k;
                                    if (!InBounds(board, tx, ty) || !IsStarCell(tx, ty) || IsOccupied(tx, ty))
                                    {
                                        clearAfter = false;
                                        break;
                                    }
                                }
                                int jx = cx + dq * dist * 2;
                                int jy = cy + dr * dist * 2;
                                if (clearAfter && InBounds(board, jx, jy) && IsStarCell(jx, jy)
                                    && !IsOccupied(jx, jy)
                                    && visited.Add((jx, jy)))
                                {
                                    dests.Add((jx, jy));
                                    queue.Enqueue((jx, jy));
                                }
                                break;
                            }
                            dist++;
                        }
                    }
                }
            }

            return dests;
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (!IsValidMove(board, player, move)) return false;
            var pm = (PieceMove)move;
            var piece = PlayerPieces[player];
            board.PieceAt(pm.FromX, pm.FromY, BlankPiece.Blank);
            board.PieceAt(pm.ToX, pm.ToY, piece);
            return true;
        }

        public IReadOnlyList<IMove> GetLegalMoves(IBoard board, IPlayer player)
        {
            var moves = new List<IMove>();
            if (board == null || player == null || !PlayerPieces.TryGetValue(player, out var piece))
                return moves;

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (!IsStarCell(x, y) || board.PieceAt(x, y).Value != piece.Value) continue;
                    foreach (var (tx, ty) in GetReachableDestinations(board, x, y))
                    {
                        moves.Add(new PieceMove(x, y, tx, ty));
                    }
                }
            }
            return moves;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (board == null || list.Count < 2) return Array.Empty<IPlayer>();

            bool p1Won = true;
            bool p2Won = true;
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (IsNorthTriangle(x, y) && board.PieceAt(x, y).Value != BlackPiece.Black.Value)
                        p1Won = false;
                    if (IsSouthTriangle(x, y) && board.PieceAt(x, y).Value != WhitePiece.White.Value)
                        p2Won = false;
                }
            }

            if (p1Won) return new[] { list[0] };
            if (p2Won) return new[] { list[1] };
            return Array.Empty<IPlayer>();
        }

        private static bool InBounds(IBoard board, int x, int y) =>
            x >= 0 && x < board.Width && y >= 0 && y < board.Height;
    }
}
