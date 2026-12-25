namespace BoardGame.Addon.Deduction.Implementations.Battleship
{
    using System;
    using System.Collections.Generic;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class SmartBattleshipPlayer : IStanceAwarePlayer
    {
        public AiStance Stance { get; set; } = AiStance.Neutral;
        internal int PlayerIndexOverride { get; set; } = -1;
        private readonly BattleshipLogic _logic;
        private readonly Random _rng = new();

        public SmartBattleshipPlayer(string name, BattleshipLogic logic = null)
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
                : (_logic.PlayerPieces.TryGetValue(this, out var p) && p.Value == "B" ? 1 : 0);
            int opp = 1 - pIdx;
            var fleet = _logic.Fleets[opp];

            var legal = new List<Location>();
            for (int y = 0; y < BattleshipLogic.GridSize; y++)
            {
                for (int x = 0; x < BattleshipLogic.GridSize; x++)
                {
                    int v = fleet[y * BattleshipLogic.GridSize + x];
                    if (v == 0 || v == 1) legal.Add(new Location(x, y));
                }
            }
            if (legal.Count == 0) return new Location(-1, -1);

            // Target cells adjacent to existing hits
            var targets = new List<Location>();
            var parity = new List<Location>();
            foreach (var loc in legal)
            {
                bool adjHit =
                    (loc.X > 0 && fleet[loc.Y * 10 + (loc.X - 1)] == 3) ||
                    (loc.X < 9 && fleet[loc.Y * 10 + (loc.X + 1)] == 3) ||
                    (loc.Y > 0 && fleet[(loc.Y - 1) * 10 + loc.X] == 3) ||
                    (loc.Y < 9 && fleet[(loc.Y + 1) * 10 + loc.X] == 3);
                if (adjHit) targets.Add(loc);
                else if ((loc.X + loc.Y) % 2 == 0) parity.Add(loc);
            }

            if (targets.Count > 0) return targets[_rng.Next(targets.Count)];
            if (parity.Count > 0) return parity[_rng.Next(parity.Count)];
            return legal[_rng.Next(legal.Count)];
        }
    }
}
