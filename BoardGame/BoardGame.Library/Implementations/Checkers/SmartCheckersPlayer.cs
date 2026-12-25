namespace BoardGame.Library.Implementations.Checkers
{
    using System;
    using Enumerations;
    using Interfaces;
    using Search;

    public class SmartCheckersPlayer : IStanceAwarePlayer
    {
        public AiStance Stance { get; set; } = AiStance.Neutral;
        private readonly Random _random = new Random();
        private readonly string _symbol;

        internal string AssignedSymbol { get; set; }
        internal bool MandatoryCapture { get; set; } = true;
        internal bool IsGiveaway { get; set; } = false;
        internal bool IsBreakthrough { get; set; } = false;

        public string Name { get; }

        public SmartCheckersPlayer(string name = "Checkers Bot (Smart)", string symbol = null)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _symbol = symbol;
        }

        public ILocation GetMove(IBoard board)
        {
            if (board == null) return new Location(0, 0);

            string side = _symbol ?? AssignedSymbol ?? CheckersLogic.InferSide(board);
            string oppSide = side == RedCheckerPiece.Red.Value
                ? BlackCheckerPiece.Black.Value
                : RedCheckerPiece.Red.Value;

            var validMoves = CheckersLogic.GetValidMovesForSide(board, side, MandatoryCapture, IsBreakthrough);
            if (validMoves.Count == 0)
            {
                return new Location(-1, -1);
            }

            if (IsBreakthrough)
            {
                return SelectBreakthroughMove(board, validMoves, side, oppSide, IsGiveaway);
            }

            var simBoard = CheckersLogic.CloneBoard(board);
            var (bestMove, _) = AlphaBetaSearcher.FindBestMove<IBoard, PieceMove>(
                simBoard,
                4,
                Stance,
                (b, s) => CheckersLogic.GetValidMovesForSide(b, s == 1 ? side : oppSide, MandatoryCapture, false),
                (b, move, s) =>
                {
                    var snap = SaveSnapshot(b);
                    SimulateMove(b, move, s == 1 ? side : oppSide);
                    return (snap, s);
                },
                (b, _, undo) => RestoreSnapshot(b, ((IPiece[,], int))undo),
                (b, ply) =>
                {
                    // Checkers terminal blockade depends on whose turn it is next:
                    // ply is incremented after each move, so odd ply means oppSide to move, even ply means side to move.
                    bool oppToMove = (ply % 2) == 1;
                    string turnSide = oppToMove ? oppSide : side;
                    if (CheckersLogic.GetValidMovesForSide(b, turnSide, MandatoryCapture, false).Count == 0)
                    {
                        bool sideLoses = !oppToMove;
                        if (IsGiveaway) sideLoses = !sideLoses;
                        return sideLoses ? -(AlphaBetaSearcher.WinScore - ply) : (AlphaBetaSearcher.WinScore - ply);
                    }
                    return null;
                },
                (b, _) => EvaluateCheckersBoard(b, side, oppSide, IsGiveaway, Stance));

            return bestMove ?? validMoves[0];
        }

        private static IPiece[,] SaveSnapshot(IBoard board)
        {
            var snap = new IPiece[board.Width, board.Height];
            for (int x = 0; x < board.Width; x++)
                for (int y = 0; y < board.Height; y++)
                    snap[x, y] = board.PieceAt(x, y);
            return snap;
        }

        private static void RestoreSnapshot(IBoard board, (IPiece[,] Grid, int Side) undo)
        {
            var snap = undo.Grid;
            for (int x = 0; x < board.Width; x++)
                for (int y = 0; y < board.Height; y++)
                    board.PieceAt(x, y, snap[x, y]);
        }

        private static int EvaluateCheckersBoard(IBoard board, string side, string oppSide, bool isGiveaway, AiStance stance)
        {
            int myScore = 0, oppScore = 0;
            string myKing = side == RedCheckerPiece.Red.Value ? RedKingPiece.RedKing.Value : BlackKingPiece.BlackKing.Value;
            string oppKing = oppSide == RedCheckerPiece.Red.Value ? RedKingPiece.RedKing.Value : BlackKingPiece.BlackKing.Value;

            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    string v = board.PieceAt(x, y)?.Value ?? BlankPiece.BlankValue;
                    if (v == BlankPiece.BlankValue) continue;

                    int centerBonus = 4 - Math.Abs(x - board.Width / 2);
                    int edgeBonus = (x == 0 || x == board.Width - 1) ? 8 : 0;

                    if (v == side)
                    {
                        int adv = side == RedCheckerPiece.Red.Value ? (board.Height - 1 - y) : y;
                        myScore += 100 + adv * 6 + centerBonus * 3 + edgeBonus;
                    }
                    else if (v == myKing)
                    {
                        myScore += 180 + centerBonus * 5 + edgeBonus;
                    }
                    else if (v == oppSide)
                    {
                        int adv = oppSide == RedCheckerPiece.Red.Value ? (board.Height - 1 - y) : y;
                        oppScore += 100 + adv * 6 + centerBonus * 3 + edgeBonus;
                    }
                    else if (v == oppKing)
                    {
                        oppScore += 180 + centerBonus * 5 + edgeBonus;
                    }
                }
            }

            if (isGiveaway)
            {
                (myScore, oppScore) = (oppScore, myScore);
            }

            return AlphaBetaSearcher.CombineStanceHeuristic(myScore, oppScore, stance);
        }

        private PieceMove SelectBreakthroughMove(
            IBoard board,
            System.Collections.Generic.List<PieceMove> moves,
            string side,
            string oppSide,
            bool isGiveaway)
        {
            int goalY = side == RedCheckerPiece.Red.Value ? 0 : board.Height - 1;
            int enemyGoalY = side == RedCheckerPiece.Red.Value ? board.Height - 1 : 0;

            int bestScore = int.MinValue;
            PieceMove bestMove = moves[0];

            foreach (var m in moves)
            {
                int score = _random.Next(0, 4);
                string targetVal = board.PieceAt(m.ToX, m.ToY)?.Value ?? BlankPiece.BlankValue;

                if (m.ToY == goalY)
                {
                    score += 10000;
                }

                if (targetVal == oppSide)
                {
                    score += Stance == AiStance.Passive ? 110 : Stance == AiStance.Aggressive ? 90 : 80;
                    int distFromOurHome = Math.Abs(m.ToY - enemyGoalY);
                    score += Math.Max(0, (board.Height - distFromOurHome) * 6);
                    if (distFromOurHome <= 1) score += 250;
                }

                // Block enemy pawn one step from winning straight ahead
                int enemyNextY = m.ToY + (side == RedCheckerPiece.Red.Value ? -1 : 1);
                if (m.ToY == goalY + (side == RedCheckerPiece.Red.Value ? 1 : -1) &&
                    enemyNextY >= 0 && enemyNextY < board.Height &&
                    board.PieceAt(m.ToX, enemyNextY)?.Value == oppSide)
                {
                    score += 300;
                }

                int progress = side == RedCheckerPiece.Red.Value ? (board.Height - 1 - m.ToY) : m.ToY;
                score += progress * (Stance == AiStance.Aggressive ? 14 : Stance == AiStance.Passive ? 7 : 10);

                int supportY = side == RedCheckerPiece.Red.Value ? m.ToY + 1 : m.ToY - 1;
                if (supportY >= 0 && supportY < board.Height)
                {
                    int supportBonus = Stance == AiStance.Passive || Stance == AiStance.CounterDraw ? 18 : 12;
                    if (m.ToX - 1 >= 0 && board.PieceAt(m.ToX - 1, supportY)?.Value == side) score += supportBonus;
                    if (m.ToX + 1 < board.Width && board.PieceAt(m.ToX + 1, supportY)?.Value == side) score += supportBonus;
                }

                if (isGiveaway)
                {
                    score = -score;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMove = m;
                }
            }

            return bestMove;
        }

        private static void SimulateMove(IBoard board, PieceMove move, string side)
        {
            string currentVal = board.PieceAt(move.FromX, move.FromY)?.Value;
            bool isCapture = Math.Abs(move.Path[1].X - move.Path[0].X) == 2;

            if (isCapture)
            {
                for (int i = 0; i < move.Path.Count - 1; i++)
                {
                    var cur = move.Path[i];
                    var next = move.Path[i + 1];
                    int midX = (cur.X + next.X) / 2;
                    int midY = (cur.Y + next.Y) / 2;

                    board.PieceAt(cur.X, cur.Y, BlankPiece.Blank);
                    board.PieceAt(midX, midY, BlankPiece.Blank);
                    IPiece landed = ResolvePiece(currentVal, side, next.Y, board.Height);
                    board.PieceAt(next.X, next.Y, landed);
                    currentVal = landed.Value;
                }
            }
            else
            {
                board.PieceAt(move.FromX, move.FromY, BlankPiece.Blank);
                board.PieceAt(move.ToX, move.ToY, ResolvePiece(currentVal, side, move.ToY, board.Height));
            }
        }

        private static IPiece ResolvePiece(string pieceVal, string side, int toY, int height)
        {
            if (side == RedCheckerPiece.Red.Value)
            {
                return (pieceVal == RedKingPiece.RedKing.Value || toY == 0)
                    ? (IPiece)RedKingPiece.RedKing
                    : RedCheckerPiece.Red;
            }
            return (pieceVal == BlackKingPiece.BlackKing.Value || toY == height - 1)
                ? (IPiece)BlackKingPiece.BlackKing
                : BlackCheckerPiece.Black;
        }
    }
}
