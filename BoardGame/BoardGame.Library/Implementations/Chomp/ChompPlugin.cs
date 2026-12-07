namespace BoardGame.Library.Implementations.Chomp
{
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Chomp and Nim Heaps.</summary>
    public sealed class ChompPlugin : GamePluginBase
    {
        public override string GameType => "chomp";
        public override string DisplayName => "Nim & Chomp";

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
    }
}
