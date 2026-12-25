namespace BoardGame.Addon.ClassicPuzzles.Implementations.Mahjong
{
    using System.Collections.Generic;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class MahjongPlugin : GamePluginBase
    {
        public override string GameType => "mahjong";
        public override string DisplayName => "Mahjong Solitaire";
        public override string ShortName => "Mahjong";
        public override string Icon => "🀄";
        public override string CategoryId => "puzzles";
        public override string CategoryLabel => "Word & Puzzles";
        public override string CategoryIcon => "🧩";
        public override string PackId => "classic-puzzles";
        public override string PackName => "Classic Puzzles & Board Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 12;
        public override int DefaultHeight => 12;
        public override bool IsSoloOnlyPuzzle => true;

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("turtle", "Classic Turtle (144)", "Traditional 5-layer 144-tile Mahjong Solitaire pyramid."),
            new GameVariantDefinition("mini", "Quick Pyramid (72)", "Compact 72-tile 4-layer pyramid for faster games.")
        };

        public override string RulesSummary => "🀄 MAHJONG SOLITAIRE:\nMatch identical free tiles (open on top and at least one side) to clear the board. Flowers and Seasons match within their group.";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            string layout = options.Variant == "mini" ? "mini" : "turtle";
            IGameLogic logic = options.Mode == "daily"
                ? MahjongLogic.CreateDaily(layout)
                : new MahjongLogic(seed: null, layout: layout);
            return (layout, new Board(12, layout == "mini" ? 6 : 12), logic);
        }

        public override string GetInvalidMoveMessage(string variant) => "Tiles must be free and matching.";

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
            if (input.ToX.HasValue)
            {
                var pm = new PieceMove(input.X, input.Y, input.ToX.Value, input.ToY ?? 0);
                result = new ParsedMoveResult(pm, pm.ToX, pm.ToY, $"{player.Name} matched a pair");
                return true;
            }
            var loc = new Location(input.X, input.Y);
            result = new ParsedMoveResult(loc, input.X, input.Y, $"{player.Name} shuffled tiles");
            return true;
        }

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            if (board == null || gameLogic is not MahjongLogic mj) return null;

            var freeTiles = new List<MahjongTile>();
            foreach (var t in mj.Tiles)
            {
                if (mj.IsTileFree(t.Id)) freeTiles.Add(t);
            }

            for (int i = 0; i < freeTiles.Count; i++)
            {
                for (int j = i + 1; j < freeTiles.Count; j++)
                {
                    if (MahjongLogic.FacesMatch(freeTiles[i].Face, freeTiles[j].Face))
                    {
                        return new GameHintResult(
                            X: freeTiles[i].Id, Y: 0,
                            ToX: freeTiles[j].Id, ToY: 0,
                            HintType: "solve",
                            Reason: $"Match the two free {freeTiles[i].Face} tiles.",
                            Stance: stance);
                    }
                }
            }

            if (mj.IsValidMove(board, player, new Location(0, 0)))
            {
                return new GameHintResult(X: 0, Y: 0, HintType: "solve", Reason: "No matching pairs free—shuffle remaining tiles.", Stance: stance);
            }

            return null;
        }
    }
}
