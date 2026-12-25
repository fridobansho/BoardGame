namespace BoardGame.Addon.RaceDice.Implementations.Backgammon
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    /// <summary>
    /// Full 24-point Backgammon rules engine with bar re-entry, hitting blots,
    /// doubles (4 submoves), bearing off, and turn-flow support.
    /// </summary>
    public class BackgammonLogic :
        IMoveGameLogic,
        ILegalMoveProvider,
        ITurnFlowGameLogic,
        IGameViewStateProvider,
        ICustomStateGameLogic,
        IPostMoveInfoProvider
    {
        public const int PointCount = 24;

        private readonly int[] _points = new int[PointCount]; // >0 = P1 (White), <0 = P2 (Black)
        private readonly int[] _bar = new int[2];
        private readonly int[] _off = new int[2];
        private int[] _dice = new int[2];
        private readonly List<int> _remainingDice = new();
        private readonly Random _rng;
        private IPlayer[] _players = Array.Empty<IPlayer>();
        private int _currentTurnPlayerIndex;
        private string _lastMoveMessage = string.Empty;
        private int _lastMoveX = -1;
        private int _lastMoveY = -1;

        public BackgammonLogic(int? seed = null)
        {
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        public IDictionary<IPlayer, IPiece> PlayerPieces { get; private set; } = new Dictionary<IPlayer, IPiece>();

        public IReadOnlyList<int> Points => _points;
        public IReadOnlyList<int> Bar => _bar;
        public IReadOnlyList<int> BorneOff => _off;
        public IReadOnlyList<int> Dice => _dice;
        public IReadOnlyList<int> RemainingDice => _remainingDice;

        public void MapPieces(IEnumerable<IPlayer> players)
        {
            var list = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
            if (list.Count < 2)
                throw new ArgumentException("Backgammon requires 2 players.", nameof(players));

            _players = list.Take(2).ToArray();
            PlayerPieces = new Dictionary<IPlayer, IPiece>
            {
                [_players[0]] = WhitePiece.White,
                [_players[1]] = BlackPiece.Black
            };
        }

        public IPiece GetPiece(IPlayer player) =>
            PlayerPieces.TryGetValue(player, out var piece) ? piece : WhitePiece.White;

        public void InitializeBoard(IBoard board)
        {
            Array.Clear(_points, 0, PointCount);
            // Standard Backgammon setup: P1 moves 0->23 (+), P2 moves 23->0 (-)
            _points[0] = 2;
            _points[11] = 5;
            _points[16] = 3;
            _points[18] = 5;

            _points[23] = -2;
            _points[12] = -5;
            _points[7] = -3;
            _points[5] = -5;

            _bar[0] = 0;
            _bar[1] = 0;
            _off[0] = 0;
            _off[1] = 0;
            _currentTurnPlayerIndex = 0;
            _lastMoveMessage = string.Empty;

            RollDiceForTurn(0);
            SyncBoardGrid(board);
        }

        private void RollDiceForTurn(int playerIndex)
        {
            _currentTurnPlayerIndex = playerIndex;
            int d1 = _rng.Next(1, 7);
            int d2 = _rng.Next(1, 7);
            _dice = new[] { d1, d2 };
            _remainingDice.Clear();
            if (d1 == d2)
            {
                for (int i = 0; i < 4; i++) _remainingDice.Add(d1);
            }
            else
            {
                _remainingDice.Add(d1);
                _remainingDice.Add(d2);
            }
        }

        private int GetPlayerIndex(IPlayer player)
        {
            if (_players.Length >= 2 && ReferenceEquals(player, _players[1])) return 1;
            if (_players.Length >= 1 && ReferenceEquals(player, _players[0])) return 0;
            return PlayerPieces.TryGetValue(player, out var piece) && piece.Value == "B" ? 1 : 0;
        }

        private bool IsAllInHome(int playerIndex)
        {
            if (_bar[playerIndex] > 0) return false;
            if (playerIndex == 0)
            {
                for (int i = 0; i < 18; i++)
                    if (_points[i] > 0) return false;
                return true;
            }
            else
            {
                for (int i = 6; i < 24; i++)
                    if (_points[i] < 0) return false;
                return true;
            }
        }

        private bool CanLand(int playerIndex, int point)
        {
            if (point < 0 || point >= PointCount) return false;
            int val = _points[point];
            return playerIndex == 0 ? val >= -1 : val <= 1;
        }

        public IReadOnlyList<IMove> GetLegalMoves(IBoard board, IPlayer player)
            => GetLegalMovesForPlayerIndex(GetPlayerIndex(player));

        internal IReadOnlyList<IMove> GetLegalMovesForPlayerIndex(int pIdx)
        {
            if (_off[0] >= 15 || _off[1] >= 15) return Array.Empty<IMove>();

            var moves = new List<IMove>();
            var seen = new HashSet<(int, int)>();
            var distinctDice = _remainingDice.Distinct().ToList();
            if (distinctDice.Count == 0) return moves;

            if (_bar[pIdx] > 0)
            {
                foreach (int die in distinctDice)
                {
                    int target = pIdx == 0 ? die - 1 : 24 - die;
                    if (CanLand(pIdx, target) && seen.Add((-1, target)))
                    {
                        moves.Add(new PieceMove(-1, 0, target, 0));
                    }
                }
                return moves;
            }

            bool canBearOff = IsAllInHome(pIdx);
            int bearOffTarget = pIdx == 0 ? 24 : -1;

            for (int pt = 0; pt < PointCount; pt++)
            {
                bool hasOwn = pIdx == 0 ? _points[pt] > 0 : _points[pt] < 0;
                if (!hasOwn) continue;

                foreach (int die in distinctDice)
                {
                    int target = pIdx == 0 ? pt + die : pt - die;
                    if (target >= 0 && target < PointCount)
                    {
                        if (CanLand(pIdx, target) && seen.Add((pt, target)))
                        {
                            moves.Add(new PieceMove(pt, 0, target, 0));
                        }
                    }
                    else if (canBearOff)
                    {
                        bool exact = pIdx == 0 ? target == 24 : target == -1;
                        if (exact || IsFurthestHomeChecker(pIdx, pt))
                        {
                            if (seen.Add((pt, bearOffTarget)))
                            {
                                moves.Add(new PieceMove(pt, 0, bearOffTarget, 0));
                            }
                        }
                    }
                }
            }

            return moves;
        }

        private bool IsFurthestHomeChecker(int pIdx, int pt)
        {
            if (pIdx == 0)
            {
                for (int i = 18; i < pt; i++)
                    if (_points[i] > 0) return false;
                return true;
            }
            else
            {
                for (int i = 5; i > pt; i--)
                    if (_points[i] < 0) return false;
                return true;
            }
        }

        public bool IsValidMove(IBoard board, ILocation location)
        {
            var player = _players.Length > _currentTurnPlayerIndex ? _players[_currentTurnPlayerIndex] : null;
            return player != null && IsValidMove(board, player, location);
        }

        public bool IsValidMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is not PieceMove pm) return false;
            var legal = GetLegalMoves(board, player);
            return legal.Any(m => m is PieceMove lm && lm.FromX == pm.FromX && lm.ToX == pm.ToX);
        }

        public bool ApplyMove(IBoard board, IPlayer player, ILocation location) =>
            ApplyMove(board, player, (IMove)location);

        public bool ApplyMove(IBoard board, IPlayer player, IMove move)
        {
            if (move is not PieceMove pm || !IsValidMove(board, player, pm))
                return false;

            int pIdx = GetPlayerIndex(player);
            int dir = pIdx == 0 ? 1 : -1;
            int sign = pIdx == 0 ? 1 : -1;

            int usedDie = ResolveUsedDie(pIdx, pm.FromX, pm.ToX);
            _remainingDice.Remove(usedDie);

            // Remove from source
            if (pm.FromX == -1)
            {
                _bar[pIdx]--;
            }
            else
            {
                _points[pm.FromX] -= sign;
            }

            // Place on destination
            bool hit = false;
            if (pm.ToX == 24 || pm.ToX == -1)
            {
                _off[pIdx]++;
                _lastMoveMessage = $"{player.Name} bore off a checker from point {pm.FromX + 1} (die {usedDie})";
            }
            else
            {
                int destVal = _points[pm.ToX];
                if (pIdx == 0 && destVal == -1)
                {
                    _points[pm.ToX] = 1;
                    _bar[1]++;
                    hit = true;
                }
                else if (pIdx == 1 && destVal == 1)
                {
                    _points[pm.ToX] = -1;
                    _bar[0]++;
                    hit = true;
                }
                else
                {
                    _points[pm.ToX] += sign;
                }

                string fromLabel = pm.FromX == -1 ? "Bar" : $"Pt {pm.FromX + 1}";
                _lastMoveMessage = $"{player.Name} moved {fromLabel} → Pt {pm.ToX + 1} (die {usedDie})" + (hit ? " — Hit!" : "");
            }

            _lastMoveX = pm.ToX;
            _lastMoveY = pm.ToY;

            // If no more legal moves remain for remaining dice, clear them so turn advances
            if (_remainingDice.Count > 0 && GetLegalMoves(board, player).Count == 0)
            {
                _remainingDice.Clear();
            }

            SyncBoardGrid(board);
            return true;
        }

        private int ResolveUsedDie(int pIdx, int fromX, int toX)
        {
            if (fromX == -1)
            {
                return pIdx == 0 ? toX + 1 : 24 - toX;
            }
            if (toX == 24 || toX == -1)
            {
                int exact = pIdx == 0 ? 24 - fromX : fromX + 1;
                if (_remainingDice.Contains(exact)) return exact;
                return _remainingDice.Where(d => d >= exact).OrderBy(d => d).First();
            }
            return Math.Abs(toX - fromX);
        }

        public bool ShouldKeepTurn(IBoard board, IPlayer activePlayer, IPlayer nextPlayer, out string turnMessage)
        {
            if (_off[0] >= 15 || _off[1] >= 15)
            {
                turnMessage = string.Empty;
                return false;
            }

            if (_remainingDice.Count > 0 && GetLegalMoves(board, activePlayer).Count > 0)
            {
                turnMessage = $"{activePlayer.Name} has dice [{string.Join(", ", _remainingDice)}] remaining.";
                return true;
            }

            int nextIdx = GetPlayerIndex(nextPlayer);
            int activeIdx = GetPlayerIndex(activePlayer);
            RollDiceForTurn(nextIdx);
            int blockedD0 = _dice[0];
            int blockedD1 = _dice[1];
            turnMessage = $"{nextPlayer.Name} rolled {blockedD0} & {blockedD1}.";
            if (GetLegalMoves(board, nextPlayer).Count == 0)
            {
                // Bounded alternating retries prevent deadlock when both players are blocked on the bar
                for (int retry = 0; retry < 20; retry++)
                {
                    _remainingDice.Clear();
                    RollDiceForTurn(activeIdx);
                    if (GetLegalMoves(board, activePlayer).Count > 0)
                    {
                        turnMessage = $"{nextPlayer.Name} rolled {blockedD0} & {blockedD1} (blocked — {activePlayer.Name} rolls {_dice[0]} & {_dice[1]}).";
                        return true;
                    }
                    _remainingDice.Clear();
                    RollDiceForTurn(nextIdx);
                    if (GetLegalMoves(board, nextPlayer).Count > 0)
                    {
                        turnMessage = $"{nextPlayer.Name} rolled {_dice[0]} & {_dice[1]} after both players were blocked.";
                        return false;
                    }
                }
                _remainingDice.Clear();
                turnMessage = $"{nextPlayer.Name} rolled {blockedD0} & {blockedD1} (no legal moves).";
                return false;
            }

            return false;
        }

        public IEnumerable<IPlayer> GetWinners(IBoard board, IEnumerable<IPlayer> players)
        {
            var list = players.ToList();
            if (_off[0] >= 15 && list.Count >= 1) return new[] { list[0] };
            if (_off[1] >= 15 && list.Count >= 2) return new[] { list[1] };
            return Array.Empty<IPlayer>();
        }

        public string GetLastMoveText(IPlayer player) => _lastMoveMessage;
        public (int? X, int? Y) GetLastMoveCoords(IPlayer player) => _lastMoveX >= -1 ? (_lastMoveX, _lastMoveY) : (null, null);

        public GameViewState GetViewState(IBoard board, IReadOnlyList<IPlayer> players, int currentTurnIndex, int? viewerPlayerIndex)
        {
            return new GameViewState(ExtraState: ExportCustomState(players));
        }

        public Dictionary<string, string> ExportCustomState(IReadOnlyList<IPlayer> players)
        {
            return new Dictionary<string, string>
            {
                ["points"] = JsonSerializer.Serialize(_points),
                ["bar"] = JsonSerializer.Serialize(_bar),
                ["off"] = JsonSerializer.Serialize(_off),
                ["dice"] = JsonSerializer.Serialize(_dice),
                ["remainingDice"] = JsonSerializer.Serialize(_remainingDice),
                ["turnIdx"] = _currentTurnPlayerIndex.ToString()
            };
        }

        public void ImportCustomState(IReadOnlyList<IPlayer> players, IReadOnlyDictionary<string, string> state)
        {
            if (state == null) return;
            if (state.TryGetValue("points", out var ptsJson))
            {
                var pts = JsonSerializer.Deserialize<int[]>(ptsJson);
                if (pts is { Length: PointCount }) Array.Copy(pts, _points, PointCount);
            }
            if (state.TryGetValue("bar", out var barJson))
            {
                var bar = JsonSerializer.Deserialize<int[]>(barJson);
                if (bar is { Length: 2 }) Array.Copy(bar, _bar, 2);
            }
            if (state.TryGetValue("off", out var offJson))
            {
                var off = JsonSerializer.Deserialize<int[]>(offJson);
                if (off is { Length: 2 }) Array.Copy(off, _off, 2);
            }
            if (state.TryGetValue("dice", out var diceJson))
            {
                var dice = JsonSerializer.Deserialize<int[]>(diceJson);
                if (dice is { Length: 2 }) _dice = dice;
            }
            if (state.TryGetValue("remainingDice", out var remJson))
            {
                var rem = JsonSerializer.Deserialize<List<int>>(remJson);
                if (rem != null)
                {
                    _remainingDice.Clear();
                    _remainingDice.AddRange(rem);
                }
            }
            if (state.TryGetValue("turnIdx", out var tStr) && int.TryParse(tStr, out int tIdx))
            {
                _currentTurnPlayerIndex = tIdx;
            }
        }

        private void SyncBoardGrid(IBoard board)
        {
            for (int x = 0; x < Math.Min(PointCount, board.Width); x++)
            {
                int val = _points[x];
                board.PieceAt(x, 0, val > 0 ? WhitePiece.White : (val < 0 ? BlackPiece.Black : BlankPiece.Blank));
                if (board.Height > 1)
                {
                    board.PieceAt(x, 1, val == 0 ? BlankPiece.Blank : new Piece(Math.Abs(val).ToString()));
                }
            }
        }
    }
}
