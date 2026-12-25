namespace BoardGame.Library.Implementations
{
    using System;
    using System.Collections.Generic;
    using Interfaces;

    public class RandomAiPlayer : IPlayer
    {
        private readonly Random _random = new();

        public string Name { get; }
        public IGameLogic Logic { get; set; }

        public RandomAiPlayer(string name = "Bot (Easy)", IGameLogic logic = null)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Logic = logic;
        }

        public ILocation GetMove(IBoard board)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));

            if (Logic is ILegalMoveProvider legalMoveProvider)
            {
                var legalMoves = legalMoveProvider.GetLegalMoves(board, this);
                if (legalMoves.Count == 0)
                {
                    return new Location(-1, -1);
                }
                var chosen = legalMoves[_random.Next(legalMoves.Count)];
                if (chosen is ILocation loc) return loc;
            }

            var valid = new List<ILocation>();
            var moveLogic = Logic as IMoveGameLogic;
            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    var loc = new Location(x, y);
                    bool isValid = Logic == null
                        ? board.PieceAt(x, y)?.Value == BlankPiece.BlankValue
                        : (moveLogic != null
                            ? moveLogic.IsValidMove(board, this, loc)
                            : Logic.IsValidMove(board, loc));
                    if (isValid)
                    {
                        valid.Add(loc);
                    }
                }
            }

            return valid.Count == 0 ? new Location(-1, -1) : valid[_random.Next(valid.Count)];
        }
    }
}
