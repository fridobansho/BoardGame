namespace BoardGame.Library.Implementations.ConnectFour
{
    using Enumerations;
    using Interfaces;
    using Search;
    using System;
    using System.Collections.Generic;

    public class ConnectFourPlayer : IStanceAwarePlayer
    {
        public string Name { get; }
        public AiStance Stance { get; set; } = AiStance.Neutral;
        internal string AssignedSymbol { get; set; }
        internal int TargetLength { get; set; } = 4;
        internal bool IsMisere { get; set; } = false;

        public ConnectFourPlayer() : this(nameof(ConnectFourPlayer))
        {
        }

        public ConnectFourPlayer(string name)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
        }

        public ILocation GetMove(IBoard board)
        {
            if (board == null) return new Location(0, 0);

            var validCols = new List<int>();
            for (int x = 0; x < board.Width; x++)
            {
                if (board.PieceAt(x, 0).Value == BlankPiece.BlankValue)
                {
                    validCols.Add(x);
                }
            }

            if (validCols.Count == 0) return new Location(0, 0);

            IPiece myPiece;
            if (!string.IsNullOrEmpty(AssignedSymbol))
            {
                myPiece = AssignedSymbol == RedPiece.Red.Value ? RedPiece.Red : YellowPiece.Yellow;
            }
            else
            {
                int rCount = 0;
                int yCount = 0;
                for (int x = 0; x < board.Width; x++)
                {
                    for (int y = 0; y < board.Height; y++)
                    {
                        var p = board.PieceAt(x, y);
                        if (p != null && p.Value == RedPiece.Red.Value) rCount++;
                        else if (p != null && p.Value == YellowPiece.Yellow.Value) yCount++;
                    }
                }
                myPiece = (rCount <= yCount) ? (IPiece)RedPiece.Red : YellowPiece.Yellow;
            }

            IPiece oppPiece = (myPiece.Value == RedPiece.Red.Value) ? (IPiece)YellowPiece.Yellow : RedPiece.Red;
            int target = Math.Max(2, TargetLength);
            var sim = CloneBoard(board);
            int center = board.Width / 2;
            int[] columnPreference = GenerateColumnPreference(board.Width, center);

            if (IsMisere)
            {
                var safeCols = new List<int>();
                foreach (var col in validCols)
                {
                    int row = ApplyGravity(sim, col, myPiece);
                    if (row >= 0)
                    {
                        bool losesImmediately = HasWon(sim, myPiece, target);
                        sim.PieceAt(col, row, BlankPiece.Blank);
                        if (!losesImmediately) safeCols.Add(col);
                    }
                }

                if (safeCols.Count == 0)
                {
                    return new Location(validCols[0], 0);
                }

                foreach (var col in columnPreference)
                {
                    if (!safeCols.Contains(col)) continue;
                    int row = ApplyGravity(sim, col, myPiece);
                    if (row >= 0)
                    {
                        bool forcesSelfTrap = false;
                        if (sim.PieceAt(col, 0).Value == BlankPiece.BlankValue)
                        {
                            int nextRow = ApplyGravity(sim, col, oppPiece);
                            if (nextRow >= 0 && sim.PieceAt(col, 0).Value == BlankPiece.BlankValue)
                            {
                                int thirdRow = ApplyGravity(sim, col, myPiece);
                                if (thirdRow >= 0)
                                {
                                    forcesSelfTrap = HasWon(sim, myPiece, target);
                                    sim.PieceAt(col, thirdRow, BlankPiece.Blank);
                                }
                            }
                            if (nextRow >= 0) sim.PieceAt(col, nextRow, BlankPiece.Blank);
                        }
                        sim.PieceAt(col, row, BlankPiece.Blank);
                        if (!forcesSelfTrap) return new Location(col, 0);
                    }
                }

                return new Location(safeCols[0], 0);
            }

            // 1. Can we win this turn in any column?
            foreach (var col in validCols)
            {
                int row = ApplyGravity(sim, col, myPiece);
                if (row >= 0)
                {
                    bool wins = HasWon(sim, myPiece, target);
                    sim.PieceAt(col, row, BlankPiece.Blank);
                    if (wins) return new Location(col, 0);
                }
            }

            // 2. Can opponent win next turn in any column? Block it!
            foreach (var col in validCols)
            {
                int row = ApplyGravity(sim, col, oppPiece);
                if (row >= 0)
                {
                    bool oppWins = HasWon(sim, oppPiece, target);
                    sim.PieceAt(col, row, BlankPiece.Blank);
                    if (oppWins) return new Location(col, 0);
                }
            }

            // 3. Depth-5 Alpha-Beta search with center-column move ordering & stance weights
            var orderedCols = new List<int>();
            foreach (var col in columnPreference)
            {
                if (validCols.Contains(col)) orderedCols.Add(col);
            }

            int searchDepth = board.Width * board.Height <= 42 ? 5 : 4;
            var (bestCol, _) = AlphaBetaSearcher.FindBestMove<IBoard, int>(
                sim,
                searchDepth,
                Stance,
                (b, _) =>
                {
                    var cols = new List<int>();
                    foreach (var c in columnPreference)
                    {
                        if (b.PieceAt(c, 0).Value == BlankPiece.BlankValue) cols.Add(c);
                    }
                    return cols;
                },
                (b, col, side) => ApplyGravity(b, col, side == 1 ? myPiece : oppPiece),
                (b, col, undo) =>
                {
                    int row = (int)undo;
                    if (row >= 0) b.PieceAt(col, row, BlankPiece.Blank);
                },
                (b, ply) =>
                {
                    if (HasWon(b, myPiece, target)) return AlphaBetaSearcher.WinScore - ply;
                    if (HasWon(b, oppPiece, target)) return -(AlphaBetaSearcher.WinScore - ply);
                    bool full = true;
                    for (int x = 0; x < b.Width; x++)
                    {
                        if (b.PieceAt(x, 0).Value == BlankPiece.BlankValue) { full = false; break; }
                    }
                    return full ? AlphaBetaSearcher.GetDrawScore(Stance) : null;
                },
                (b, _) => EvaluateBoardStance(b, myPiece, oppPiece, target, center, Stance));

            return new Location(bestCol, 0);
        }

        private static int EvaluateBoardStance(IBoard board, IPiece myPiece, IPiece oppPiece, int target, int center, AiStance stance)
        {
            int myAdv = 0;
            int oppThreat = 0;

            for (int y = 0; y < board.Height; y++)
            {
                var p = board.PieceAt(center, y);
                if (p?.Value == myPiece.Value) myAdv += 4;
                else if (p?.Value == oppPiece.Value) oppThreat += 4;
            }

            (int dx, int dy)[] dirs = { (1, 0), (0, 1), (1, 1), (1, -1) };
            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    foreach (var (dx, dy) in dirs)
                    {
                        int endX = x + (target - 1) * dx;
                        int endY = y + (target - 1) * dy;
                        if (!board.CheckBounds(endX, endY)) continue;

                        int myCnt = 0, oppCnt = 0;
                        for (int k = 0; k < target; k++)
                        {
                            string v = board.PieceAt(x + k * dx, y + k * dy)?.Value ?? BlankPiece.BlankValue;
                            if (v == myPiece.Value) myCnt++;
                            else if (v == oppPiece.Value) oppCnt++;
                        }

                        if (oppCnt == 0 && myCnt > 0)
                        {
                            myAdv += myCnt == target - 1 ? 50 : myCnt == target - 2 ? 10 : 2;
                        }
                        else if (myCnt == 0 && oppCnt > 0)
                        {
                            oppThreat += oppCnt == target - 1 ? 55 : oppCnt == target - 2 ? 11 : 2;
                        }
                    }
                }
            }

            return AlphaBetaSearcher.CombineStanceHeuristic(myAdv, oppThreat, stance);
        }

        private static int[] GenerateColumnPreference(int width, int center)
        {
            var list = new List<int> { center };
            for (int offset = 1; offset < width; offset++)
            {
                if (center - offset >= 0) list.Add(center - offset);
                if (center + offset < width) list.Add(center + offset);
            }
            return list.ToArray();
        }

        private static int ApplyGravity(IBoard board, int col, IPiece piece)
        {
            for (int y = board.Height - 1; y >= 0; y--)
            {
                if (board.PieceAt(col, y).Value == BlankPiece.BlankValue)
                {
                    board.PieceAt(col, y, piece);
                    return y;
                }
            }
            return -1;
        }

        private static bool HasWon(IBoard board, IPiece piece, int targetLength)
        {
            (int dx, int dy)[] directions = { (1, 0), (0, 1), (1, 1), (1, -1) };

            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    if (board.PieceAt(x, y).Value != piece.Value) continue;

                    foreach (var (dx, dy) in directions)
                    {
                        if (TicTacToe.TicTacToeLogic.HasTargetInARow(board, x, y, dx, dy, piece.Value, targetLength, exactOnly: false))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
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
    }
}
