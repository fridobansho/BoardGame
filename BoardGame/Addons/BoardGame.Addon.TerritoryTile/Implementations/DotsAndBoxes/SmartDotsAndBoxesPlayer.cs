namespace BoardGame.Addon.TerritoryTile.Implementations.DotsAndBoxes
{
    using System;
    using System.Collections.Generic;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class SmartDotsAndBoxesPlayer : IStanceAwarePlayer
    {
        public AiStance Stance { get; set; } = AiStance.Neutral;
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

            // All remaining moves open a 3-sided box for opponent; pick the edge with fewest 2-sided adjacent boxes (shortest chain)
            Location bestGiveaway = legal[0] as Location ?? new Location(1, 0);
            int minRisk = int.MaxValue;
            foreach (var m in legal)
            {
                if (m is not Location loc) continue;
                int risk = CountTwoSidedAdjacentBoxes(board, loc.X, loc.Y);
                if (risk < minRisk)
                {
                    minRisk = risk;
                    bestGiveaway = loc;
                }
            }
            return bestGiveaway;
        }

        private static int CountTwoSidedAdjacentBoxes(IBoard board, int ex, int ey)
        {
            int count = 0;
            int[][] deltas = { new[] { 0, -1 }, new[] { 0, 1 }, new[] { -1, 0 }, new[] { 1, 0 } };
            foreach (var d in deltas)
            {
                int bx = ex + d[0], by = ey + d[1];
                if (bx % 2 == 1 && by % 2 == 1 && bx > 0 && bx < board.Width - 1 && by > 0 && by < board.Height - 1)
                {
                    int sides = 0;
                    if (board.PieceAt(bx, by - 1).Value != " ") sides++;
                    if (board.PieceAt(bx, by + 1).Value != " ") sides++;
                    if (board.PieceAt(bx - 1, by).Value != " ") sides++;
                    if (board.PieceAt(bx + 1, by).Value != " ") sides++;
                    if (sides == 2) count++;
                }
            }
            return count;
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
