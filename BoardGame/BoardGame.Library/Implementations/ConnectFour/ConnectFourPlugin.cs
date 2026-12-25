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
        public override string ShortName => "Connect 4";
        public override string Icon => "🔴";
        public override string CategoryId => "alignment";
        public override string CategoryLabel => "Line & Connection";
        public override string CategoryIcon => "🎯";
        public override int DefaultWidth => 7;
        public override int DefaultHeight => 6;

        public override IReadOnlyList<GameGridOption> GridOptions { get; } = new[]
        {
            new GameGridOption("7×6 (Standard)", 7, 6),
            new GameGridOption("6×5 (Quick)", 6, 5),
            new GameGridOption("8×7 (Expanded)", 8, 7)
        };

        public override string RulesSummary => "🔴 CONNECT FOUR:\nTake turns dropping discs into columns.\nFirst player to connect 4 discs horizontally, vertically, or diagonally wins!";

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
            string variant = options.Variant is "connect5" or "misere" ? options.Variant : "standard";
            int width = options.CustomWidth is >= 4 and <= 10 ? options.CustomWidth.Value : 7;
            int height = options.CustomHeight is >= 4 and <= 10 ? options.CustomHeight.Value : 6;
            var board = new Board(width, height);
            var logic = new ConnectFourLogic
            {
                TargetLength = variant == "connect5" ? 5 : 4,
                IsMisere = variant == "misere"
            };
            return (variant, board, logic);
        }

        public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic)
        {
            var ai = new ConnectFourPlayer(name);
            if (gameLogic is ConnectFourLogic c4)
            {
                ai.TargetLength = c4.TargetLength;
                ai.IsMisere = c4.IsMisere;
            }
            return ai;
        }

        protected override IPlayer CreateHintAiPlayer(IGameLogic gameLogic, IPlayer player, Enumerations.AiStance stance)
        {
            var ai = (ConnectFourPlayer)CreateSmartAiPlayer(player?.Name ?? "Hint", gameLogic);
            ai.Stance = stance;
            if (gameLogic is ConnectFourLogic c4 && player != null && c4.PlayerPieces.TryGetValue(player, out var piece))
            {
                ai.AssignedSymbol = piece.Value;
            }
            return ai;
        }
    }
}
