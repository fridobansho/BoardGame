namespace BoardGame.Library.Implementations.Chomp
{
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Chomp and Nim Heaps.</summary>
    public sealed class ChompPlugin : GamePluginBase
    {
        public override string GameType => "chomp";
        public override string DisplayName => "Nim & Chomp";
        public override string ShortName => "Chomp / Nim";
        public override string Icon => "🍫";
        public override string CategoryId => "strategy";
        public override string CategoryLabel => "Strategy & Capture";
        public override string CategoryIcon => "♟️";
        public override string PackId => "classic-strategy";
        public override string PackName => "Classic Strategy Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 5;
        public override int DefaultHeight => 4;

        public override IReadOnlyList<GameGridOption> GridOptions { get; } = new[]
        {
            new GameGridOption("5×4 (Standard)", 5, 4),
            new GameGridOption("4×3 (Quick)", 4, 3),
            new GameGridOption("7×5 (Large)", 7, 5)
        };

        public override string RulesSummary => "🍫 CHOMP / NIM:\nEat a square and all squares down-right of it. Avoid eating the top-left poison square!";

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("nim", DefaultVariant: "nim")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Chomp (Misère)", "2D chocolate grid: eating the top-left poison block loses."),
            new GameVariantDefinition("normal", "Chomp (Normal)", "2D chocolate grid: eating the last block wins!"),
            new GameVariantDefinition("nim", "Nim Heaps (Normal)", "1D stone rows (1-3-5-7): taking the last stone wins!"),
            new GameVariantDefinition("nim_misere", "Misère Nim", "1D stone rows (1-3-5-7): player forced to take the last stone loses!")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            bool isNim = options.Variant == "nim" || options.Variant == "nim_misere";
            if (isNim)
            {
                return (options.Variant, new Board(7, 4), new ChompLogic
                {
                    IsRowOnlyNim = true,
                    IsMisere = options.Variant == "nim_misere"
                });
            }

            int width = options.CustomWidth is >= 2 and <= 10 ? options.CustomWidth.Value : 5;
            int height = options.CustomHeight is >= 2 and <= 10 ? options.CustomHeight.Value : 4;
            return (options.Variant, new Board(width, height), new ChompLogic
            {
                IsRowOnlyNim = false,
                IsMisere = options.Variant != "normal"
            });
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) => new SmartChompPlayer(name);

        public override IPiece ResolvePiece(string value)
        {
            return value switch
            {
                "P" => PoisonPiece.Poison,
                "C" => ChocolatePiece.Chocolate,
                "S" => StonePiece.Stone,
                _ => base.ResolvePiece(value)
            };
        }
    }
}
