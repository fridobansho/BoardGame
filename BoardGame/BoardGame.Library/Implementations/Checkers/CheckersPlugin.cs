namespace BoardGame.Library.Implementations.Checkers
{
    using System;
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Checkers (Draughts) and Breakthrough.</summary>
    public sealed class CheckersPlugin : GamePluginBase
    {
        public override string GameType => "checkers";
        public override string DisplayName => "Checkers";
        public override string ShortName => "Checkers";
        public override string Icon => "👑";
        public override string CategoryId => "strategy";
        public override string CategoryLabel => "Strategy & Capture";
        public override string CategoryIcon => "♟️";
        public override int DefaultWidth => 8;
        public override int DefaultHeight => 8;

        public override IReadOnlyList<GameGridOption> GridOptions { get; } = new[]
        {
            new GameGridOption("8×8 (Standard)", 8, 8)
        };

        public override string RulesSummary => "👑 CHECKERS:\nMove diagonally forward, jump opponent pieces to capture, and reach the far rank to crown a King!";

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("draughts"),
            new GameAlias("checker"),
            new GameAlias("breakthrough", DefaultVariant: "breakthrough"),
            new GameAlias("bt", DefaultVariant: "breakthrough")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard Draughts", "Mandatory jump captures with multi-jump chains and King promotion."),
            new GameVariantDefinition("casual", "Casual Draughts", "Optional captures—choose any legal diagonal move."),
            new GameVariantDefinition("giveaway", "Giveaway (Misère)", "Lose all your pieces or get blocked to win!"),
            new GameVariantDefinition("breakthrough", "Breakthrough", "Pawn race! Move 1 step forward or diagonally forward; first to the back rank wins."),
            new GameVariantDefinition("breakthrough_misere", "Misère Breakthrough", "Pawn race reverse rules: avoid reaching the opponent back rank!")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            string variant = options.Variant switch
            {
                "casual" or "giveaway" or "breakthrough" or "breakthrough_misere" => options.Variant,
                _ => "standard"
            };
            bool isBreakthrough = variant == "breakthrough" || variant == "breakthrough_misere";
            int size = isBreakthrough && options.CustomWidth is >= 6 and <= 10
                ? options.CustomWidth.Value
                : CheckersLogic.DefaultSize;
            var board = new Board(size, size);
            var logic = new CheckersLogic
            {
                MandatoryCapture = variant != "casual",
                IsGiveaway = variant == "giveaway" || variant == "breakthrough_misere",
                IsBreakthrough = isBreakthrough
            };
            return (variant, board, logic);
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic)
        {
            var ai = new SmartCheckersPlayer(name);
            if (gameLogic is CheckersLogic cl)
            {
                ai.MandatoryCapture = cl.MandatoryCapture;
                ai.IsGiveaway = cl.IsGiveaway;
                ai.IsBreakthrough = cl.IsBreakthrough;
            }
            return ai;
        }

        protected override IPlayer CreateHintAiPlayer(IGameLogic gameLogic, IPlayer player, Enumerations.AiStance stance)
        {
            var ai = (SmartCheckersPlayer)CreateSmartAiPlayer(player?.Name ?? "Hint", gameLogic);
            ai.Stance = stance;
            if (gameLogic is CheckersLogic cl && player != null && cl.PlayerPieces.TryGetValue(player, out var piece))
            {
                ai.AssignedSymbol = piece.Value == RedKingPiece.RedKing.Value ? RedCheckerPiece.Red.Value
                    : piece.Value == BlackKingPiece.BlackKing.Value ? BlackCheckerPiece.Black.Value
                    : piece.Value;
            }
            return ai;
        }

        public override IPiece ResolvePiece(string value)
        {
            return value switch
            {
                "R" => RedCheckerPiece.Red,
                "B" => BlackCheckerPiece.Black,
                _ => base.ResolvePiece(value)
            };
        }

        public override string NormalizeLegacyPieceValue(string rawGameType, string value)
        {
            if (string.Equals(rawGameType, "breakthrough", StringComparison.OrdinalIgnoreCase) && value == "W")
            {
                return "R";
            }
            return value;
        }

        public override string GetInvalidMoveMessage(string variant)
        {
            return variant switch
            {
                "breakthrough" or "breakthrough_misere" => "Invalid move. Pawns move 1 square forward or diagonally forward.",
                "casual" => "Invalid move. Move diagonally forward (or jump an opponent piece).",
                _ => "Invalid move. Captures are mandatory when available!"
            };
        }

        public override bool TryParseMove(
            GameMoveInput input,
            IBoard board,
            IPlayer player,
            IGameLogic logic,
            out ParsedMoveResult result,
            out string error)
        {
            result = null;
            error = null;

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
            if (!input.ToX.HasValue || !input.ToY.HasValue)
            {
                error = "Select a piece and a destination square.";
                return false;
            }

            var pm = new PieceMove(input.X, input.Y, input.ToX.Value, input.ToY.Value);
            var resolved = logic is IResolvedMoveGameLogic resolver && resolver.ResolveMove(board, player, pm) is PieceMove r
                ? r
                : pm;
            result = new ParsedMoveResult(
                pm,
                resolved.ToX,
                resolved.ToY,
                $"{player.Name} moved ({pm.FromX}, {pm.FromY}) to ({resolved.ToX}, {resolved.ToY})");
            return true;
        }
    }
}
