namespace BoardGame.Addon.ClassicStrategy.Implementations.ChineseCheckers
{
    using System;
    using System.Linq;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>Heuristic AI for Chinese Checkers prioritizing forward advancement and goal occupancy.</summary>
    public sealed class SmartChineseCheckersPlayer : IStanceAwarePlayer
    {
        public SmartChineseCheckersPlayer(string name)
        {
            Name = name;
        }

        public string Name { get; }
        public AiStance Stance { get; set; } = AiStance.Neutral;
        internal string AssignedSymbol { get; set; } = BlackPiece.Black.Value;
        internal bool IsFastVariant { get; set; }

        public ILocation GetMove(IBoard board)
        {
            if (board == null) return new Location(-1, -1);
            var logic = new ChineseCheckersLogic { IsFastVariant = IsFastVariant };
            var dummyOther = new RandomAiPlayer("Opp", logic);
            bool isBlack = AssignedSymbol == BlackPiece.Black.Value;
            logic.MapPieces(isBlack ? new IPlayer[] { this, dummyOther } : new IPlayer[] { dummyOther, this });
            return GetBestMove(board, logic, this) as ILocation ?? new Location(-1, -1);
        }

        public IMove GetBestMove(IBoard board, ChineseCheckersLogic logic, IPlayer self)
        {
            var legal = logic.GetLegalMoves(board, self).OfType<PieceMove>().ToList();
            if (legal.Count == 0) return null;

            bool isBlack = logic.GetPiece(self).Value == BlackPiece.Black.Value;
            PieceMove best = legal[0];
            double bestScore = double.NegativeInfinity;

            foreach (var pm in legal)
            {
                double score = EvaluateMove(pm, isBlack);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = pm;
                }
            }
            return best;
        }

        public static double EvaluateMove(PieceMove pm, bool isBlack)
        {
            int progress = isBlack ? (pm.FromY - pm.ToY) : (pm.ToY - pm.FromY);
            double score = progress * 10.0;

            bool toGoal = isBlack ? ChineseCheckersLogic.IsNorthTriangle(pm.ToX, pm.ToY) : ChineseCheckersLogic.IsSouthTriangle(pm.ToX, pm.ToY);
            bool fromGoal = isBlack ? ChineseCheckersLogic.IsNorthTriangle(pm.FromX, pm.FromY) : ChineseCheckersLogic.IsSouthTriangle(pm.FromX, pm.FromY);

            if (toGoal && !fromGoal) score += 18.0;
            if (fromGoal && !toGoal) score -= 25.0;

            int fromDist = isBlack ? pm.FromY : (16 - pm.FromY);
            score += fromDist * 0.35;

            double toCenterOffset = Math.Abs((pm.ToX - 8) + (pm.ToY - 8) * 0.5);
            score -= toCenterOffset * 0.4;

            return score;
        }
    }
}
