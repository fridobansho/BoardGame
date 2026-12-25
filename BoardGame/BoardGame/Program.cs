namespace BoardGame
{
    using Library.Implementations;
    using Library.Implementations.Checkers;
    using Library.Implementations.Chomp;
    using Library.Implementations.ConnectFour;
    using Library.Implementations.Hex;
    using Library.Implementations.Mancala;
    using Library.Implementations.Othello;
    using Library.Implementations.Scrabble;
    using Library.Implementations.Sudoku;
    using Library.Implementations.TicTacToe;
    using Library.Interfaces;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;

    public class Program
    {
        private static readonly HashSet<string> SupportedGames = new(StringComparer.OrdinalIgnoreCase)
        {
            "all", "connect4", "c4", "connectfour",
            "tictactoe", "ttt", "gomoku",
            "chomp", "nim", "othello", "hex",
            "checkers", "draughts", "breakthrough",
            "mancala", "scrabble", "sudoku"
        };

        public static int Main(string[] args)
        {
            if (args.Contains("--help") || args.Contains("-h"))
            {
                PrintHelp();
                return 0;
            }

            bool forceInPlace = args.Contains("--in-place");
            bool forceStream = args.Contains("--stream");
            bool useInPlace = !forceStream && (forceInPlace || !Console.IsOutputRedirected);

            bool forceAlt = args.Contains("--alt");
            bool forceNoAlt = args.Contains("--no-alt");
            bool useAlt = useInPlace && (forceAlt || (!forceNoAlt && !Console.IsOutputRedirected && !Console.IsInputRedirected));

            int turnDelayMs = useInPlace ? 300 : 0;
            string requestedGame = null;
            bool forceInteractive = args.Contains("--interactive") || args.Contains("-i");

            for (int i = 0; i < args.Length; i++)
            {
                var arg = args[i].ToLowerInvariant();
                if ((arg == "--game" || arg == "-g") && i + 1 < args.Length)
                {
                    requestedGame = args[++i].ToLowerInvariant();
                }
                else if ((arg == "--delay" || arg == "-d") && i + 1 < args.Length && int.TryParse(args[i + 1], out int delay))
                {
                    turnDelayMs = delay;
                    i++;
                }
                else if (!arg.StartsWith("-", StringComparison.Ordinal) && SupportedGames.Contains(arg))
                {
                    requestedGame = arg;
                }
            }

            if (requestedGame != null && !SupportedGames.Contains(requestedGame))
            {
                Console.Error.WriteLine($"Unknown game '{requestedGame}'. Run with --help to list supported games.");
                return 1;
            }

            InPlaceBoardRenderer inPlaceRenderer = null;
            ConsoleCancelEventHandler cancelHandler = (_, _) => inPlaceRenderer?.Dispose();
            Console.CancelKeyPress += cancelHandler;

            try
            {
                if (forceInteractive || (requestedGame == null && !Console.IsInputRedirected))
                {
                    if (useInPlace)
                    {
                        inPlaceRenderer = new InPlaceBoardRenderer(new ConsoleRenderer(), useAlternateScreen: useAlt);
                    }
                    RunInteractiveMenu(inPlaceRenderer, useAlt);
                    return 0;
                }

                requestedGame ??= "all";

                IBoardRenderer renderer;
                if (useInPlace)
                {
                    inPlaceRenderer = new InPlaceBoardRenderer(new ConsoleRenderer(), useAlternateScreen: useAlt);
                    if (useAlt)
                    {
                        inPlaceRenderer.EnterAlternateScreen();
                    }
                    renderer = inPlaceRenderer;
                }
                else
                {
                    renderer = new ConsoleRenderer();
                }

                bool effectiveInPlace = useInPlace && !Console.IsOutputRedirected;
                Console.WriteLine("========================================");
                Console.WriteLine("   BoardGame Multi-Game Engine (Linux)   ");
                Console.WriteLine($"   Render Mode: {(effectiveInPlace ? (useAlt ? "In-Place (TUI / Alternate Screen)" : "In-Place (TUI / No Scrolling)") : "Streaming (Log Output)")}");
                if (turnDelayMs > 0)
                {
                    Console.WriteLine($"   Turn Pacing: {turnDelayMs}ms per move");
                }
                Console.WriteLine("========================================");

                void RunDemoGame(string title, Func<(IBoard Board, IPlayer[] Players, IGameLogic Logic)> factory)
                {
                    inPlaceRenderer?.Reset();
                    if (useAlt) Console.Clear();
                    Console.WriteLine($"\n=== {title} ===");
                    var (b, players, logic) = factory();
                    PlayGame(b, players, logic, renderer, turnDelayMs);
                    if (requestedGame == "all" && turnDelayMs > 0) Thread.Sleep(1500);
                }

                if (requestedGame == "all" || requestedGame == "tictactoe" || requestedGame == "ttt")
                {
                    RunDemoGame("Tic-Tac-Toe (Minimax AI vs Easy AI)", () => (
                        new Board(3, 3),
                        new IPlayer[] { new MinimaxPlayer("Minimax (X)"), new RandomAiPlayer("Random (O)") },
                        new TicTacToeLogic()));
                }

                if (requestedGame == "all" || requestedGame == "gomoku")
                {
                    RunDemoGame("Gomoku 9x9 (Smart AI vs Easy AI)", () => (
                        new Board(9, 9),
                        new IPlayer[] { new MinimaxPlayer("Smart (X)"), new RandomAiPlayer("Random (O)") },
                        new TicTacToeLogic()));
                }

                if (requestedGame == "all" || requestedGame == "connect4" || requestedGame == "c4" || requestedGame == "connectfour")
                {
                    RunDemoGame("Connect Four (Smart AI vs Easy AI)", () => (
                        new Board(7, 6),
                        new IPlayer[] { new ConnectFourPlayer("Red (Smart)"), new RandomAiPlayer("Yellow (Random)") },
                        new ConnectFourLogic()));
                }

                if (requestedGame == "all" || requestedGame == "chomp")
                {
                    RunDemoGame("Chomp (Smart AI vs Easy AI)", () => (
                        new Board(5, 4),
                        new IPlayer[] { new SmartChompPlayer("SmartBot"), new RandomAiPlayer("RandomBot") },
                        new ChompLogic()));
                }

                if (requestedGame == "all" || requestedGame == "nim")
                {
                    RunDemoGame("Nim (Smart AI vs Easy AI)", () => (
                        new Board(7, 4),
                        new IPlayer[] { new SmartChompPlayer("SmartBot"), new RandomAiPlayer("RandomBot") },
                        new ChompLogic { IsRowOnlyNim = true, IsMisere = false }));
                }

                if (requestedGame == "all" || requestedGame == "othello")
                {
                    RunDemoGame("Othello (Smart AI vs Easy AI)", () => (
                        new Board(8, 8),
                        new IPlayer[] { new SmartOthelloPlayer("Black (Smart)", BlackPiece.Black.Value), new RandomAiPlayer("White (Random)") },
                        new OthelloLogic()));
                }

                if (requestedGame == "all" || requestedGame == "hex")
                {
                    RunDemoGame("Hex (Smart AI vs Easy AI)", () => (
                        new Board(7, 7),
                        new IPlayer[] { new SmartHexPlayer("Black (Smart)"), new RandomAiPlayer("White (Random)") },
                        new HexLogic()));
                }

                if (requestedGame == "all" || requestedGame == "checkers" || requestedGame == "draughts")
                {
                    RunDemoGame("Checkers (Smart AI vs Easy AI)", () => (
                        new Board(8, 8),
                        new IPlayer[] { new SmartCheckersPlayer("Red (Smart)"), new RandomAiPlayer("Black (Random)") },
                        new CheckersLogic()));
                }

                if (requestedGame == "all" || requestedGame == "breakthrough")
                {
                    RunDemoGame("Breakthrough (Smart AI vs Easy AI)", () => (
                        new Board(8, 8),
                        new IPlayer[] { new SmartCheckersPlayer("Red (Smart)"), new RandomAiPlayer("Black (Random)") },
                        new CheckersLogic { IsBreakthrough = true }));
                }

                if (requestedGame == "all" || requestedGame == "mancala")
                {
                    RunDemoGame("Mancala (Smart AI vs Easy AI)", () => (
                        new Board(6, 2),
                        new IPlayer[] { new SmartMancalaPlayer("SmartBot"), new RandomAiPlayer("RandomBot") },
                        new MancalaLogic()));
                }

                if (requestedGame == "all" || requestedGame == "scrabble")
                {
                    RunDemoGame("Scrabble (Smart AI vs Easy AI)", () => (
                        new Board(15, 15),
                        new IPlayer[] { new SmartScrabblePlayer("SmartBot"), new RandomAiPlayer("RandomBot") },
                        new ScrabbleLogic()));
                }

                if (requestedGame == "all" || requestedGame == "sudoku")
                {
                    RunDemoGame("Sudoku (Generated 9x9 Puzzle)", () => (
                        new Board(9, 9),
                        new IPlayer[] { new RandomAiPlayer("Solver") },
                        SudokuLogic.CreateDaily()));
                }

                return 0;
            }
            finally
            {
                Console.CancelKeyPress -= cancelHandler;
                inPlaceRenderer?.Dispose();
            }
        }

        private static void PrintHelp()
        {
            Console.WriteLine("BoardGame Multi-Game TUI");
            Console.WriteLine();
            Console.WriteLine("Usage:");
            Console.WriteLine("  dotnet run --project BoardGame/BoardGame/BoardGame.csproj -- [options] [game]");
            Console.WriteLine();
            Console.WriteLine("Games:");
            Console.WriteLine("  tictactoe (ttt, gomoku), connect4 (c4), chomp (nim), othello, hex, checkers (breakthrough), mancala, scrabble, sudoku, all");
            Console.WriteLine();
            Console.WriteLine("Options:");
            Console.WriteLine("  -i, --interactive   Launch the interactive game & settings menu");
            Console.WriteLine("  -g, --game <name>   Run automated AI vs AI demo for the specified game");
            Console.WriteLine("  -d, --delay <ms>    Turn pacing delay in milliseconds (default: 300 in-place, 0 stream)");
            Console.WriteLine("  --in-place          Render board in-place without scrolling");
            Console.WriteLine("  --stream            Stream board output line by line");
            Console.WriteLine("  --alt / --no-alt    Enable or disable alternate screen buffer");
            Console.WriteLine("  -h, --help          Show this help message");
        }

        private static void RunInteractiveMenu(InPlaceBoardRenderer inPlaceRenderer, bool useAlt)
        {
            IBoardRenderer streamRenderer = new ConsoleRenderer();

            while (true)
            {
                Console.WriteLine("\n========================================");
                Console.WriteLine("   BoardGame Multi-Game TUI");
                Console.WriteLine("========================================");
                Console.WriteLine("1. Tic-Tac-Toe & Gomoku");
                Console.WriteLine("2. Connect Four");
                Console.WriteLine("3. Chomp & Nim");
                Console.WriteLine("4. Othello (Reversi)");
                Console.WriteLine("5. Hex");
                Console.WriteLine("6. Checkers & Breakthrough");
                Console.WriteLine("7. Mancala");
                Console.WriteLine("8. Scrabble");
                Console.WriteLine("9. Sudoku (Solo)");
                Console.WriteLine("0. Exit");
                Console.Write("Select a game: ");

                var rawChoice = Console.ReadLine();
                if (rawChoice == null)
                {
                    return;
                }
                var gameChoice = rawChoice.Trim();
                if (gameChoice == "0" || string.Equals(gameChoice, "q", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                string gameKey = gameChoice switch
                {
                    "1" => "tictactoe",
                    "2" => "connect4",
                    "3" => "chomp",
                    "4" => "othello",
                    "5" => "hex",
                    "6" => "checkers",
                    "7" => "mancala",
                    "8" => "scrabble",
                    "9" => "sudoku",
                    _ => null
                };

                if (gameKey == null)
                {
                    Console.WriteLine("Invalid selection.");
                    continue;
                }

                string modeChoice = "1";
                bool smartAi = true;
                if (gameKey != "sudoku")
                {
                    Console.WriteLine("\nSelect Mode:");
                    Console.WriteLine("1. Human vs AI");
                    Console.WriteLine("2. Human vs Human");
                    Console.WriteLine("3. AI vs AI (Demo)");
                    Console.Write("Choice [1]: ");
                    var rawMode = Console.ReadLine();
                    if (rawMode == null) return;
                    modeChoice = rawMode.Trim();
                    if (string.IsNullOrEmpty(modeChoice)) modeChoice = "1";

                    if (modeChoice == "1" || modeChoice == "3")
                    {
                        Console.WriteLine("\nAI Difficulty:");
                        Console.WriteLine("1. Smart (Recommended)");
                        Console.WriteLine("2. Easy");
                        Console.Write("Choice [1]: ");
                        var rawDiff = Console.ReadLine();
                        if (rawDiff == null) return;
                        smartAi = rawDiff.Trim() != "2";
                    }
                }

                var (width, height, isNimVariant, isBreakthroughVariant) = PromptBoardConfig(gameKey);
                var board = new Board(width, height);
                IGameLogic logic = gameKey switch
                {
                    "tictactoe" => new TicTacToeLogic(),
                    "connect4" => new ConnectFourLogic(),
                    "chomp" => new ChompLogic { IsRowOnlyNim = isNimVariant, IsMisere = !isNimVariant },
                    "othello" => new OthelloLogic(),
                    "hex" => new HexLogic(),
                    "checkers" => new CheckersLogic { IsBreakthrough = isBreakthroughVariant },
                    "mancala" => new MancalaLogic(),
                    "scrabble" => new ScrabbleLogic(),
                    "sudoku" => new SudokuLogic(),
                    _ => new TicTacToeLogic()
                };

                IPlayer[] players = gameKey == "sudoku"
                    ? new IPlayer[] { new ConsolePlayer("Player 1") }
                    : new[]
                    {
                        modeChoice == "3" ? CreateAi(gameKey, smartAi, "AI 1", isFirst: true) : new ConsolePlayer("Player 1"),
                        modeChoice == "2" ? new ConsolePlayer("Player 2") : CreateAi(gameKey, smartAi, "AI", isFirst: false)
                    };

                bool hasHuman = players.Any(p => p is ConsolePlayer);
                int delay = hasHuman ? 0 : 300;
                // Use streaming renderer when human prompts write lines so cursor tracking cannot drift
                IBoardRenderer activeRenderer = (!hasHuman && inPlaceRenderer != null) ? inPlaceRenderer : streamRenderer;
                Console.WriteLine($"\nStarting {gameKey} ({width}x{height})...");
                if (!hasHuman && useAlt) inPlaceRenderer?.EnterAlternateScreen();
                try
                {
                    PlayGame(board, players, logic, activeRenderer, delay);
                }
                finally
                {
                    if (!hasHuman)
                    {
                        inPlaceRenderer?.Reset();
                        if (useAlt) inPlaceRenderer?.ExitAlternateScreen();
                    }
                }
            }
        }

        private static (int width, int height, bool isNim, bool isBreakthrough) PromptBoardConfig(string gameKey)
        {
            switch (gameKey)
            {
                case "tictactoe":
                    var tttSize = PromptChoice("Board Size: 1) 3x3  2) 4x4  3) 5x5  4) 9x9 (Gomoku)  5) 15x15 (Gomoku)", new[] { (3, 3), (4, 4), (5, 5), (9, 9), (15, 15) });
                    return (tttSize.Item1, tttSize.Item2, false, false);
                case "connect4":
                    var c4Size = PromptChoice("Board Size: 1) 7x6  2) 6x5  3) 8x7", new[] { (7, 6), (6, 5), (8, 7) });
                    return (c4Size.Item1, c4Size.Item2, false, false);
                case "chomp":
                    var chompChoice = PromptChoice("Variant / Size: 1) Chomp 5x4  2) Chomp 4x3  3) Nim (1-3-5-7)", new[] { (5, 4, false), (4, 3, false), (7, 4, true) });
                    return (chompChoice.Item1, chompChoice.Item2, chompChoice.Item3, false);
                case "hex":
                    var hexSize = PromptChoice("Board Size: 1) 7x7  2) 5x5  3) 11x11", new[] { (7, 7), (5, 5), (11, 11) });
                    return (hexSize.Item1, hexSize.Item2, false, false);
                case "checkers":
                    var chkChoice = PromptChoice("Ruleset: 1) Standard Draughts (8x8)  2) Breakthrough (8x8)", new[] { (8, 8, false), (8, 8, true) });
                    return (chkChoice.Item1, chkChoice.Item2, false, chkChoice.Item3);
                case "othello":
                    return (8, 8, false, false);
                case "mancala":
                    return (6, 2, false, false);
                case "scrabble":
                    return (15, 15, false, false);
                case "sudoku":
                    return (9, 9, false, false);
                default:
                    return (3, 3, false, false);
            }
        }

        private static T PromptChoice<T>(string prompt, T[] options)
        {
            Console.WriteLine($"\n{prompt}");
            Console.Write("Choice [1]: ");
            var input = Console.ReadLine()?.Trim();
            if (int.TryParse(input, out int idx) && idx >= 1 && idx <= options.Length)
            {
                return options[idx - 1];
            }
            return options[0];
        }

        private static IPlayer CreateAi(string gameKey, bool smart, string name, bool isFirst)
        {
            if (!smart)
            {
                return new RandomAiPlayer(name);
            }

            return gameKey switch
            {
                "tictactoe" => new MinimaxPlayer(name),
                "connect4" => new ConnectFourPlayer(name),
                "chomp" => new SmartChompPlayer(name),
                "othello" => new SmartOthelloPlayer(name, isFirst ? BlackPiece.Black.Value : WhitePiece.White.Value),
                "hex" => new SmartHexPlayer(name),
                "checkers" => new SmartCheckersPlayer(name, isFirst ? RedCheckerPiece.Red.Value : BlackCheckerPiece.Black.Value),
                "mancala" => new SmartMancalaPlayer(name),
                "scrabble" => new SmartScrabblePlayer(name),
                _ => new RandomAiPlayer(name)
            };
        }

        private static void PlayGame(IBoard board, IPlayer[] players, IGameLogic logic, IBoardRenderer renderer, int turnDelayMs)
        {
            var game = new Game(board, players, logic);
            var runner = new GameRunner(game, renderer, turnDelayMs);
            var winners = runner.RunGame().ToList();
            if (winners.Count == 1)
            {
                Console.WriteLine($"\nWinner: {winners[0].Name}!");
            }
            else if (winners.Count > 1)
            {
                Console.WriteLine("\nResult: Draw!");
            }
        }
    }
}
