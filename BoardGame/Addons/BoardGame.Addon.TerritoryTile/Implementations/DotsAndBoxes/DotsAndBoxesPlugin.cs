namespace BoardGame.Addon.TerritoryTile.Implementations.DotsAndBoxes
{
    using System.Collections.Generic;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class DotsAndBoxesPlugin : GamePluginBase
    {
        public override string GameType => "dotsandboxes";
        public override string DisplayName => "Dots & Boxes";
        public override string ShortName => "Dots & Boxes";
        public override string Icon => "🟦";
        public override string CategoryId => "territory";
        public override string CategoryLabel => "Territory & Tile";
        public override string CategoryIcon => "🗺️";
        public override string PackId => "territory-tile";
        public override string PackName => "Territory & Tile Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 7;
        public override int DefaultHeight => 7;

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("dots")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard", "Connect dots to claim boxes; completing a box grants an extra turn.")
        };

        public override IReadOnlyList<GameGridOption> GridOptions { get; } = new[]
        {
            new GameGridOption("3×3 Boxes", 7, 7),
            new GameGridOption("4×4 Boxes", 9, 9),
            new GameGridOption("5×5 Boxes", 11, 11)
        };

        public override string RulesSummary => "🟦 DOTS & BOXES:\nDraw lines between dots. Complete the 4th side of a box to claim it and earn an extra turn!";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            int w = options.CustomWidth is 7 or 9 or 11 ? options.CustomWidth.Value : 7;
            int h = options.CustomHeight is 7 or 9 or 11 ? options.CustomHeight.Value : w;
            return ("standard", new Board(w, h), new DotsAndBoxesLogic());
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) =>
            new SmartDotsAndBoxesPlayer(name, gameLogic as DotsAndBoxesLogic);
    }
}
