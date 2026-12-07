namespace BoardGame.Addon.TerritoryTile.Implementations.DotsAndBoxes
{
    using System;
    using System.Collections.Generic;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class SmartDotsAndBoxesPlayer : IPlayer
    {
        private readonly DotsAndBoxesLogic _logic;
        private readonly Random _rng = new();

        public SmartDotsAndBoxesPlayer(string name, DotsAndBoxesLogic logic = null)
        {
            Name = name;
            _logic = logic;
        }

        public string Name { get; }

        public ILocation GetMove(IBoard board)
        {
            if (_logic == null) return new Location(1, 0);
            var legal = _logic.GetLegalMoves(board, this);
            if (legal.Count == 0) return new Location(1, 0);

            var safeMoves = new List<Location>();
            foreach (var m in legal)
            {
                if (m is not Location loc) continue;
                int maxSides = MaxAdjacentBoxSides(board, loc.X, loc.Y);
                if (maxSides == 3) return loc; // Completes a box!
                if (maxSides < 2) safeMoves.Add(loc);
            }

            if (safeMoves.Count > 0) return safeMoves[_rng.Next(safeMoves.Count)];
            return legal[_rng.Next(legal.Count)] as ILocation ?? new Location(1, 0);
        }

        private static int MaxAdjacentBoxSides(IBoard board, int ex, int ey)
        {
            int max = 0;
            int[][] deltas = { new[] { 0, -1 }, new[] { 0, 1 }, new[] { -1, 0 }, new[] { 1, 0 } };
            foreach (var d in deltas)
            {
                int bx = ex + d[0];
                int by = ey + d[1];
                if (bx % 2 == 1 && by % 2 == 1 && bx > 0 && bx < board.Width - 1 && by > 0 && by < board.Height - 1)
                {
                    int sides = 0;
                    if (board.PieceAt(bx, by - 1).Value != " ") sides++;
                    if (board.PieceAt(bx, by + 1).Value != " ") sides++;
                    if (board.PieceAt(bx - 1, by).Value != " ") sides++;
                    if (board.PieceAt(bx + 1, by).Value != " ") sides++;
                    if (sides > max) max = sides;
                }
            }
            return max;
        }
    }
}
