namespace BoardGame.Addon.CardGames.Implementations.Spider
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// Spider Solitaire engine supporting 1-suit, 2-suit, and 4-suit variants,
    /// deterministic daily deals, scoring, and undo/replay state export.
    /// </summary>
    public class SpiderLogic :
        IMoveGameLogic,
        IScoredGameLogic,
        IGameViewStateProvider,
        ICustomStateGameLogic,
        IPostMoveInfoProvider
    {
        private readonly List<string> _stock = new();
        private readonly List<string>[] _tableau = Enumerable.Range(0, 10).Select(_ => new List<string>()).ToArray();
        private readonly List<string> _completedSuits = new();
        private readonly int? _seed;
        private int _score = 500;
        private string _lastMoveMessage = string.Empty;
        private IPlayer[] _players = Array.Empty<IPlayer>();

        public SpiderLogic(int? seed = null, int suitCount = 1)
        {
            _seed = seed;
            SuitCount = suitCount is 2 or 4 ? suitCount : 1;
        }

        public static SpiderLogic CreateDaily(int suitCount = 1)
        {
            string dateKey = DateTime.UtcNow.ToString("yyyy-MM-dd") + $"-spider-{suitCount}";
            return new SpiderLogic(CardDeck.HashDailySeed(dateKey), suitCount);
        }

        public int SuitCount { get; }
        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();
        public IReadOnlyList<string> Stock => _stock;
        public IReadOnlyList<string>[] Tableau => _tableau;
        public IReadOnlyList<string> CompletedSuits => _completedSuits;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 1)
                throw new ArgumentException("Spider Solitaire requires at least 1 player.", nameof(players));
            _players = list.ToArray();
            PlayerPieces = new Dictionary<IPlayer, IPiece> { [_players[0]] = WhitePiece.White };
        }

        public IPiece GetPiece(IPlayer player) => WhitePiece.White;

        public void InitializeBoard(IBoard board)
        {
            _stock.Clear();
            _completedSuits.Clear();
            foreach (var col in _tableau) col.Clear();
            _score = 500;
            _lastMoveMessage = string.Empty;

            var deck = CreateSpiderDeck();
            int idx = 0;
            for (int col = 0; col < 10; col++)
            {
                int count = col < 4 ? 6 : 5;
                for (int row = 0; row < count; row++)
                {
                    bool up = row == count - 1;
                    _tableau[col].Add(CardDeck.WithFaceUp(deck[idx++], up));
                }
            }
            while (idx < deck.Count)
            {
                _stock.Add(CardDeck.WithFaceUp(deck[idx++], false));
            }

            SyncBoardGrid(board);
        }

        private List<string> CreateSpiderDeck()
        {
            var deck = new List<string>(104);
            int decksPerSuit = 8 / SuitCount;
            for (int s = 0; s < SuitCount; s++)
            {
                for (int d = 0; d < decksPerSuit; d++)
                {
                    for (int r = 1; r <= 13; r++)
                    {
                        deck.Add(CardDeck.EncodeCard(s, r, false));
                    }
                }
            }
            var rng = _seed.HasValue ? new Random(_seed.Value) : new Random();
            for (int i = deck.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }
            return deck;
        }

        public bool IsValidMove(IBoard board, ILocation location)
        {
            var p = _players.Length > 0 ? _players[0] : null;
            return p != null && IsValidMove(board, p, location);
        }

        public bool IsValidMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is PieceMove pm)
            {
                if (pm.FromX < 0 || pm.FromX >= 10 || pm.ToX < 0 || pm.ToX >= 10 || pm.FromX == pm.ToX)
                    return false;

                var src = _tableau[pm.FromX];
                if (pm.FromY < 0 || pm.FromY >= src.Count) return false;
                if (!IsMovableRun(src, pm.FromY)) return false;

                var dest = _tableau[pm.ToX];
                if (dest.Count == 0) return true;

                string lead = src[pm.FromY];
                string destTop = dest[^1];
                return CardDeck.IsFaceUp(destTop) && CardDeck.GetRank(lead) == CardDeck.GetRank(destTop) - 1;
            }
            if (move is Location)
            {
                if (_stock.Count < 10) return false;
                int totalCards = _tableau.Sum(c => c.Count);
                if (totalCards >= 10 && _tableau.Any(c => c.Count == 0)) return false;
                return true;
            }
            return false;
        }

        private static bool IsMovableRun(List<string> col, int startIdx)
        {
            if (!CardDeck.IsFaceUp(col[startIdx])) return false;
            char suit = CardDeck.GetSuit(col[startIdx]);
            int prevRank = CardDeck.GetRank(col[startIdx]);
            for (int i = startIdx + 1; i < col.Count; i++)
            {
                if (!CardDeck.IsFaceUp(col[i])) return false;
                if (CardDeck.GetSuit(col[i]) != suit) return false;
                int r = CardDeck.GetRank(col[i]);
                if (r != prevRank - 1) return false;
                prevRank = r;
            }
            return true;
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (!IsValidMove(board, player, move))
                return false;

            if (move is not PieceMove pm)
            {
                for (int col = 0; col < 10 && _stock.Count > 0; col++)
                {
                    var card = _stock[^1];
                    _stock.RemoveAt(_stock.Count - 1);
                    _tableau[col].Add(CardDeck.WithFaceUp(card, true));
                    CheckCompletedRun(col);
                }
                _score = Math.Max(0, _score - 1);
                _lastMoveMessage = $"{player.Name} dealt 10 cards from stock";
                SyncBoardGrid(board);
                return true;
            }
            var src = _tableau[pm.FromX];
            var cards = src.Skip(pm.FromY).ToList();
            src.RemoveRange(pm.FromY, src.Count - pm.FromY);
            if (src.Count > 0 && !CardDeck.IsFaceUp(src[^1]))
            {
                src[^1] = CardDeck.WithFaceUp(src[^1], true);
            }

            _tableau[pm.ToX].AddRange(cards);
            _score = Math.Max(0, _score - 1);
            _lastMoveMessage = $"{player.Name} moved {cards[0][..3]} to column {pm.ToX + 1}";

            if (CheckCompletedRun(pm.ToX))
            {
                _lastMoveMessage = $"{player.Name} completed a King-to-Ace run!";
            }

            SyncBoardGrid(board);
            return true;
        }

        private bool CheckCompletedRun(int colIdx)
        {
            var col = _tableau[colIdx];
            if (col.Count < 13) return false;
            int start = col.Count - 13;
            if (!CardDeck.IsFaceUp(col[start]) || CardDeck.GetRank(col[start]) != 13) return false;
            char suit = CardDeck.GetSuit(col[start]);
            for (int i = 0; i < 13; i++)
            {
                string c = col[start + i];
                if (!CardDeck.IsFaceUp(c) || CardDeck.GetSuit(c) != suit || CardDeck.GetRank(c) != 13 - i)
                    return false;
            }
            col.RemoveRange(start, 13);
            _completedSuits.Add(suit.ToString());
            _score += 100;
            if (col.Count > 0 && !CardDeck.IsFaceUp(col[^1]))
            {
                col[^1] = CardDeck.WithFaceUp(col[^1], true);
            }
            return true;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (_completedSuits.Count == 8 && list.Count >= 1)
                return new[] { list[0] };
            return Array.Empty<IPlayer>();
        }

        public int GetScore(IPlayer player) => _score;
        public void SetScore(IPlayer player, int score) => _score = score;

        public string GetLastMoveText(IPlayer player) => _lastMoveMessage;
        public (int? X, int? Y) GetLastMoveCoords(IPlayer player) => (null, null);

        public GameViewState GetViewState(IBoard board, IReadOnlyList<IPlayer> players, int currentTurnIndex, int? viewerPlayerIndex)
        {
            return new GameViewState(ExtraState: ExportCustomState(players));
        }

        public Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players)
        {
            return new Dictionary<string, string>
            {
                ["stock"] = JsonSerializer.Serialize(_stock),
                ["tableau"] = JsonSerializer.Serialize(_tableau),
                ["completedSuits"] = JsonSerializer.Serialize(_completedSuits),
                ["score"] = _score.ToString(),
                ["suitCount"] = SuitCount.ToString()
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("stock", out var sJson))
            {
                _stock.Clear();
                _stock.AddRange(JsonSerializer.Deserialize<List<string>>(sJson) ?? new List<string>());
            }
            if (state.TryGetValue("tableau", out var tJson))
            {
                var arr = JsonSerializer.Deserialize<List<string>[]>(tJson);
                if (arr is { Length: 10 })
                {
                    for (int i = 0; i < 10; i++) { _tableau[i].Clear(); _tableau[i].AddRange(arr[i]); }
                }
            }
            if (state.TryGetValue("completedSuits", out var cJson))
            {
                _completedSuits.Clear();
                _completedSuits.AddRange(JsonSerializer.Deserialize<List<string>>(cJson) ?? new List<string>());
            }
            if (state.TryGetValue("score", out var scStr) && int.TryParse(scStr, out int sc)) _score = sc;
        }

        private void SyncBoardGrid(IBoard board)
        {
            for (int x = 0; x < Math.Min(10, board.Width); x++)
            {
                var col = _tableau[x];
                board.PieceAt(x, 0, col.Count > 0 ? new Piece(col[^1]) : BlankPiece.Blank);
            }
        }
    }
}
