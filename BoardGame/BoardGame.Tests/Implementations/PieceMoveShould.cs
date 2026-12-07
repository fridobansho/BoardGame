namespace BoardGame.Tests.Implementations
{
    using System;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class PieceMoveShould
    {
        [Test]
        public void ConstructWithCoordinatesAndDefaultPath()
        {
            var move = new PieceMove(1, 2, 3, 4);

            move.FromX.ShouldBe(1);
            move.FromY.ShouldBe(2);
            move.ToX.ShouldBe(3);
            move.ToY.ShouldBe(4);
            move.X.ShouldBe(3);
            move.Y.ShouldBe(4);
            move.From.ShouldBe(new Location(1, 2));
            move.To.ShouldBe(new Location(3, 4));
            move.Path.Count.ShouldBe(2);
            move.ToString().ShouldBe("(1, 2) -> (3, 4)");
        }

        [Test]
        public void ConstructWithLocationsAndCustomPath()
        {
            var path = new ILocation[] { new Location(0, 0), new Location(2, 2), new Location(4, 4) };
            var move = new PieceMove(new Location(0, 0), new Location(4, 4), path);

            move.Path.Count.ShouldBe(3);
            move.Path[1].ShouldBe(new Location(2, 2));
        }

        [Test]
        public void ThrowOnNullLocationArguments()
        {
            Should.Throw<ArgumentNullException>(() => new PieceMove(null!, new Location(1, 1)));
            Should.Throw<ArgumentNullException>(() => new PieceMove(new Location(1, 1), null!));
        }

        [Test]
        public void SupportSymmetricEqualityAndHashCode()
        {
            var a = new PieceMove(1, 2, 3, 4);
            var b = new PieceMove(1, 2, 3, 4);
            var c = new PieceMove(1, 2, 4, 4);
            var loc = new Location(3, 4);

            a.Equals(b).ShouldBeTrue();
            a.GetHashCode().ShouldBe(b.GetHashCode());
            a.Equals(c).ShouldBeFalse();
            a.Equals(loc).ShouldBeFalse();
            loc.Equals(a).ShouldBeFalse();
            a.Equals((object)null).ShouldBeFalse();
        }
    }
}
