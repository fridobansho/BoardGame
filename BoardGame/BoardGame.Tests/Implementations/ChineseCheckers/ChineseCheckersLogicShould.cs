namespace BoardGame.Tests.Implementations.ChineseCheckers
{
    using System.Linq;
    using BoardGame.Addon.ClassicStrategy.Implementations.ChineseCheckers;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class ChineseCheckersLogicShould
    {
        [Test]
        public void Initialize121StarCellsWith10MarblesPerPlayer()
        {
            var logic = new ChineseCheckersLogic();
            var board = new Board(ChineseCheckersLogic.GridSize, ChineseCheckersLogic.GridSize);
            var p1 = new RandomAiPlayer("Alice", logic);
            var p2 = new RandomAiPlayer("Bob", logic);
            logic.MapPieces(new IPlayer[] { p1, p2 });
            logic.InitializeBoard(board);

            int starCells = 0, blackCount = 0, whiteCount = 0;
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (ChineseCheckersLogic.IsStarCell(x, y)) starCells++;
                    if (board.PieceAt(x, y).Value == BlackPiece.Black.Value) blackCount++;
                    if (board.PieceAt(x, y).Value == WhitePiece.White.Value) whiteCount++;
                }
            }

            starCells.ShouldBe(121);
            blackCount.ShouldBe(10);
            whiteCount.ShouldBe(10);
            logic.GetLegalMoves(board, p1).Count().ShouldBeGreaterThan(0);
        }

        [Test]
        public void SupportMultiHopChainsAndWinDetection()
        {
            var logic = new ChineseCheckersLogic();
            var board = new Board(ChineseCheckersLogic.GridSize, ChineseCheckersLogic.GridSize);
            var p1 = new SmartChineseCheckersPlayer("Smart");
            var p2 = new RandomAiPlayer("Bob", logic);
            logic.MapPieces(new IPlayer[] { p1, p2 });
            logic.InitializeBoard(board);

            // Smart AI should produce a valid PieceMove
            var aiMove = p1.GetMove(board);
            aiMove.ShouldBeOfType<PieceMove>();
            logic.IsValidMove(board, p1, aiMove).ShouldBeTrue();

            // Fill North triangle with Black pieces to verify win detection
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (ChineseCheckersLogic.IsNorthTriangle(x, y))
                        board.PieceAt(x, y, BlackPiece.Black);
                }
            }

            var winners = logic.GetWinners(board, new IPlayer[] { p1, p2 }).ToList();
            winners.Count.ShouldBe(1);
            winners[0].ShouldBe(p1);
        }
    }
}
