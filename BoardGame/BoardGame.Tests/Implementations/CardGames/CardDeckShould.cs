namespace BoardGame.Tests.Implementations.CardGames
{
    using System.Linq;
    using BoardGame.Addon.CardGames.Implementations;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class CardDeckShould
    {
        [Test]
        public void EncodeDecodeAndColorCardsAccurately()
        {
            var aceSpades = CardDeck.EncodeCard(0, 1, faceUp: true);
            aceSpades.ShouldBe("S01U");
            CardDeck.GetSuit(aceSpades).ShouldBe('S');
            CardDeck.GetRank(aceSpades).ShouldBe(1);
            CardDeck.IsFaceUp(aceSpades).ShouldBeTrue();
            CardDeck.IsRed(aceSpades).ShouldBeFalse();
            CardDeck.GetSuitIndex(aceSpades).ShouldBe(0);

            var queenHeartsDown = CardDeck.WithFaceUp(CardDeck.EncodeCard(1, 12, faceUp: true), false);
            queenHeartsDown.ShouldBe("H12D");
            CardDeck.IsFaceUp(queenHeartsDown).ShouldBeFalse();
            CardDeck.IsRed(queenHeartsDown).ShouldBeTrue();
            CardDeck.GetSuitIndex(queenHeartsDown).ShouldBe(1);

            CardDeck.IsRed(CardDeck.EncodeCard(2, 5)).ShouldBeTrue();
            CardDeck.IsRed(CardDeck.EncodeCard(3, 5)).ShouldBeFalse();
        }

        [Test]
        public void CreateDeterministic52UniqueCardDeckPerSeed()
        {
            var d1 = CardDeck.CreateShuffledDeck(seed: 12345, faceUp: true);
            var d2 = CardDeck.CreateShuffledDeck(seed: 12345, faceUp: true);
            var d3 = CardDeck.CreateShuffledDeck(seed: 54321, faceUp: true);

            d1.Count.ShouldBe(52);
            d1.Distinct().Count().ShouldBe(52);
            d1.ShouldBe(d2);
            d1.ShouldNotBe(d3);
        }

        [Test]
        public void HashDailySeedDeterministicallyAndNonNegatively()
        {
            var h1 = CardDeck.HashDailySeed("2026-12-25-klondike-1");
            var h2 = CardDeck.HashDailySeed("2026-12-25-klondike-1");
            var h3 = CardDeck.HashDailySeed("2026-12-26-klondike-1");

            h1.ShouldBeGreaterThanOrEqualTo(0);
            h1.ShouldBe(h2);
            h1.ShouldNotBe(h3);
        }
    }
}
