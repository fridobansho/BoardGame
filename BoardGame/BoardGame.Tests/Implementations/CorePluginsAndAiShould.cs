namespace BoardGame.Tests.Implementations
{
    using System;
    using System.Linq;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.Checkers;
    using BoardGame.Library.Implementations.ConnectFour;
    using BoardGame.Library.Implementations.Othello;
    using BoardGame.Library.Implementations.Sudoku;
    using BoardGame.Library.Implementations.TicTacToe;
    using BoardGame.Library.Interfaces;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class CorePluginsAndAiShould
    {
        private sealed class FakePassHintPlugin : GamePluginBase
        {
            private readonly IMove _aiMove;
            public FakePassHintPlugin(IMove aiMove) => _aiMove = aiMove;
            public override string GameType => "fake_pass";
            public override string DisplayName => "Fake";
            public override (string Variant, IBoard Board, IGameLogic Logic) CreateGame(GameCreationOptions options)
                => ("standard", new Board(3, 3), new OthelloLogic());
            public override IPlayer CreateSmartAiPlayer(string name, IGameLogic gameLogic)
                => new FixedMovePlayer(name, _aiMove);
        }

        private sealed class FixedMovePlayer : IPlayer
        {
            private readonly IMove _move;
            public FixedMovePlayer(string name, IMove move) { Name = name; _move = move; }
            public string Name { get; }
            public ILocation GetMove(IBoard board) => (ILocation)_move;
        }

        private sealed class PassValidatingLogic : IMoveGameLogic
        {
            public System.Collections.Generic.IDictionary<IPlayer, IPiece> PlayerPieces { get; } = new System.Collections.Generic.Dictionary<IPlayer, IPiece>();
            public void MapPieces(System.Collections.Generic.IEnumerable<IPlayer> players) { }
            public void InitializeBoard(IBoard board) { }
            public IPiece GetPiece(IPlayer player) => BlankPiece.Blank;
            public bool IsValidMove(IBoard board, ILocation move) => move != null && move.X == -1 && move.Y == 0;
            public bool IsValidMove(IBoard board, IPlayer player, IMove move) => move is ILocation l && l.X == -1 && l.Y == 0;
            public bool ApplyMove(IBoard board, IPlayer player, ILocation move) => true;
            public bool ApplyMove(IBoard board, IPlayer player, IMove move) => true;
            public System.Collections.Generic.IEnumerable<IPlayer> GetWinners(IBoard board, System.Collections.Generic.IEnumerable<IPlayer> players) => Array.Empty<IPlayer>();
        }

        [Test]
        public void GamePluginBaseRejectsMinusOneMinusOneButAllowsValidNegativePassHint()
        {
            var board = new Board(3, 3);
            var logic = new PassValidatingLogic();
            var player = new SimplePlayer("P1");

            var badPlugin = new FakePassHintPlugin(new Location(-1, -1));
            badPlugin.GetHint(board, logic, player).ShouldBeNull();

            var passPlugin = new FakePassHintPlugin(new Location(-1, 0));
            var hint = passPlugin.GetHint(board, logic, player);
            hint.ShouldNotBeNull();
            hint.IsPass.ShouldBeTrue();
            hint.X.ShouldBe(-1);
            hint.Y.ShouldBe(0);
        }

        [Test]
        public void CorePluginsProvideLegalHintsForBothPlayersAndHandleFullBoards()
        {
            var corePlugins = GamePluginRegistry.CreateCoreRegistry().GetAllPlugins().ToList();
            corePlugins.Count.ShouldBe(5);

            foreach (var plugin in corePlugins)
            {
                var (variant, board, logic) = plugin.CreateGame(new GameCreationOptions("pass-and-play", "smart", "standard"));
                var p1 = new SimplePlayer("Alice");
                var p2 = new SimplePlayer("Bob");
                var players = plugin.IsSoloOnlyPuzzle ? new[] { p1 } : new[] { p1, p2 };
                logic.MapPieces(players);
                logic.InitializeBoard(board);

                foreach (var player in players)
                {
                    var hint = plugin.GetHint(board, logic, player, AiStance.Neutral);
                    hint.ShouldNotBeNull($"Expected hint for {plugin.GameType}/{variant}/{player.Name}");
                    if (plugin is SudokuPlugin)
                    {
                        hint.Digit.ShouldNotBeNull();
                        ((IMoveGameLogic)logic).IsValidMove(board, player, new SudokuMove(hint.X!.Value, hint.Y!.Value, hint.Digit!.Value)).ShouldBeTrue();
                    }
                    else if (hint.ToX.HasValue && hint.ToY.HasValue)
                    {
                        ((IMoveGameLogic)logic).IsValidMove(board, player, new PieceMove(hint.X!.Value, hint.Y!.Value, hint.ToX.Value, hint.ToY.Value)).ShouldBeTrue();
                    }
                    else
                    {
                        logic.IsValidMove(board, new Location(hint.X!.Value, hint.Y!.Value)).ShouldBeTrue();
                    }
                }
            }

            // Full Tic-Tac-Toe board returns null hint
            var tttPlugin = new TicTacToePlugin();
            var (_, tttBoard, tttLogic) = tttPlugin.CreateGame(new GameCreationOptions("pass-and-play", "smart", "standard"));
            var tp1 = new SimplePlayer("X");
            var tp2 = new SimplePlayer("O");
            tttLogic.MapPieces(new[] { tp1, tp2 });
            for (int x = 0; x < 3; x++)
                for (int y = 0; y < 3; y++)
                    tttBoard.PieceAt(x, y, (x + y) % 2 == 0 ? XPiece.X : OPiece.O);
            tttPlugin.GetHint(tttBoard, tttLogic, tp1).ShouldBeNull();
        }

        [Test]
        public void SmartOthelloPlayerHandlesNullForcedPassAndStances()
        {
            Should.Throw<ArgumentNullException>(() => new SmartOthelloPlayer(null));
            var smart = new SmartOthelloPlayer("OthelloBot", BlackPiece.Black.Value);
            smart.GetMove(null).ShouldBeNull();

            // Board with no legal Black moves returns null
            var empty = new Board(8, 8);
            smart.GetMove(empty).ShouldBeNull();

            var logic = new OthelloLogic();
            var board = new Board(8, 8);
            var p2 = new SimplePlayer("White");
            logic.MapPieces(new IPlayer[] { smart, p2 });
            logic.InitializeBoard(board);
            foreach (var stance in new[] { AiStance.Neutral, AiStance.Aggressive, AiStance.Passive, AiStance.CounterDraw })
            {
                smart.Stance = stance;
                var mv = smart.GetMove(board);
                mv.ShouldNotBeNull();
                logic.IsValidMove(board, smart, mv).ShouldBeTrue();
            }
        }

        [Test]
        public void SmartCheckersPlayerHandlesNullBreakthroughBlockadeAndStances()
        {
            Should.Throw<ArgumentNullException>(() => new SmartCheckersPlayer(null));
            var smart = new SmartCheckersPlayer("CheckerBot", RedCheckerPiece.Red.Value);
            smart.GetMove(null).ShouldNotBeNull();

            // No pieces / no legal moves -> (-1, -1)
            var empty = new Board(8, 8);
            var noMove = smart.GetMove(empty);
            noMove.X.ShouldBe(-1);
            noMove.Y.ShouldBe(-1);

            // Breakthrough mode returns valid forward/diagonal move
            var btLogic = new CheckersLogic { IsBreakthrough = true };
            var btBoard = new Board(8, 8);
            var btBot = new CheckersPlugin().CreateSmartAiPlayer("BT", btLogic);
            var btOpp = new SimplePlayer("Opp");
            btLogic.MapPieces(new IPlayer[] { btBot, btOpp });
            btLogic.InitializeBoard(btBoard);
            var btMove = btBot.GetMove(btBoard);
            btMove.ShouldBeOfType<PieceMove>();
            btLogic.IsValidMove(btBoard, btBot, btMove).ShouldBeTrue();

            // Blockade awareness: Red can move (3,4)->(2,3) or (4,3), check legal move returned across stances
            var stdLogic = new CheckersLogic();
            var stdBoard = new Board(8, 8);
            stdLogic.MapPieces(new IPlayer[] { smart, btOpp });
            stdLogic.InitializeBoard(stdBoard);
            foreach (var stance in new[] { AiStance.Aggressive, AiStance.Passive, AiStance.CounterDraw })
            {
                smart.Stance = stance;
                var mv = smart.GetMove(stdBoard);
                stdLogic.IsValidMove(stdBoard, smart, mv).ShouldBeTrue();
            }
        }

        [Test]
        public void CheckersPluginNormalizesUnknownVariantAndCasualMessage()
        {
            var plugin = new CheckersPlugin();
            var (variant, _, logic) = plugin.CreateGame(new GameCreationOptions("pass-and-play", "smart", "bogus"));
            variant.ShouldBe("standard");
            ((CheckersLogic)logic).MandatoryCapture.ShouldBeTrue();
            plugin.GetInvalidMoveMessage("casual").ShouldNotContain("Mandatory");
        }
    }
}
