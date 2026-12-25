namespace BoardGame.Tests.Implementations
{
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.Checkers;
    using BoardGame.Library.Implementations.Chomp;
    using BoardGame.Library.Implementations.ConnectFour;
    using BoardGame.Library.Implementations.Hex;
    using BoardGame.Library.Implementations.Mancala;
    using BoardGame.Library.Implementations.Minesweeper;
    using BoardGame.Library.Implementations.Othello;
    using BoardGame.Library.Implementations.Scrabble;
    using BoardGame.Library.Implementations.Sudoku;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Implementations.Wordle;
    using BoardGame.Web.Services;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class GameFactoryShould
    {
        [TestCase("connect4", "standard", 7, 6)]
        [TestCase("c4", "connect5", 7, 6)]
        [TestCase("tictactoe", "standard", 3, 3)]
        [TestCase("gomoku", "standard", 15, 15)]
        [TestCase("ttt", "exact5", 15, 15)]
        [TestCase("chomp", "standard", 5, 4)]
        [TestCase("nim", "misere", 7, 4)]
        [TestCase("othello", "reversed", 8, 8)]
        [TestCase("reversi", "standard", 8, 8)]
        [TestCase("hex", "misere", 7, 7)]
        [TestCase("checkers", "casual", 8, 8)]
        [TestCase("breakthrough", "standard", 8, 8)]
        [TestCase("scrabble", "blitz", 15, 15)]
        [TestCase("sudoku", "easy_puzzle", 9, 9)]
        [TestCase("mancala", "quick", 6, 2)]
        [TestCase("wordle", "any_word", 5, 6)]
        [TestCase("minesweeper", "hard_puzzle", 9, 9)]
        public void CreateExpectedBoardAndLogicForAllGamesAndAliases(
            string rawGameType,
            string variant,
            int expectedWidth,
            int expectedHeight)
        {
            var (_, _, board, logic) = GameFactory.CreateGame(rawGameType, "pass-and-play", "smart", variant);

            board.Width.ShouldBe(expectedWidth);
            board.Height.ShouldBe(expectedHeight);
            logic.ShouldNotBeNull();
        }

        [Test]
        public void ConfigureExact5TargetLengthEvenWithCustomWidth()
        {
            var (_, _, board, logic) = GameFactory.CreateGame("tictactoe", "pass-and-play", "smart", "exact5", customWidth: 5);

            board.Width.ShouldBe(5);
            var ttt = logic.ShouldBeOfType<TicTacToeLogic>();
            ttt.ExactTargetOnly.ShouldBeTrue();
            ttt.TargetLength.ShouldBe(5);
        }

        [Test]
        public void CreateSmartAndEasyAiPlayersForAllHeadToHeadGames()
        {
            GameFactory.CreateAiPlayer("connect4", "smart", "Bot").ShouldBeOfType<ConnectFourPlayer>();
            GameFactory.CreateAiPlayer("chomp", "smart", "Bot").ShouldBeOfType<SmartChompPlayer>();
            GameFactory.CreateAiPlayer("othello", "smart", "Bot").ShouldBeOfType<SmartOthelloPlayer>();
            GameFactory.CreateAiPlayer("hex", "smart", "Bot").ShouldBeOfType<SmartHexPlayer>();
            GameFactory.CreateAiPlayer("checkers", "smart", "Bot").ShouldBeOfType<SmartCheckersPlayer>();
            GameFactory.CreateAiPlayer("scrabble", "smart", "Bot").ShouldBeOfType<SmartScrabblePlayer>();
            GameFactory.CreateAiPlayer("mancala", "smart", "Bot").ShouldBeOfType<SmartMancalaPlayer>();
            GameFactory.CreateAiPlayer("tictactoe", "smart", "Bot").ShouldBeOfType<MinimaxPlayer>();

            GameFactory.CreateAiPlayer("connect4", "easy", "Easy").ShouldBeOfType<RandomAiPlayer>();
            GameFactory.CreateAiPlayer("sudoku", "smart", "Puzzle").ShouldBeOfType<RandomAiPlayer>();
        }

        [Test]
        public void IdentifySoloOnlyPuzzles()
        {
            GameFactory.IsSoloOnlyPuzzle("sudoku").ShouldBeTrue();
            GameFactory.IsSoloOnlyPuzzle("wordle").ShouldBeTrue();
            GameFactory.IsSoloOnlyPuzzle("minesweeper").ShouldBeTrue();
            GameFactory.IsSoloOnlyPuzzle("klondike").ShouldBeTrue();
            GameFactory.IsSoloOnlyPuzzle("spider").ShouldBeTrue();
            GameFactory.IsSoloOnlyPuzzle("freecell").ShouldBeTrue();
            GameFactory.IsSoloOnlyPuzzle("mahjong").ShouldBeTrue();
            GameFactory.IsSoloOnlyPuzzle("mastermind").ShouldBeTrue();
            GameFactory.IsSoloOnlyPuzzle("connect4").ShouldBeFalse();
        }

        [Test]
        public void CreateExpansionGamesAndHandleUnknownGameFallback()
        {
            foreach (var id in new[] { "klondike", "spider", "freecell", "memory", "mahjong", "snakesandladders", "chinesecheckers", "battleship", "mastermind", "backgammon", "ludo", "dotsandboxes", "dominoes" })
            {
                var (_, _, board, logic) = GameFactory.CreateGame(id, "pass-and-play", "smart", "standard");
                board.ShouldNotBeNull();
                logic.ShouldNotBeNull();
            }
        }
    }
}
