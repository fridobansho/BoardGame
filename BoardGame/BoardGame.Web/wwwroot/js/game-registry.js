// ============================================================================
// Unified Game Metadata & Dynamic Plugin Registry
// ============================================================================

import connect4 from './games/connect4.js';
import tictactoe from './games/tictactoe.js';
import othello from './games/othello.js';
import checkers from './games/checkers.js';
import sudoku from './games/sudoku.js';

export const BUILTIN_PLUGINS = [
  connect4,
  tictactoe,
  othello,
  checkers,
  sudoku
];

const DEFAULT_CATEGORIES = {
  alignment: { id: 'alignment', label: 'Line & Connection', icon: '🎯' },
  strategy:  { id: 'strategy',  label: 'Strategy & Capture', icon: '♟️' },
  puzzles:   { id: 'puzzles',   label: 'Word & Puzzles', icon: '🧩' },
  race:      { id: 'race',      label: 'Race & Dice', icon: '🎲' },
  card:      { id: 'card',      label: 'Card Games', icon: '🃏' },
  deduction: { id: 'deduction', label: 'Deduction', icon: '🔍' },
  territory: { id: 'territory', label: 'Territory & Tile', icon: '🗺️' }
};

const _regState = globalThis.__BG_REGISTRY_STATE__ || (globalThis.__BG_REGISTRY_STATE__ = {
  GAME_PLUGINS: {},
  GAME_REGISTRY: {},
  VARIANT_OPTIONS: {},
  GAME_CATEGORY_MAP: {},
  CATEGORY_REGISTRY: {},
  DAILY_PUZZLE_GAMES: new Set(),
  SOLO_GAMES: new Set(),
  AI_VS_AI_GAMES: new Set(),
  HEAD_TO_HEAD_GAMES: new Set(),
  GRID_OPTIONS: {}
});

export const GAME_PLUGINS = _regState.GAME_PLUGINS;
export const GAME_REGISTRY = _regState.GAME_REGISTRY;
export const VARIANT_OPTIONS = _regState.VARIANT_OPTIONS;
export const GAME_CATEGORY_MAP = _regState.GAME_CATEGORY_MAP;
export const CATEGORY_REGISTRY = _regState.CATEGORY_REGISTRY;
export const DAILY_PUZZLE_GAMES = _regState.DAILY_PUZZLE_GAMES;
export const SOLO_GAMES = _regState.SOLO_GAMES;
export const AI_VS_AI_GAMES = _regState.AI_VS_AI_GAMES;
export const HEAD_TO_HEAD_GAMES = _regState.HEAD_TO_HEAD_GAMES;
export const GRID_OPTIONS = _regState.GRID_OPTIONS;

const loadedScriptUrls = new Set();
const loadedStyleUrls = new Set();
let availableAddons = [];
let availableGamesById = {};
let lastCatalogSource = 'builtin';

function clearObject(obj) {
  for (const key of Object.keys(obj)) {
    delete obj[key];
  }
}

