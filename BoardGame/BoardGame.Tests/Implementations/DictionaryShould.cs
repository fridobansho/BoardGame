namespace BoardGame.Tests.Implementations
{
    using System.Linq;
    using BoardGame.Library.Implementations.Scrabble;
    using BoardGame.Library.Implementations.Wordle;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class DictionaryShould
    {
        [Test]
        public void LoadScrabbleWordsAndSupportCaseInsensitiveLookup()
        {
            ScrabbleDictionary.Words.Count.ShouldBeGreaterThan(100);
            ScrabbleDictionary.IsValidWord("about").ShouldBeTrue();
            ScrabbleDictionary.IsValidWord("  ABOUT  ").ShouldBeTrue();
            ScrabbleDictionary.IsValidWord("ZZZZZ").ShouldBeFalse();
            ScrabbleDictionary.IsValidWord(string.Empty).ShouldBeFalse();
            ScrabbleDictionary.GetWordsContaining('Q').Count.ShouldBeGreaterThan(0);
        }

        [Test]
        public void LoadWordleAnswersAndGuessesWithFiveLetterUppercaseInvariant()
        {
            WordleDictionary.AnswerWords.Count.ShouldBeGreaterThan(100);
            WordleDictionary.AllowedGuesses.Count.ShouldBeGreaterThanOrEqualTo(WordleDictionary.AnswerWords.Count);
            WordleDictionary.AnswerWords.All(w => w.Length == 5 && w == w.ToUpperInvariant()).ShouldBeTrue();

            string sampleAnswer = WordleDictionary.AnswerWords[0];
            WordleDictionary.IsAnswerWord(sampleAnswer.ToLowerInvariant()).ShouldBeTrue();
            WordleDictionary.IsValidGuess(sampleAnswer.ToLowerInvariant()).ShouldBeTrue();
            WordleDictionary.IsValidGuess("TOOLONG").ShouldBeFalse();
            WordleDictionary.IsValidGuess(string.Empty).ShouldBeFalse();
        }
    }
}
