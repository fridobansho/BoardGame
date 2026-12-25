# Contributing to BoardGame

Thank you for your interest in contributing to **BoardGame**! This guide covers repository structure, coding standards, and how to run all test suites locally.

## Project Structure

- `BoardGame/BoardGame.Library`: Core .NET 8 headless board game engine, interfaces, 5 core game implementations, plugin registry, and AI players.
- `BoardGame/Addons`: 6 modular addon packs providing 19 additional games (staged to `addons/` on Release builds).
- `BoardGame/BoardGame`: Terminal TUI demo and console runner.
- `BoardGame/BoardGame.Web`: ASP.NET Core Minimal API server, SQLite persistence, SSE multiplayer rooms, and PWA/offline JavaScript frontend (`wwwroot/`).
- `BoardGame/BoardGame.Tests`: NUnit C# unit/compliance/API tests and Node.js offline engine/UI/asset integrity tests.
- `BoardGame.Android`: Native Android WebView wrapper hosting the offline web suite and addon bundles.

## Coding Standards

- Follow standard .NET naming and style conventions (see `.editorconfig`).
- Document all public types and members in `BoardGame.Library` using XML doc comments (`/// <summary>`).
- Keep `BoardGame.Library` UI- and transport-agnostic (no console/web dependencies in core game logic).
- For web/offline changes, keep `BoardGame.Web` C# rules and `wwwroot/js/offline-engine.js` in parity.

## Running Tests

### 1. C# (.NET 8)
```bash
dotnet build BoardGame/BoardGame.sln --configuration Release
dotnet test BoardGame/BoardGame.sln --configuration Release --no-build
```

To run the Android JVM helper test (zero external dependencies):
```bash
mkdir -p /tmp/bg-android-test
javac --release 11 -d /tmp/bg-android-test \
  BoardGame.Android/app/src/main/java/com/boardgame/app/WebAssetHelper.java \
  BoardGame.Android/app/src/test/java/com/boardgame/app/WebAssetHelperTest.java
java -cp /tmp/bg-android-test com.boardgame.app.WebAssetHelperTest
```

### 2. JavaScript Offline Engine & Modules
```bash
node BoardGame/BoardGame.Tests/verify-offline-engine.mjs
node --test BoardGame/BoardGame.Tests/js/*.test.mjs
```

### 3. Static Offline Export & Android Helper
```bash
./build-offline-web.sh
```

## Pull Request Checklist

1. Add or update unit tests for any new game rules, variants, or bug fixes.
2. Verify all C# and JS tests pass with zero warnings/errors.
3. Update `README.md` or `docs/` if public APIs, games, or CLI flags change.
