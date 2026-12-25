namespace BoardGame.Library.Implementations.Othello
{
    using Enumerations;
    using Interfaces;
    using Search;
    using System;
    using System.Collections.Generic;

    public class SmartOthelloPlayer : IStanceAwarePlayer
    {
        public AiStance Stance { get; set; } = AiStance.Neutral;
        private static readonly int[,] Weights =
        {
            { 100, -25, 10,  5,  5, 10, -25, 100 },
            { -25, -50, -2, -2, -2, -2, -50, -25 },
            {  10,  -2,  5,  1,  1,  5,  -2,  10 },
            {   5,  -2,  1,  0,  0,  1,  -2,   5 },
            {   5,  -2,  1,  0,  0,  1,  -2,   5 },
            {  10,  -2,  5,  1,  1,  5,  -2,  10 },
            { -25, -50, -2, -2, -2, -2, -50, -25 },
            { 100, -25, 10,  5,  5, 10, -25, 100 }
        };

        private readonly string _symbol;

        internal string AssignedSymbol { get; set; }
        internal bool FewerDiscsWins { get; set; }

        public string Name { get; }

        public SmartOthelloPlayer(string name = "Othello Bot (Smart)", string symbol = null)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _symbol = symbol;
        }

        public ILocation GetMove(IBoard board)
        {
            if (board == null) return null;
            var mySymbol = _symbol ?? AssignedSymbol ?? OthelloLogic.InferSymbol(board);
            var oppSymbol = mySymbol == BlackPiece.Black.Value ? WhitePiece.White.Value : BlackPiece.Black.Value;

            var legalMoves = GetLegalMoves(board, mySymbol);
            if (legalMoves.Count == 0) return null;

            int empties = CountEmpties(board);
            int depth = empties <= 8 ? empties : 4;
            var sim = CloneBoard(board);

            var (bestMove, _) = AlphaBetaSearcher.FindBestMove<IBoard, ILocation>(
                sim,
                depth,
                Stance,
                (b, side) => GetLegalMoves(b, side == 1 ? mySymbol : oppSymbol),
                (b, move, side) =>
                {
                    string sym = side == 1 ? mySymbol : oppSymbol;
                    var flips = OthelloLogic.GetFlips(b, move.X, move.Y, sym);
                    var piece = sym == BlackPiece.Black.Value ? (IPiece)BlackPiece.Black : WhitePiece.White;
                    b.PieceAt(move.X, move.Y, piece);
                    foreach (var f in flips) b.PieceAt(f.x, f.y, piece);
                    return flips;
                },
                (b, move, undo) =>
                {
                    var flips = (List<(int x, int y)>)undo;
                    b.PieceAt(move.X, move.Y, BlankPiece.Blank);
                    if (flips.Count > 0)
                    {
                        var origPiece = b.PieceAt(flips[0].x, flips[0].y)?.Value == BlackPiece.Black.Value
                            ? (IPiece)WhitePiece.White
                            : BlackPiece.Black;
                        foreach (var f in flips) b.PieceAt(f.x, f.y, origPiece);
                    }
                },
                (b, ply) =>
                {
                    if (GetLegalMoves(b, mySymbol).Count > 0 || GetLegalMoves(b, oppSymbol).Count > 0) return null;
                    int diff = CountDiff(b, mySymbol, oppSymbol);
                    if (FewerDiscsWins) diff = -diff;
                    if (diff > 0) return AlphaBetaSearcher.WinScore - ply + diff;
                    if (diff < 0) return -(AlphaBetaSearcher.WinScore - ply) + diff;
                    return AlphaBetaSearcher.GetDrawScore(Stance);
                },
                (b, _) => EvaluateOthello(b, mySymbol, oppSymbol, FewerDiscsWins, Stance),
                allowPass: true);

            return bestMove ?? legalMoves[0];
        }

        private static List<ILocation> GetLegalMoves(IBoard board, string symbol)
        {
            var moves = new List<ILocation>();
            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    var piece = board.PieceAt(x, y);
                    if (piece != null && piece.Value != BlankPiece.BlankValue) continue;
                    if (OthelloLogic.GetFlips(board, x, y, symbol).Count > 0)
                    {
                        moves.Add(new Location(x, y));
                    }
                }
            }
            return moves;
        }

        private static IBoard CloneBoard(IBoard board)
        {
            var clone = new Board(board.Width, board.Height);
            for (int x = 0; x < board.Width; x++)
                for (int y = 0; y < board.Height; y++)
                    clone.PieceAt(x, y, board.PieceAt(x, y) ?? BlankPiece.Blank);
            return clone;
        }

        private static int CountEmpties(IBoard board)
        {
            int c = 0;
            for (int x = 0; x < board.Width; x++)
                for (int y = 0; y < board.Height; y++)
                    if ((board.PieceAt(x, y)?.Value ?? BlankPiece.BlankValue) == BlankPiece.BlankValue) c++;
            return c;
        }

        private static int CountDiff(IBoard board, string mySymbol, string oppSymbol)
        {
            int my = 0, opp = 0;
            for (int x = 0; x < board.Width; x++)
                for (int y = 0; y < board.Height; y++)
                {
                    string v = board.PieceAt(x, y)?.Value ?? BlankPiece.BlankValue;
                    if (v == mySymbol) my++;
                    else if (v == oppSymbol) opp++;
                }
            return my - opp;
        }

        private static int EvaluateOthello(IBoard board, string mySymbol, string oppSymbol, bool fewerWins, AiStance stance)
        {
            int myScore = 0, oppScore = 0;
            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    string v = board.PieceAt(x, y)?.Value ?? BlankPiece.BlankValue;
                    if (v == BlankPiece.BlankValue) continue;
                    int w = (board.Width == 8 && board.Height == 8) ? Weights[y, x] : 1;
                    // Shift weights to be strictly non-negative so CombineStanceHeuristic preserves stance direction
                    int val = (w + 51) * 10 + 1;
                    if (v == mySymbol) myScore += val;
                    else if (v == oppSymbol) oppScore += val;
                }
            }

            if (fewerWins)
            {
                (myScore, oppScore) = (oppScore, myScore);
            }

            return AlphaBetaSearcher.CombineStanceHeuristic(myScore, oppScore, stance);
        }
    }
}
