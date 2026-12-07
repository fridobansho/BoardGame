---
name: add-boardgame
description: >-
  Use this skill when adding a new board game, puzzle, or play mode to the
  BoardGame C#/.NET 8 library/addons, ASP.NET Core web app, and NUnit/JS test suites.
---

# Adding a New Game or Mode to BoardGame

## 1. Engine & Plugin (`BoardGame.Addons` or `BoardGame.Library`)
1. Place expansion games under `BoardGame/Addons/BoardGame.Addon.<Pack>/Implementations/<GameName>/` (core built-in games live in `BoardGame.Library`, registered in `GamePluginRegistry.CreateCoreRegistry()`).
2. Implement `IMoveGameLogic` (and optional `IScoredGameLogic`, `ICustomStateGameLogic`, `ITurnFlowGameLogic`, `IGameViewStateProvider`, `ILegalMoveProvider`, `ITerminalStateGameLogic`, `IPostMoveInfoProvider`).
3. Implement `IGamePlugin` via `GamePluginBase`:
   - Set `GameType`, `DisplayName`, `ShortName`, `Icon`, `CategoryId`, `CategoryLabel`, `CategoryIcon`, `PackId`, `PackName`, `IsBuiltIn`, `DefaultWidth`, `DefaultHeight`, `SupportsSolo`, `SupportsDaily`, `SupportsHeadToHead`, `Variants`, `GridOptions`, and `RulesSummary`.
   - Override `TryParseMove`, `CreateGame`, and `CreateSmartAiPlayer` as needed (no per-game switch is needed in `GameSession.cs`).
4. Add the pack's JS/CSS paths to `addon.manifest.json` (`Directory.Build.targets` stages DLLs, manifests, `wwwroot/`, and `shared.js` into `addons/<pack-id>/` on build).

## 2. Frontend Plugin & Offline Parity
1. Create `wwwroot/js/<game>.js` in the addon (or `BoardGame.Web/wwwroot/js/games/` for core) exporting `default { meta, engine, render }`:
   - `meta.category` **must** match the C# `CategoryId` (e.g., `puzzles`, `race`, `card`, `deduction`, `territory`).
   - `engine` hooks for `offline-engine.js`: `normalizeConfig`, `initializeBoard(s)`, `isValidLoc` / `validateSpecialMove(s, playerIndex, req, playerName)`, `applyPreparedMove(s, playerIndex, move)`, `shouldKeepTurn(s)`, `getWinners(s)`, `selectAiMove(s, playerIndex, isSmart)`.
   - `shared.js` signatures: `randInt(max)` (single bound, not `(min, max)`) and `getDailySeedInt(new Date(), salt)`.
2. Do **not** hardcode category/game pills in `index.html` or renderers in `renderers.js` — `GET /api/catalog`, `game-registry.js`, and `app.js` render them dynamically.
3. Bump `?v=N` on any modified static imports (`index.html`, `style.css`, `app.js`).

## 3. Verification
1. Add unit, `GameSession`, and `GameComplianceShould` tests in `BoardGame/BoardGame.Tests/` (`TestAddonSetup.cs` loads staged addons automatically) and offline tests in `BoardGame/BoardGame.Tests/js/offline-engine.test.mjs`.
2. Run:
   - `export PATH="/var/home/david/.dotnet:/home/linuxbrew/.linuxbrew/bin:$PATH"`
   - `dotnet build BoardGame/BoardGame.sln --configuration Release --no-restore && dotnet test BoardGame/BoardGame.sln --configuration Release --no-build`
   - `node BoardGame/BoardGame.Tests/verify-offline-engine.mjs && node --test BoardGame/BoardGame.Tests/js/*.test.mjs`
   - `./build-offline-web.sh`
3. Restart `boardgame-web.service` (`BypassSandbox: true`) if C# DTOs/addons changed and smoke-test `GET /api/catalog` and `POST /api/session/new`.
