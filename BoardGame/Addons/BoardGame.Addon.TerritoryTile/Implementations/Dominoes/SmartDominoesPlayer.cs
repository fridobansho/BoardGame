namespace BoardGame.Addon.TerritoryTile.Implementations.Dominoes
{
    using System.Linq;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class SmartDominoesPlayer : IStanceAwarePlayer
    {
        public AiStance Stance { get; set; } = AiStance.Neutral;
        private readonly DominoesLogic _logic;

        public SmartDominoesPlayer(string name, DominoesLogic logic = null)
        {
            Name = name;
            _logic = logic;
        }

        public string Name { get; }

        public ILocation GetMove(IBoard board)
        {
            if (_logic == null) return new Location(0, 0);
            var legal = _logic.GetLegalMoves(board, this);
            if (legal.Count == 0) return new Location(-1, 0);

            int pIdx = _logic.PlayerPieces.TryGetValue(this, out var p) && p.Value == "B" ? 1 : 0;
            var hand = _logic.Hands[pIdx];

            ILocation best = legal[0] as ILocation ?? new Location(-1, 0);
            int bestPips = -1;
            foreach (var m in legal)
            {
                if (m is Location loc && loc.X >= 0 && loc.X < hand.Count)
                {
                    var parts = hand[loc.X].Split('-');
                    int pips = int.Parse(parts[0]) + int.Parse(parts[1]);
                    if (pips > bestPips)
                    {
                        bestPips = pips;
                        best = loc;
                    }
                }
            }
            return best;
        }
    }
}
