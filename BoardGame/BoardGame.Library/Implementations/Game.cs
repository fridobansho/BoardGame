namespace BoardGame.Library.Implementations
{
    using System;
    using System.Collections.Generic;
    using Enumerations;
    using Interfaces;
    using System.Linq;

    public class Game : IGame
    {
        public IGameLogic GameLogic { get; }

        public Status Status { get; private set; }

        public IBoard Board { get; }

        public IEnumerable<IPlayer> Players { get; }

        public Game() : this(new Board(3, 3), new IPlayer[] { new TicTacToe.SimplePlayer(), new TicTacToe.SimplePlayer() }, new TicTacToe.TicTacToeLogic())
        {
        }

        public Game(IBoard board, IEnumerable<IPlayer> players, IGameLogic gameLogic)
        {
            Board = board ?? throw new ArgumentNullException(nameof(board));
            var playerList = (players ?? throw new ArgumentNullException(nameof(players))).ToList();
            Players = playerList;
            GameLogic = gameLogic ?? throw new ArgumentNullException(nameof(gameLogic));
            GameLogic.MapPieces(playerList);
            GameLogic.InitializeBoard(Board);
            Status = Status.InProgress;
        }

        public bool DoTurns()
        {
            if (Status == Status.Finished) return false;

            var playerList = Players as IReadOnlyList<IPlayer> ?? Players.ToList();
            bool validMoves = false;
            var turnFlow = GameLogic as ITurnFlowGameLogic;
            var terminalLogic = GameLogic as ITerminalStateGameLogic;

            for (int i = 0; i < playerList.Count; i++)
            {
                var player = playerList[i];
                var nextPlayer = playerList.Count > 1 ? playerList[(i + 1) % playerList.Count] : null;
                int extraTurns = 0;

                while (extraTurns++ < 16)
                {
                    var location = player.GetMove(Board);

                    bool isValid = GameLogic is IMoveGameLogic moveLogic
                        ? moveLogic.IsValidMove(Board, player, location)
                        : GameLogic.IsValidMove(Board, location);

                    if (isValid)
                    {
                        if (GameLogic is IMoveGameLogic applyMoveLogic)
                        {
                            applyMoveLogic.ApplyMove(Board, player, location);
                        }
                        else
                        {
                            GameLogic.ApplyMove(Board, player, location);
                        }
                        validMoves = true;
                    }

                    if (GetWinners().Any() || (terminalLogic != null && terminalLogic.TryGetTerminalState(Board, playerList, out _)))
                    {
                        Status = Status.Finished;
                        return false;
                    }

                    if (!isValid || turnFlow == null || !turnFlow.ShouldKeepTurn(Board, player, nextPlayer, out _))
                    {
                        break;
                    }
                }
            }

            if (GetWinners().Any() || (terminalLogic != null && terminalLogic.TryGetTerminalState(Board, playerList, out _)))
            {
                Status = Status.Finished;
                return false;
            }
            return validMoves;
        }

        public IEnumerable<IPlayer> GetWinners()
        {
            if (GameLogic is ITerminalStateGameLogic terminalLogic &&
                terminalLogic.TryGetTerminalState(Board, Players, out var outcome) &&
                outcome.PrecedesWinCheck && outcome.IsDraw)
            {
                return Enumerable.Empty<IPlayer>();
            }
            return GameLogic.GetWinners(Board, Players);
        }
    }
}
