namespace BoardGame.Tests.Implementations.Spider
{
    using System.Linq;
    using BoardGame.Addon.CardGames.Implementations;
    using BoardGame.Addon.CardGames.Implementations.Spider;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class SpiderLogicShould
    {
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        public void Initialize104CardsAcross10ColumnsAndStock(int suitCount)
        {
            var logic = new SpiderLogic(seed: 42, suitCount: suitCount);
            var board = new Board(10, 1);
            var p1 = new RandomAiPlayer("Alice", logic);
            logic.MapPieces(new IPlayer[] { p1 });
            logic.InitializeBoard(board);

            logic.Tableau.Sum(c => c.Count).ShouldBe(54);
            logic.Stock.Count.ShouldBe(50);
            logic.CompletedSuits.Count.ShouldBe(0);
            logic.GetScore(p1).ShouldBe(500);
        }

        [Test]
        public void DealFromStockOnlyWhenNoEmptyColumns()
        {
            var logic = new SpiderLogic(seed: 7, suitCount: 1);
            var board = new Board(10, 1);
            var p1 = new RandomAiPlayer("Alice", logic);
            logic.MapPieces(new IPlayer[] { p1 });
            logic.InitializeBoard(board);

            logic.IsValidMove(board, p1, new Location(0, 0)).ShouldBeTrue();
            logic.ApplyMove(board, p1, new Location(0, 0)).ShouldBeTrue();
            logic.Stock.Count.ShouldBe(40);
            logic.Tableau.Sum(c => c.Count).ShouldBe(64);
        }

        [Test]
        public void ProduceDeterministicDailyDeals()
        {
            var d1 = SpiderLogic.CreateDaily(1);
            var d2 = SpiderLogic.CreateDaily(1);
            var b1 = new Board(10, 1);
            var b2 = new Board(10, 1);
            d1.InitializeBoard(b1);
            d2.InitializeBoard(b2);

            for (int c = 0; c < 10; c++)
            {
                d1.Tableau[c].ShouldBe(d2.Tableau[c]);
            }
            d1.Stock.ShouldBe(d2.Stock);
        }
    }
}
