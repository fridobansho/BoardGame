namespace BoardGame.Addon.Deduction.Implementations.Battleship
{
    using System.Collections.Generic;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class BattleshipPlugin : GamePluginBase
    {
        public override string GameType => "battleship";
        public override string DisplayName => "Battleship";
        public override string ShortName => "Battleship";
        public override string Icon => "🚢";
        public override string CategoryId => "deduction";
        public override string CategoryLabel => "Deduction";
        public override string CategoryIcon => "🔍";
        public override string PackId => "deduction";
        public override string PackName => "Deduction Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 20;
        public override int DefaultHeight => 10;
        public override bool ReinitializeOnGuestJoin => true;

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard 10×10", "Classic 5-ship fleet (5, 4, 3, 3, 2) with hidden opponent ships.")
        };

        public override string RulesSummary => "🚢 BATTLESHIP:\nFire shots at the opponent's 10×10 ocean grid to sink all 5 hidden ships!";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            return ("standard", new Board(20, 10), new BattleshipLogic());
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) =>
            new SmartBattleshipPlayer(name, gameLogic as BattleshipLogic);

        protected override IPlayer CreateHintAiPlayer(IGameLogic gameLogic, IPlayer player, BoardGame.Library.Enumerations.AiStance stance)
        {
            var ai = new SmartBattleshipPlayer(player?.Name ?? "Hint", gameLogic as BattleshipLogic)
            {
                Stance = stance
            };
            if (gameLogic is BattleshipLogic bl && player != null && bl.PlayerPieces.TryGetValue(player, out var piece))
            {
                ai.PlayerIndexOverride = piece.Value == "B" ? 1 : 0;
            }
            return ai;
        }

        public override string GetInvalidMoveMessage(string variant) => "Already fired at that coordinate.";
    }
}
