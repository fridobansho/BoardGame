namespace BoardGame.Addon.RaceDice.Implementations.Ludo
{
    using System.Collections.Generic;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class LudoPlugin : GamePluginBase
    {
        public override string GameType => "ludo";
        public override string DisplayName => "Ludo (2-Player)";
        public override string ShortName => "Ludo";
        public override string Icon => "🎯";
        public override string CategoryId => "race";
        public override string CategoryLabel => "Race & Dice";
        public override string CategoryIcon => "🎲";
        public override string PackId => "race-dice";
        public override string PackName => "Race & Dice Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 4;
        public override int DefaultHeight => 2;

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard 2-Player", "Roll 6 to enter, land on star squares for safety, capture opponents, and reach Home!")
        };

        public override string RulesSummary => "🎯 LUDO (2-PLAYER):\nRoll 6 to enter a token from your yard. Capture opponent tokens on non-star squares and race all 4 tokens home!";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            return ("standard", new Board(4, 2), new LudoLogic());
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) =>
            new SmartLudoPlayer(name, gameLogic as LudoLogic);

        protected override IPlayer CreateHintAiPlayer(IGameLogic gameLogic, IPlayer player, BoardGame.Library.Enumerations.AiStance stance)
        {
            var ai = new SmartLudoPlayer(player?.Name ?? "Hint", gameLogic as LudoLogic)
            {
                Stance = stance
            };
            if (gameLogic is LudoLogic ll && player != null && ll.PlayerPieces.TryGetValue(player, out var piece))
            {
                ai.PlayerIndexOverride = piece.Value == "Y" ? 1 : 0;
            }
            return ai;
        }

        public override string GetInvalidMoveMessage(string variant) => "That token cannot move with the current roll.";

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
            var loc = new Location(input.X, input.Y);
            string label = input.X == -1 ? $"{player.Name} passed" : $"{player.Name} moved token #{input.X + 1}";
            result = new ParsedMoveResult(loc, input.X, input.Y, label);
            return true;
        }
    }
}
