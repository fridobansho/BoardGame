namespace BoardGame.Tests.Implementations
{
    using System;
    using System.Collections.Generic;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.Checkers;
    using BoardGame.Library.Implementations.Chomp;
    using BoardGame.Library.Implementations.ConnectFour;
    using BoardGame.Library.Implementations.Scrabble;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using Moq;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class RandomAiPlayerShould
    {
        [Test]
        public void ThrowOnNullNameOrNullBoard()
        {
            Should.Throw<ArgumentNullException>(() => new RandomAiPlayer(null!));
            var ai = new RandomAiPlayer();
            Should.Throw<ArgumentNullException>(() => ai.GetMove(null!));
        }

        [Test]
        public void UseILegalMoveProviderWhenLogicImplementsIt()
        {
            var mockProvider = new Mock<ILegalMoveProvider>();
            var board = new Board(3, 3);
            var expected = new Location(2, 1);
            mockProvider.Setup(p => p.GetLegalMoves(board, It.IsAny<IPlayer>()))
                .Returns(new ILocation[] { expected });

            var ai = new RandomAiPlayer("Bot", mockProvider.Object);
            var move = ai.GetMove(board);

            move.ShouldBe(expected);
        }

        [Test]
        public void ReturnValidMoveAcrossCoreGames()
        {
            var tttLogic = new TicTacToeLogic();
            var tttBoard = new Board(3, 3);
            var tttAi = new RandomAiPlayer("TTT", tttLogic);
            tttLogic.MapPieces(new IPlayer[] { tttAi, new SimplePlayer("P2") });
            tttLogic.IsValidMove(tttBoard, tttAi.GetMove(tttBoard)).ShouldBeTrue();

            var c4Logic = new ConnectFourLogic();
            var c4Board = new Board(7, 6);
            var c4Ai = new RandomAiPlayer("C4", c4Logic);
            c4Logic.MapPieces(new IPlayer[] { c4Ai, new ConnectFourPlayer("P2") });
            c4Logic.IsValidMove(c4Board, c4Ai.GetMove(c4Board)).ShouldBeTrue();

            var chompLogic = new ChompLogic { IsMisere = true };
            var chompBoard = new Board(5, 4);
            var chompAi = new RandomAiPlayer("Chomp", chompLogic);
            chompLogic.InitializeBoard(chompBoard);
            chompLogic.IsValidMove(chompBoard, chompAi.GetMove(chompBoard)).ShouldBeTrue();

            var chkLogic = new CheckersLogic();
            var chkBoard = new Board(8, 8);
            var chkAi = new RandomAiPlayer("Chk", chkLogic);
            chkLogic.MapPieces(new IPlayer[] { chkAi, new SmartCheckersPlayer("P2") });
            chkLogic.InitializeBoard(chkBoard);
            chkLogic.IsValidMove(chkBoard, chkAi, chkAi.GetMove(chkBoard)).ShouldBeTrue();

            var scrabbleLogic = new ScrabbleLogic();
            var scrabbleBoard = new Board(15, 15);
            var scrabbleAi = new RandomAiPlayer("Scrabble", scrabbleLogic);
            scrabbleLogic.MapPieces(new IPlayer[] { scrabbleAi, new SmartScrabblePlayer("P2") });
            scrabbleLogic.InitializeBoard(scrabbleBoard);
            scrabbleLogic.IsValidMove(scrabbleBoard, scrabbleAi, scrabbleAi.GetMove(scrabbleBoard)).ShouldBeTrue();
        }
    }
}
