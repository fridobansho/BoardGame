namespace BoardGame.Library.Implementations.Hex
{
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Hex.</summary>
    public sealed class HexPlugin : GamePluginBase
    {
        public override string GameType => "hex";
        public override string DisplayName => "Hex";

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard", "First player to connect their two opposite sides wins."),
            new GameVariantDefinition("misere", "Misère", "Avoid connecting your sides—completing a path loses!")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            int size = options.CustomWidth is >= 5 and <= 11 ? options.CustomWidth.Value : 7;
            return (options.Variant, new Board(size, size), new HexLogic
            {
                IsMisere = options.Variant == "misere"
            });
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) => new SmartHexPlayer(name);
    }
}