export function registerGamePlugin(plugin, overrides = {}) {
  if (!plugin || !plugin.meta || !plugin.meta.id) return;
  const meta = {
    ...plugin.meta,
    ...(overrides.category ? { category: overrides.category } : {}),
    ...(overrides.categoryLabel ? { categoryLabel: overrides.categoryLabel } : {}),
    ...(overrides.categoryIcon ? { categoryIcon: overrides.categoryIcon } : {}),
    ...(overrides.packId ? { packId: overrides.packId } : {}),
    ...(overrides.packName ? { packName: overrides.packName } : {}),
    ...(typeof overrides.isBuiltIn === 'boolean' ? { isBuiltIn: overrides.isBuiltIn } : {})
  };
  const wrapped = { ...plugin, meta };

  GAME_PLUGINS[meta.id] = wrapped;
  GAME_REGISTRY[meta.id] = meta;
  VARIANT_OPTIONS[meta.id] = meta.variants || [];
  GAME_CATEGORY_MAP[meta.id] = meta.category || 'strategy';

  const catId = meta.category || 'strategy';
  if (!CATEGORY_REGISTRY[catId]) {
    const def = DEFAULT_CATEGORIES[catId] || { id: catId, label: catId, icon: '🎮' };
    CATEGORY_REGISTRY[catId] = {
      id: catId,
      label: meta.categoryLabel || def.label,
      icon: meta.categoryIcon || def.icon
    };
  } else {
    if (meta.categoryLabel) CATEGORY_REGISTRY[catId].label = meta.categoryLabel;
    if (meta.categoryIcon) CATEGORY_REGISTRY[catId].icon = meta.categoryIcon;
  }

  if (meta.supportsDaily) DAILY_PUZZLE_GAMES.add(meta.id);
  else DAILY_PUZZLE_GAMES.delete(meta.id);

  if (meta.supportsSolo) SOLO_GAMES.add(meta.id);
  else SOLO_GAMES.delete(meta.id);

  if (meta.supportsAiVsAi !== false) AI_VS_AI_GAMES.add(meta.id);
  else AI_VS_AI_GAMES.delete(meta.id);

  if (meta.supportsHeadToHead !== false) HEAD_TO_HEAD_GAMES.add(meta.id);
  else HEAD_TO_HEAD_GAMES.delete(meta.id);

  if (meta.gridOptions) {
    GRID_OPTIONS[meta.id] = meta.gridOptions;
  } else {
    delete GRID_OPTIONS[meta.id];
  }
}

export function unregisterGamePlugin(gameId) {
  delete GAME_PLUGINS[gameId];
  delete GAME_REGISTRY[gameId];
  delete VARIANT_OPTIONS[gameId];
  delete GAME_CATEGORY_MAP[gameId];
  delete GRID_OPTIONS[gameId];
  DAILY_PUZZLE_GAMES.delete(gameId);
  SOLO_GAMES.delete(gameId);
  AI_VS_AI_GAMES.delete(gameId);
  HEAD_TO_HEAD_GAMES.delete(gameId);
}

export function resetToBuiltInPlugins() {
  clearObject(GAME_PLUGINS);
  clearObject(GAME_REGISTRY);
  clearObject(VARIANT_OPTIONS);
  clearObject(GAME_CATEGORY_MAP);
  clearObject(CATEGORY_REGISTRY);
  clearObject(GRID_OPTIONS);
  DAILY_PUZZLE_GAMES.clear();
  SOLO_GAMES.clear();
  AI_VS_AI_GAMES.clear();
  HEAD_TO_HEAD_GAMES.clear();

  for (const plugin of BUILTIN_PLUGINS) {
    registerGamePlugin(plugin, { packId: 'core', packName: 'Core Pack', isBuiltIn: true });
  }
}

// Initialize with built-in core plugins immediately on first module load
if (!_regState.initialized) {
  _regState.initialized = true;
  resetToBuiltInPlugins();
}

export function getActiveCategories() {
  const usedCats = new Set(Object.values(GAME_REGISTRY).map(g => g.category));
  const ordered = [];
  for (const id of Object.keys(DEFAULT_CATEGORIES)) {
    if (usedCats.has(id) && CATEGORY_REGISTRY[id]) {
      ordered.push(CATEGORY_REGISTRY[id]);
    }
  }
  for (const cat of Object.values(CATEGORY_REGISTRY)) {
    if (usedCats.has(cat.id) && !ordered.some(o => o.id === cat.id)) {
      ordered.push(cat);
    }
  }
  return ordered;
}

export function getActiveGames() {
  return Object.values(GAME_REGISTRY);
}

export function getAvailableAddons() {
  return availableAddons;
}

function injectStylesheet(href) {
  if (typeof document === 'undefined' || !href || loadedStyleUrls.has(href)) return;
  loadedStyleUrls.add(href);
  const link = document.createElement('link');
  link.rel = 'stylesheet';
  link.href = href;
  document.head.appendChild(link);
}

