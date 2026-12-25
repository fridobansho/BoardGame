namespace BoardGame.Addon.RaceDice.Implementations.Ludo
{
    using System.Linq;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>Heuristic AI for Ludo prioritizing finishes, captures, entries, and safe squares.</summary>
    public sealed class SmartLudoPlayer : IStanceAwarePlayer
    {
        public AiStance Stance { get; set; } = AiStance.Neutral;
        internal int PlayerIndexOverride { get; set; } = -1;
        private static readonly int[] SafeSquares = { 0, 8, 13, 21, 26, 34, 39, 47 };
        private readonly LudoLogic _logic;

        public SmartLudoPlayer(string name, LudoLogic logic = null)
        {
            Name = name;
            _logic = logic;
        }

        public string Name { get; }

        public ILocation GetMove(IBoard board)
        {
            if (_logic == null) return new Location(-1, -1);
            int pIdx = PlayerIndexOverride >= 0
                ? PlayerIndexOverride
                : (_logic.PlayerPieces.TryGetValue(this, out var p) && p.Value == "Y" ? 1 : 0);
            int oppIdx = 1 - pIdx;
            int roll = _logic.CurrentRoll;

            var legal = new System.Collections.Generic.List<Location>();
            for (int t = 0; t < LudoLogic.TokensPerPlayer; t++)
            {
                int prog = _logic.Tokens[pIdx][t];
                if (prog == LudoLogic.FinishProgress) continue;
                if (prog == -1 && roll == 6) legal.Add(new Location(t, pIdx));
                else if (prog >= 0 && prog + roll <= LudoLogic.FinishProgress) legal.Add(new Location(t, pIdx));
            }
            if (legal.Count == 0) return new Location(-1, 0);

            Location best = legal[0];
            int bestScore = int.MinValue;

            foreach (var loc in legal)
            {

                int prog = _logic.Tokens[pIdx][loc.X];
                int nextProg = prog == -1 ? 0 : prog + roll;
                int score = nextProg;

                if (nextProg == LudoLogic.FinishProgress) score += 200;
                if (prog == -1) score += 90;

                int globalSq = LudoLogic.ToGlobalSquare(pIdx, nextProg);
                if (globalSq >= 0)
                {
                    if (SafeSquares.Contains(globalSq))
                        score += (Stance == AiStance.Passive || Stance == AiStance.CounterDraw) ? 95 : 45;
                    else if (_logic.Tokens[oppIdx].Any(ot => LudoLogic.ToGlobalSquare(oppIdx, ot) == globalSq))
                        score += Stance == AiStance.Aggressive ? 210 : 150;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = loc;
                }
            }

            return best;
        }
    }
}
