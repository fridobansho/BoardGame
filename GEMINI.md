# BoardGame Workspace Guidelines

## Build, Test & Runtime
- `dotnet` is installed at `/var/home/david/.dotnet`; prepend `/var/home/david/.dotnet:/home/linuxbrew/.linuxbrew/bin` to `PATH` before running `dotnet build` or `dotnet test`. Always pass `--no-restore` to `dotnet build` and `dotnet test` in sandbox mode (automatic NuGet restore fails on mutex locks like `'NuGet-Migrations'`).
- Use `TARGET_DIR="." ./setup-and-test.sh` (or `./setup-and-test.sh --publish`) when running locally to avoid creating a nested `BoardGame-workspace/` clone.
- In `BoardGame.Tests`, use `CreateIsolatedSessionManager()` (unique temp SQLite DB) instead of `new SessionManager()` so tests do not share `boardgame.db`.
- Validate all edited frontend ES modules with `/home/linuxbrew/.linuxbrew/bin/node -c` (e.g., `app.js`, `renderers.js`, `game-registry.js`).
- `boardgame-web.service` (`Type=simple`) runs `run-service.sh`, which launches `dotnet watch --non-interactive run --no-launch-profile` with `ASPNETCORE_URLS` exported (binding `0.0.0.0:5000` and `0.0.0.0:5001` when `certs/boardgame.pfx` exists). Restart `boardgame-web.service` after adding `<EmbeddedResource>` files or changing DTOs/endpoints. Use `BypassSandbox: true` for `systemctl --user`, `journalctl --user`, and `localhost:5000` HTTP smoke tests (sandbox network proxy returns `403`).
- Bump `?v=N` cache-busting query strings across the full import chain whenever static assets change (`renderers.js?v=N` in `app.js`, `games.css?v=N` in `style.css`, and `style.css?v=N` / `app.js?v=N` in `index.html`).
- **Android APK asset sync**: After changing `BoardGame.Web/wwwroot` assets, also rebuild `dist/BoardGame-Android.apk` (`BypassSandbox: true`, `ANDROID_SDK_ROOT=/home/david/Android/Sdk`, `PATH="/home/linuxbrew/.linuxbrew/opt/openjdk/bin:/home/linuxbrew/.linuxbrew/bin:$PATH" ./build-android.sh`) so the offline Android app and Settings APK download stay current. If `d8` (`build-tools/34.0.0`) throws an NPE under `openjdk` 27 and no Java files changed, package the existing `classes.dex` from `dist/BoardGame-Android.apk` into `unaligned.apk`, then `zipalign` and `apksigner sign`.
- Git operations: `.git` internals are read-only in sandbox mode; commands modifying git state or index (`git add`, `git commit`, `git checkout`, `git stash`) must run with `BypassSandbox: true`. Read-only commands (`git status`, `git diff`, `git log`, `git show`) run sandboxed.

## UI & Game Mode Invariants
- **Mode gating**: `Daily Puzzle` (`daily`) and `Solo` (`solo`) modes must only be offered for puzzle or set-piece games (`supportsDaily` / `supportsSolo` in `GAME_REGISTRY`), never for standard head-to-head games.
- **Responsive dropdown sync**: When synchronizing `.pill-group` controls into `<select class="responsive-select">` dropdowns, always query `.pill-btn:not(.hidden)` so category-filtered games and hidden mode options never appear in mobile dropdowns.
- **Daily puzzle integrity**: Never seed `new Random(yyyyMMdd)` directly against a sorted list for daily puzzles (the first sample steps linearly); use a deterministic hash or pre-shuffled schedule. Prevent `Undo` and daily rematch/repeat-session leaderboard farming in deduction puzzles like Wordle.
- **Fluid tablet & viewport scaling**: Keep `.app-container` and `.board-container` at `max-width: 100%` (no `600px`/`480px` shell cap) and apply fluid `min(<vw>, max(..., calc(100dvh - ...)), <max>)` board sizing directly on base selectors rather than gating behind `@media (min-width: 640px)`, so high-DPR tablets (`< 640px` CSS width) and landscape viewports scale without sidebars or vertical overflow.

## Engine & Web Session Invariants
- **Player reference mapping**: `IGameLogic.PlayerPieces` uses `IPlayer` reference equality; when a guest joins a Wi-Fi room (`JoinRoomAsGuest`), mutate the existing `Players[1]` name or re-run `GameLogic.MapPieces(Players)` so Player 2 moves do not throw `ArgumentOutOfRangeException`.
- **Draw detection (`GetWinners`)**: `BoardGame.Library` implementations return *all* players (`winners.Count > 1`) on a full-board draw; `GameSession` must require `winners.Count == 1` for a win and treat `winners.Count > 1` as a draw.
- **Stateful logic reset & undo**: Reset internal `IGameLogic` flags (e.g., `ChompLogic.PoisonEaten` / `LastPlayerWhoMoved`) inside `InitializeBoard()` and recompute/restore them on `Undo()` so rematches and undos never inherit stale game-over state.
- **Replay & web payload hygiene**: Replay scrubbers must render stored `MoveHistory[stepIndex].grid` snapshots (skipping `MoveNumber: 0` with `null` coordinates in any fallback), frontend `fetch` bodies must match C# DTO field names (e.g., `playerIndex`), and user/host strings must be passed through `escapeHtml(...)` before `innerHTML` insertion.
- **Pre-merge verification**: Ensure `GameSession` tests cover Wi-Fi room guest moves, board-full draws, and rematch/undo cycles before merging to `master`.

## Console & TUI Invariants
- **Scroll-proof in-place rendering**: In-place console rendering must never rely on absolute `Console.SetCursorPosition(left, top)`. Use relative ANSI cursor movement (`\x1b[{N}F` - Cursor Previous Line) and line clearing (`\x1b[2K`) so rendering remains intact regardless of viewport position.
- **Alternate screen buffer**: Interactive full-screen animations or demo runners must use the xterm alternate screen buffer (`\x1b[?1049h` / `\x1b[?1049l`) to prevent polluting the user's terminal scrollback, auto-falling back to stream mode when output is redirected.
- **Terminal recovery**: Always register `Console.CancelKeyPress` (Ctrl+C) and `IDisposable` cleanup when hiding the cursor (`\x1b[?25l`) or entering the alternate screen buffer, guaranteeing the host terminal is restored even if interrupted.
- **Sequential demo pacing**: Clear the screen (`Console.Clear()`) between sequential games in multi-game TUI demos so tall grids (like Connect Four) always start at row 1.
