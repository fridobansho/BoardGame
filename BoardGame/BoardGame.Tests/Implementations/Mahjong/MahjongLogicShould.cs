namespace BoardGame.Tests.Implementations.Mahjong
{
    using System.Linq;
    using BoardGame.Addon.ClassicPuzzles.Implementations.Mahjong;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class MahjongLogicShould
    {
        [TestCase("turtle", 144)]
        [TestCase("mini", 72)]
        public void InitializeExpectedTileCountAndFreePairs(string layout, int expectedCount)
        {
            var logic = new MahjongLogic(seed: 123, layout: layout);
            var board = new Board(12, layout == "mini" ? 6 : 12);
            var p1 = new RandomAiPlayer("Alice", logic);
            logic.MapPieces(new IPlayer[] { p1 });
            logic.InitializeBoard(board);

            logic.Tiles.Count.ShouldBe(expectedCount);
            logic.Tiles.Count(t => logic.IsTileFree(t.Id)).ShouldBeGreaterThan(2);
            logic.GetWinners(board, new IPlayer[] { p1 }).ShouldBeEmpty();
        }

        [Test]
        public void MatchFreePairsAndFlowerSeasonGroups()
        {
            MahjongLogic.FacesMatch("FL1", "FL4").ShouldBeTrue();
            MahjongLogic.FacesMatch("SN2", "SN3").ShouldBeTrue();
            MahjongLogic.FacesMatch("FL1", "SN1").ShouldBeFalse();
            MahjongLogic.FacesMatch("B1", "B1").ShouldBeTrue();

            var logic = new MahjongLogic(seed: 99, layout: "mini");
            var board = new Board(12, 6);
            var p1 = new RandomAiPlayer("Alice", logic);
            logic.MapPieces(new IPlayer[] { p1 });
            logic.InitializeBoard(board);

            var free = logic.Tiles.Where(t => logic.IsTileFree(t.Id)).ToList();
            MahjongTile m1 = null, m2 = null;
            for (int i = 0; i < free.Count && m1 == null; i++)
            {
                for (int j = i + 1; j < free.Count; j++)
                {
                    if (MahjongLogic.FacesMatch(free[i].Face, free[j].Face))
                    {
                        m1 = free[i];
                        m2 = free[j];
                        break;
                    }
                }
            }

            m1.ShouldNotBeNull();
            m2.ShouldNotBeNull();
            logic.ApplyMove(board, p1, new PieceMove(m1!.Id, 0, m2!.Id, 0)).ShouldBeTrue();
            logic.GetScore(p1).ShouldBe(20);
            logic.Tiles.Count(t => !t.Removed).ShouldBe(70);
        }

        [Test]
        public void ShuffleRemainingTilesAndProduceDeterministicDailyDeals()
        {
            var d1 = MahjongLogic.CreateDaily("mini");
            var d2 = MahjongLogic.CreateDaily("mini");
            d1.InitializeBoard(new Board(12, 6));
            d2.InitializeBoard(new Board(12, 6));
            d1.Tiles.Select(t => t.Face).ShouldBe(d2.Tiles.Select(t => t.Face));
        }
    }
}
