namespace BoardGame.Tests.Implementations
{
    using BoardGame.Library.Implementations;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class WordMoveShould
    {
        [Test]
        public void NormalizeTilePlacementLettersAndEquality()
        {
            var t1 = new TilePlacement(3, 4, 'a');
            var t2 = new TilePlacement(3, 4, 'A');
            var t3 = new TilePlacement(3, 4, 'B');

            t1.Letter.ShouldBe('A');
            t1.Equals(t2).ShouldBeTrue();
            t1.GetHashCode().ShouldBe(t2.GetHashCode());
            t1.Equals(t3).ShouldBeFalse();
            t1.ToString().ShouldBe("A@(3,4)");
        }

        [Test]
        public void ExposePassMoveSingleton()
        {
            WordMove.Pass.IsPass.ShouldBeTrue();
            WordMove.Pass.Placements.Count.ShouldBe(0);
        }

        [Test]
        public void BuildFromWordSkippingExistingMatchingBoardTiles()
        {
            var board = new Board(15, 15);
            board.PieceAt(7, 7, new Piece("C"));

            var move = WordMove.FromWord(board, 7, 7, horizontal: true, "cat");

            move.Placements.Count.ShouldBe(2);
            move.Placements[0].ShouldBe(new TilePlacement(8, 7, 'A'));
            move.Placements[1].ShouldBe(new TilePlacement(9, 7, 'T'));
        }

        [Test]
        public void SupportSymmetricEqualityWithLocation()
        {
            var m1 = new WordMove(new TilePlacement(7, 7, 'H'), new TilePlacement(8, 7, 'I'));
            var m2 = new WordMove(new TilePlacement(7, 7, 'H'), new TilePlacement(8, 7, 'I'));
            var loc = new Location(7, 7);

            m1.Equals(m2).ShouldBeTrue();
            m1.GetHashCode().ShouldBe(m2.GetHashCode());
            m1.Equals(loc).ShouldBeFalse();
            loc.Equals(m1).ShouldBeFalse();
        }
    }
}
