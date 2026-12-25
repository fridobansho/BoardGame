# BoardGame Architecture

## Core Engine (`BoardGame.Library`)

`BoardGame.Library` separates board state, player decision-making, game rules, and rendering:

- **`IBoard` / `Board`**: 2D grid of `IPiece` cells with bounds validation.
- **`IMove` / `ILocation`**: Base move contract (`Location`, `PieceMove`, `SudokuMove`, `WordMove`).
- **`IGameLogic`**: Core rule contract (`MapPieces`, `InitializeBoard`, `IsValidMove`, `ApplyMove`, `GetWinners`).
- **Additive Capability Interfaces**:
  - `IMoveGameLogic`: Player-aware `IMove` validation and application.
  - `ILegalMoveProvider`: Enumerates legal moves for AI players and compliance testing.
  - `IScoredGameLogic`: Exposes per-player scores (e.g., Othello, Mancala, Scrabble, Sudoku, Minesweeper).
  - `ICustomStateGameLogic`: Serializes and restores game-specific state for SQLite persistence and undo.
- **`IGame` / `Game` & `IGameRunner` / `GameRunner`**: Turn loop orchestration and optional `IBoardRenderer` output.
- **Core + Addon Plugin Registry (`GamePluginRegistry`)**: `CreateCoreRegistry()` registers the 5 built-in games (`connect4`, `tictactoe`, `othello`, `checkers`, `sudoku`). Six modular addon packs under `BoardGame/Addons/` (staged into `addons/` on Release builds) contribute 19 additional games for a total of 24.

## Web & Offline Parity (`BoardGame.Web`)

- **Online Mode**: `SessionManager` + `GameSession` wrap `BoardGame.Library` and addon plugin instances with SQLite persistence, Server-Sent Events (SSE), and token-gated Wi-Fi Room multiplayer (with fail-closed hidden-state redaction).
- **Offline / PWA / Android Mode**: `wwwroot/js/offline-engine.js` plus staged `addons/*/wwwroot/` assets mirror all 24 games, variants, and AI strategies client-side when the server is unreachable.
