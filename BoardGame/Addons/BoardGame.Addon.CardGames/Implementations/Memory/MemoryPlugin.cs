namespace BoardGame.Addon.CardGames.Implementations.Memory
{
    using System.Collections.Generic;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class MemoryPlugin : GamePluginBase
    {
        public override string GameType => "memory";
        public override string DisplayName => "Memory / Concentration";
        public override string ShortName => "Memory";
        public override string Icon => "🎴";
        public override string CategoryId => "card";
        public override string CategoryLabel => "Card Games";
        public override string CategoryIcon => "🃏";
        public override string PackId => "card-games";
        public override string PackName => "Card Games Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 4;
        public override int DefaultHeight => 4;
        public override bool SupportsSolo => true;
        public override bool SupportsDaily => false;

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("concentration")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard Pairs", "Flip two cards per turn; matching pairs score a point and grant another turn.")
        };

        public override IReadOnlyList<GameGridOption> GridOptions { get; } = new[]
        {
            new GameGridOption("4×4 (8 Pairs)", 4, 4),
            new GameGridOption("6×4 (12 Pairs)", 6, 4)
        };

        public override string RulesSummary => "🎴 MEMORY / CONCENTRATION:\nFlip 2 cards per turn to find matching pairs. Match a pair to score and go again!";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            int w = options.CustomWidth is 4 or 6 ? options.CustomWidth.Value : 4;
            int h = 4;
            return ("standard", new Board(w, h), new MemoryLogic());
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) =>
            new SmartMemoryPlayer(name, gameLogic as MemoryLogic);
    }
}
