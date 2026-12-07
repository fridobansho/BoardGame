namespace BoardGame.Addon.CardGames.Implementations.FreeCell
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// FreeCell Solitaire engine with 4 free cells, 4 foundations, 8 tableau columns,
    /// supermove capacity validation, deterministic daily deals, and scoring.
    /// </summary>
    public class FreeCellLogic :
        IMoveGameLogic,
        IScoredGameLogic,
        IGameViewStateProvider,
        ICustomStateGameLogic,
        IPostMoveInfoProvider
    {
        private readonly string[] _freeCells = { "", "", "", "" };
        private readonly List<string>[] _foundations = { new(), new(), new(), new() };
        private readonly List<string>[] _tableau = { new(), new(), new(), new(), new(), new(), new(), new() };
        private readonly int? _seed;
        private int _score;
        private string _lastMoveMessage = string.Empty;
        private IPlayer[] _players = Array.Empty<IPlayer>();

        public FreeCellLogic(int? seed = null)
        {
            _seed = seed;
        }

        public static FreeCellLogic CreateDaily()
        {
            return new FreeCellLogic(CardDeck.HashDailySeed(DateTime.UtcNow.ToString("yyyy-MM-dd") + "-freecell"));
        }

        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();
        public IReadOnlyList<string> FreeCells => _freeCells;
        public IReadOnlyList<string>[] Foundations => _foundations;
        public IReadOnlyList<string>[] Tableau => _tableau;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 1)
                throw new ArgumentException("FreeCell requires at least 1 player.", nameof(players));
            _players = list.ToArray();
            PlayerPieces = new Dictionary<IPlayer, IPiece> { [_players[0]] = WhitePiece.White };
        }

        public IPiece GetPiece(IPlayer player) => WhitePiece.White;

        public void InitializeBoard(IBoard board)
        {
            Array.Fill(_freeCells, "");
            foreach (var f in _foundations) f.Clear();
            foreach (var t in _tableau) t.Clear();
            _score = 0;
            _lastMoveMessage = string.Empty;

            var deck = CardDeck.CreateShuffledDeck(_seed, faceUp: true);
            for (int i = 0; i < deck.Count; i++)
            {
                _tableau[i % 8].Add(deck[i]);
            }
            SyncBoardGrid(board);
        }

        private int GetMaxSupermove(bool destIsEmptyCol)
        {
            int emptyFree = _freeCells.Count(string.IsNullOrEmpty);
            int emptyCols = _tableau.Count(c => c.Count == 0);
            if (destIsEmptyCol && emptyCols > 0) emptyCols--;
            return (1 + emptyFree) * (1 << Math.Min(emptyCols, 6));
        }

        private bool IsValidTableauRun(List<string> col, int startIdx)
        {
            for (int i = startIdx; i < col.Count - 1; i++)
            {
                if (CardDeck.IsRed(col[i]) == CardDeck.IsRed(col[i + 1])) return false;
                if (CardDeck.GetRank(col[i]) != CardDeck.GetRank(col[i + 1]) + 1) return false;
            }
            return true;
        }

        private bool TryGetMovingCards(int fromX, int fromY, out List<string> cards)
        {
            cards = null;
            if (fromX == 1)
            {
                if (fromY < 0 || fromY >= 4 || string.IsNullOrEmpty(_freeCells[fromY])) return false;
                cards = new List<string> { _freeCells[fromY] };
                return true;
            }
            if (fromX >= 3 && fromX <= 10)
            {
                var col = _tableau[fromX - 3];
                if (fromY < 0 || fromY >= col.Count) return false;
                if (!IsValidTableauRun(col, fromY)) return false;
                cards = col.Skip(fromY).ToList();
                return true;
            }
            return false;
        }

        public bool IsValidMove(IBoard board, ILocation location)
        {
            var p = _players.Length > 0 ? _players[0] : null;
            return p != null && IsValidMove(board, p, location);
        }

        public bool IsValidMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is not PieceMove pm) return false;
            if (!TryGetMovingCards(pm.FromX, pm.FromY, out var cards) || cards.Count == 0) return false;

            string lead = cards[0];

            // To FreeCell (toX == 1)
            if (pm.ToX == 1)
            {
                return cards.Count == 1 && pm.ToY >= 0 && pm.ToY < 4 && string.IsNullOrEmpty(_freeCells[pm.ToY]);
            }

            // To Foundation (toX == 2)
            if (pm.ToX == 2)
            {
                if (cards.Count != 1) return false;
                int fIdx = pm.ToY >= 0 && pm.ToY < 4 ? pm.ToY : CardDeck.GetSuitIndex(lead);
                if (fIdx < 0 || fIdx >= 4) return false;
                var fPile = _foundations[fIdx];
                if (fPile.Count == 0) return CardDeck.GetRank(lead) == 1 && CardDeck.GetSuitIndex(lead) == fIdx;
                string top = fPile[^1];
                return CardDeck.GetSuit(lead) == CardDeck.GetSuit(top) && CardDeck.GetRank(lead) == CardDeck.GetRank(top) + 1;
            }

            // To Tableau (toX in 3..10)
            if (pm.ToX >= 3 && pm.ToX <= 10 && pm.FromX != pm.ToX)
            {
                var dest = _tableau[pm.ToX - 3];
                if (cards.Count > GetMaxSupermove(dest.Count == 0)) return false;
                if (dest.Count == 0) return true;
                string top = dest[^1];
                return CardDeck.IsRed(lead) != CardDeck.IsRed(top) && CardDeck.GetRank(lead) == CardDeck.GetRank(top) - 1;
            }

            return false;
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is not PieceMove pm || !IsValidMove(board, player, pm))
                return false;

            TryGetMovingCards(pm.FromX, pm.FromY, out var cards);

            if (pm.FromX == 1)
            {
                _freeCells[pm.FromY] = "";
            }
            else
            {
                var src = _tableau[pm.FromX - 3];
                src.RemoveRange(pm.FromY, src.Count - pm.FromY);
            }

            if (pm.ToX == 1)
            {
                _freeCells[pm.ToY] = cards[0];
                _lastMoveMessage = $"{player.Name} parked {cards[0][..3]} in free cell";
            }
            else if (pm.ToX == 2)
            {
                int fIdx = pm.ToY >= 0 && pm.ToY < 4 ? pm.ToY : CardDeck.GetSuitIndex(cards[0]);
                _foundations[fIdx].Add(cards[0]);
                _score += 10;
                _lastMoveMessage = $"{player.Name} moved {cards[0][..3]} to foundation";
            }
            else
            {
                _tableau[pm.ToX - 3].AddRange(cards);
                _lastMoveMessage = $"{player.Name} moved {cards[0][..3]} to column {pm.ToX - 2}";
            }

            SyncBoardGrid(board);
            return true;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (_foundations.All(f => f.Count == 13) && list.Count >= 1)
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
                ["freeCells"] = JsonSerializer.Serialize(_freeCells),
                ["foundations"] = JsonSerializer.Serialize(_foundations),
                ["tableau"] = JsonSerializer.Serialize(_tableau),
                ["score"] = _score.ToString()
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("freeCells", out var fcJson))
            {
                var arr = JsonSerializer.Deserialize<string[]>(fcJson);
                if (arr is { Length: 4 }) Array.Copy(arr, _freeCells, 4);
            }
            if (state.TryGetValue("foundations", out var fJson))
            {
                var arr = JsonSerializer.Deserialize<List<string>[]>(fJson);
                if (arr is { Length: 4 })
                    for (int i = 0; i < 4; i++) { _foundations[i].Clear(); _foundations[i].AddRange(arr[i]); }
            }
            if (state.TryGetValue("tableau", out var tJson))
            {
                var arr = JsonSerializer.Deserialize<List<string>[]>(tJson);
                if (arr is { Length: 8 })
                    for (int i = 0; i < 8; i++) { _tableau[i].Clear(); _tableau[i].AddRange(arr[i]); }
            }
            if (state.TryGetValue("score", out var scStr) && int.TryParse(scStr, out int sc)) _score = sc;
        }

        private void SyncBoardGrid(IBoard board)
        {
            for (int x = 0; x < Math.Min(8, board.Width); x++)
            {
                var col = _tableau[x];
                board.PieceAt(x, 0, col.Count > 0 ? new Piece(col[^1]) : BlankPiece.Blank);
            }
        }
    }
}
