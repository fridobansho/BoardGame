namespace BoardGame.Addon.RaceDice.Implementations.Backgammon
{
    using System;
    using System.Collections.Generic;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class BackgammonPlugin : GamePluginBase
    {
        public override string GameType => "backgammon";
        public override string DisplayName => "Backgammon";
        public override string ShortName => "Backgammon";
        public override string Icon => "🎲";
        public override string CategoryId => "race";
        public override string CategoryLabel => "Race & Dice";
        public override string CategoryIcon => "🎲";
        public override string PackId => "race-dice";
        public override string PackName => "Race & Dice Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 24;
        public override int DefaultHeight => 2;

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("bg")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard Backgammon", "Classic 24-point race with 2d6 dice, hitting blots, and bearing off.")
        };

        public override string RulesSummary => "🎲 BACKGAMMON:\nRoll 2d6 and move checkers around the 24 points toward your home board, then bear all 15 off!";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            return ("standard", new Board(24, 2), new BackgammonLogic());
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) =>
            new SmartBackgammonPlayer(name, gameLogic as BackgammonLogic);

        protected override IPlayer CreateHintAiPlayer(IGameLogic gameLogic, IPlayer player, BoardGame.Library.Enumerations.AiStance stance)
        {
            var ai = new SmartBackgammonPlayer(player?.Name ?? "Hint", gameLogic as BackgammonLogic)
            {
                Stance = stance
            };
            if (gameLogic is BackgammonLogic bl && player != null && bl.PlayerPieces.TryGetValue(player, out var piece))
            {
                ai.PlayerIndexOverride = piece.Value == "W" ? 0 : 1;
            }
            return ai;
        }

        public override string GetInvalidMoveMessage(string variant) => "Invalid Backgammon move for the current dice.";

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

            if (!input.ToX.HasValue)
            {
                error = "Select a source point (or Bar) and a destination point.";
                return false;
            }

            var pm = new PieceMove(input.X, input.Y, input.ToX.Value, input.ToY ?? 0);
            string fromLabel = pm.FromX == -1 ? "Bar" : $"Pt {pm.FromX + 1}";
            string toLabel = (pm.ToX == 24 || pm.ToX == -1) ? "Off" : $"Pt {pm.ToX + 1}";
            result = new ParsedMoveResult(pm, pm.ToX, pm.ToY, $"{player.Name}: {fromLabel} → {toLabel}");
            return true;
        }
    }
}
