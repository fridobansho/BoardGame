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

## Web & Offline Parity (`BoardGame.Web`)

- **Online Mode**: `SessionManager` + `GameSession` wrap `BoardGame.Library` instances with SQLite persistence, Server-Sent Events (SSE), and token-gated Wi-Fi Room multiplayer.
- **Offline / PWA / Android Mode**: `wwwroot/js/offline-engine.js` mirrors all 11 games, variants, and AI strategies client-side when the server is unreachable.
