namespace BoardGame.Addon.CardGames.Implementations.Klondike
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// Klondike Solitaire engine supporting Draw-1 and Draw-3 variants,
    /// deterministic daily deals, scoring, and undo/replay state export.
    /// </summary>
    public class KlondikeLogic :
        IMoveGameLogic,
        IScoredGameLogic,
        IGameViewStateProvider,
        ICustomStateGameLogic,
        IPostMoveInfoProvider
    {
        private readonly List<string> _stock = new();
        private readonly List<string> _waste = new();
        private readonly List<string>[] _foundations = { new(), new(), new(), new() };
        private readonly List<string>[] _tableau = { new(), new(), new(), new(), new(), new(), new() };
        private readonly int? _seed;
        private int _score;
        private string _lastMoveMessage = string.Empty;
        private IPlayer[] _players = Array.Empty<IPlayer>();

        public KlondikeLogic(int? seed = null, int drawCount = 1)
        {
            _seed = seed;
            DrawCount = drawCount == 3 ? 3 : 1;
        }

        public static KlondikeLogic CreateDaily(int drawCount = 1)
        {
            string dateKey = DateTime.UtcNow.ToString("yyyy-MM-dd") + $"-klondike-{drawCount}";
            return new KlondikeLogic(CardDeck.HashDailySeed(dateKey), drawCount);
        }

        public int DrawCount { get; }
        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();
        public IReadOnlyList<string> Stock => _stock;
        public IReadOnlyList<string> Waste => _waste;
        public IReadOnlyList<string>[] Foundations => _foundations;
        public IReadOnlyList<string>[] Tableau => _tableau;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 1)
                throw new ArgumentException("Klondike requires at least 1 player.", nameof(players));
            _players = list.ToArray();
            PlayerPieces = new Dictionary<IPlayer, IPiece> { [_players[0]] = WhitePiece.White };
        }

        public IPiece GetPiece(IPlayer player) => WhitePiece.White;

        public void InitializeBoard(IBoard board)
        {
            _stock.Clear();
            _waste.Clear();
            foreach (var f in _foundations) f.Clear();
            foreach (var t in _tableau) t.Clear();
            _score = 0;
            _lastMoveMessage = string.Empty;

            var deck = CardDeck.CreateShuffledDeck(_seed, faceUp: false);
            int idx = 0;
            for (int col = 0; col < 7; col++)
            {
                for (int row = 0; row <= col; row++)
                {
                    bool up = row == col;
                    _tableau[col].Add(CardDeck.WithFaceUp(deck[idx++], up));
                }
            }
            while (idx < deck.Count)
            {
                _stock.Add(CardDeck.WithFaceUp(deck[idx++], false));
            }

            SyncBoardGrid(board);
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
                if (!TryGetMovingCards(pm.FromX, pm.FromY, out var cards) || cards.Count == 0)
                    return false;

                string lead = cards[0];

                // Move to foundation (toX == 2)
                if (pm.ToX == 2)
                {
                    if (cards.Count != 1) return false;
                    int fIdx = pm.ToY >= 0 && pm.ToY < 4 ? pm.ToY : CardDeck.GetSuitIndex(lead);
                    if (fIdx < 0 || fIdx >= 4) return false;
                    var fPile = _foundations[fIdx];
                    if (fPile.Count == 0)
                    {
                        return CardDeck.GetRank(lead) == 1 && CardDeck.GetSuitIndex(lead) == fIdx;
                    }
                    string top = fPile[^1];
                    return CardDeck.GetSuit(lead) == CardDeck.GetSuit(top) && CardDeck.GetRank(lead) == CardDeck.GetRank(top) + 1;
                }

                // Move to tableau (toX in 3..9)
                if (pm.ToX >= 3 && pm.ToX <= 9)
                {
                    int destCol = pm.ToX - 3;
                    if (pm.FromX == pm.ToX) return false;
                    var destPile = _tableau[destCol];
                    if (destPile.Count == 0)
                    {
                        return CardDeck.GetRank(lead) == 13; // King on empty column
                    }
                    string top = destPile[^1];
                    return CardDeck.IsFaceUp(top)
                        && CardDeck.IsRed(lead) != CardDeck.IsRed(top)
                        && CardDeck.GetRank(lead) == CardDeck.GetRank(top) - 1;
                }

                return false;
            }
            if (move is Location)
            {
                return _stock.Count > 0 || _waste.Count > 0;
            }
            return false;
        }

        private bool TryGetMovingCards(int fromX, int fromY, out List<string> cards)
        {
            cards = null;
            if (fromX == 1)
            {
                if (_waste.Count == 0) return false;
                cards = new List<string> { _waste[^1] };
                return true;
            }
            if (fromX == 2)
            {
                if (fromY < 0 || fromY >= 4 || _foundations[fromY].Count == 0) return false;
                cards = new List<string> { _foundations[fromY][^1] };
                return true;
            }
            if (fromX >= 3 && fromX <= 9)
            {
                var col = _tableau[fromX - 3];
                if (fromY < 0 || fromY >= col.Count) return false;
                if (!CardDeck.IsFaceUp(col[fromY])) return false;
                cards = col.Skip(fromY).ToList();
                return true;
            }
            return false;
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (!IsValidMove(board, player, move))
                return false;

            if (move is not PieceMove && move is Location)
            {
                if (_stock.Count > 0)
                {
                    int take = Math.Min(DrawCount, _stock.Count);
                    for (int i = 0; i < take; i++)
                    {
                        var c = _stock[^1];
                        _stock.RemoveAt(_stock.Count - 1);
                        _waste.Add(CardDeck.WithFaceUp(c, true));
                    }
                    _lastMoveMessage = $"{player.Name} drew {take} card{(take > 1 ? "s" : "")}";
                }
                else
                {
                    while (_waste.Count > 0)
                    {
                        var c = _waste[^1];
                        _waste.RemoveAt(_waste.Count - 1);
                        _stock.Add(CardDeck.WithFaceUp(c, false));
                    }
                    if (DrawCount == 1) _score = Math.Max(0, _score - 20);
                    _lastMoveMessage = $"{player.Name} recycled waste to stock";
                }
                SyncBoardGrid(board);
                return true;
            }

            var pm = (PieceMove)move;
            TryGetMovingCards(pm.FromX, pm.FromY, out var cards);

            // Remove from source
            if (pm.FromX == 1)
            {
                _waste.RemoveAt(_waste.Count - 1);
            }
            else if (pm.FromX == 2)
            {
                _foundations[pm.FromY].RemoveAt(_foundations[pm.FromY].Count - 1);
                _score = Math.Max(0, _score - 15);
            }
            else if (pm.FromX >= 3 && pm.FromX <= 9)
            {
                var src = _tableau[pm.FromX - 3];
                src.RemoveRange(pm.FromY, src.Count - pm.FromY);
                if (src.Count > 0 && !CardDeck.IsFaceUp(src[^1]))
                {
                    src[^1] = CardDeck.WithFaceUp(src[^1], true);
                    _score += 5;
                }
            }

            // Add to destination
            if (pm.ToX == 2)
            {
                int fIdx = pm.ToY >= 0 && pm.ToY < 4 ? pm.ToY : CardDeck.GetSuitIndex(cards[0]);
                _foundations[fIdx].Add(cards[0]);
                _score += 10;
                _lastMoveMessage = $"{player.Name} moved {cards[0][..3]} to foundation";
            }
            else
            {
                _tableau[pm.ToX - 3].AddRange(cards);
                if (pm.FromX == 1) _score += 5;
                _lastMoveMessage = $"{player.Name} moved {cards[0][..3]} to column {pm.ToX - 2}";
            }

            SyncBoardGrid(board);
            return true;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (_foundations.All(f => f.Count == 13) && list.Count >= 1)
            {
                return new[] { list[0] };
            }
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
                ["waste"] = JsonSerializer.Serialize(_waste),
                ["foundations"] = JsonSerializer.Serialize(_foundations),
                ["tableau"] = JsonSerializer.Serialize(_tableau),
                ["score"] = _score.ToString(),
                ["drawCount"] = DrawCount.ToString()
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
            if (state.TryGetValue("waste", out var wJson))
            {
                _waste.Clear();
                _waste.AddRange(JsonSerializer.Deserialize<List<string>>(wJson) ?? new List<string>());
            }
            if (state.TryGetValue("foundations", out var fJson))
            {
                var arr = JsonSerializer.Deserialize<List<string>[]>(fJson);
                if (arr is { Length: 4 })
                {
                    for (int i = 0; i < 4; i++) { _foundations[i].Clear(); _foundations[i].AddRange(arr[i]); }
                }
            }
            if (state.TryGetValue("tableau", out var tJson))
            {
                var arr = JsonSerializer.Deserialize<List<string>[]>(tJson);
                if (arr is { Length: 7 })
                {
                    for (int i = 0; i < 7; i++) { _tableau[i].Clear(); _tableau[i].AddRange(arr[i]); }
                }
            }
            if (state.TryGetValue("score", out var scStr) && int.TryParse(scStr, out int sc)) _score = sc;
        }

        private void SyncBoardGrid(IBoard board)
        {
            for (int x = 0; x < Math.Min(7, board.Width); x++)
            {
                var col = _tableau[x];
                board.PieceAt(x, 0, col.Count > 0 ? new Piece(col[^1]) : BlankPiece.Blank);
            }
        }
    }
}
