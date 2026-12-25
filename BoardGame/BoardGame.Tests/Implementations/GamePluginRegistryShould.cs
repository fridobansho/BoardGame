namespace BoardGame.Tests.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using BoardGame.Library.Implementations;
    using BoardGame.Library.Implementations.Checkers;
    using BoardGame.Library.Implementations.Chomp;
    using BoardGame.Library.Implementations.ConnectFour;
    using BoardGame.Library.Implementations.Scrabble;
    using BoardGame.Library.Interfaces;
    using Moq;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class GamePluginRegistryShould
    {
        [Test]
        public void RegisterAllBuiltInPlugins()
        {
            var plugins = GamePluginRegistry.CreateCoreRegistry().GetAllPlugins();
            plugins.Count.ShouldBe(5);
            plugins.Select(p => p.GameType).ShouldBe(
                new[] { "connect4", "tictactoe", "othello", "checkers", "sudoku" },
                ignoreOrder: true);
        }

        [Test]
        public void ResolveAliasesWithDefaultVariantsAndDimensions()
        {
            var (tttPlugin, gVariant, gWidth, gHeight) = GamePluginRegistry.Default.Resolve("gomoku", "standard", null, null);
            tttPlugin.GameType.ShouldBe("tictactoe");
            gVariant.ShouldBe("gomoku");
            gWidth.ShouldBe(15);
            gHeight.ShouldBe(15);

            var (chompPlugin, nimVariant, _, _) = GamePluginRegistry.Default.Resolve("nim", "misere", null, null);
            chompPlugin.GameType.ShouldBe("chomp");
            nimVariant.ShouldBe("nim_misere");

            var (chkPlugin, btVariant, _, _) = GamePluginRegistry.Default.Resolve("breakthrough", "standard", null, null);
            chkPlugin.GameType.ShouldBe("checkers");
            btVariant.ShouldBe("breakthrough");
        }

        [Test]
        public void SupportCustomPluginRegistration()
        {
            var registry = new GamePluginRegistry();
            var mockPlugin = new Mock<IGamePlugin>();
            mockPlugin.Setup(p => p.GameType).Returns("custom_hex_chess");
            mockPlugin.Setup(p => p.Aliases).Returns(new[] { new GameAlias("hchess", "blitz") });

            registry.Register(mockPlugin.Object);

            registry.TryGetPlugin("custom_hex_chess", out var direct).ShouldBeTrue();
            direct.ShouldBe(mockPlugin.Object);

            var (resolved, variant, _, _) = registry.Resolve("hchess", "standard", null, null);
            resolved.ShouldBe(mockPlugin.Object);
            variant.ShouldBe("blitz");
        }

        [Test]
        public void ProvideLegalMovesViaILegalMoveProviderOnPreviouslyHardcodedGames()
        {
            var c4 = new ConnectFourLogic();
            var c4Board = new Board(7, 6);
            c4.GetLegalMoves(c4Board, new RandomAiPlayer("P1", c4)).Count.ShouldBe(7);

            var chomp = new ChompLogic { IsMisere = true };
            var chompBoard = new Board(5, 4);
            chomp.InitializeBoard(chompBoard);
            var chompMoves = chomp.GetLegalMoves(chompBoard, new RandomAiPlayer("P1", chomp));
            chompMoves.Count.ShouldBe(19); // 20 squares minus (0,0) poison in misere mode

            var checkers = new CheckersLogic();
            var chkBoard = new Board(8, 8);
            var chkP1 = new RandomAiPlayer("P1", checkers);
            var chkP2 = new RandomAiPlayer("P2", checkers);
            checkers.MapPieces(new IPlayer[] { chkP1, chkP2 });
            checkers.InitializeBoard(chkBoard);
            checkers.GetLegalMoves(chkBoard, chkP1).Count.ShouldBe(7);

            var scrabble = new ScrabbleLogic();
            var scrabbleBoard = new Board(15, 15);
            var scrP1 = new RandomAiPlayer("P1", scrabble);
            var scrP2 = new RandomAiPlayer("P2", scrabble);
            scrabble.MapPieces(new IPlayer[] { scrP1, scrP2 });
            scrabble.InitializeBoard(scrabbleBoard);
            scrabble.GetLegalMoves(scrabbleBoard, scrP1).Count.ShouldBeGreaterThan(0);
        }

        [Test]
        public void CleanStaleAliasesThrowOnEmptyRegistryAndResolvePackMetadataViaAlias()
        {
            var empty = new GamePluginRegistry();
            Should.Throw<InvalidOperationException>(() => empty.Resolve("connect4", "standard", null, null));

            var reg = new GamePluginRegistry();
            var p1 = new Mock<IGamePlugin>();
            p1.Setup(p => p.GameType).Returns("demo");
            p1.Setup(p => p.Aliases).Returns(new[] { new GameAlias("oldalias") });
            reg.Register(p1.Object, new GamePackMetadata("pack-a", "Pack A", false));
            reg.TryGetPlugin("oldalias", out _).ShouldBeTrue();
            reg.GetPackMetadata("oldalias").PackId.ShouldBe("pack-a");

            var p2 = new Mock<IGamePlugin>();
            p2.Setup(p => p.GameType).Returns("demo");
            p2.Setup(p => p.Aliases).Returns(new[] { new GameAlias("newalias") });
            reg.Register(p2.Object);
            reg.TryGetPlugin("oldalias", out _).ShouldBeFalse();
            reg.TryGetPlugin("newalias", out _).ShouldBeTrue();
        }
    }
}
