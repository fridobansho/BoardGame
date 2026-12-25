namespace BoardGame.Addon.TerritoryTile.Implementations.Dominoes
{
    using System.Collections.Generic;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class DominoesPlugin : GamePluginBase
    {
        public override string GameType => "dominoes";
        public override string DisplayName => "Dominoes";
        public override string ShortName => "Dominoes";
        public override string Icon => "🁣";
        public override string CategoryId => "territory";
        public override string CategoryLabel => "Territory & Tile";
        public override string CategoryIcon => "🗺️";
        public override string PackId => "territory-tile";
        public override string PackName => "Territory & Tile Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 28;
        public override int DefaultHeight => 1;
        public override bool ReinitializeOnGuestJoin => true;

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Draw Dominoes", "Double-6 set; match pips on either end or draw from the boneyard.")
        };

        public override string RulesSummary => "🁣 DOMINOES:\nMatch tile pips to either open end of the chain. First player to empty their hand wins!";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            return ("standard", new Board(28, 1), new DominoesLogic());
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) =>
            new SmartDominoesPlayer(name, gameLogic as DominoesLogic);

        protected override IPlayer CreateHintAiPlayer(IGameLogic gameLogic, IPlayer player, BoardGame.Library.Enumerations.AiStance stance)
        {
            var ai = new SmartDominoesPlayer(player?.Name ?? "Hint", gameLogic as DominoesLogic)
            {
                Stance = stance
            };
            if (gameLogic is DominoesLogic dl && player != null && dl.PlayerPieces.TryGetValue(player, out var piece))
            {
                ai.PlayerIndexOverride = piece.Value == "B" ? 1 : 0;
            }
            return ai;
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
            if (input.IsPass || input.X == -1)
            {
                result = new ParsedMoveResult(new Location(-1, 0), -1, 0, $"{player.Name} drew/passed");
                return true;
            }
            var loc = new Location(input.X, input.Y);
            result = new ParsedMoveResult(loc, input.X, input.Y, $"{player.Name} played a domino");
            return true;
        }
    }
}
