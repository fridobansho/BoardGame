# BoardGame

A multi-game board game engine written in C# / .NET 8, featuring terminal TUI demos and a mobile-friendly local web app with real-time multiplayer.

## Games Included (24 Total: 5 Core + 19 Across 6 Addon Packs)

### Core Built-Ins (`BoardGame.Library`)
- 🔴 **Connect Four**: 7×6 gravity grid (`standard`, `connect5`, `misere`).
- ❌ **Tic-Tac-Toe / Gomoku**: 3×3 Minimax solver or 15×15 Gomoku (`standard`, `gomoku`, `exact5`, `misere`).
- ⚫ **Othello (Reversi)**: 8×8 disc-flipping strategy (`standard`, `reversed`).
- ♟️ **Checkers / Breakthrough**: 8×8 capture & promotion (`standard`, `casual`, `giveaway`, `breakthrough`, `breakthrough_misere`).
- 🔢 **Sudoku**: 9×9 deterministic Daily & Solo puzzles (`standard`, `easy_puzzle`, `hard_puzzle`).

### Optional Addon Packs (`BoardGame/Addons/` → `addons/`)
- **Card Games (`card-games`)**: Klondike Solitaire, Spider Solitaire, FreeCell, Memory / Concentration.
- **Classic Puzzles (`classic-puzzles`)**: Wordle, Scrabble, Minesweeper, Mahjong Solitaire, Snakes & Ladders.
- **Classic Strategy (`classic-strategy`)**: Chomp & Nim, Hex, Mancala (Kalah), Chinese Checkers.
- **Deduction (`deduction`)**: Battleship (server-side fleet redaction), Mastermind.
- **Race & Dice (`race-dice`)**: Backgammon, 2-Player Ludo.
- **Territory & Tile (`territory-tile`)**: Dots & Boxes, Dominoes.

---

## 📦 Using `BoardGame.Library`

```csharp
using BoardGame.Library.Implementations;
using BoardGame.Library.Implementations.TicTacToe;
using BoardGame.Library.Interfaces;

var board = new Board(3, 3);
var players = new IPlayer[] { new MinimaxPlayer("X"), new RandomAiPlayer("O") };
var game = new Game(board, players, new TicTacToeLogic());
var winners = new GameRunner(game).RunGame();
```

See [docs/architecture.md](docs/architecture.md) for interface details, [CONTRIBUTING.md](CONTRIBUTING.md) for contribution guidelines, and [LICENSE](LICENSE) (MIT).

---

## 📱 Mobile-Friendly Local Web App

Play on your phone, tablet, or desktop over your local Wi-Fi network without installing any apps!

### Starting the Web Server
```bash
./play-web.sh
```
*Note: Auto-recompilation (watch mode) is enabled by default. Any saved changes to C# or web files reload automatically. Use `--no-watch` for standard execution.*

Or specify a custom port:
```bash
./play-web.sh --port 8080
```

### Playing from Your Mobile Device
1. Ensure your phone is connected to the same Wi-Fi network as your computer.
2. Open your mobile browser and navigate to the LAN URL displayed when `./play-web.sh` starts (e.g., `http://192.168.1.X:5000`).
3. **Scan to Join**: Tap the **Share** button in the web app to view an on-screen QR code for friends and family to scan and join instantly.

### Supported Play Modes
- 📱 **Pass & Play (Hotseat)**: Take turns on a single phone or tablet.
- 🤖 **vs AI**: Play solo against Casual or Smart AI opponents (unbeatable Minimax in Tic-Tac-Toe, memoized solver in Chomp).
- 🌐 **Wi-Fi Room**: Host a room on your computer or phone; another phone joins with a 4-letter room code for real-time multiplayer over Server-Sent Events (SSE).

> **Firewall Note (Linux / Bazzite / Fedora)**:
> If devices on your local network cannot connect, ensure port 5000 is open in your local firewall:
> ```bash
> sudo firewall-cmd --add-port=5000/tcp --temporary
> ```

---

## ⚙️ Running as a Systemd Background Service

You can run the web server as a systemd user unit (no `sudo` required):

### Install & Enable
```bash
# 1. Symlink unit to ~/.config/systemd/user/ and publish Release binary
./install-service.sh

# 2. Enable & start immediately
systemctl --user enable --now boardgame-web.service
```

### Manage the Service
```bash
# Check status
systemctl --user status boardgame-web.service

# View live journal logs
journalctl --user -u boardgame-web.service -f

# Restart or stop
systemctl --user restart boardgame-web.service
systemctl --user stop boardgame-web.service

# Uninstall
./install-service.sh --uninstall
```

---

## ✈️ Offline Web Version (Play When Server Is Off)

All 24 games (5 core + 19 addon), variants, Casual & Master AI opponents, undo/replay history, and local leaderboards run completely client-side in JavaScript ([`offline-engine.js`](BoardGame/BoardGame.Web/wwwroot/js/offline-engine.js) + `addons/*/wwwroot/`) whenever the backend server is unavailable:

- **Automatic PWA Offline Mode**: Visit the web app once while your server is running to cache all assets via [`sw.js`](BoardGame/BoardGame.Web/wwwroot/sw.js). When you stop the server later, reopening the app automatically switches to the local offline engine (indicated by the sky-blue status dot).
- **Manual Toggle & LAN URL**: Open **⚙️ Settings → Connection & Offline Mode** to switch between **Auto (Server + Offline)** and **Offline Only (Local)**, or point an offline/static client at your LAN server URL.
- **Standalone Static Bundle**: Export a zero-backend static bundle (`dist/web-offline/` + `dist/boardgame-web-offline.tar.gz`) suitable for local file/static HTTP servers or GitHub Pages:
  ```bash
  ./build-offline-web.sh
  python3 -m http.server 8090 -d dist/web-offline
  ```

---

## 🤖 Native Android Client (`BoardGame.Android`)

Play every game natively on Android offline by default, with optional LAN Wi-Fi Room connectivity when your server is turned on:

- **Build the APK**:
  ```bash
  ./build-android.sh
  ```
  This syncs the offline web suite into `BoardGame.Android/app/src/main/assets/www/`, compiles `MainActivity.java` against Android SDK 35, and packages a signed APK at `dist/BoardGame-Android.apk`.
- **Install on Device**:
  ```bash
  adb install -r dist/BoardGame-Android.apk
  ```
  *(Or copy `dist/BoardGame-Android.apk` to your phone and open it to install.)*
- **Native Features**: Hardware-accelerated local HTTPS asset hosting (`https://appassets.androidplatform.net/`), native Android vibration haptics, back-button modal navigation, native Android share sheet, and **LAN Server URL** persistence in **⚙️ Settings** for joining live Wi-Fi Rooms.

---

## 🖥️ Terminal TUI Automated Demo

Run the animated in-place terminal demo:
```bash
./play-demo.sh [connect4|tictactoe|gomoku|othello|checkers|breakthrough|sudoku|chomp|nim|hex|mancala|scrabble|all] [--delay <ms>] [--alt|--no-alt]
```

---

## 🧪 Testing

Run the full C# unit test suite and Node.js offline engine verification suite:
```bash
dotnet test BoardGame/BoardGame.Tests/BoardGame.Tests.csproj --no-restore
node BoardGame/BoardGame.Tests/verify-offline-engine.mjs
```

