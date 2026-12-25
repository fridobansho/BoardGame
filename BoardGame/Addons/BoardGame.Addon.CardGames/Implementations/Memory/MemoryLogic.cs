namespace BoardGame.Addon.CardGames.Implementations.Memory
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// Memory / Concentration pair-matching game supporting Head-to-Head and Solo modes,
    /// extra turn on match, redacted face-down cards, and Smart AI memory.
    /// </summary>
    public class MemoryLogic :
        IMoveGameLogic,
        ILegalMoveProvider,
        ITurnFlowGameLogic,
        IScoredGameLogic,
        IGameViewStateProvider,
        ICustomStateGameLogic,
        IPostMoveInfoProvider
    {
        private string[] _hiddenCards = Array.Empty<string>();
        private bool[] _matched = Array.Empty<bool>();
        private int _firstPick = -1;
        private int _secondPick = -1;
        private int _lastX = -1;
        private int _lastY = -1;
        private readonly int[] _scores = new int[2];
        private bool _keepTurn;
        private string _lastMoveMessage = string.Empty;
        private readonly int? _seed;
        private IPlayer[] _players = Array.Empty<IPlayer>();

        public MemoryLogic(int? seed = null)
        {
            _seed = seed;
        }

        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();
        public int FirstPick => _firstPick;
        public bool[] Matched => _matched;
        public string[] HiddenCards => _hiddenCards;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 1)
                throw new ArgumentException("Memory requires at least 1 player.", nameof(players));
            _players = list.ToArray();
            var map = new Dictionary<IPlayer, IPiece> { [_players[0]] = WhitePiece.White };
            if (_players.Length > 1) map[_players[1]] = BlackPiece.Black;
            PlayerPieces = map;
        }

        public IPiece GetPiece(IPlayer player) =>
            PlayerPieces.TryGetValue(player, out var piece) ? piece : WhitePiece.White;

        public void InitializeBoard(IBoard board)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            int total = board.Width * board.Height;
            if (total < 2 || total % 2 != 0)
                throw new ArgumentException("Memory board must have an even number of cells (>= 2).", nameof(board));
            int pairs = total / 2;
            var deck = CardDeck.CreateShuffledDeck(_seed, faceUp: true).Take(pairs).ToList();
            var pool = new List<string>(total);
            foreach (var c in deck)
            {
                pool.Add(c);
                pool.Add(c);
            }
            var rng = _seed.HasValue ? new Random(_seed.Value) : new Random();
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            _hiddenCards = pool.ToArray();
            _matched = new bool[total];
            _firstPick = -1;
            _secondPick = -1;
            _lastX = -1;
            _lastY = -1;
            _scores[0] = 0;
            _scores[1] = 0;
            _keepTurn = false;
            _lastMoveMessage = string.Empty;

            SyncBoardGrid(board);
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
                    int idx = y * board.Width + x;
                    if (!_matched[idx] && idx != _firstPick)
                    {
                        moves.Add(new Location(x, y));
                    }
                }
            }
            return moves;
        }

        public bool IsValidMove(IBoard board, ILocation location)
        {
            if (location == null) return false;
            if (location.X < 0 || location.X >= board.Width || location.Y < 0 || location.Y >= board.Height) return false;
            int idx = location.Y * board.Width + location.X;
            return idx >= 0 && idx < _matched.Length && !_matched[idx] && idx != _firstPick;
        }

        public bool IsValidMove(IBoard board, IPlayer player, IMove move) => move is ILocation loc && IsValidMove(board, loc);

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is not ILocation loc || !IsValidMove(board, player, loc))
                return false;

            int idx = loc.Y * board.Width + loc.X;
            int pIdx = GetPlayerIndex(player);
            _lastX = loc.X;
            _lastY = loc.Y;

            if (_firstPick == -1)
            {
                _secondPick = -1;
                _firstPick = idx;
                _keepTurn = true;
                _lastMoveMessage = $"{player.Name} flipped {_hiddenCards[idx][..3]}";
            }
            else
            {
                _secondPick = idx;
                if (_hiddenCards[_firstPick] == _hiddenCards[_secondPick])
                {
                    _matched[_firstPick] = true;
                    _matched[_secondPick] = true;
                    _scores[pIdx]++;
                    _firstPick = -1;
                    _secondPick = -1;
                    _keepTurn = true;
                    _lastMoveMessage = $"{player.Name} matched a pair ({_hiddenCards[idx][..3]})!";
                }
                else
                {
                    _lastMoveMessage = $"{player.Name} flipped {_hiddenCards[_firstPick][..3]} & {_hiddenCards[_secondPick][..3]} (no match)";
                    _firstPick = -1;
                    _secondPick = -1;
                    _keepTurn = false;
                }
            }

            SyncBoardGrid(board);
            return true;
        }

        public bool ShouldKeepTurn(IBoard board, IPlayer activePlayer, IPlayer nextPlayer, out string turnMessage)
        {
            if (_matched.Length == 0 || _matched.All(m => m))
            {
                turnMessage = string.Empty;
                return false;
            }
            turnMessage = _keepTurn ? $"{activePlayer.Name} keeps turn!" : string.Empty;
            return _keepTurn;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (_matched.Length == 0 || !_matched.All(m => m)) return Array.Empty<IPlayer>();
            if (list.Count == 1) return new[] { list[0] };
            if (_scores[0] > _scores[1]) return new[] { list[0] };
            if (_scores[1] > _scores[0]) return new[] { list[1] };
            return new[] { list[0], list[1] };
        }

        public int GetScore(IPlayer player) => _scores[GetPlayerIndex(player)];
        public void SetScore(IPlayer player, int score) => _scores[GetPlayerIndex(player)] = score;
        public string GetLastMoveText(IPlayer player) => _lastMoveMessage;
        public (int? X, int? Y) GetLastMoveCoords(IPlayer player) => _lastX >= 0 ? (_lastX, _lastY) : (null, null);

        public GameViewState GetViewState(IBoard board, IReadOnlyList<IPlayer> players, int currentTurnIndex, int? viewerPlayerIndex)
        {
            // Never expose unflipped/hidden card identities to clients
            var state = ExportCustomState(players);
            state.Remove("hidden");
            return new GameViewState(ExtraState: state);
        }

        public Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players)
        {
            // Redact unmatched & unflipped cards in ExtraState
            var visible = new string[_hiddenCards.Length];
            for (int i = 0; i < _hiddenCards.Length; i++)
            {
                visible[i] = (_matched[i] || i == _firstPick || i == _secondPick) ? _hiddenCards[i] : "BACK";
            }
            return new Dictionary<string, string>
            {
                ["hidden"] = JsonSerializer.Serialize(_hiddenCards),
                ["visible"] = JsonSerializer.Serialize(visible),
                ["matched"] = JsonSerializer.Serialize(_matched),
                ["firstPick"] = _firstPick.ToString(),
                ["secondPick"] = _secondPick.ToString(),
                ["scores"] = JsonSerializer.Serialize(_scores),
                ["keepTurn"] = _keepTurn ? "1" : "0"
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("hidden", out var hJson)) _hiddenCards = JsonSerializer.Deserialize<string[]>(hJson) ?? _hiddenCards;
            if (state.TryGetValue("matched", out var mJson)) _matched = JsonSerializer.Deserialize<bool[]>(mJson) ?? _matched;
            if (state.TryGetValue("firstPick", out var fStr) && int.TryParse(fStr, out int fp)) _firstPick = fp;
            if (state.TryGetValue("secondPick", out var sStr) && int.TryParse(sStr, out int sp)) _secondPick = sp;
            if (state.TryGetValue("scores", out var scJson))
            {
                var arr = JsonSerializer.Deserialize<int[]>(scJson);
                if (arr is { Length: 2 }) Array.Copy(arr, _scores, 2);
            }
            if (state.TryGetValue("keepTurn", out var kt)) _keepTurn = kt == "1";
        }

        private void SyncBoardGrid(IBoard board)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    int idx = y * board.Width + x;
                    bool show = _matched[idx] || idx == _firstPick || idx == _secondPick;
                    board.PieceAt(x, y, show ? new Piece(_hiddenCards[idx]) : new Piece("?"));
                }
            }
        }
    }
}
