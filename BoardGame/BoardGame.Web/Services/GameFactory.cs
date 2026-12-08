namespace BoardGame.Web.Services;

using BoardGame.Library.Enumerations;
using BoardGame.Library.Implementations;
using BoardGame.Library.Interfaces;

public static class GameFactory
{
    public static bool IsSoloOnlyPuzzle(string gameType)
    {
        return GamePluginRegistry.Default.TryGetPlugin(gameType, out var plugin) && plugin.IsSoloOnlyPuzzle;
    }

    public static (string GameType, string Variant, IBoard Board, IGameLogic GameLogic) CreateGame(
        string? rawGameType,
        string mode,
        string aiDifficulty,
        string variant,
        int? customWidth = null,
        int? customHeight = null)
    {
        var (plugin, normVariant, width, height) = GamePluginRegistry.Default.Resolve(
            rawGameType ?? string.Empty,
            variant,
            customWidth,
            customHeight);

        var (finalVariant, board, gameLogic) = plugin.CreateGame(
            new GameCreationOptions(mode, aiDifficulty, normVariant, width, height));

        return (plugin.GameType, finalVariant, board, gameLogic);
    }

    public static IPlayer CreateAiPlayer(
        string gameType,
        string difficulty,
        string name,
        IGameLogic? gameLogic = null,
        AiStance stance = AiStance.Neutral)
    {
        if (difficulty != "smart")
        {
            return new RandomAiPlayer(name, gameLogic);
        }

        if (GamePluginRegistry.Default.TryGetPlugin(gameType, out var plugin))
        {
            var smartAi = gameLogic != null ? plugin.CreateSmartAiPlayer(name, gameLogic) : plugin.CreateSmartAiPlayer(name, null!);
            if (smartAi != null)
            {
                if (smartAi is IStanceAwarePlayer stanceAware)
                {
                    stanceAware.Stance = stance;
                }
                return smartAi;
            }
        }

        return new RandomAiPlayer(name, gameLogic);
    }

    public static IMove? SelectFallbackAiMove(
        string gameType,
        IBoard board,
        IGameLogic gameLogic,
        IPlayer aiPlayer,
        Func<IPlayer, IMove, bool> isMoveValid)
    {
        if (GamePluginRegistry.Default.TryGetPlugin(gameType, out var plugin))
        {
            return plugin.SelectFallbackAiMove(board, gameLogic, aiPlayer, isMoveValid);
        }

        for (int x = 0; x < board.Width; x++)
        {
            for (int y = 0; y < board.Height; y++)
            {
                var loc = new Location(x, y);
                if (isMoveValid(aiPlayer, loc))
                {
                    return loc;
                }
            }
        }

        return null;
    }

    public static string GetInvalidMoveMessage(string gameType, string variant = "standard")
    {
        return GamePluginRegistry.Default.TryGetPlugin(gameType, out var plugin)
            ? plugin.GetInvalidMoveMessage(variant)
            : "Invalid move.";
    }
}
