namespace BoardGame.Addon.Deduction.Implementations.Mastermind
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// Mastermind 4-peg code-breaking puzzle (6 colors, 10 guesses) with Solo and Daily Puzzle support.
    /// </summary>
    public class MastermindLogic :
        IMoveGameLogic,
        IScoredGameLogic,
        ITerminalStateGameLogic,
        IGameViewStateProvider,
        ICustomStateGameLogic,
        IPostMoveInfoProvider
    {
        public const int CodeLength = 4;
        public const int MaxGuesses = 10;
        public static readonly char[] Colors = { 'R', 'G', 'B', 'Y', 'O', 'P' };

        private string _secret = "RGBY";
        private int _currentRow;
        private bool _solved;
        private readonly List<int[]> _feedback = new(); // [exact, colorOnly] per row
        private readonly int? _seed;
        private string _lastMoveMessage = string.Empty;
        private IPlayer[] _players = Array.Empty<IPlayer>();

        public MastermindLogic(int? seed = null)
        {
            _seed = seed;
        }

        public static MastermindLogic CreateDaily()
        {
            string dateKey = DateTime.UtcNow.ToString("yyyy-MM-dd") + "-mastermind";
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in dateKey) { h ^= c; h *= 16777619; }
                return new MastermindLogic((int)(h & 0x7FFFFFFF));
            }
        }

        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();
        public int CurrentRow => _currentRow;
        public bool IsSolved => _solved;
        public IReadOnlyList<int[]> Feedback => _feedback;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 1)
                throw new ArgumentException("Mastermind requires at least 1 player.", nameof(players));
            _players = list.ToArray();
            PlayerPieces = new Dictionary<IPlayer, IPiece> { [_players[0]] = WhitePiece.White };
        }

        public IPiece GetPiece(IPlayer player) => WhitePiece.White;

        public void InitializeBoard(IBoard board)
        {
            var rng = _seed.HasValue ? new Random(_seed.Value) : new Random();
            var chars = new char[CodeLength];
            for (int i = 0; i < CodeLength; i++) chars[i] = Colors[rng.Next(Colors.Length)];
            _secret = new string(chars);
            _currentRow = 0;
            _solved = false;
            _feedback.Clear();
            _lastMoveMessage = string.Empty;

            for (int y = 0; y < board.Height; y++)
                for (int x = 0; x < board.Width; x++)
                    board.PieceAt(x, y, BlankPiece.Blank);
        }

        public bool IsValidMove(IBoard board, ILocation location) => false;

        public bool IsValidMove(IBoard board, IPlayer player, IMove move)
        {
            if (_solved || _currentRow >= MaxGuesses) return false;
            if (move is not WordMove wm || wm.Placements.Count != CodeLength) return false;

            var ordered = wm.Placements.OrderBy(p => p.X).ToList();
            for (int i = 0; i < CodeLength; i++)
            {
                if (ordered[i].X != i || ordered[i].Y != _currentRow) return false;
                if (!Colors.Contains(char.ToUpperInvariant(ordered[i].Letter))) return false;
            }
            return true;
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is not WordMove wm || !IsValidMove(board, player, wm))
                return false;

            var ordered = wm.Placements.OrderBy(p => p.X).ToList();
            var guess = new char[CodeLength];
            for (int i = 0; i < CodeLength; i++)
            {
                char ch = char.ToUpperInvariant(ordered[i].Letter);
                guess[i] = ch;
                board.PieceAt(i, _currentRow, new Piece(ch.ToString()));
            }

            int exact = 0;
            var secRem = new Dictionary<char, int>();
            var gRem = new Dictionary<char, int>();
            for (int i = 0; i < CodeLength; i++)
            {
                if (guess[i] == _secret[i])
                {
                    exact++;
                }
                else
                {
                    secRem[_secret[i]] = secRem.GetValueOrDefault(_secret[i]) + 1;
                    gRem[guess[i]] = gRem.GetValueOrDefault(guess[i]) + 1;
                }
            }
            int colorOnly = 0;
            foreach (var kv in gRem)
            {
                colorOnly += Math.Min(kv.Value, secRem.GetValueOrDefault(kv.Key));
            }

            _feedback.Add(new[] { exact, colorOnly });
            _solved = exact == CodeLength;
            _currentRow++;
            _lastMoveMessage = $"{player.Name} guessed {new string(guess)} → {exact} exact, {colorOnly} color";
            return true;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (_solved && list.Count >= 1) return new[] { list[0] };
            if (_currentRow >= MaxGuesses && list.Count >= 2) return new[] { list[0], list[1] };
            return Array.Empty<IPlayer>();
        }

        public bool TryGetTerminalState(IBoard board, IEnumerable<IPlayer> players, out GameTerminalOutcome outcome)
        {
            if (!_solved && _currentRow >= MaxGuesses)
            {
                outcome = new GameTerminalOutcome(
                    IsDraw: true,
                    Message: $"Out of guesses! Secret code was {_secret}.",
                    PrecedesWinCheck: true);
                return true;
            }
            outcome = default;
            return false;
        }

        public int GetScore(IPlayer player) => _solved ? Math.Max(100, 1000 - (_currentRow - 1) * 90) : 0;
        public void SetScore(IPlayer player, int score) { }
        public string GetLastMoveText(IPlayer player) => _lastMoveMessage;
        public (int? X, int? Y) GetLastMoveCoords(IPlayer player) => (null, null);

        public GameViewState GetViewState(IBoard board, IReadOnlyList<IPlayer> players, int currentTurnIndex, int? viewerPlayerIndex)
        {
            bool reveal = _solved || _currentRow >= MaxGuesses;
            var extra = new Dictionary<string, string>
            {
                ["feedback"] = JsonSerializer.Serialize(_feedback),
                ["currentRow"] = _currentRow.ToString(),
                ["solved"] = _solved ? "1" : "0",
                ["secret"] = reveal ? _secret : ""
            };
            return new GameViewState(ExtraState: extra);
        }

        public Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players)
        {
            return new Dictionary<string, string>
            {
                ["secret"] = _secret,
                ["currentRow"] = _currentRow.ToString(),
                ["solved"] = _solved ? "1" : "0",
                ["feedback"] = JsonSerializer.Serialize(_feedback)
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("secret", out var sec) && sec.Length == CodeLength) _secret = sec;
            if (state.TryGetValue("currentRow", out var cr) && int.TryParse(cr, out int r)) _currentRow = r;
            if (state.TryGetValue("solved", out var slv)) _solved = slv == "1";
            if (state.TryGetValue("feedback", out var fbJson))
            {
                var fb = JsonSerializer.Deserialize<List<int[]>>(fbJson);
                if (fb != null) { _feedback.Clear(); _feedback.AddRange(fb); }
            }
        }
    }
}
