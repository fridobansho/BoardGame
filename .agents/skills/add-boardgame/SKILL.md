---
name: add-boardgame
description: >-
  Use this skill when adding a new board game, puzzle, or play mode to the
  BoardGame C#/.NET 8 library/addons, ASP.NET Core web app, and NUnit/JS test suites.
---

# Adding a New Game or Mode to BoardGame

## 1. Engine Implementation (`BoardGame.Library`)
1. Add game logic under `BoardGame/BoardGame.Library/Implementations/<GameName>/`:
   - Implement `IMoveGameLogic` (supporting `Location`, `PieceMove`, `WordMove`, or `SudokuMove`).
   - If supporting both `PieceMove` and `Location`, always check `move is PieceMove` **before** `move is Location` (`PieceMove` inherits `Location`).
   - Implement optional capability interfaces as needed: `IScoredGameLogic`, `ICustomStateGameLogic`, `ITurnFlowGameLogic` (extra turns/passes), `ILegalMoveProvider`, `IGameViewStateProvider` (racks/redacted state), and `IPostMoveInfoProvider` (post-move text/coords for stochastic/dice games).
2. Add a `<GameName>Plugin : GamePluginBase` and register it in `GamePluginRegistry.CreateDefaultRegistry()` (`BoardGame/BoardGame.Library/Implementations/GamePluginRegistry.cs`). `GameSession` and `GameFactory` resolve plugins automatically—do not add per-game `switch` branches in `GameSession.cs`.

## 2. Frontend Plugin & UI (`BoardGame.Web/wwwroot`)
1. Create `BoardGame/BoardGame.Web/wwwroot/js/games/<id>.js` exporting `{ meta, engine, render }`, and register it in `BUILTIN_PLUGINS` in `BoardGame/BoardGame.Web/wwwroot/js/game-registry.js`:
   - Implement `engine.getPostMoveInfo(s, playerIndex)` if move text/coordinates are determined during `applyPreparedMove` (e.g., dice rolls).
   - In `render(session, ctx)`, gate interactive actions with `session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null`, and dispatch moves via `ctx.submitMove(x, y)`, `ctx.submitPieceMove(...)`, or `ctx.submitWordMove(...)` (never `ctx.makeMove`).
   - For games where tokens start off-board (`pos === 0`), render starting token indicators in the HUD/controls from turn 0.
2. Add the game pill button (with matching `data-category`) to `#group-game`, `#group-setting-fav`, and `#group-lb-filter` in `BoardGame/BoardGame.Web/wwwroot/index.html` (and add any new category pill to `#group-game-category` and `#group-setting-fav-category`).
3. Add styles in the addon's `css/` (and register in `addon.manifest.json`, bumping `version`) or `BoardGame.Web/wwwroot/css/games.css`; bump `?v=N` on `style.css`/`app.js` in `index.html` and `CACHE_NAME` in `sw.js` (keep `game-registry.js` import specifiers identical across all modules).

## 3. Verification
1. Add unit/session tests in `BoardGame/BoardGame.Tests/Implementations/<GameName>/`, add a `TestCase` in `GameComplianceShould.cs`, and update the built-in plugin count in `GamePluginRegistryShould.cs` and `BoardGame/BoardGame.Tests/js/client-modules.test.mjs`.
2. Run:
   - `/home/linuxbrew/.linuxbrew/bin/node -c BoardGame/BoardGame.Web/wwwroot/js/app.js`
   - `PATH="/home/linuxbrew/.linuxbrew/bin:$PATH" node BoardGame/BoardGame.Tests/verify-offline-engine.mjs && PATH="/home/linuxbrew/.linuxbrew/bin:$PATH" node --test BoardGame/BoardGame.Tests/js/*.test.mjs`
   - `export PATH="/var/home/david/.dotnet:/home/linuxbrew/.linuxbrew/bin:$PATH" && dotnet build BoardGame/BoardGame.sln --configuration Release --no-restore && dotnet test BoardGame/BoardGame.sln --configuration Release --no-build`
3. Restart `boardgame-web.service` if C# library/DTOs changed, and smoke-test `POST http://localhost:5000/api/session/new` + `/move`.
