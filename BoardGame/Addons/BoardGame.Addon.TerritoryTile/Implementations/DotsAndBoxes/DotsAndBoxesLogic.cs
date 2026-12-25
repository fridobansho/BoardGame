namespace BoardGame.Addon.TerritoryTile.Implementations.DotsAndBoxes
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// Dots &amp; Boxes engine on a (2*cols+1) x (2*rows+1) grid with extra turn on box completion
    /// and score tracking.
    /// </summary>
    public class DotsAndBoxesLogic :
        IMoveGameLogic,
        ILegalMoveProvider,
        ITurnFlowGameLogic,
        IScoredGameLogic,
        ICustomStateGameLogic,
        IPostMoveInfoProvider
    {
        private readonly int[] _scores = new int[2];
        private bool _completedBoxOnLastMove;
        private string _lastMoveMessage = string.Empty;
        private int _lastMoveX = -1;
        private int _lastMoveY = -1;
        private IPlayer[] _players = Array.Empty<IPlayer>();

        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 2)
                throw new ArgumentException("Dots & Boxes requires 2 players.", nameof(players));
            _players = list.Take(2).ToArray();
            PlayerPieces = new Dictionary<IPlayer, IPiece>
            {
                [_players[0]] = new Piece("1"),
                [_players[1]] = new Piece("2")
            };
        }

        public IPiece GetPiece(IPlayer player) =>
            PlayerPieces.TryGetValue(player, out var piece) ? piece : new Piece("1");

        public void InitializeBoard(IBoard board)
        {
            _scores[0] = 0;
            _scores[1] = 0;
            _completedBoxOnLastMove = false;
            _lastMoveMessage = string.Empty;
            _lastMoveX = -1;
            _lastMoveY = -1;

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (x % 2 == 0 && y % 2 == 0)
                        board.PieceAt(x, y, new Piece("•"));
                    else
                        board.PieceAt(x, y, BlankPiece.Blank);
                }
            }
        }

        private static bool IsEdge(int x, int y, IBoard board)
        {
            if (x < 0 || x >= board.Width || y < 0 || y >= board.Height) return false;
            return (x % 2 == 1 && y % 2 == 0) || (x % 2 == 0 && y % 2 == 1);
        }

        private int GetPlayerIndex(IPlayer player)
        {
            if (_players.Length >= 2 && ReferenceEquals(player, _players[1])) return 1;
            return 0;
        }

        public IReadOnlyList<IMove> GetLegalMoves(IBoard board, IPlayer player)
        {
            var moves = new List<IMove>();
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (IsEdge(x, y, board) && board.PieceAt(x, y).Value == " ")
                        moves.Add(new Location(x, y));
                }
            }
            return moves;
        }

        public bool IsValidMove(IBoard board, ILocation location)
        {
            if (location == null) return false;
            return IsEdge(location.X, location.Y, board) && board.PieceAt(location.X, location.Y).Value == " ";
        }

        public bool IsValidMove(IBoard board, IPlayer player, IMove move) => move is ILocation loc && IsValidMove(board, loc);

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is not ILocation loc || !IsValidMove(board, player, loc))
                return false;

            int pIdx = GetPlayerIndex(player);
            _lastMoveX = loc.X;
            _lastMoveY = loc.Y;
            string edgeSym = loc.Y % 2 == 0 ? "-" : "|";
            board.PieceAt(loc.X, loc.Y, new Piece(edgeSym));

            int boxesClaimed = 0;
            // Check adjacent box centers (odd, odd)
            int[][] deltas = { new[] { 0, -1 }, new[] { 0, 1 }, new[] { -1, 0 }, new[] { 1, 0 } };
            foreach (var d in deltas)
            {
                int bx = loc.X + d[0];
                int by = loc.Y + d[1];
                if (bx % 2 == 1 && by % 2 == 1 && bx > 0 && bx < board.Width - 1 && by > 0 && by < board.Height - 1)
                {
                    if (board.PieceAt(bx, by).Value == " " &&
                        board.PieceAt(bx, by - 1).Value != " " &&
                        board.PieceAt(bx, by + 1).Value != " " &&
                        board.PieceAt(bx - 1, by).Value != " " &&
                        board.PieceAt(bx + 1, by).Value != " ")
                    {
                        board.PieceAt(bx, by, new Piece(pIdx == 0 ? "1" : "2"));
                        _scores[pIdx]++;
                        boxesClaimed++;
                    }
                }
            }

            _completedBoxOnLastMove = boxesClaimed > 0;
            _lastMoveMessage = boxesClaimed > 0
                ? $"{player.Name} claimed {boxesClaimed} box{(boxesClaimed > 1 ? "es" : "")}!"
                : $"{player.Name} drew an edge at ({loc.X}, {loc.Y})";
            return true;
        }

        public bool ShouldKeepTurn(IBoard board, IPlayer activePlayer, IPlayer nextPlayer, out string turnMessage)
        {
            if (GetLegalMoves(board, activePlayer).Count == 0)
            {
                turnMessage = string.Empty;
                return false;
            }
            turnMessage = _completedBoxOnLastMove ? $"{activePlayer.Name} completed a box and goes again!" : string.Empty;
            return _completedBoxOnLastMove;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (list.Count == 0) return Array.Empty<IPlayer>();
            if (GetLegalMoves(board, list[0]).Count > 0) return Array.Empty<IPlayer>();
            if (list.Count == 1) return new[] { list[0] };
            if (_scores[0] > _scores[1]) return new[] { list[0] };
            if (_scores[1] > _scores[0]) return new[] { list[1] };
            return new[] { list[0], list[1] };
        }

        public int GetScore(IPlayer player) => _scores[GetPlayerIndex(player)];
        public void SetScore(IPlayer player, int score) => _scores[GetPlayerIndex(player)] = score;
        public string GetLastMoveText(IPlayer player) => _lastMoveMessage;
        public (int? X, int? Y) GetLastMoveCoords(IPlayer player) => _lastMoveX >= 0 ? (_lastMoveX, _lastMoveY) : (null, null);

        public Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players)
        {
            return new Dictionary<string, string>
            {
                ["completedBox"] = _completedBoxOnLastMove ? "1" : "0",
                ["scores"] = $"{_scores[0]},{_scores[1]}"
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("completedBox", out var cb)) _completedBoxOnLastMove = cb == "1";
            if (state.TryGetValue("scores", out var sc))
            {
                var parts = sc.Split(',');
                if (parts.Length == 2 && int.TryParse(parts[0], out int s0) && int.TryParse(parts[1], out int s1))
                {
                    _scores[0] = s0;
                    _scores[1] = s1;
                }
            }
        }
    }
}
