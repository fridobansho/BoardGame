namespace BoardGame.Library.Implementations.SnakesAndLadders
{
    using System.Collections.Generic;
    using Enumerations;
    using Interfaces;

    /// <summary>Plugin definition for Snakes &amp; Ladders.</summary>
    public sealed class SnakesAndLaddersPlugin : GamePluginBase
    {
        public override string GameType => "snakesandladders";
        public override string DisplayName => "Snakes & Ladders";
        public override string ShortName => "Snakes & Ladders";
        public override string Icon => "🐍";
        public override string CategoryId => "race";
        public override string CategoryLabel => "Race & Dice";
        public override string CategoryIcon => "🎲";
        public override string PackId => "classic-puzzles";
        public override string PackName => "Classic Puzzles & Board Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 10;
        public override int DefaultHeight => 10;

        public override string RulesSummary => "🐍 SNAKES & LADDERS:\nRoll the die to race from square 1 to 100! Climb ladders up, slide down snakes.";

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("snakes"),
            new GameAlias("chutes")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Classic", "Roll 1-6 to race to 100. Exact roll required to finish."),
            new GameVariantDefinition("bounce", "Bounce-Back", "Overshooting 100 bounces your token backward."),
            new GameVariantDefinition("roll6", "Roll-6 Extra Turn", "Rolling a 6 grants an immediate bonus roll!")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            string normVariant = options.Variant is "bounce" or "roll6" ? options.Variant : "standard";
            return (normVariant, new Board(SnakesAndLaddersLogic.BoardSize, SnakesAndLaddersLogic.BoardSize), new SnakesAndLaddersLogic
            {
                Variant = normVariant
            });
        }

        public override bool TryParseMove(
            GameMoveInput input,
            IBoard board,
            IPlayer player,
            IGameLogic logic,
            out ParsedMoveResult result,
            out string error)
        {
            if (!base.TryParseMove(input, board, player, logic, out var baseResult, out error))
            {
                result = null;
                return false;
            }

            result = baseResult with { MoveText = $"{player.Name} rolled the dice" };
            return true;
        }

        public override string GetInvalidMoveMessage(string variant) => "Game is already over or move is out of bounds.";

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            int pos = 1;
            if (gameLogic is SnakesAndLaddersLogic snl)
            {
                if (snl.P1Pos >= SnakesAndLaddersLogic.WinningSquare || snl.P2Pos >= SnakesAndLaddersLogic.WinningSquare)
                {
                    return null;
                }
                bool isP1 = snl.PlayerPieces.Count > 0 && player != null && snl.PlayerPieces.TryGetValue(player, out var piece) && piece.Value == "P1";
                pos = isP1 ? snl.P1Pos : snl.P2Pos;
            }
            int remaining = System.Math.Max(0, SnakesAndLaddersLogic.WinningSquare - pos);
            return new GameHintResult(
                X: 0,
                Y: 0,
                HintType: "info",
                Reason: $"Roll the dice! You are on square {pos} ({remaining} square{(remaining == 1 ? "" : "s")} from 100).",
                Stance: stance);
        }
    }
}
