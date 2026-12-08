namespace BoardGame.Addon.CardGames.Implementations.Memory
{
    using System;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class SmartMemoryPlayer : IStanceAwarePlayer
    {
        public AiStance Stance { get; set; } = AiStance.Neutral;
        private readonly MemoryLogic _logic;
        private readonly Random _rng = new();

        public SmartMemoryPlayer(string name, MemoryLogic logic = null)
        {
            Name = name;
            _logic = logic;
        }

        public string Name { get; }

        public ILocation GetMove(IBoard board)
        {
            if (_logic == null) return new Location(0, 0);
            var legal = _logic.GetLegalMoves(board, this);
            if (legal.Count == 0) return new Location(0, 0);

            if (_logic.FirstPick >= 0 && _logic.FirstPick < _logic.HiddenCards.Length)
            {
                string target = _logic.HiddenCards[_logic.FirstPick];
                foreach (var m in legal)
                {
                    if (m is Location loc)
                    {
                        int idx = loc.Y * board.Width + loc.X;
                        if (_logic.HiddenCards[idx] == target && _rng.NextDouble() < 0.7)
                        {
                            return loc;
                        }
                    }
                }
            }

            return legal[_rng.Next(legal.Count)] as ILocation ?? new Location(0, 0);
        }
    }
}
