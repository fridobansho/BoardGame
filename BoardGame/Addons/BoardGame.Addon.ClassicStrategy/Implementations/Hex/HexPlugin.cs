namespace BoardGame.Library.Implementations.Hex
{
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Hex.</summary>
    public sealed class HexPlugin : GamePluginBase
    {
        public override string GameType => "hex";
        public override string DisplayName => "Hex";
        public override string ShortName => "Hex";
        public override string Icon => "⬡";
        public override string CategoryId => "alignment";
        public override string CategoryLabel => "Line & Connection";
        public override string CategoryIcon => "🎯";
        public override string PackId => "classic-strategy";
        public override string PackName => "Classic Strategy Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 7;
        public override int DefaultHeight => 7;

        public override IReadOnlyList<GameGridOption> GridOptions { get; } = new[]
        {
            new GameGridOption("7×7 (Standard)", 7, 7),
            new GameGridOption("5×5 (Quick)", 5, 5),
            new GameGridOption("9×9 (Classic)", 9, 9),
            new GameGridOption("11×11 (Tournament)", 11, 11)
        };

        public override string RulesSummary => "⬡ HEX:\nConnect your two opposite colored edges with an unbroken chain of hexagons.";

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard", "First player to connect their two opposite sides wins."),
            new GameVariantDefinition("misere", "Misère", "Avoid connecting your sides—completing a path loses!")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            string variant = options.Variant == "misere" ? "misere" : "standard";
            int size = options.CustomWidth is >= 5 and <= 11 ? options.CustomWidth.Value : 7;
            return (variant, new Board(size, size), new HexLogic
            {
                IsMisere = variant == "misere"
            });
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic)
        {
            var ai = new SmartHexPlayer(name);
            if (gameLogic is HexLogic hl)
            {
                ai.IsMisere = hl.IsMisere;
            }
            return ai;
        }

        protected override IPlayer CreateHintAiPlayer(IGameLogic gameLogic, IPlayer player, Enumerations.AiStance stance)
        {
            var ai = (SmartHexPlayer)CreateSmartAiPlayer(player?.Name ?? "Hint", gameLogic);
            ai.Stance = stance;
            if (gameLogic is HexLogic hl && player != null && hl.PlayerPieces.TryGetValue(player, out var piece))
            {
                ai.AssignedSymbol = piece.Value;
            }
            return ai;
        }
    }
}
