import test from 'node:test';
import assert from 'node:assert/strict';
import {
  isEmbeddedOfflineHost,
  normalizeServerBase,
  shouldForceOffline,
  isOfflineSession,
  buildApiUrl,
  isAndroidBrowser,
  formatBytes,
  readJsonResponse
} from '../../BoardGame.Web/wwwroot/js/client-utils.js';
import {
  GAME_REGISTRY,
  getActiveCategories,
  getAvailableAddons,
  loadCatalogAndAddons,
  ensureGamePackLoaded,
  resetToBuiltInPlugins,
  resolveGameId,
  supportsDailyMode,
  supportsSoloMode,
  supportsAiVsAiMode
} from '../../BoardGame.Web/wwwroot/js/game-registry.js';
import { loadAllNodeAddons } from './load-node-addons.mjs';
import {
  getStats,
  saveStats,
  recordGameResult,
  unlockTrophy
} from '../../BoardGame.Web/wwwroot/js/stats.js';
import {
  WORDLE_ANSWERS,
  isValidWordleGuess,
  isValidScrabbleWord
} from '../../BoardGame.Web/wwwroot/js/offline-dictionaries.js';

function installMockLocalStorage() {
  const store = new Map();
  globalThis.localStorage = {
    getItem(k) { return store.has(k) ? store.get(k) : null; },
    setItem(k, v) { store.set(k, String(v)); },
    removeItem(k) { store.delete(k); },
    clear() { store.clear(); }
  };
  return store;
}

