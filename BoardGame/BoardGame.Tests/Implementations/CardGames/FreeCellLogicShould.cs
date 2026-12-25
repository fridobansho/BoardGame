namespace BoardGame.Tests.Implementations.CardGames
{
    using System.Linq;
    using BoardGame.Addon.CardGames.Implementations;
    using BoardGame.Addon.CardGames.Implementations.FreeCell;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class FreeCellLogicShould
    {
        [Test]
        public void InitializeAll52CardsAcross8ColumnsWith4EmptyFreeCells()
        {
            var logic = new FreeCellLogic(seed: 101);
            var board = new Board(8, 1);
            var p1 = new SimplePlayer("Solo");
            logic.MapPieces(new[] { p1 });
            logic.InitializeBoard(board);

            logic.Tableau.Sum(c => c.Count).ShouldBe(52);
            logic.Tableau[0].Count.ShouldBe(7);
            logic.Tableau[3].Count.ShouldBe(7);
            logic.Tableau[4].Count.ShouldBe(6);
            logic.Tableau[7].Count.ShouldBe(6);
            logic.FreeCells.All(string.IsNullOrEmpty).ShouldBeTrue();
        }

        [Test]
        public void MoveCardToFreeCellRejectOccupiedAndRoundTripCustomState()
        {
            var logic = new FreeCellLogic(seed: 101);
            var board = new Board(8, 1);
            var p1 = new SimplePlayer("Solo");
            logic.MapPieces(new[] { p1 });
            logic.InitializeBoard(board);

            int topIdx = logic.Tableau[0].Count - 1;
            string movedCard = logic.Tableau[0][topIdx];
            var toFree = new PieceMove(3, topIdx, 1, 0);
            logic.IsValidMove(board, p1, toFree).ShouldBeTrue();
            logic.ApplyMove(board, p1, toFree).ShouldBeTrue();
            logic.FreeCells[0].ShouldBe(movedCard);

            // Moving another card onto the occupied free cell must fail
            int topIdx2 = logic.Tableau[1].Count - 1;
            logic.IsValidMove(board, p1, new PieceMove(4, topIdx2, 1, 0)).ShouldBeFalse();

            // Non-PieceMove locations are rejected
            logic.IsValidMove(board, p1, new Location(0, 0)).ShouldBeFalse();

            // Round-trip state
            var exported = logic.ExportCustomState(new[] { p1 });
            var restored = new FreeCellLogic(seed: 202);
            restored.MapPieces(new[] { p1 });
            restored.InitializeBoard(new Board(8, 1));
            restored.ImportCustomState(new[] { p1 }, exported);
            restored.FreeCells[0].ShouldBe(movedCard);
            restored.Tableau[0].Count.ShouldBe(6);
        }

        [Test]
        public void ProvideHintAndDetectWinWhenAllFoundationsComplete()
        {
            var logic = new FreeCellLogic(seed: 7);
            var board = new Board(8, 1);
            var p1 = new SimplePlayer("Solo");
            logic.MapPieces(new[] { p1 });
            logic.InitializeBoard(board);

            var plugin = new FreeCellPlugin();
            var hint = plugin.GetHint(board, logic, p1);
            hint.ShouldNotBeNull();
            hint.ToX.ShouldNotBeNull();
            logic.IsValidMove(board, p1, new PieceMove(hint.X!.Value, hint.Y!.Value, hint.ToX!.Value, hint.ToY!.Value)).ShouldBeTrue();

            var wonState = new System.Collections.Generic.Dictionary<string, string>
            {
                ["freeCells"] = "[\"\",\"\",\"\",\"\"]",
                ["foundations"] = System.Text.Json.JsonSerializer.Serialize(
                    Enumerable.Range(0, 4).Select(s => Enumerable.Range(1, 13).Select(r => CardDeck.EncodeCard(s, r, true)).ToList()).ToArray()),
                ["tableau"] = "[[],[],[],[],[],[],[],[]]",
                ["score"] = "520"
            };
            logic.ImportCustomState(new[] { p1 }, wonState);
            logic.GetWinners(board, new[] { p1 }).Single().ShouldBe(p1);
        }
    }
}