async function importAddonScript(url, metaByGameId = {}) {
  if (!url) return;
  const mod = await import(url);
  loadedScriptUrls.add(url);
  const exported = mod?.default;
  const plugins = Array.isArray(exported) ? exported : (exported ? [exported] : []);
  for (const plugin of plugins) {
    if (plugin?.meta?.id) {
      const serverMeta = metaByGameId[plugin.meta.id];
      registerGamePlugin(plugin, serverMeta ? {
        category: serverMeta.category,
        categoryLabel: serverMeta.categoryLabel,
        categoryIcon: serverMeta.categoryIcon,
        packId: serverMeta.packId,
        packName: serverMeta.packName,
        isBuiltIn: serverMeta.isBuiltIn
      } : {});
    }
  }
}

async function loadAddonPackAssets(addon, { base = '', isOfflineBundle = false, metaByGameId = {} } = {}) {
  const vSuffix = (!isOfflineBundle && addon.version) ? `?v=${encodeURIComponent(addon.version)}` : '';
  for (const stylePath of (addon.styles || [])) {
    const href = isOfflineBundle ? `./${stylePath.replace(/^\/+/, '')}` : `${base}${stylePath}${vSuffix}`;
    injectStylesheet(href);
  }
  for (const scriptPath of (addon.scripts || [])) {
    try {
      const url = isOfflineBundle
        ? new URL(`./${scriptPath.replace(/^\/+/, '')}`, globalThis.location?.href || import.meta.url).href
        : `${base}${scriptPath}${vSuffix}`;
      await importAddonScript(url, metaByGameId);
    } catch (err) {
      console.warn(`Failed to load addon script ${scriptPath}:`, err);
    }
  }
}

export async function ensureGamePackLoaded(gameType, { serverBase = '', forceOffline = false } = {}) {
  const key = String(gameType || '').trim().toLowerCase();
  if (!key || GAME_PLUGINS[key]) return true;
  const serverMeta = availableGamesById[key];
  const packId = serverMeta?.packId;
  if (!packId || packId === 'core') return false;
  const addon = availableAddons.find(a => a.id === packId);
  if (!addon) return false;

  const base = serverBase ? String(serverBase).replace(/\/+$/, '') : '';
  await loadAddonPackAssets(addon, {
    base,
    isOfflineBundle: forceOffline || lastCatalogSource === 'offline-bundle',
    metaByGameId: availableGamesById
  });
  return Boolean(GAME_PLUGINS[key]);
}

