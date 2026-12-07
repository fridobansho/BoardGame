namespace BoardGame.Library.Implementations.SnakesAndLadders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Interfaces;

    /// <summary>
    /// Game logic for Snakes &amp; Ladders on a 10x10 boustrophedon board (squares 1-100).
    /// </summary>
    public class SnakesAndLaddersLogic : IMoveGameLogic, IScoredGameLogic, ICustomStateGameLogic, ITurnFlowGameLogic, ILegalMoveProvider, IPostMoveInfoProvider
    {
        public const int BoardSize = 10;
        public const int WinningSquare = 100;

        public static readonly IReadOnlyDictionary<int, int> Ladders = new Dictionary<int, int>
        {
            [4] = 25,
            [13] = 46,
            [33] = 49,
            [42] = 63,
            [50] = 69,
            [62] = 81,
            [74] = 92
        };

        public static readonly IReadOnlyDictionary<int, int> Snakes = new Dictionary<int, int>
        {
            [27] = 5,
            [40] = 3,
            [43] = 18,
            [54] = 31,
            [66] = 45,
            [76] = 58,
            [89] = 53,
            [99] = 41
        };

        private readonly Random _rng;
        private readonly Dictionary<IPlayer, int> _scores = new();
        private IPlayer _p1;
        private IPlayer _p2;

        public string Variant { get; set; } = "standard";
        public int P1Pos { get; private set; }
        public int P2Pos { get; private set; }
        public int LastRoll { get; private set; }
        public string LastEvent { get; private set; } = string.Empty;
        public bool ExtraTurn { get; private set; }

        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();

        public SnakesAndLaddersLogic(int? seed = null)
        {
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        public static (int X, int Y) SquareToCoords(int square)
        {
            int clamped = Math.Clamp(square, 1, WinningSquare);
            int zeroBased = clamped - 1;
            int rowFromBottom = zeroBased / BoardSize;
            int y = (BoardSize - 1) - rowFromBottom;
            int colInRow = zeroBased % BoardSize;
            int x = (rowFromBottom % 2 == 0) ? colInRow : ((BoardSize - 1) - colInRow);
            return (x, y);
        }

        public static int CoordsToSquare(int x, int y)
        {
            int rowFromBottom = (BoardSize - 1) - y;
            int col = (rowFromBottom % 2 == 0) ? x : ((BoardSize - 1) - x);
            return rowFromBottom * BoardSize + col + 1;
        }

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            if (players == null) throw new ArgumentNullException(nameof(players));
            var list = players.ToList();
            if (list.Count != 2) throw new ArgumentOutOfRangeException(nameof(players));

            PlayerPieces.Clear();
            _scores.Clear();
            _p1 = list[0];
            _p2 = list[1];
            PlayerPieces[_p1] = new Piece("P1");
            PlayerPieces[_p2] = new Piece("P2");
            _scores[_p1] = P1Pos;
            _scores[_p2] = P2Pos;
        }

        public void InitializeBoard(IBoard board)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));

            P1Pos = 0;
            P2Pos = 0;
            LastRoll = 0;
            LastEvent = string.Empty;
            ExtraTurn = false;

            foreach (var key in _scores.Keys.ToList())
            {
                _scores[key] = 0;
            }

            SyncBoardGrid(board);
        }

        public IPiece GetPiece(IPlayer player)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            return PlayerPieces[player];
        }

        public int GetScore(IPlayer player)
        {
            if (player != null && _scores.TryGetValue(player, out int score))
            {
                return score;
            }
            return 0;
        }

        public void SetScore(IPlayer player, int score)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            _scores[player] = score;
            if (ReferenceEquals(player, _p1)) P1Pos = score;
            else if (ReferenceEquals(player, _p2)) P2Pos = score;
        }

        public bool IsValidMove(IBoard board, ILocation location)
        {
            if (board == null || location == null) return false;
            if (P1Pos >= WinningSquare || P2Pos >= WinningSquare) return false;
            return board.CheckBounds(location.X, location.Y);
        }

        public bool IsValidMove(IBoard board, IPlayer player, IMove move)
        {
            if (player == null || !PlayerPieces.ContainsKey(player)) return false;
            return move is ILocation loc && IsValidMove(board, loc);
        }

        public IReadOnlyList<IMove> GetLegalMoves(IBoard board, IPlayer player)
        {
            if (board == null || player == null || P1Pos >= WinningSquare || P2Pos >= WinningSquare)
            {
                return Array.Empty<IMove>();
            }
            return new IMove[] { new Location(0, 0) };
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location)
        {
            return ApplyMove(board, player, (IMove)location);
        }

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (!IsValidMove(board, player, move))
            {
                return false;
            }

            int roll = _rng.Next(1, 7);
            ApplyRoll(board, player, roll);
            return true;
        }

        /// <summary>
        /// Applies an explicit die roll (1-6) for the given player. Exposed for deterministic testing.
        /// </summary>
        public void ApplyRoll(IBoard board, IPlayer player, int roll)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (player == null || !PlayerPieces.ContainsKey(player)) throw new ArgumentException("Unknown player.", nameof(player));
            if (roll < 1 || roll > 6) throw new ArgumentOutOfRangeException(nameof(roll));

            bool isP1 = ReferenceEquals(player, _p1);
            int currentPos = isP1 ? P1Pos : P2Pos;
            int target = currentPos + roll;
            string evt = $"Rolled {roll}";

            if (target > WinningSquare)
            {
                if (Variant == "bounce")
                {
                    target = WinningSquare - (target - WinningSquare);
                    evt = $"Rolled {roll} -> bounced back to {target}";
                }
                else
                {
                    target = currentPos;
                    evt = $"Rolled {roll} -> stayed at {currentPos} (need exact {WinningSquare - currentPos})";
                }
            }
            else
            {
                evt = $"Rolled {roll} -> moved to {target}";
            }

            if (Ladders.TryGetValue(target, out int ladderTop))
            {
                evt = $"Rolled {roll} -> climbed ladder {target} to {ladderTop}!";
                target = ladderTop;
            }
            else if (Snakes.TryGetValue(target, out int snakeTail))
            {
                evt = $"Rolled {roll} -> slid down snake {target} to {snakeTail}!";
                target = snakeTail;
            }

            if (isP1) P1Pos = target;
            else P2Pos = target;

            _scores[player] = target;
            LastRoll = roll;
            LastEvent = evt;
            ExtraTurn = Variant == "roll6" && roll == 6 && target < WinningSquare;

            SyncBoardGrid(board);
        }

        public bool ShouldKeepTurn(IBoard board, IPlayer activePlayer, IPlayer nextPlayer, out string turnMessage)
        {
            if (ExtraTurn)
            {
                turnMessage = "Rolled 6 — extra turn!";
                return true;
            }
            turnMessage = null;
            return false;
        }

        public string GetLastMoveText(IPlayer player)
        {
            string name = player?.Name ?? "Player";
            return string.IsNullOrEmpty(LastEvent) ? $"{name} rolled" : $"{name}: {LastEvent}";
        }

        public (int? X, int? Y) GetLastMoveCoords(IPlayer player)
        {
            int pos = ReferenceEquals(player, _p1) ? P1Pos : P2Pos;
            if (pos < 1 || pos > WinningSquare) return (null, null);
            var (x, y) = SquareToCoords(pos);
            return (x, y);
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            if (players == null) yield break;
            foreach (var p in players)
            {
                if (ReferenceEquals(p, _p1) && P1Pos >= WinningSquare) yield return p;
                else if (ReferenceEquals(p, _p2) && P2Pos >= WinningSquare) yield return p;
            }
        }

        public Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players)
        {
            return new Dictionary<string, string>
            {
                ["P1Pos"] = P1Pos.ToString(),
                ["P2Pos"] = P2Pos.ToString(),
                ["LastRoll"] = LastRoll.ToString(),
                ["LastEvent"] = LastEvent ?? string.Empty,
                ["ExtraTurn"] = ExtraTurn ? "1" : "0"
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("P1Pos", out var p1Str) && int.TryParse(p1Str, out int p1)) P1Pos = p1;
            if (state.TryGetValue("P2Pos", out var p2Str) && int.TryParse(p2Str, out int p2)) P2Pos = p2;
            if (state.TryGetValue("LastRoll", out var lrStr) && int.TryParse(lrStr, out int lr)) LastRoll = lr;
            if (state.TryGetValue("LastEvent", out var le)) LastEvent = le ?? string.Empty;
            if (state.TryGetValue("ExtraTurn", out var et)) ExtraTurn = et == "1";

            if (_p1 != null) _scores[_p1] = P1Pos;
            if (_p2 != null) _scores[_p2] = P2Pos;
        }

        private void SyncBoardGrid(IBoard board)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    board.PieceAt(x, y, BlankPiece.Blank);
                }
            }

            if (P1Pos >= 1 && P1Pos <= WinningSquare && P1Pos == P2Pos)
            {
                var (x, y) = SquareToCoords(P1Pos);
                board.PieceAt(x, y, new Piece("P12"));
                return;
            }

            if (P1Pos >= 1 && P1Pos <= WinningSquare)
            {
                var (x, y) = SquareToCoords(P1Pos);
                board.PieceAt(x, y, new Piece("P1"));
            }

            if (P2Pos >= 1 && P2Pos <= WinningSquare)
            {
                var (x, y) = SquareToCoords(P2Pos);
                board.PieceAt(x, y, new Piece("P2"));
            }
        }
    }
}
