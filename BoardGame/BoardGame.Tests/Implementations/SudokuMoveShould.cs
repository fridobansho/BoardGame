namespace BoardGame.Tests.Implementations
{
    using BoardGame.Library.Implementations;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class SudokuMoveShould
    {
        [Test]
        public void ConstructAndFormatToString()
        {
            var move = new SudokuMove(2, 5, 9);

            move.X.ShouldBe(2);
            move.Y.ShouldBe(5);
            move.Digit.ShouldBe(9);
            move.ToString().ShouldBe("9@(2, 5)");
        }

        [Test]
        public void SupportSymmetricEqualityAndHashCode()
        {
            var a = new SudokuMove(1, 2, 7);
            var b = new SudokuMove(1, 2, 7);
            var c = new SudokuMove(1, 2, 8);
            var loc = new Location(1, 2);

            a.Equals(b).ShouldBeTrue();
            a.GetHashCode().ShouldBe(b.GetHashCode());
            a.Equals(c).ShouldBeFalse();
            a.Equals(loc).ShouldBeFalse();
            loc.Equals(a).ShouldBeFalse();
            a.Equals((object)null).ShouldBeFalse();
        }
    }
}
