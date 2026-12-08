namespace BoardGame.Library.Implementations.Hex
{
    using Enumerations;
    using Interfaces;
    using Search;
    using System;
    using System.Collections.Generic;

    public class SmartHexPlayer : IStanceAwarePlayer
    {
        public AiStance Stance { get; set; } = AiStance.Neutral;
        private static readonly (int dx, int dy)[] HexNeighbors =
        {
            (-1, 0), (1, 0), (0, -1), (0, 1), (1, -1), (-1, 1)
        };

        private readonly Random _random = new Random();

        internal string AssignedSymbol { get; set; }
        internal bool IsMisere { get; set; } = false;

        public string Name { get; }

        public SmartHexPlayer(string name = "Hex Bot (Smart)")
        {
            Name = name;
        }

        public ILocation GetMove(IBoard board)
        {
            string mySymbol = AssignedSymbol ?? InferSymbol(board);
            string oppSymbol = mySymbol == BlackPiece.Black.Value ? WhitePiece.White.Value : BlackPiece.Black.Value;
            bool isTopToBottom = mySymbol == BlackPiece.Black.Value;
            IPiece myPiece = mySymbol == BlackPiece.Black.Value ? BlackPiece.Black : WhitePiece.White;
            IPiece oppPiece = oppSymbol == BlackPiece.Black.Value ? BlackPiece.Black : WhitePiece.White;
            IBoard simBoard = CloneBoard(board);

            int centerX = board.Width / 2;
            int centerY = board.Height / 2;
            var candidates = new List<(ILocation Loc, int Score)>();

            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    if (board.PieceAt(x, y)?.Value != BlankPiece.BlankValue) continue;

                    int ownNeighbors = 0;
                    int oppNeighbors = 0;
                    bool bridgesNewRowOrCol = false;

                    foreach (var (dx, dy) in HexNeighbors)
                    {
                        int nx = x + dx;
                        int ny = y + dy;
                        if (board.CheckBounds(nx, ny))
                        {
                            var val = board.PieceAt(nx, ny)?.Value;
                            if (val == mySymbol)
                            {
                                ownNeighbors++;
                                if ((isTopToBottom && ny != y) || (!isTopToBottom && nx != x))
                                {
                                    bridgesNewRowOrCol = true;
                                }
                            }
                            else if (val == oppSymbol)
                            {
                                oppNeighbors++;
                            }
                        }
                    }

                    int neighborScore = ownNeighbors * 15 + oppNeighbors * 6 + (bridgesNewRowOrCol ? 12 : 0);
                    if (isTopToBottom && (y == 0 || y == board.Height - 1)) neighborScore += 8;
                    if (!isTopToBottom && (x == 0 || x == board.Width - 1)) neighborScore += 8;
                    int distFromCenter = Math.Abs(x - centerX) + Math.Abs(y - centerY);
                    candidates.Add((new Location(x, y), neighborScore - distFromCenter));
                }
            }

            if (candidates.Count == 0) return null;
            candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
            int limit = Math.Min(candidates.Count, 14);
            var topMoves = new List<ILocation>(limit);
            for (int i = 0; i < limit; i++) topMoves.Add(candidates[i].Loc);

            var (bestMove, _) = AlphaBetaSearcher.FindBestMove<IBoard, ILocation>(
                simBoard,
                2,
                Stance,
                (b, _) =>
                {
                    var list = new List<ILocation>();
                    foreach (var m in topMoves)
                    {
                        if (b.PieceAt(m.X, m.Y)?.Value == BlankPiece.BlankValue) list.Add(m);
                    }
                    return list;
                },
                (b, m, side) => { b.PieceAt(m.X, m.Y, side == 1 ? myPiece : oppPiece); return null; },
                (b, m, _) => b.PieceAt(m.X, m.Y, BlankPiece.Blank),
                (b, ply) =>
                {
                    if (HexLogic.HasConnectedPath(b, mySymbol, isTopToBottom))
                        return IsMisere ? -(AlphaBetaSearcher.WinScore - ply) : AlphaBetaSearcher.WinScore - ply;
                    if (HexLogic.HasConnectedPath(b, oppSymbol, !isTopToBottom))
                        return IsMisere ? AlphaBetaSearcher.WinScore - ply : -(AlphaBetaSearcher.WinScore - ply);
                    return null;
                },
                (b, _) =>
                {
                    int myDist = ShortestBridgeDist(b, mySymbol, isTopToBottom);
                    int oppDist = ShortestBridgeDist(b, oppSymbol, !isTopToBottom);
                    int eval = AlphaBetaSearcher.CombineStanceHeuristic((b.Width + 2 - myDist) * 20, (b.Width + 2 - oppDist) * 20, Stance);
                    return IsMisere ? -eval : eval;
                });

            return bestMove ?? candidates[0].Loc;
        }

        private static int ShortestBridgeDist(IBoard board, string sym, bool topToBottom)
        {
            int w = board.Width, h = board.Height;
            var dist = new int[w, h];
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    dist[x, y] = 999;

            var q = new LinkedList<(int X, int Y)>();
            if (topToBottom)
            {
                for (int x = 0; x < w; x++)
                {
                    string v = board.PieceAt(x, 0)?.Value ?? BlankPiece.BlankValue;
                    int cost = v == sym ? 0 : (v == BlankPiece.BlankValue ? 1 : 999);
                    if (cost < 999)
                    {
                        dist[x, 0] = cost;
                        if (cost == 0) q.AddFirst((x, 0)); else q.AddLast((x, 0));
                    }
                }
            }
            else
            {
                for (int y = 0; y < h; y++)
                {
                    string v = board.PieceAt(0, y)?.Value ?? BlankPiece.BlankValue;
                    int cost = v == sym ? 0 : (v == BlankPiece.BlankValue ? 1 : 999);
                    if (cost < 999)
                    {
                        dist[0, y] = cost;
                        if (cost == 0) q.AddFirst((0, y)); else q.AddLast((0, y));
                    }
                }
            }

            while (q.Count > 0)
            {
                var (cx, cy) = q.First.Value;
                q.RemoveFirst();
                int d = dist[cx, cy];
                foreach (var (dx, dy) in HexNeighbors)
                {
                    int nx = cx + dx, ny = cy + dy;
                    if (!board.CheckBounds(nx, ny)) continue;
                    string v = board.PieceAt(nx, ny)?.Value ?? BlankPiece.BlankValue;
                    if (v != sym && v != BlankPiece.BlankValue) continue;
                    int nd = d + (v == sym ? 0 : 1);
                    if (nd < dist[nx, ny])
                    {
                        dist[nx, ny] = nd;
                        if (v == sym) q.AddFirst((nx, ny)); else q.AddLast((nx, ny));
                    }
                }
            }

            int best = 999;
            if (topToBottom)
            {
                for (int x = 0; x < w; x++) best = Math.Min(best, dist[x, h - 1]);
            }
            else
            {
                for (int y = 0; y < h; y++) best = Math.Min(best, dist[w - 1, y]);
            }
            return best;
        }

        private static IBoard CloneBoard(IBoard board)
        {
            var clone = new Board(board.Width, board.Height);
            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    clone.PieceAt(x, y, board.PieceAt(x, y));
                }
            }
            return clone;
        }

        private static string InferSymbol(IBoard board)
        {
            int b = 0, w = 0;
            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    var val = board.PieceAt(x, y)?.Value;
                    if (val == BlackPiece.Black.Value) b++;
                    else if (val == WhitePiece.White.Value) w++;
                }
            }
            return b <= w ? BlackPiece.Black.Value : WhitePiece.White.Value;
        }
    }
}
