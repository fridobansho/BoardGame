namespace BoardGame.Addon.TerritoryTile.Implementations.Dominoes
{
    using System.Linq;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class SmartDominoesPlayer : IStanceAwarePlayer
    {
        public AiStance Stance { get; set; } = AiStance.Neutral;
        internal int PlayerIndexOverride { get; set; } = -1;
        private readonly DominoesLogic _logic;

        public SmartDominoesPlayer(string name, DominoesLogic logic = null)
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
            var hand = _logic.Hands[pIdx];

            ILocation best = null;
            int bestPips = -1;
            for (int i = 0; i < hand.Count; i++)
            {
                var parts = hand[i].Split('-');
                int a = int.Parse(parts[0]);
                int b = int.Parse(parts[1]);
                int pips = a + b;
                foreach (int end in new[] { 0, 1 })
                {
                    bool ok = _logic.LeftEnd < 0
                        || (end == 0 ? (a == _logic.LeftEnd || b == _logic.LeftEnd) : (a == _logic.RightEnd || b == _logic.RightEnd));
                    if (!ok) continue;
                    if (pips > bestPips)
                    {
                        bestPips = pips;
                        best = new Location(i, end);
                    }
                }
            }
            return best ?? new Location(-1, 0);
        }
    }
}