export async function loadCatalogAndAddons({ serverBase = '', forceOffline = false, disabledPacks = [] } = {}) {
  const base = serverBase ? String(serverBase).replace(/\/+$/, '') : '';
  const disabledSet = new Set((disabledPacks || []).map(p => String(p).trim().toLowerCase()).filter(Boolean));

  if (!forceOffline) {
    try {
      const res = await fetch(`${base}/api/catalog`, { cache: 'no-store' });
      if (res.ok) {
        const catalog = await res.json();
        lastCatalogSource = 'server';
        resetToBuiltInPlugins();

        const serverGamesById = Object.fromEntries((catalog.games || []).map(g => [g.id, g]));
        availableGamesById = serverGamesById;

        // Remove any built-in game not in active server catalog
        for (const id of Object.keys(GAME_REGISTRY)) {
          if (!serverGamesById[id]) {
            unregisterGamePlugin(id);
          } else {
            const sg = serverGamesById[id];
            registerGamePlugin(GAME_PLUGINS[id], {
              category: sg.category,
              categoryLabel: sg.categoryLabel,
              categoryIcon: sg.categoryIcon,
              packId: sg.packId,
              packName: sg.packName,
              isBuiltIn: sg.isBuiltIn
            });
          }
        }

        for (const cat of (catalog.categories || [])) {
          CATEGORY_REGISTRY[cat.id] = { id: cat.id, label: cat.label, icon: cat.icon };
        }

        const gamesByPack = {};
        for (const g of (catalog.games || [])) {
          if (!g.packId || g.isBuiltIn) continue;
          if (!gamesByPack[g.packId]) gamesByPack[g.packId] = [];
          gamesByPack[g.packId].push({ id: g.id, name: g.shortName || g.name, icon: g.icon });
        }

        availableAddons = (catalog.addons || []).map(a => ({
          ...a,
          games: gamesByPack[a.id] || []
        }));

        for (const addon of availableAddons) {
          if (disabledSet.has(String(addon.id).toLowerCase())) continue;
          await loadAddonPackAssets(addon, { base, isOfflineBundle: false, metaByGameId: serverGamesById });
        }

        return { source: 'server', catalog };
      }
    } catch (_) {
      // Fall through to offline catalog
    }
  }

  // Offline / static bundle fallback: try ./addons/catalog.json
  try {
    const res = await fetch('./addons/catalog.json', { cache: 'no-store' });
    if (res.ok) {
      const offlineCatalog = await res.json();
      lastCatalogSource = 'offline-bundle';
      resetToBuiltInPlugins();
      availableAddons = (offlineCatalog.addons || []).map(a => ({ ...a, games: a.games || [] }));
      availableGamesById = {};
      for (const addon of availableAddons) {
        if (Array.isArray(addon.games)) {
          for (const g of addon.games) {
            const gid = typeof g === 'string' ? g : (g && g.id);
            if (gid) availableGamesById[String(gid).toLowerCase()] = { packId: addon.id, addon };
          }
        }
      }
      for (const addon of availableAddons) {
        if (disabledSet.has(String(addon.id).toLowerCase())) continue;
        await loadAddonPackAssets(addon, { base: '', isOfflineBundle: true });
      }
      return { source: 'offline-bundle', catalog: offlineCatalog };
    }
  } catch (_) {
    // Core built-in plugins remain active
  }

  lastCatalogSource = 'builtin';
  availableAddons = [];
  return { source: 'builtin', catalog: null };
}

export function resolveGameId(raw) {
  if (!raw) return null;
  const key = String(raw).trim().toLowerCase();
  if (GAME_REGISTRY[key]) return key;
  for (const g of Object.values(GAME_REGISTRY)) {
    if (g.aliases && g.aliases.includes(key)) return g.id;
  }
  for (const g of Object.values(GAME_REGISTRY)) {
    if (key.includes(g.id) || (g.aliases && g.aliases.some(a => key.includes(a)))) return g.id;
  }
  return null;
}

export function getGamePlugin(game) {
  const id = resolveGameId(game);
  if (id && GAME_PLUGINS[id]) return GAME_PLUGINS[id];
  return GAME_PLUGINS.connect4 || Object.values(GAME_PLUGINS)[0];
}

export function getGameMeta(game) {
  const id = resolveGameId(game);
  if (id && GAME_REGISTRY[id]) return GAME_REGISTRY[id];
  return GAME_REGISTRY.connect4 || Object.values(GAME_REGISTRY)[0];
}

export function getCategoryForGame(game) {
  const id = resolveGameId(game);
  if (id && GAME_CATEGORY_MAP[id]) return GAME_CATEGORY_MAP[id];
  return GAME_CATEGORY_MAP.connect4 || Object.values(GAME_CATEGORY_MAP)[0] || 'alignment';
}

export function supportsDailyMode(game) {
  return DAILY_PUZZLE_GAMES.has(game);
}

export function supportsSoloMode(game) {
  return SOLO_GAMES.has(game);
}

export function supportsAiVsAiMode(game) {
  return AI_VS_AI_GAMES.has(game);
}

export function supportsHeadToHeadMode(game) {
  return HEAD_TO_HEAD_GAMES.has(game);
}
