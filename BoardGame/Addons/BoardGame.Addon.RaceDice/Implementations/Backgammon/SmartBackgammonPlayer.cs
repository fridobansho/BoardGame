namespace BoardGame.Addon.RaceDice.Implementations.Backgammon
{
    using System;
    using System.Linq;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>Heuristic AI for Backgammon evaluating hits, primes, blots, and bearing off.</summary>
    public sealed class SmartBackgammonPlayer : IStanceAwarePlayer
    {
        public AiStance Stance { get; set; } = AiStance.Neutral;
        internal int PlayerIndexOverride { get; set; } = -1;
        private readonly BackgammonLogic _logic;

        public SmartBackgammonPlayer(string name, BackgammonLogic logic = null)
        {
            Name = name;
            _logic = logic;
        }

        public string Name { get; }

        public ILocation GetMove(IBoard board) => _logic != null ? GetMove(board, _logic) : new Location(-1, -1);

        public ILocation GetMove(IBoard board, BackgammonLogic logic)
        {
            bool isP1 = PlayerIndexOverride >= 0
                ? PlayerIndexOverride == 0
                : (logic.PlayerPieces.TryGetValue(this, out var p) && p.Value == "W");
            int sign = isP1 ? 1 : -1;
            var legal = PlayerIndexOverride >= 0
                ? logic.GetLegalMovesForPlayerIndex(PlayerIndexOverride)
                : logic.GetLegalMoves(board, this);
            if (legal.Count == 0) return new Location(-1, -1);

            IMove best = legal[0];
            int bestScore = int.MinValue;

            foreach (var m in legal)
            {
                if (m is not PieceMove pm) continue;
                int score = 0;

                // Bearing off is high priority
                if (pm.ToX == 24 || pm.ToX == -1)
                {
                    score += 40;
                }
                else
                {
                    int destVal = logic.Points[pm.ToX];
                    // Hitting an opponent blot
                    if (destVal == -sign) score += Stance == AiStance.Aggressive ? 55 : 35;
                    // Making a secure point (2+ own checkers)
                    if (destVal == sign) score += (Stance == AiStance.Passive || Stance == AiStance.CounterDraw) ? 45 : 25;
                    // Escaping a blot from source
                    if (pm.FromX >= 0 && logic.Points[pm.FromX] == sign) score += 10;
                    // Leaving a blot behind
                    if (pm.FromX >= 0 && logic.Points[pm.FromX] == 2 * sign)
                        score -= (Stance == AiStance.Passive || Stance == AiStance.CounterDraw) ? 28 : 12;
                    // Advancing toward home board (including P2 entering from bar: FromX == -1 -> 24 - ToX)
                    int adv = pm.FromX == -1
                        ? (isP1 ? (pm.ToX + 1) : (24 - pm.ToX))
                        : (isP1 ? (pm.ToX - pm.FromX) : (pm.FromX - pm.ToX));
                    score += Stance == AiStance.Aggressive ? adv * 2 : adv;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = pm;
                }
            }

            return best as ILocation ?? new Location(-1, -1);
        }
    }
}
