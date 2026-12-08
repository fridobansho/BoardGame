namespace BoardGame.Addon.CardGames.Implementations.Spider
{
    using System.Collections.Generic;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;

    public sealed class SpiderPlugin : GamePluginBase
    {
        public override string GameType => "spider";
        public override string DisplayName => "Spider Solitaire";
        public override string ShortName => "Spider";
        public override string Icon => "🕷️";
        public override string CategoryId => "card";
        public override string CategoryLabel => "Card Games";
        public override string CategoryIcon => "🃏";
        public override string PackId => "card-games";
        public override string PackName => "Card Games Pack";
        public override bool IsBuiltIn => false;
        public override int DefaultWidth => 10;
        public override int DefaultHeight => 1;
        public override bool IsSoloOnlyPuzzle => true;

        public override IReadOnlyList<GameVariantDefinition> Variants { get; } = new[]
        {
            new GameVariantDefinition("1suit", "1 Suit (♠)", "All 8 decks in Spades—ideal for learning Spider strategy."),
            new GameVariantDefinition("2suit", "2 Suits (♠ ♥)", "Four decks each of Spades and Hearts for balanced challenge."),
            new GameVariantDefinition("4suit", "4 Suits (♠ ♥ ♦ ♣)", "Two full 52-card decks—the classic master Spider challenge.")
        };

        public override string RulesSummary => "🕷️ SPIDER SOLITAIRE:\nBuild 8 complete K→A same-suit runs in the tableau to clear them. Deal 10 cards from stock when stuck.";

        public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
        {
            int suitCount = options.Variant switch
            {
                "2suit" => 2,
                "4suit" => 4,
                _ => 1
            };
            string normVariant = suitCount switch
            {
                2 => "2suit",
                4 => "4suit",
                _ => "1suit"
            };
            IGameLogic logic = options.Mode == "daily"
                ? SpiderLogic.CreateDaily(suitCount)
                : new SpiderLogic(seed: null, suitCount: suitCount);
            return (normVariant, new Board(10, 1), logic);
        }

        public override string GetInvalidMoveMessage(string variant) => "Invalid Spider Solitaire move.";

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
                result = new ParsedMoveResult(pm, pm.ToX, pm.ToY, $"{player.Name} moved card(s)");
                return true;
            }
            var loc = new Location(input.X, input.Y);
            result = new ParsedMoveResult(loc, input.X, input.Y, $"{player.Name} dealt from stock");
            return true;
        }

        public override GameHintResult GetHint(IBoard board, IGameLogic gameLogic, IPlayer player, AiStance stance = AiStance.Neutral)
        {
            if (board == null || gameLogic is not SpiderLogic sp) return null;

            // 1. Prefer same-suit connections onto non-empty columns
            for (int col = 0; col < 10; col++)
            {
                var pile = sp.Tableau[col];
                for (int y = 0; y < pile.Count; y++)
                {
                    if (!CardDeck.IsFaceUp(pile[y])) continue;
                    char srcSuit = CardDeck.GetSuit(pile[y]);
                    for (int dest = 0; dest < 10; dest++)
                    {
                        if (dest == col || sp.Tableau[dest].Count == 0) continue;
                        var pm = new PieceMove(col, y, dest, 0);
                        if (sp.IsValidMove(board, player, pm) && CardDeck.GetSuit(sp.Tableau[dest][^1]) == srcSuit)
                        {
                            return new GameHintResult(X: col, Y: y, ToX: dest, ToY: 0, HintType: "solve", Reason: $"Build same-suit run from column {col + 1} onto column {dest + 1}.", Stance: stance);
                        }
                    }
                }
            }

            // 2. Any move onto non-empty or empty column (avoid moving a full-column face-up stack to an empty column)
            for (int col = 0; col < 10; col++)
            {
                var pile = sp.Tableau[col];
                for (int y = 0; y < pile.Count; y++)
                {
                    for (int dest = 0; dest < 10; dest++)
                    {
                        if (dest == col) continue;
                        if (y == 0 && sp.Tableau[dest].Count == 0) continue;
                        var pm = new PieceMove(col, y, dest, 0);
                        if (sp.IsValidMove(board, player, pm))
                        {
                            return new GameHintResult(X: col, Y: y, ToX: dest, ToY: 0, HintType: "solve", Reason: $"Move card(s) from column {col + 1} to column {dest + 1}.", Stance: stance);
                        }
                    }
                }
            }

            // 3. Deal from stock
            if (sp.IsValidMove(board, player, new Location(0, 0)))
            {
                return new GameHintResult(X: 0, Y: 0, HintType: "solve", Reason: "Deal a new row of 10 cards from the Stock.", Stance: stance);
            }

            return null;
        }
    }
}
