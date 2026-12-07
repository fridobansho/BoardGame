// ============================================================================
// Unified Game Metadata & Plugin Registry
// ============================================================================

import connect4 from './games/connect4.js';
import tictactoe from './games/tictactoe.js';
import hex from './games/hex.js';
import chomp from './games/chomp.js';
import othello from './games/othello.js';
import checkers from './games/checkers.js';
import mancala from './games/mancala.js';
import scrabble from './games/scrabble.js';
import sudoku from './games/sudoku.js';
import wordle from './games/wordle.js';
import minesweeper from './games/minesweeper.js';
import snakesandladders from './games/snakesandladders.js';

const BUILTIN_PLUGINS = [
  connect4,
  tictactoe,
  hex,
  chomp,
  othello,
  checkers,
  mancala,
  scrabble,
  sudoku,
  wordle,
  minesweeper,
  snakesandladders
];

export const GAME_PLUGINS = Object.fromEntries(BUILTIN_PLUGINS.map(p => [p.meta.id, p]));
export const GAME_REGISTRY = Object.fromEntries(BUILTIN_PLUGINS.map(p => [p.meta.id, p.meta]));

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
  return GAME_PLUGINS[resolveGameId(game) || 'connect4'] || GAME_PLUGINS.connect4;
}

export function getGameMeta(game) {
  return GAME_REGISTRY[resolveGameId(game) || 'connect4'] || GAME_REGISTRY.connect4;
}

export const VARIANT_OPTIONS = Object.fromEntries(Object.values(GAME_REGISTRY).map(g => [g.id, g.variants]));
export const GAME_CATEGORY_MAP = Object.fromEntries(Object.values(GAME_REGISTRY).map(g => [g.id, g.category]));
export const DAILY_PUZZLE_GAMES = new Set(Object.values(GAME_REGISTRY).filter(g => g.supportsDaily).map(g => g.id));
export const SOLO_GAMES = new Set(Object.values(GAME_REGISTRY).filter(g => g.supportsSolo).map(g => g.id));
export const AI_VS_AI_GAMES = new Set(Object.values(GAME_REGISTRY).filter(g => g.supportsAiVsAi !== false).map(g => g.id));
export const HEAD_TO_HEAD_GAMES = new Set(Object.values(GAME_REGISTRY).filter(g => g.supportsHeadToHead !== false).map(g => g.id));
export const GRID_OPTIONS = Object.fromEntries(Object.values(GAME_REGISTRY).filter(g => g.gridOptions).map(g => [g.id, g.gridOptions]));

export function getCategoryForGame(game) {
  return GAME_CATEGORY_MAP[resolveGameId(game) || 'connect4'] || 'alignment';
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
