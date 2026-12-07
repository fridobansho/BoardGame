namespace BoardGame.Library.Implementations.ConnectFour
{
    using System;
    using System.Collections.Generic;
    using Interfaces;

    /// <summary>Plugin definition for Connect Four and its variants.</summary>
    public sealed class ConnectFourPlugin : GamePluginBase
    {
        public override string GameType => "connect4";
        public override string DisplayName => "Connect Four";

        public override IReadOnlyList<GameAlias> Aliases { get; } = new[]
        {
            new GameAlias("connectfour"),
            new GameAlias("connect-four"),
            new GameAlias("connect-4"),
            new GameAlias("c4")
        };

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("standard", "Standard (4)", "Connect 4 discs horizontally, vertically, or diagonally."),
            new GameVariantDefinition("connect5", "Connect 5", "Align 5 discs in a row to win (great on 7x6 or 8x7)."),
            new GameVariantDefinition("misere", "Misère", "Avoid 4-in-a-row! First player to align 4 loses.")
        };

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            int width = options.CustomWidth is >= 4 and <= 10 ? options.CustomWidth.Value : 7;
            int height = options.CustomHeight is >= 4 and <= 10 ? options.CustomHeight.Value : 6;
            var board = new Board(width, height);
            var logic = new ConnectFourLogic
            {
                TargetLength = options.Variant == "connect5" ? 5 : 4,
                IsMisere = options.Variant == "misere"
            };
            return (options.Variant, board, logic);
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic) => new ConnectFourPlayer(name);
    }
}
