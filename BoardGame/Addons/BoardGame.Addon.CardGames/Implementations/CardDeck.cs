namespace BoardGame.Addon.CardGames.Implementations
{
    using System;
    using System.Collections.Generic;

    /// <summary>Shared playing card utilities for Solitaire, FreeCell, and Memory.</summary>
    public static class CardDeck
    {
        // Suits: S=Spades, H=Hearts, D=Diamonds, C=Clubs
        public static readonly char[] Suits = { 'S', 'H', 'D', 'C' };

        public static string EncodeCard(int suitIdx, int rank, bool faceUp = true)
        {
            return $"{Suits[suitIdx]}{rank:D2}{(faceUp ? 'U' : 'D')}";
        }

        public static char GetSuit(string card) => card[0];
        public static int GetRank(string card) => int.Parse(card.Substring(1, 2));
        public static bool IsFaceUp(string card) => card.Length >= 4 && card[3] == 'U';
        public static bool IsRed(string card) => card[0] == 'H' || card[0] == 'D';
        public static int GetSuitIndex(string card) => Array.IndexOf(Suits, card[0]);

        public static string WithFaceUp(string card, bool faceUp)
        {
            return $"{card[..3]}{(faceUp ? 'U' : 'D')}";
        }

        public static int HashDailySeed(string dateKey)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in dateKey)
                {
                    hash ^= c;
                    hash *= 16777619;
                }
                return (int)(hash & 0x7FFFFFFF);
            }
        }

        public static List<string> CreateShuffledDeck(int? seed = null, bool faceUp = false)
        {
            var deck = new List<string>(52);
            for (int s = 0; s < 4; s++)
            {
                for (int r = 1; r <= 13; r++)
                {
                    deck.Add(EncodeCard(s, r, faceUp));
                }
            }
            var rng = seed.HasValue ? new Random(seed.Value) : new Random();
            for (int i = deck.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }
            return deck;
        }
    }
}