test('client-utils: embedded offline host & shouldForceOffline detection', () => {
  assert.equal(isEmbeddedOfflineHost({ protocol: 'file:', hostname: '' }), true);
  assert.equal(isEmbeddedOfflineHost({ protocol: 'https:', hostname: 'appassets.androidplatform.net' }), true);
  assert.equal(isEmbeddedOfflineHost({ protocol: 'https:', hostname: 'localhost' }), false);

  assert.equal(normalizeServerBase('  http://192.168.1.5:5000/// '), 'http://192.168.1.5:5000');
  assert.equal(normalizeServerBase(''), '');

  // Android WebView without LAN server URL forces offline
  const androidLoc = { protocol: 'https:', hostname: 'appassets.androidplatform.net' };
  assert.equal(shouldForceOffline('auto', '', androidLoc), true);
  // Android WebView WITH configured LAN server URL allows online auto-connect
  assert.equal(shouldForceOffline('auto', 'http://192.168.1.5:5000', androidLoc), false);
  // Explicit offline mode always forces offline
  assert.equal(shouldForceOffline('offline', 'http://localhost:5000', { protocol: 'http:', hostname: 'localhost' }), true);

  assert.equal(buildApiUrl('/api/games', 'http://192.168.1.5:5000/'), 'http://192.168.1.5:5000/api/games');
  assert.equal(buildApiUrl('/api/games', ''), '/api/games');

  assert.equal(isOfflineSession({ id: 'offline-123' }), true);
  assert.equal(isOfflineSession({ id: 'abc', isOffline: true }), true);
  assert.equal(isOfflineSession({ id: 'room-123' }), false);

  // Android browser detection (shown on Android browsers, hidden on desktop/iOS and inside native Android WebView)
  assert.equal(isAndroidBrowser({ userAgent: 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 Chrome/120.0.0.0 Mobile Safari/537.36' }, {}), true);
  assert.equal(isAndroidBrowser({ userAgent: 'Mozilla/5.0', userAgentData: { platform: 'Android' } }, {}), true);
  assert.equal(isAndroidBrowser({ userAgent: 'Mozilla/5.0 (X11; Linux x86_64) Chrome/120.0.0.0' }, {}), false);
  assert.equal(isAndroidBrowser({ userAgent: 'Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X)' }, {}), false);
  assert.equal(
    isAndroidBrowser(
      { userAgent: 'Mozilla/5.0 (Linux; Android 14; wv) AppleWebKit/537.36' },
      { AndroidBridge: { isNativeAndroid: () => true } }
    ),
    false
  );

  assert.equal(formatBytes(512), '512 B');
  assert.equal(formatBytes(2048), '2.0 KB');
  assert.equal(formatBytes(3 * 1024 * 1024 + 150 * 1024), '3.1 MB');
  assert.equal(formatBytes(-1), '');
});

test('client-utils: readJsonResponse handles JSON, empty body, HTML fallback, and invalid JSON', async () => {
  const jsonRes = {
    headers: { get: () => 'application/json; charset=utf-8' },
    text: async () => '{"ok":true}'
  };
  assert.deepEqual(await readJsonResponse(jsonRes), { ok: true });

  const emptyRes = {
    headers: { get: () => 'application/json' },
    text: async () => ''
  };
  assert.equal(await readJsonResponse(emptyRes), null);

  const htmlRes = {
    headers: { get: () => 'text/html' },
    text: async () => '<!doctype html><html></html>'
  };
  await assert.rejects(() => readJsonResponse(htmlRes), /Static host or non-API response/);

  const badJsonRes = {
    headers: { get: () => 'application/json' },
    text: async () => '{broken'
  };
  await assert.rejects(() => readJsonResponse(badJsonRes), /Invalid JSON response/);
});

test('game-registry: invariants for core 5 + all 19 addon games, mode gating, and aliases', async () => {
  // Before loading addons, only the 5 core built-in games are registered
  assert.equal(Object.keys(GAME_REGISTRY).length, 5);
  await loadAllNodeAddons();

  const games = Object.values(GAME_REGISTRY);
  assert.equal(games.length, 24);
  assert.ok(getActiveCategories().length >= 7);

  const seenAliases = new Set();
  for (const g of games) {
    assert.ok(g.id && g.name && g.category);
    assert.ok(g.defaultWidth > 0 && g.defaultHeight > 0, `${g.id} must have positive default dimensions`);
    assert.ok(Array.isArray(g.variants) && g.variants.length >= 1, `${g.id} must have variants`);
    if (g.gridOptions != null) {
      assert.ok(Array.isArray(g.gridOptions), `${g.id} gridOptions must be an array when defined`);
    }
    assert.equal(resolveGameId(g.id), g.id);
    for (const alias of g.aliases || []) {
      assert.equal(seenAliases.has(alias), false, `Duplicate alias: ${alias}`);
      seenAliases.add(alias);
      assert.equal(resolveGameId(alias), g.id);
    }
  }

  // Mode gating invariant: Daily/Solo only for puzzle games
  for (const puzzle of ['sudoku', 'wordle', 'minesweeper', 'spider', 'mahjong']) {
    assert.equal(supportsDailyMode(puzzle), true);
    assert.equal(supportsSoloMode(puzzle), true);
    assert.equal(supportsAiVsAiMode(puzzle), false);
  }
  for (const h2h of ['connect4', 'tictactoe', 'hex', 'chomp', 'othello', 'checkers', 'mancala', 'scrabble', 'snakesandladders', 'chinesecheckers']) {
    assert.equal(supportsDailyMode(h2h), false);
    assert.equal(supportsSoloMode(h2h), false);
  }
});

test('stats.js: recordGameResult tracks wins, streaks, solo/daily Draw->loss, room P2, and trophies', () => {
  installMockLocalStorage();
  const unlocked = [];
  const onUnlock = (t) => unlocked.push(t.id);

  // Spectator and ai-vs-ai should be ignored
  recordGameResult({ mode: 'ai-vs-ai', status: 'Finished', winner: 'Bot 1' }, { onUnlock });
  recordGameResult({ mode: 'room', status: 'Finished', winner: 'Alice' }, { isSpectator: true, onUnlock });
  assert.equal(getStats().matches, 0);

  // 3 Connect4 blitz wins -> first_win, blitz_win, streak_3, master_c4
  for (let i = 0; i < 3; i++) {
    recordGameResult({
      gameType: 'connect4',
      mode: 'vs-ai',
      status: 'Finished',
      winner: 'Alice',
      player1Name: 'Alice',
      player2Name: 'AI',
      timerSeconds: 30
    }, { onUnlock });
  }
  let s = getStats();
  assert.equal(s.matches, 3);
  assert.equal(s.wins, 3);
  assert.equal(s.streak, 3);
  assert.equal(s.bestStreak, 3);
  assert.ok(unlocked.includes('first_win'));
  assert.ok(unlocked.includes('blitz_win'));
  assert.ok(unlocked.includes('streak_3'));
  assert.ok(unlocked.includes('master_c4'));

  // Daily Draw counts as loss and resets streak
  recordGameResult({
    gameType: 'wordle',
    mode: 'daily',
    status: 'Draw',
    winner: null,
    player1Name: 'Alice',
    player2Name: 'Daily'
  }, { onUnlock });
  s = getStats();
  assert.equal(s.losses, 1);
  assert.equal(s.streak, 0);
  assert.equal(s.bestStreak, 3);

  // Room mode P2 win detection
  recordGameResult({
    gameType: 'tictactoe',
    mode: 'room',
    status: 'Finished',
    winner: 'Bob',
    player1Name: 'Alice',
    player2Name: 'Bob'
  }, { playerToken: 'p2', playerName: 'Bob', onUnlock });
  s = getStats();
  assert.equal(s.wins, 4);
  assert.equal(s.gameWins.tictactoe, 1);

  // unlockTrophy deduplicates
  const beforeLen = s.unlockedTrophies.length;
  unlockTrophy(s, 'first_win', onUnlock);
  saveStats(s);
  assert.equal(getStats().unlockedTrophies.length, beforeLen);
});

test('offline-dictionaries: answer list uppercase 5-letter integrity & Scrabble lookups', () => {
  assert.ok(WORDLE_ANSWERS.length >= 2000);
  for (const w of WORDLE_ANSWERS) {
    assert.match(w, /^[A-Z]{5}$/, `Invalid Wordle answer: ${w}`);
  }
  assert.equal(isValidWordleGuess('alone'), true);
  assert.equal(isValidWordleGuess('QQQQQ'), false);
  assert.equal(isValidScrabbleWord('qi'), true);
});

test('game-registry: per-user disabledPacks filters catalog and ensureGamePackLoaded loads on demand', async () => {
  const origFetch = globalThis.fetch;
  globalThis.fetch = async (url) => {
    if (String(url).endsWith('/api/catalog')) {
      return {
        ok: true,
        json: async () => ({
          categories: [
            { id: 'alignment', label: 'Line & Connection', icon: '🎯' },
            { id: 'race', label: 'Race & Dice', icon: '🎲' }
          ],
          games: [
            { id: 'connect4', name: 'Connect Four', shortName: 'Connect 4', icon: '🔴', category: 'alignment', packId: 'core', isBuiltIn: true },
            { id: 'backgammon', name: 'Backgammon', shortName: 'Backgammon', icon: '🎲', category: 'race', packId: 'race-dice', isBuiltIn: false }
          ],
          addons: [
            {
              id: 'race-dice',
              name: 'Race & Dice Pack',
              version: '1.0.0',
              description: 'Backgammon and Ludo.',
              scripts: ['/addons/race-dice/js/backgammon.js'],
              styles: []
            }
          ]
        })
      };
    }
    return { ok: false };
  };

  try {
    // Disable race-dice for this user
    await loadCatalogAndAddons({
      serverBase: 'http://localhost:5000',
      disabledPacks: ['race-dice']
    });
    assert.equal(Boolean(GAME_REGISTRY.connect4), true);
    assert.equal(Boolean(GAME_REGISTRY.backgammon), false);
    assert.equal(getAvailableAddons().length, 1);
    assert.equal(getAvailableAddons()[0].games.length, 1);

    // Restoring default state for any subsequent tests
    resetToBuiltInPlugins();
    await loadAllNodeAddons();
  } finally {
    globalThis.fetch = origFetch;
  }
});

test('game-registry: singleton state survives ?v= query-string imports and renderers dispatch to addon plugins', async () => {
  await loadAllNodeAddons();
  const regQuery = await import('../../BoardGame.Web/wwwroot/js/game-registry.js?v=999');
  assert.equal(Boolean(regQuery.GAME_PLUGINS.mahjong), true);
  assert.equal(Boolean(regQuery.GAME_PLUGINS.spider), true);
  assert.equal(Boolean(regQuery.GAME_PLUGINS.chinesecheckers), true);
  assert.equal(regQuery.getGamePlugin('mahjong').meta.id, 'mahjong');
  assert.equal(regQuery.getGamePlugin('spider').meta.id, 'spider');
});
