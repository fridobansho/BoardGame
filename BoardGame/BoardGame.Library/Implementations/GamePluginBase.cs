namespace BoardGame.Library.Implementations
{
    using System;
    using System.Collections.Generic;
    using Checkers;
    using ConnectFour;
    using Interfaces;
    using TicTacToe;

    /// <summary>
    /// Base class providing sensible defaults for <see cref="IGamePlugin"/> implementations.
    /// </summary>
    public abstract class GamePluginBase : IGamePlugin
    {
        public abstract string GameType { get; }
        public abstract string DisplayName { get; }
        public virtual string ShortName => DisplayName;
        public virtual string Icon => "🎲";
        public virtual string CategoryId => "strategy";
        public virtual string CategoryLabel => "Strategy & Capture";
        public virtual string CategoryIcon => "♟️";
        public virtual string PackId => "core";
        public virtual string PackName => "Core Pack";
        public virtual bool IsBuiltIn => true;
        public virtual int DefaultWidth => 7;
        public virtual int DefaultHeight => 6;
        public virtual bool IsSoloOnlyPuzzle => false;
        public virtual bool SupportsSolo => IsSoloOnlyPuzzle;
        public virtual bool SupportsDaily => IsSoloOnlyPuzzle;
        public virtual bool SupportsHeadToHead => !IsSoloOnlyPuzzle;
        public virtual bool SupportsAiVsAi => !IsSoloOnlyPuzzle;
        public virtual bool SupportsUndo => true;
        public virtual bool IncrementGameNumberOnDailyReset => false;
        public virtual bool ReinitializeOnGuestJoin => false;
        public virtual IReadOnlyList<GameAlias> Aliases => Array.Empty<GameAlias>();
        public virtual IReadOnlyList<GameVariantDefinition> Variants => Array.Empty<GameVariantDefinition>();
        public virtual IReadOnlyList<GameGridOption> GridOptions => Array.Empty<GameGridOption>();
        public virtual string RulesSummary => string.Empty;

        public abstract (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options);

        public virtual IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) => null;

        public virtual IPiece ResolvePiece(string value)
        {
            return value switch
            {
                "R" => RedPiece.Red,
                "Y" => YellowPiece.Yellow,
                "X" => XPiece.X,
                "O" => OPiece.O,
                "B" => BlackPiece.Black,
                "W" => WhitePiece.White,
                "RK" => RedKingPiece.RedKing,
                "BK" => BlackKingPiece.BlackKing,
                " " or "" => BlankPiece.Blank,
                _ => new Piece(value)
            };
        }

        public virtual string NormalizeLegacyPieceValue(string rawGameType, string value) => value;

        public virtual string GetInvalidMoveMessage(string variant) => "Invalid move.";

        public virtual bool TryParseMove(
            GameMoveInput input,
            IBoard board,
            IPlayer player,
            IGameLogic logic,
            out ParsedMoveResult result,
            out string error)
        {
            result = null;
            error = null;

            if (input.ToX.HasValue || input.ToY.HasValue)
            {
                error = "Two-square piece moves are only valid in Checkers / Breakthrough.";
                return false;
            }
            if (input.IsPass)
            {
                error = "Passing is only supported in Scrabble.";
                return false;
            }
            if (input.Placements is { Count: > 0 })
            {
                error = "Tile placements are only valid in Scrabble and Wordle.";
                return false;
            }
            if (input.Digit.HasValue)
            {
                error = "Digit moves are only supported in Sudoku and Minesweeper.";
                return false;
            }

            IMove move = new Location(input.X, input.Y);
            int displayX = input.X;
            int displayY = input.Y;
            if (logic is IResolvedMoveGameLogic resolver && resolver.ResolveMove(board, player, move) is ILocation resolvedLoc)
            {
                displayX = resolvedLoc.X;
                displayY = resolvedLoc.Y;
            }

            result = new ParsedMoveResult(move, displayX, displayY, $"{player.Name} played at ({displayX}, {displayY})");
            return true;
        }

        public virtual IMove SelectFallbackAiMove(
            IBoard board,
            IGameLogic gameLogic,
            IPlayer aiPlayer,
            Func<IPlayer, IMove, bool> isMoveValid)
        {
            if (gameLogic is ILegalMoveProvider provider)
            {
                var legalMoves = provider.GetLegalMoves(board, aiPlayer);
                foreach (var m in legalMoves)
                {
                    if (isMoveValid(aiPlayer, m))
                    {
                        return m;
                    }
                }
            }

            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    var loc = new Location(x, y);
                    if (isMoveValid(aiPlayer, loc))
                    {
                        return loc;
                    }
                }
            }

            return null;
        }
    }
}
