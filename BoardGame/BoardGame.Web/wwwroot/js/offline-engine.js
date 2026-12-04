// ============================================================================
// BoardGame Client-Side Offline Engine (Full 11-Game + Smart AI Suite)
// Mirrors BoardGame.Library + GameSession.cs + SessionManager.cs DTO contract
// ============================================================================

import { GAME_REGISTRY, resolveGameId } from './game-registry.js';
import {
  WORDLE_ANSWERS,
  isValidWordleGuess,
  getDailyWordleAnswer,
  SCRABBLE_WORDS_LIST,
  getScrabbleWordsContaining,
  isValidScrabbleWord
} from './offline-dictionaries.js';

// Safe storage abstraction (works in browser localStorage and Node.js tests)
const memoryStorage = new Map();
function readStorage(key) {
  try {
    if (typeof globalThis.localStorage !== 'undefined' && globalThis.localStorage) {
      return globalThis.localStorage.getItem(key);
    }
  } catch (_) { }
  return memoryStorage.has(key) ? memoryStorage.get(key) : null;
}
function writeStorage(key, value) {
  try {
    if (typeof globalThis.localStorage !== 'undefined' && globalThis.localStorage) {
      globalThis.localStorage.setItem(key, value);
      return;
    }
  } catch (_) { }
  memoryStorage.set(key, value);
}

function generateId(prefix = 'offline') {
  try {
    if (typeof globalThis.crypto !== 'undefined' && typeof globalThis.crypto.randomUUID === 'function') {
      return `${prefix}-${globalThis.crypto.randomUUID().replace(/-/g, '')}`;
    }
  } catch (_) { }
  const rnd = Math.random().toString(36).slice(2) + Date.now().toString(36);
  return `${prefix}-${rnd}`;
}

function generateRoomCode() {
  const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  let out = '';
  for (let i = 0; i < 4; i++) {
    out += chars[Math.floor(Math.random() * chars.length)];
  }
  return out;
}

function cloneGrid(grid) {
  return grid.map(row => [...row]);
}

function createBlankGrid(width, height, fill = ' ') {
  const g = new Array(height);
  for (let y = 0; y < height; y++) {
    g[y] = new Array(width).fill(fill);
  }
  return g;
}

function checkBounds(grid, x, y) {
  return y >= 0 && y < grid.length && x >= 0 && x < grid[0].length;
}

function deepCloneCustomState(state) {
  return state ? JSON.parse(JSON.stringify(state)) : {};
}

// Deterministic 32-bit PRNG (Mulberry32) for seeded daily Sudoku & Minesweeper
function createSeededRng(seed) {
  let a = (Number(seed) >>> 0) || 1;
  return function nextFloat() {
    a = (a + 0x6D2B79F5) >>> 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function getUtcDateString(dateObj = new Date()) {
  const y = dateObj.getUTCFullYear();
  const m = String(dateObj.getUTCMonth() + 1).padStart(2, '0');
  const d = String(dateObj.getUTCDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function getDailySeedInt(dateObj = new Date()) {
  const y = dateObj.getUTCFullYear();
  const m = dateObj.getUTCMonth() + 1;
  const d = dateObj.getUTCDate();
  return y * 10000 + m * 100 + d;
}

function shuffleArray(arr, randFn = Math.random) {
  for (let i = arr.length - 1; i > 0; i--) {
    const j = Math.floor(randFn() * (i + 1));
    const tmp = arr[i];
    arr[i] = arr[j];
    arr[j] = tmp;
  }
  return arr;
}

function randInt(max, randFn = Math.random) {
  return Math.floor(randFn() * max);
}

function formatTimeAgo(isoDate) {
  if (!isoDate) return 'just now';
  const t = Date.parse(isoDate);
  if (Number.isNaN(t)) return 'recently';
  const sec = Math.max(0, Math.floor((Date.now() - t) / 1000));
  if (sec < 60) return 'just now';
  const min = Math.floor(sec / 60);
  if (min < 60) return `${min}m ago`;
  const hrs = Math.floor(min / 60);
  if (hrs < 24) return `${hrs}h ago`;
  return `${Math.floor(hrs / 24)}d ago`;
}

// ============================================================================
// Game-Specific Logic & AI Engines
// ============================================================================

const ALL_8_DIRS = [
  [-1, -1], [0, -1], [1, -1],
  [-1, 0],           [1, 0],
  [-1, 1],  [0, 1],  [1, 1]
];

const LINE_4_DIRS = [
  [1, 0], [0, 1], [1, 1], [1, -1]
];

const HEX_NEIGHBORS = [
  [-1, 0], [1, 0], [0, -1], [0, 1], [1, -1], [-1, 1]
];

function hasTargetInARow(grid, startX, startY, dx, dy, value, target, exactOnly) {
  const height = grid.length;
  const width = grid[0].length;
  const endX = startX + (target - 1) * dx;
  const endY = startY + (target - 1) * dy;
  if (endX < 0 || endX >= width || endY < 0 || endY >= height) return false;

  for (let step = 1; step < target; step++) {
    if (grid[startY + step * dy][startX + step * dx] !== value) return false;
  }

  if (exactOnly) {
    const prevX = startX - dx;
    const prevY = startY - dy;
    if (prevX >= 0 && prevX < width && prevY >= 0 && prevY < height && grid[prevY][prevX] === value) {
      return false;
    }
    const afterX = startX + target * dx;
    const afterY = startY + target * dy;
    if (afterX >= 0 && afterX < width && afterY >= 0 && afterY < height && grid[afterY][afterX] === value) {
      return false;
    }
  }
  return true;
}

// --- Connect Four ---
function c4ApplyGravity(grid, col, symbol) {
  for (let y = grid.length - 1; y >= 0; y--) {
    if (grid[y][col] === ' ') {
      grid[y][col] = symbol;
      return y;
    }
  }
  return -1;
}

function c4HasWon(grid, symbol, targetLength) {
  const height = grid.length;
  const width = grid[0].length;
  for (let x = 0; x < width; x++) {
    for (let y = 0; y < height; y++) {
      if (grid[y][x] !== symbol) continue;
      for (const [dx, dy] of LINE_4_DIRS) {
        if (hasTargetInARow(grid, x, y, dx, dy, symbol, targetLength, false)) return true;
      }
    }
  }
  return false;
}

function c4GetSmartAiMove(s, playerIndex) {
  const grid = cloneGrid(s.grid);
  const width = s.width;
  const mySym = playerIndex === 0 ? 'R' : 'Y';
  const oppSym = playerIndex === 0 ? 'Y' : 'R';
  const target = s.variant === 'connect5' ? 5 : 4;
  const isMisere = s.variant === 'misere';

  const validCols = [];
  for (let x = 0; x < width; x++) {
    if (grid[0][x] === ' ') validCols.push(x);
  }
  if (validCols.length === 0) return { x: 0, y: 0 };

  const center = Math.floor(width / 2);
  const colPref = [center];
  for (let off = 1; off < width; off++) {
    if (center - off >= 0) colPref.push(center - off);
    if (center + off < width) colPref.push(center + off);
  }

  if (isMisere) {
    const safeCols = [];
    for (const col of validCols) {
      const row = c4ApplyGravity(grid, col, mySym);
      if (row >= 0) {
        const loses = c4HasWon(grid, mySym, target);
        grid[row][col] = ' ';
        if (!loses) safeCols.push(col);
      }
    }
    if (safeCols.length === 0) return { x: validCols[0], y: 0 };

    for (const col of colPref) {
      if (!safeCols.includes(col)) continue;
      const row = c4ApplyGravity(grid, col, mySym);
      if (row >= 0) {
        let forcesSelfTrap = false;
        if (grid[0][col] === ' ') {
          const nextRow = c4ApplyGravity(grid, col, oppSym);
          if (nextRow >= 0 && grid[0][col] === ' ') {
            const thirdRow = c4ApplyGravity(grid, col, mySym);
            if (thirdRow >= 0) {
              forcesSelfTrap = c4HasWon(grid, mySym, target);
              grid[thirdRow][col] = ' ';
            }
          }
          if (nextRow >= 0) grid[nextRow][col] = ' ';
        }
        grid[row][col] = ' ';
        if (!forcesSelfTrap) return { x: col, y: 0 };
      }
    }
    return { x: safeCols[0], y: 0 };
  }

  // 1. Win immediately
  for (const col of validCols) {
    const row = c4ApplyGravity(grid, col, mySym);
    if (row >= 0) {
      const wins = c4HasWon(grid, mySym, target);
      grid[row][col] = ' ';
      if (wins) return { x: col, y: 0 };
    }
  }
  // 2. Block opponent win
  for (const col of validCols) {
    const row = c4ApplyGravity(grid, col, oppSym);
    if (row >= 0) {
      const oppWins = c4HasWon(grid, oppSym, target);
      grid[row][col] = ' ';
      if (oppWins) return { x: col, y: 0 };
    }
  }
  // 3. Center preference without gifting opp win above
  for (const col of colPref) {
    if (!validCols.includes(col)) continue;
    const row = c4ApplyGravity(grid, col, mySym);
    if (row >= 0) {
      let givesOppWin = false;
      if (grid[0][col] === ' ') {
        const oppRow = c4ApplyGravity(grid, col, oppSym);
        if (oppRow >= 0) {
          givesOppWin = c4HasWon(grid, oppSym, target);
          grid[oppRow][col] = ' ';
        }
      }
      grid[row][col] = ' ';
      if (!givesOppWin) return { x: col, y: 0 };
    }
  }

  return { x: validCols[0], y: 0 };
}

// --- Tic-Tac-Toe & Gomoku ---
function tttEffectiveTarget(s) {
  if (s.variant === 'gomoku' && Math.max(s.width, s.height) >= 5) return 5;
  const maxDim = Math.max(s.width, s.height);
  if (maxDim <= 3) return maxDim;
  if (maxDim <= 5) return 4;
  return 5;
}

function tttHasWon(grid, symbol, target, exactOnly) {
  const height = grid.length;
  const width = grid[0].length;
  for (let x = 0; x < width; x++) {
    for (let y = 0; y < height; y++) {
      if (grid[y][x] !== symbol) continue;
      for (const [dx, dy] of LINE_4_DIRS) {
        if (hasTargetInARow(grid, x, y, dx, dy, symbol, target, exactOnly)) return true;
      }
    }
  }
  return false;
}

function tttIsFull(grid) {
  for (let y = 0; y < grid.length; y++) {
    for (let x = 0; x < grid[0].length; x++) {
      if (grid[y][x] === ' ') return false;
    }
  }
  return true;
}

function tttMinimax(grid, depth, isMax, mySym, oppSym, target, exactOnly, isMisere, alpha, beta) {
  if (tttHasWon(grid, mySym, target, exactOnly)) return isMisere ? depth - 10 : 10 - depth;
  if (tttHasWon(grid, oppSym, target, exactOnly)) return isMisere ? 10 - depth : depth - 10;
  if (tttIsFull(grid)) return 0;

  if (isMax) {
    let maxEval = -Infinity;
    for (let x = 0; x < grid[0].length; x++) {
      for (let y = 0; y < grid.length; y++) {
        if (grid[y][x] === ' ') {
          grid[y][x] = mySym;
          const ev = tttMinimax(grid, depth + 1, false, mySym, oppSym, target, exactOnly, isMisere, alpha, beta);
          grid[y][x] = ' ';
          if (ev > maxEval) maxEval = ev;
          if (ev > alpha) alpha = ev;
          if (beta <= alpha) break;
        }
      }
      if (beta <= alpha) break;
    }
    return maxEval;
  } else {
    let minEval = Infinity;
    for (let x = 0; x < grid[0].length; x++) {
      for (let y = 0; y < grid.length; y++) {
        if (grid[y][x] === ' ') {
          grid[y][x] = oppSym;
          const ev = tttMinimax(grid, depth + 1, true, mySym, oppSym, target, exactOnly, isMisere, alpha, beta);
          grid[y][x] = ' ';
          if (ev < minEval) minEval = ev;
          if (ev < beta) beta = ev;
          if (beta <= alpha) break;
        }
      }
      if (beta <= alpha) break;
    }
    return minEval;
  }
}

function tttEvaluateCell(grid, x, y, symbol, target, exactOnly) {
  let score = 0;
  for (const [dx, dy] of LINE_4_DIRS) {
    let count = 1;
    let openEnds = 0;

    let fx = x + dx;
    let fy = y + dy;
    while (checkBounds(grid, fx, fy) && grid[fy][fx] === symbol) {
      count++;
      fx += dx;
      fy += dy;
    }
    if (checkBounds(grid, fx, fy) && grid[fy][fx] === ' ') openEnds++;

    let bx = x - dx;
    let by = y - dy;
    while (checkBounds(grid, bx, by) && grid[by][bx] === symbol) {
      count++;
      bx -= dx;
      by -= dy;
    }
    if (checkBounds(grid, bx, by) && grid[by][bx] === ' ') openEnds++;

    const isWin = exactOnly ? count === target : count >= target;
    if (isWin) score += 100000;
    else if (count === target - 1 && openEnds === 2) score += 10000;
    else if (count === target - 1 && openEnds === 1) score += 1000;
    else if (target >= 3 && count === target - 2 && openEnds === 2) score += 500;
    else if (target >= 3 && count === target - 2 && openEnds === 1) score += 100;
    else if (count >= 2 && openEnds === 2) score += 50;
    else if (count >= 2 && openEnds === 1) score += 10;
  }
  return score;
}

function tttGetSmartAiMove(s, playerIndex) {
  const grid = cloneGrid(s.grid);
  const mySym = playerIndex === 0 ? 'X' : 'O';
  const oppSym = playerIndex === 0 ? 'O' : 'X';
  const target = tttEffectiveTarget(s);
  const exactOnly = s.variant === 'exact5';
  const isMisere = s.variant === 'misere';

  if (s.width <= 3 && s.height <= 3) {
    let bestScore = -Infinity;
    let bestMove = null;
    for (let x = 0; x < s.width; x++) {
      for (let y = 0; y < s.height; y++) {
        if (grid[y][x] === ' ') {
          grid[y][x] = mySym;
          const score = tttMinimax(grid, 0, false, mySym, oppSym, target, exactOnly, isMisere, -Infinity, Infinity);
          grid[y][x] = ' ';
          if (score > bestScore) {
            bestScore = score;
            bestMove = { x, y };
          }
        }
      }
    }
    return bestMove || { x: 0, y: 0 };
  }

  // Large board candidate evaluation
  const occupied = [];
  for (let x = 0; x < s.width; x++) {
    for (let y = 0; y < s.height; y++) {
      if (grid[y][x] !== ' ') occupied.push([x, y]);
    }
  }
  if (occupied.length === 0) {
    return { x: Math.floor(s.width / 2), y: Math.floor(s.height / 2) };
  }

  const seen = new Set();
  const candidates = [];
  for (const [ox, oy] of occupied) {
    for (let dx = -2; dx <= 2; dx++) {
      for (let dy = -2; dy <= 2; dy++) {
        const nx = ox + dx;
        const ny = oy + dy;
        const key = `${nx},${ny}`;
        if (checkBounds(grid, nx, ny) && !seen.has(key) && grid[ny][nx] === ' ') {
          seen.add(key);
          candidates.push({ x: nx, y: ny });
        }
      }
    }
  }
  if (candidates.length === 0) {
    for (let x = 0; x < s.width; x++) {
      for (let y = 0; y < s.height; y++) {
        if (grid[y][x] === ' ') candidates.push({ x, y });
      }
    }
  }

  let bestMove = candidates[0] || { x: 0, y: 0 };
  let bestScore = -Infinity;
  for (const move of candidates) {
    const attackScore = tttEvaluateCell(grid, move.x, move.y, mySym, target, exactOnly);
    const defenseScore = tttEvaluateCell(grid, move.x, move.y, oppSym, target, exactOnly);
    let totalScore;
    if (isMisere) {
      totalScore = attackScore >= 100000 ? -1000000 : (-attackScore * 2 - Math.floor(defenseScore / 2));
    } else {
      totalScore = attackScore >= 100000 ? 1000000 : (defenseScore >= 100000 ? 500000 : (attackScore * 2 + defenseScore));
    }
    if (totalScore > bestScore || (totalScore === bestScore && Math.random() < 0.5)) {
      bestScore = totalScore;
      bestMove = move;
    }
  }
  return bestMove;
}

// --- Hex ---
function hexHasConnectedPath(grid, symbol, topToBottom) {
  const height = grid.length;
  const width = grid[0].length;
  const queue = [];
  const visited = new Set();

  if (topToBottom) {
    for (let x = 0; x < width; x++) {
      if (grid[0][x] === symbol) {
        queue.push([x, 0]);
        visited.add(`${x},0`);
      }
    }
  } else {
    for (let y = 0; y < height; y++) {
      if (grid[y][0] === symbol) {
        queue.push([0, y]);
        visited.add(`0,${y}`);
      }
    }
  }

  let head = 0;
  while (head < queue.length) {
    const [cx, cy] = queue[head++];
    if (topToBottom && cy === height - 1) return true;
    if (!topToBottom && cx === width - 1) return true;

    for (const [dx, dy] of HEX_NEIGHBORS) {
      const nx = cx + dx;
      const ny = cy + dy;
      const key = `${nx},${ny}`;
      if (checkBounds(grid, nx, ny) && !visited.has(key) && grid[ny][nx] === symbol) {
        visited.add(key);
        queue.push([nx, ny]);
      }
    }
  }
  return false;
}

function hexGetSmartAiMove(s, playerIndex) {
  const grid = cloneGrid(s.grid);
  const mySym = playerIndex === 0 ? 'B' : 'W';
  const oppSym = playerIndex === 0 ? 'W' : 'B';
  const isTopToBottom = mySym === 'B';
  const isMisere = s.variant === 'misere';
  const centerX = Math.floor(s.width / 2);
  const centerY = Math.floor(s.height / 2);

  let bestMove = null;
  let bestScore = -Infinity;

  for (let x = 0; x < s.width; x++) {
    for (let y = 0; y < s.height; y++) {
      if (grid[y][x] !== ' ') continue;
      let ownNeighbors = 0;
      let oppNeighbors = 0;
      let bridges = false;

      for (const [dx, dy] of HEX_NEIGHBORS) {
        const nx = x + dx;
        const ny = y + dy;
        if (checkBounds(grid, nx, ny)) {
          const val = grid[ny][nx];
          if (val === mySym) {
            ownNeighbors++;
            if ((isTopToBottom && ny !== y) || (!isTopToBottom && nx !== x)) bridges = true;
          } else if (val === oppSym) {
            oppNeighbors++;
          }
        }
      }

      let neighborScore = ownNeighbors * 15 + oppNeighbors * 6 + (bridges ? 12 : 0);
      if (isTopToBottom && (y === 0 || y === s.height - 1)) neighborScore += 8;
      if (!isTopToBottom && (x === 0 || x === s.width - 1)) neighborScore += 8;
      const distFromCenter = Math.abs(x - centerX) + Math.abs(y - centerY);

      let score;
      if (isMisere) {
        grid[y][x] = mySym;
        const completesPath = hexHasConnectedPath(grid, mySym, isTopToBottom);
        grid[y][x] = ' ';
        score = completesPath ? -1000000 : (-neighborScore - distFromCenter);
      } else {
        score = neighborScore - distFromCenter;
      }

      if (score > bestScore || (score === bestScore && Math.random() < 0.5)) {
        bestScore = score;
        bestMove = { x, y };
      }
    }
  }
  return bestMove || { x: 0, y: 0 };
}

// --- Chomp & Nim ---
const chompMemo = new Map();

function chompApplyHeights(heights, moveX, moveY) {
  const next = [...heights];
  for (let x = moveX; x < next.length; x++) {
    if (next[x] > moveY) next[x] = moveY;
  }
  return next;
}

function chompIsWinningState(heights) {
  let onlyPoison = heights[0] === 1;
  if (onlyPoison) {
    for (let x = 1; x < heights.length; x++) {
      if (heights[x] > 0) {
        onlyPoison = false;
        break;
      }
    }
    if (onlyPoison) return false;
  }
  if (heights[0] === 0) return false;

  const key = heights.join(',');
  if (chompMemo.has(key)) return chompMemo.get(key);

  for (let x = 0; x < heights.length; x++) {
    for (let y = 0; y < heights[x]; y++) {
      if (x === 0 && y === 0) continue;
      const next = chompApplyHeights(heights, x, y);
      if (!chompIsWinningState(next)) {
        chompMemo.set(key, true);
        return true;
      }
    }
  }
  chompMemo.set(key, false);
  return false;
}

function chompGetSmartAiMove(s) {
  const grid = s.grid;
  const width = s.width;
  const height = s.height;
  const isRowOnlyNim = s.variant === 'nim' || s.variant === 'nim_misere';
  const isMisere = isRowOnlyNim ? (s.variant === 'nim_misere') : (s.variant !== 'normal');

  if (isRowOnlyNim) {
    const rowCounts = new Array(height).fill(0);
    let nimSum = 0;
    let rowsWithGt1 = 0;
    let rowsWith1 = 0;
    let bigRow = -1;

    for (let y = 0; y < height; y++) {
      let count = 0;
      for (let x = 0; x < width; x++) {
        if (grid[y][x] === 'S') count++;
      }
      rowCounts[y] = count;
      nimSum ^= count;
      if (count > 1) {
        rowsWithGt1++;
        bigRow = y;
      } else if (count === 1) {
        rowsWith1++;
      }
    }

    if (isMisere && rowsWithGt1 === 1) {
      const target = (rowsWith1 % 2 === 0) ? 1 : 0;
      return { x: target, y: bigRow };
    }

    if (nimSum !== 0) {
      for (let y = 0; y < height; y++) {
        const target = rowCounts[y] ^ nimSum;
        if (target < rowCounts[y]) {
          return { x: target, y };
        }
      }
    }

    let bestRow = -1;
    let maxCount = 0;
    for (let y = 0; y < height; y++) {
      if (rowCounts[y] > maxCount) {
        maxCount = rowCounts[y];
        bestRow = y;
      }
    }
    return bestRow >= 0 ? { x: maxCount - 1, y: bestRow } : { x: 0, y: 0 };
  }

  if (!isMisere && grid[0][0] !== ' ') {
    return { x: 0, y: 0 };
  }

  const heights = new Array(width).fill(0);
  for (let x = 0; x < width; x++) {
    let h = 0;
    for (let y = 0; y < height; y++) {
      if (grid[y][x] !== ' ') h = y + 1;
    }
    heights[x] = h;
  }

  if (heights[0] === 1 && heights.slice(1).every(h => h === 0)) {
    return { x: 0, y: 0 };
  }

  const candidates = [];
  for (let x = 0; x < width; x++) {
    for (let y = 0; y < heights[x]; y++) {
      if (x === 0 && y === 0) continue;
      candidates.push({ x, y });
    }
  }
  if (candidates.length === 0) return { x: 0, y: 0 };

  for (const move of candidates) {
    const nextHeights = chompApplyHeights(heights, move.x, move.y);
    if (!chompIsWinningState(nextHeights)) {
      return move;
    }
  }

  return candidates[candidates.length - 1];
}

// --- Othello ---
const OTHELLO_WEIGHTS = [
  [100, -25, 10,  5,  5, 10, -25, 100],
  [-25, -50, -2, -2, -2, -2, -50, -25],
  [ 10,  -2,  5,  1,  1,  5,  -2,  10],
  [  5,  -2,  1,  0,  0,  1,  -2,   5],
  [  5,  -2,  1,  0,  0,  1,  -2,   5],
  [ 10,  -2,  5,  1,  1,  5,  -2,  10],
  [-25, -50, -2, -2, -2, -2, -50, -25],
  [100, -25, 10,  5,  5, 10, -25, 100]
];

function othelloGetFlips(grid, startX, startY, mySym) {
  const oppSym = mySym === 'B' ? 'W' : 'B';
  const allFlips = [];
  for (const [dx, dy] of ALL_8_DIRS) {
    const line = [];
    let x = startX + dx;
    let y = startY + dy;
    while (checkBounds(grid, x, y)) {
      const piece = grid[y][x];
      if (!piece || piece === ' ') break;
      if (piece === oppSym) {
        line.push([x, y]);
      } else if (piece === mySym) {
        for (const pt of line) allFlips.push(pt);
        break;
      }
      x += dx;
      y += dy;
    }
  }
  return allFlips;
}

function othelloHasValidMoves(grid, mySym) {
  for (let x = 0; x < grid[0].length; x++) {
    for (let y = 0; y < grid.length; y++) {
      if (grid[y][x] === ' ' && othelloGetFlips(grid, x, y, mySym).length > 0) {
        return true;
      }
    }
  }
  return false;
}

function othelloGetSmartAiMove(s, playerIndex) {
  const mySym = playerIndex === 0 ? 'B' : 'W';
  const fewerDiscsWins = s.variant === 'reversed';
  let bestMove = null;
  let bestScore = -Infinity;

  for (let x = 0; x < s.width; x++) {
    for (let y = 0; y < s.height; y++) {
      if (s.grid[y][x] !== ' ') continue;
      const flips = othelloGetFlips(s.grid, x, y, mySym);
      if (flips.length === 0) continue;
      const posWeight = (s.width === 8 && s.height === 8) ? OTHELLO_WEIGHTS[y][x] : 0;
      let score = posWeight * 10 + flips.length;
      if (fewerDiscsWins) score = -score;
      if (score > bestScore || (score === bestScore && Math.random() < 0.5)) {
        bestScore = score;
        bestMove = { x, y };
      }
    }
  }
  return bestMove;
}

// --- Checkers & Breakthrough ---
function checkersIsPlayerPiece(val, side) {
  if (!val || !side) return false;
  if (side === 'R') return val === 'R' || val === 'RK';
  if (side === 'B') return val === 'B' || val === 'BK';
  return false;
}

function checkersIsKing(val) {
  return val === 'RK' || val === 'BK';
}

function checkersMoveDirs(val) {
  if (val === 'R') return [[-1, -1], [1, -1]];
  if (val === 'B') return [[-1, 1], [1, 1]];
  if (checkersIsKing(val)) return [[-1, -1], [1, -1], [-1, 1], [1, 1]];
  return [];
}

function checkersResolvePieceAfterMove(pieceVal, side, toY, height) {
  if (side === 'R') {
    return (pieceVal === 'RK' || toY === 0) ? 'RK' : 'R';
  }
  return (pieceVal === 'BK' || toY === height - 1) ? 'BK' : 'B';
}

function checkersExploreCaptures(grid, x, y, pieceVal, side, currentPath, results) {
  const oppSide = side === 'R' ? 'B' : 'R';
  const height = grid.length;
  let found = false;

  for (const [dx, dy] of checkersMoveDirs(pieceVal)) {
    const midX = x + dx;
    const midY = y + dy;
    const landX = x + 2 * dx;
    const landY = y + 2 * dy;
    if (!checkBounds(grid, landX, landY) || !checkBounds(grid, midX, midY)) continue;

    const midVal = grid[midY][midX];
    const landVal = grid[landY][landX];
    if (!checkersIsPlayerPiece(midVal, oppSide) || landVal !== ' ') continue;

    found = true;
    const origStart = grid[y][x];
    const origMid = grid[midY][midX];
    const origLand = grid[landY][landX];

    grid[y][x] = ' ';
    grid[midY][midX] = ' ';
    const reachesKingRow = (side === 'R' && landY === 0) || (side === 'B' && landY === height - 1);
    const promotedNow = !checkersIsKing(pieceVal) && reachesKingRow;
    const movedPiece = checkersResolvePieceAfterMove(pieceVal, side, landY, height);
    grid[landY][landX] = movedPiece;

    const nextPath = [...currentPath, { x: landX, y: landY }];
    if (promotedNow) {
      results.push(nextPath);
    } else {
      checkersExploreCaptures(grid, landX, landY, movedPiece, side, nextPath, results);
    }

    grid[y][x] = origStart;
    grid[midY][midX] = origMid;
    grid[landY][landX] = origLand;
  }

  if (!found && currentPath.length > 1) {
    results.push(currentPath);
  }
}

function checkersGetCaptureMoves(grid, side) {
  const work = cloneGrid(grid);
  const moves = [];
  const height = work.length;
  const width = work[0].length;
  for (let x = 0; x < width; x++) {
    for (let y = 0; y < height; y++) {
      const val = work[y][x];
      if (!checkersIsPlayerPiece(val, side)) continue;
      const sequences = [];
      checkersExploreCaptures(work, x, y, val, side, [{ x, y }], sequences);
      for (const seq of sequences) {
        const start = seq[0];
        const end = seq[seq.length - 1];
        moves.push({ fromX: start.x, fromY: start.y, toX: end.x, toY: end.y, path: seq });
      }
    }
  }
  return moves;
}

function checkersHasStepMoves(grid, side) {
  const height = grid.length;
  const width = grid[0].length;
  for (let x = 0; x < width; x++) {
    for (let y = 0; y < height; y++) {
      const val = grid[y][x];
      if (!checkersIsPlayerPiece(val, side)) continue;
      for (const [dx, dy] of checkersMoveDirs(val)) {
        const nx = x + dx;
        const ny = y + dy;
        if (checkBounds(grid, nx, ny) && grid[ny][nx] === ' ') return true;
      }
    }
  }
  return false;
}

function checkersIsValidBreakthroughMove(grid, side, fromX, fromY, toX, toY) {
  if (!checkBounds(grid, fromX, fromY) || !checkBounds(grid, toX, toY)) return false;
  const src = grid[fromY][fromX];
  if (!checkersIsPlayerPiece(src, side)) return false;
  const expectedDy = side === 'R' ? -1 : 1;
  const dy = toY - fromY;
  const dx = toX - fromX;
  if (dy !== expectedDy || Math.abs(dx) > 1) return false;
  const target = grid[toY][toX];
  if (dx === 0) return target === ' ';
  return !checkersIsPlayerPiece(target, side);
}

function checkersGetValidMoves(grid, side, mandatoryCapture, isBreakthrough) {
  const height = grid.length;
  const width = grid[0].length;
  if (isBreakthrough) {
    const moves = [];
    const dy = side === 'R' ? -1 : 1;
    for (let x = 0; x < width; x++) {
      for (let y = 0; y < height; y++) {
        if (!checkersIsPlayerPiece(grid[y][x], side)) continue;
        const ny = y + dy;
        if (ny < 0 || ny >= height) continue;
        for (let dx = -1; dx <= 1; dx++) {
          if (checkersIsValidBreakthroughMove(grid, side, x, y, x + dx, ny)) {
            moves.push({ fromX: x, fromY: y, toX: x + dx, toY: ny, path: [{ x, y }, { x: x + dx, y: ny }] });
          }
        }
      }
    }
    return moves;
  }

  const captures = checkersGetCaptureMoves(grid, side);
  if (mandatoryCapture && captures.length > 0) return captures;

  const allMoves = [...captures];
  for (let x = 0; x < width; x++) {
    for (let y = 0; y < height; y++) {
      const val = grid[y][x];
      if (!checkersIsPlayerPiece(val, side)) continue;
      for (const [dx, dy] of checkersMoveDirs(val)) {
        const nx = x + dx;
        const ny = y + dy;
        if (checkBounds(grid, nx, ny) && grid[ny][nx] === ' ') {
          allMoves.push({ fromX: x, fromY: y, toX: nx, toY: ny, path: [{ x, y }, { x: nx, y: ny }] });
        }
      }
    }
  }
  return allMoves;
}

function checkersHasValidMoves(grid, side, mandatoryCapture, isBreakthrough) {
  if (isBreakthrough) return checkersGetValidMoves(grid, side, mandatoryCapture, true).length > 0;
  if (!mandatoryCapture && checkersHasStepMoves(grid, side)) return true;
  if (checkersGetCaptureMoves(grid, side).length > 0) return true;
  return checkersHasStepMoves(grid, side);
}

function checkersResolveMove(grid, side, fromX, fromY, toX, toY, mandatoryCapture, isBreakthrough) {
  if (!checkBounds(grid, fromX, fromY) || !checkBounds(grid, toX, toY)) return null;
  if (!checkersIsPlayerPiece(grid[fromY][fromX], side)) return null;
  if (isBreakthrough) {
    return checkersIsValidBreakthroughMove(grid, side, fromX, fromY, toX, toY)
      ? { fromX, fromY, toX, toY, path: [{ x: fromX, y: fromY }, { x: toX, y: toY }] }
      : null;
  }
  const validMoves = checkersGetValidMoves(grid, side, mandatoryCapture, false);
  for (const cand of validMoves) {
    if (cand.fromX === fromX && cand.fromY === fromY && cand.toX === toX && cand.toY === toY) {
      return cand;
    }
  }
  if (Math.abs(toX - fromX) === 2 && Math.abs(toY - fromY) === 2) {
    for (const cand of validMoves) {
      if (cand.fromX === fromX && cand.fromY === fromY && cand.path.length >= 2 &&
          cand.path[1].x === toX && cand.path[1].y === toY) {
        return cand;
      }
    }
  }
  return null;
}

function checkersSimulateMove(grid, move, side, isBreakthrough) {
  if (isBreakthrough) {
    grid[move.fromY][move.fromX] = ' ';
    grid[move.toY][move.toX] = side;
    return;
  }
  let currentVal = grid[move.fromY][move.fromX];
  const isCapture = Math.abs(move.path[1].x - move.path[0].x) === 2;
  if (isCapture) {
    for (let i = 0; i < move.path.length - 1; i++) {
      const cur = move.path[i];
      const next = move.path[i + 1];
      const midX = (cur.x + next.x) >> 1;
      const midY = (cur.y + next.y) >> 1;
      grid[cur.y][cur.x] = ' ';
      grid[midY][midX] = ' ';
      const landed = checkersResolvePieceAfterMove(currentVal, side, next.y, grid.length);
      grid[next.y][next.x] = landed;
      currentVal = landed;
    }
  } else {
    grid[move.fromY][move.fromX] = ' ';
    grid[move.toY][move.toX] = checkersResolvePieceAfterMove(currentVal, side, move.toY, grid.length);
  }
}

function checkersGetSmartAiMove(s, playerIndex) {
  const side = playerIndex === 0 ? 'R' : 'B';
  const oppSide = side === 'R' ? 'B' : 'R';
  const isBreakthrough = s.variant === 'breakthrough' || s.variant === 'breakthrough_misere';
  const isGiveaway = s.variant === 'giveaway' || s.variant === 'breakthrough_misere';
  const mandatoryCapture = s.variant !== 'casual';
  const validMoves = checkersGetValidMoves(s.grid, side, mandatoryCapture, isBreakthrough);
  if (validMoves.length === 0) return null;

  if (isBreakthrough) {
    const goalY = side === 'R' ? 0 : s.height - 1;
    const enemyGoalY = side === 'R' ? s.height - 1 : 0;
    let bestScore = -Infinity;
    let bestMove = validMoves[0];
    for (const m of validMoves) {
      let score = Math.floor(Math.random() * 4);
      const targetVal = s.grid[m.toY][m.toX];
      if (m.toY === goalY) score += 10000;
      if (targetVal === oppSide) {
        score += 80;
        const distFromOurHome = Math.abs(m.toY - enemyGoalY);
        score += Math.max(0, (s.height - distFromOurHome) * 6);
        if (distFromOurHome <= 1) score += 250;
      }
      const progress = side === 'R' ? (s.height - 1 - m.toY) : m.toY;
      score += progress * 10;
      const supportY = side === 'R' ? m.toY + 1 : m.toY - 1;
      if (supportY >= 0 && supportY < s.height) {
        if (m.toX - 1 >= 0 && s.grid[supportY][m.toX - 1] === side) score += 12;
        if (m.toX + 1 < s.width && s.grid[supportY][m.toX + 1] === side) score += 12;
      }
      if (isGiveaway) score = -score;
      if (score > bestScore) {
        bestScore = score;
        bestMove = m;
      }
    }
    return bestMove;
  }

  let bestScore = -Infinity;
  let bestMove = validMoves[0];
  for (const move of validMoves) {
    let score = 0;
    const isCapture = Math.abs(move.path[1].x - move.path[0].x) === 2;
    if (isCapture) score += (move.path.length - 1) * 150;

    const pieceVal = s.grid[move.fromY][move.fromX];
    const wasKing = checkersIsKing(pieceVal);
    const promotes = !wasKing && ((side === 'R' && move.toY === 0) || (side === 'B' && move.toY === s.height - 1));
    if (promotes) score += 120;

    const sim = cloneGrid(s.grid);
    checkersSimulateMove(sim, move, side, false);
    const oppCaptures = checkersGetCaptureMoves(sim, oppSide);
    if (oppCaptures.length > 0) {
      let maxOppLoss = 0;
      for (const cap of oppCaptures) {
        const loss = (cap.path.length - 1) * 110;
        if (loss > maxOppLoss) maxOppLoss = loss;
      }
      score -= maxOppLoss;
    }

    const oppHasMoves = oppCaptures.length > 0 || checkersHasStepMoves(sim, oppSide);
    if (!oppHasMoves) score += 10000;

    const centerDist = Math.abs(move.toX - Math.floor(s.width / 2));
    score += (4 - centerDist) * 5;
    if (!wasKing) {
      const adv = side === 'R' ? (s.height - 1 - move.toY) : move.toY;
      score += adv * 8;
    }
    if (move.toX === 0 || move.toX === s.width - 1) score += 12;
    if (isGiveaway) score = -score;

    if (score > bestScore || (score === bestScore && Math.random() < 0.5)) {
      bestScore = score;
      bestMove = move;
    }
  }
  return bestMove;
}

// --- Mancala ---
function mancalaGetPitCount(grid, x, y) {
  if (!checkBounds(grid, x, y)) return 0;
  const n = parseInt(grid[y][x], 10);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

function mancalaGetSmartAiMove(s, playerIndex) {
  const y = playerIndex === 0 ? 1 : 0;
  const isMisere = s.variant === 'misere';
  let bestScore = -Infinity;
  let bestMove = { x: 0, y };

  for (let x = 0; x < 6; x++) {
    const stones = mancalaGetPitCount(s.grid, x, y);
    if (stones <= 0) continue;
    let h = 0;
    const distToStore = playerIndex === 0 ? (6 - x) : (x + 1);
    if (stones === distToStore || (stones > distToStore && (stones - distToStore) % 13 === 0)) {
      h += 500;
    }
    if (stones >= distToStore) h += 40;

    const targetX = playerIndex === 0 ? (x + stones) : (x - stones);
    if (targetX >= 0 && targetX < 6 && mancalaGetPitCount(s.grid, targetX, y) === 0) {
      const opp = mancalaGetPitCount(s.grid, targetX, 1 - y);
      if (opp > 0) h += 100 + opp * 25;
    }
    const score = (isMisere ? -h : h) + Math.floor(Math.random() * 3);
    if (score > bestScore) {
      bestScore = score;
      bestMove = { x, y };
    }
  }
  return bestMove;
}

// --- Scrabble ---
const SCRABBLE_TILE_DISTRIBUTION = [
  ['A', 9, 1], ['B', 2, 3], ['C', 2, 3], ['D', 4, 2], ['E', 12, 1],
  ['F', 2, 4], ['G', 3, 2], ['H', 2, 4], ['I', 9, 1], ['J', 1, 8],
  ['K', 1, 5], ['L', 4, 1], ['M', 2, 3], ['N', 6, 1], ['O', 8, 1],
  ['P', 2, 3], ['Q', 1, 10], ['R', 6, 1], ['S', 4, 1], ['T', 6, 1],
  ['U', 4, 1], ['V', 2, 4], ['W', 2, 4], ['X', 1, 8], ['Y', 2, 4],
  ['Z', 1, 10]
];
const SCRABBLE_POINTS = Object.fromEntries(SCRABBLE_TILE_DISTRIBUTION.map(([l, _, pts]) => [l, pts]));
const SCRABBLE_BONUS_GRID = (() => {
  const N = 15;
  const g = createBlankGrid(N, N, '');
  const setSym = (x, y, b) => {
    const mx = N - 1 - x;
    const my = N - 1 - y;
    g[y][x] = b; g[y][mx] = b; g[my][x] = b; g[my][mx] = b;
    g[x][y] = b; g[x][my] = b; g[mx][y] = b; g[mx][my] = b;
  };
  setSym(0, 0, 'TW'); setSym(7, 0, 'TW');
  for (let i = 1; i <= 4; i++) setSym(i, i, 'DW');
  g[7][7] = 'DW';
  setSym(5, 1, 'TL'); setSym(5, 5, 'TL');
  setSym(3, 0, 'DL'); setSym(6, 2, 'DL'); setSym(7, 3, 'DL'); setSym(6, 6, 'DL');
  return g;
})();

function scrabbleGetBonusAt(x, y, width = 15, height = 15) {
  if (x < 0 || x >= width || y < 0 || y >= height) return '';
  if (width === 15 && height === 15) return SCRABBLE_BONUS_GRID[y][x];
  if (x === Math.floor(width / 2) && y === Math.floor(height / 2)) return 'DW';
  return '';
}

function scrabbleIsBoardEmpty(grid) {
  for (let y = 0; y < grid.length; y++) {
    for (let x = 0; x < grid[0].length; x++) {
      if (grid[y][x] !== ' ') return false;
    }
  }
  return true;
}

function scrabbleTryGetLetterAt(grid, placementMap, x, y) {
  const key = `${x},${y}`;
  if (placementMap.has(key)) {
    return { letter: placementMap.get(key), isNew: true };
  }
  if (checkBounds(grid, x, y)) {
    const val = grid[y][x];
    if (val && val !== ' ') {
      return { letter: val[0].toUpperCase(), isNew: false };
    }
  }
  return null;
}

function scrabbleExtractLineWord(grid, placementMap, startX, startY, dx, dy) {
  let x = startX;
  let y = startY;
  while (scrabbleTryGetLetterAt(grid, placementMap, x - dx, y - dy)) {
    x -= dx;
    y -= dy;
  }
  const cells = [];
  let info;
  while ((info = scrabbleTryGetLetterAt(grid, placementMap, x, y))) {
    cells.push({ x, y, letter: info.letter, isNew: info.isNew });
    x += dx;
    y += dy;
  }
  return cells;
}

function scrabbleExtractFormedWords(grid, placements, placementMap) {
  const words = [];
  if (placements.length === 0) return words;
  if (placements.length === 1) {
    const p = placements[0];
    const h = scrabbleExtractLineWord(grid, placementMap, p.x, p.y, 1, 0);
    if (h.length >= 2) words.push(h);
    const v = scrabbleExtractLineWord(grid, placementMap, p.x, p.y, 0, 1);
    if (v.length >= 2) words.push(v);
    return words;
  }
  const isHoriz = placements.every(p => p.y === placements[0].y);
  const pdx = isHoriz ? 1 : 0;
  const pdy = isHoriz ? 0 : 1;
  const cdx = isHoriz ? 0 : 1;
  const cdy = isHoriz ? 1 : 0;

  const primary = scrabbleExtractLineWord(grid, placementMap, placements[0].x, placements[0].y, pdx, pdy);
  if (primary.length >= 2) words.push(primary);
  for (const p of placements) {
    const cross = scrabbleExtractLineWord(grid, placementMap, p.x, p.y, cdx, cdy);
    if (cross.length >= 2) words.push(cross);
  }
  return words;
}

function scrabbleIsValidWordMove(grid, rack, placements, isPass) {
  if (isPass) return true;
  if (!placements || placements.length === 0) return false;
  const placementMap = new Map();
  for (const p of placements) {
    if (!checkBounds(grid, p.x, p.y)) return false;
    const l = String(p.letter || '').trim().toUpperCase();
    if (l.length !== 1 || l < 'A' || l > 'Z') return false;
    const key = `${p.x},${p.y}`;
    if (placementMap.has(key)) return false;
    if (grid[p.y][p.x] !== ' ') return false;
    placementMap.set(key, l);
  }

  if (rack && rack.length > 0) {
    const avail = new Array(26).fill(0);
    for (const c of rack) {
      const idx = c.charCodeAt(0) - 65;
      if (idx >= 0 && idx < 26) avail[idx]++;
    }
    for (const p of placements) {
      const idx = p.letter.toUpperCase().charCodeAt(0) - 65;
      if (--avail[idx] < 0) return false;
    }
  }

  const allSameY = placements.every(p => p.y === placements[0].y);
  const allSameX = placements.every(p => p.x === placements[0].x);
  if (!allSameY && !allSameX) return false;

  if (placements.length > 1) {
    if (allSameY) {
      const y = placements[0].y;
      const minX = Math.min(...placements.map(p => p.x));
      const maxX = Math.max(...placements.map(p => p.x));
      for (let x = minX; x <= maxX; x++) {
        if (!placementMap.has(`${x},${y}`) && grid[y][x] === ' ') return false;
      }
    } else {
      const x = placements[0].x;
      const minY = Math.min(...placements.map(p => p.y));
      const maxY = Math.max(...placements.map(p => p.y));
      for (let y = minY; y <= maxY; y++) {
        if (!placementMap.has(`${x},${y}`) && grid[y][x] === ' ') return false;
      }
    }
  }

  const empty = scrabbleIsBoardEmpty(grid);
  if (empty) {
    if (placements.length < 2) return false;
    const cx = Math.floor(grid[0].length / 2);
    const cy = Math.floor(grid.length / 2);
    if (!placementMap.has(`${cx},${cy}`)) return false;
  } else {
    let touches = false;
    for (const p of placements) {
      const neighbors = [[p.x - 1, p.y], [p.x + 1, p.y], [p.x, p.y - 1], [p.x, p.y + 1]];
      if (neighbors.some(([nx, ny]) => checkBounds(grid, nx, ny) && grid[ny][nx] !== ' ')) {
        touches = true;
        break;
      }
    }
    if (!touches) return false;
  }

  const normPlacements = placements.map(p => ({ x: p.x, y: p.y, letter: p.letter.toUpperCase() }));
  const formed = scrabbleExtractFormedWords(grid, normPlacements, placementMap);
  if (formed.length === 0) return false;
  for (const wordCells of formed) {
    const wordStr = wordCells.map(c => c.letter).join('');
    if (!isValidScrabbleWord(wordStr)) return false;
  }
  return true;
}

function scrabbleCalculateMoveScore(grid, placements, doubleBonuses) {
  if (!placements || placements.length === 0) return 0;
  const normPlacements = placements.map(p => ({ x: p.x, y: p.y, letter: p.letter.toUpperCase() }));
  const placementMap = new Map(normPlacements.map(p => [`${p.x},${p.y}`, p.letter]));
  const formed = scrabbleExtractFormedWords(grid, normPlacements, placementMap);
  const width = grid[0].length;
  const height = grid.length;

  let total = 0;
  for (const wordCells of formed) {
    let wordScore = 0;
    let wordMult = 1;
    for (const cell of wordCells) {
      let pts = SCRABBLE_POINTS[cell.letter] || 0;
      if (cell.isNew) {
        const bonus = scrabbleGetBonusAt(cell.x, cell.y, width, height);
        if (bonus === 'DL') pts *= doubleBonuses ? 3 : 2;
        else if (bonus === 'TL') pts *= doubleBonuses ? 5 : 3;
        else if (bonus === 'DW') wordMult *= doubleBonuses ? 3 : 2;
        else if (bonus === 'TW') wordMult *= doubleBonuses ? 4 : 3;
      }
      wordScore += pts;
    }
    total += wordScore * wordMult;
  }
  if (normPlacements.length === 7) total += 50;
  return total;
}

function scrabbleCanFormFromRack(word, rackCounts) {
  const needed = new Array(26).fill(0);
  for (let i = 0; i < word.length; i++) {
    const idx = word.charCodeAt(i) - 65;
    if (idx < 0 || idx >= 26) return false;
    if (++needed[idx] > rackCounts[idx]) return false;
  }
  return true;
}

function scrabbleTryBuildPlacement(grid, startX, startY, horizontal, word, rackCounts) {
  const endX = horizontal ? startX + word.length - 1 : startX;
  const endY = horizontal ? startY : startY + word.length - 1;
  if (!checkBounds(grid, startX, startY) || !checkBounds(grid, endX, endY)) return null;

  const beforeX = horizontal ? startX - 1 : startX;
  const beforeY = horizontal ? startY : startY - 1;
  if (checkBounds(grid, beforeX, beforeY) && grid[beforeY][beforeX] !== ' ') return null;

  const afterX = horizontal ? endX + 1 : endX;
  const afterY = horizontal ? endY : endY + 1;
  if (checkBounds(grid, afterX, afterY) && grid[afterY][afterX] !== ' ') return null;

  const used = new Array(26).fill(0);
  const placements = [];
  for (let i = 0; i < word.length; i++) {
    const x = horizontal ? startX + i : startX;
    const y = horizontal ? startY : startY + i;
    const ch = word[i];
    const existing = grid[y][x];
    if (existing !== ' ') {
      if (existing[0].toUpperCase() !== ch) return null;
    } else {
      const idx = ch.charCodeAt(0) - 65;
      if (idx < 0 || idx >= 26 || ++used[idx] > rackCounts[idx]) return null;
      placements.push({ x, y, letter: ch });
    }
  }
  return placements.length > 0 ? placements : null;
}

function scrabbleGenerateCandidates(s, playerIndex, maxCandidates) {
  const rack = playerIndex === 0 ? s.custom.p1Rack : s.custom.p2Rack;
  if (!rack || rack.length === 0) return [];
  const doubleBonuses = s.variant === 'double_bonus';
  const rackCounts = new Array(26).fill(0);
  for (const c of rack) {
    const idx = c.charCodeAt(0) - 65;
    if (idx >= 0 && idx < 26) rackCounts[idx]++;
  }

  const results = [];
  if (scrabbleIsBoardEmpty(s.grid)) {
    const cx = Math.floor(s.width / 2);
    const cy = Math.floor(s.height / 2);
    for (const word of SCRABBLE_WORDS_LIST) {
      if (word.length < 2 || word.length > rack.length) continue;
      if (!scrabbleCanFormFromRack(word, rackCounts)) continue;
      for (let off = 0; off < word.length; off++) {
        const startX = cx - off;
        if (startX < 0 || startX + word.length > s.width) continue;
        const placements = [];
        for (let i = 0; i < word.length; i++) {
          placements.push({ x: startX + i, y: cy, letter: word[i] });
        }
        if (scrabbleIsValidWordMove(s.grid, rack, placements, false)) {
          results.push({ placements, score: scrabbleCalculateMoveScore(s.grid, placements, doubleBonuses) });
        }
      }
      if (results.length >= maxCandidates) break;
    }
    return results;
  }

  const anchors = [];
  for (let x = 0; x < s.width; x++) {
    for (let y = 0; y < s.height; y++) {
      const v = s.grid[y][x];
      if (v && v !== ' ') {
        const ch = v[0].toUpperCase();
        if (ch >= 'A' && ch <= 'Z') anchors.push([x, y, ch]);
      }
    }
  }
  if (anchors.length === 0) return results;

  const perAnchorCap = Math.max(8, Math.floor(maxCandidates / anchors.length));
  for (const [ax, ay, anchorChar] of anchors) {
    let anchorCount = 0;
    const matching = getScrabbleWordsContaining(anchorChar);
    for (let w = matching.length - 1; w >= 0 && anchorCount < perAnchorCap; w--) {
      const word = matching[w];
      if (word.length > s.width && word.length > s.height) continue;
      for (let idx = 0; idx < word.length && anchorCount < perAnchorCap; idx++) {
        if (word[idx] !== anchorChar) continue;
        const hPlacements = scrabbleTryBuildPlacement(s.grid, ax - idx, ay, true, word, rackCounts);
        if (hPlacements && scrabbleIsValidWordMove(s.grid, rack, hPlacements, false)) {
          results.push({ placements: hPlacements, score: scrabbleCalculateMoveScore(s.grid, hPlacements, doubleBonuses) });
          anchorCount++;
          if (results.length >= maxCandidates) return results;
        }
        if (anchorCount < perAnchorCap) {
          const vPlacements = scrabbleTryBuildPlacement(s.grid, ax, ay - idx, false, word, rackCounts);
          if (vPlacements && scrabbleIsValidWordMove(s.grid, rack, vPlacements, false)) {
            results.push({ placements: vPlacements, score: scrabbleCalculateMoveScore(s.grid, vPlacements, doubleBonuses) });
            anchorCount++;
            if (results.length >= maxCandidates) return results;
          }
        }
      }
    }
  }
  return results;
}

function scrabbleGetAiMove(s, playerIndex, isSmart) {
  const candidates = scrabbleGenerateCandidates(s, playerIndex, isSmart ? 250 : 80);
  if (candidates.length === 0) return { isPass: true, placements: [] };
  if (!isSmart) {
    const pick = candidates[randInt(candidates.length)];
    return { isPass: false, placements: pick.placements };
  }
  let best = candidates[0];
  for (const cand of candidates) {
    if (cand.score > best.score || (cand.score === best.score && Math.random() < 0.5)) {
      best = cand;
    }
  }
  return { isPass: false, placements: best.placements };
}

// --- Sudoku ---
function sudokuGetDigitAt(grid, x, y) {
  if (!checkBounds(grid, x, y)) return 0;
  const val = grid[y][x];
  if (!val) return 0;
  if (val.length === 1 && val >= '1' && val <= '9') return Number(val);
  if (val.length === 2 && val[0] === 'G' && val[1] >= '1' && val[1] <= '9') return Number(val[1]);
  return 0;
}

function sudokuBuildGroupedOrder(randFn) {
  const groups = shuffleArray([0, 1, 2], randFn);
  const res = [];
  for (const g of groups) {
    const inner = shuffleArray([0, 1, 2], randFn);
    for (const i of inner) res.push(g * 3 + i);
  }
  return res;
}

function sudokuHasConflict(grid, targetX, targetY, digit) {
  for (let i = 0; i < 9; i++) {
    if (sudokuGetDigitAt(grid, i, targetY) === digit) return true;
    if (sudokuGetDigitAt(grid, targetX, i) === digit) return true;
  }
  const bx = Math.floor(targetX / 3) * 3;
  const by = Math.floor(targetY / 3) * 3;
  for (let dy = 0; dy < 3; dy++) {
    for (let dx = 0; dx < 3; dx++) {
      if (sudokuGetDigitAt(grid, bx + dx, by + dy) === digit) return true;
    }
  }
  return false;
}

function sudokuBitCount(mask) {
  let c = 0;
  while (mask !== 0) {
    mask &= mask - 1;
    c++;
  }
  return c;
}

function sudokuSolveMrv(boardArr, rowMask, colMask, boxMask) {
  let bestX = -1;
  let bestY = -1;
  let bestMask = 0;
  let bestCount = 10;

  for (let y = 0; y < 9; y++) {
    for (let x = 0; x < 9; x++) {
      if (boardArr[y][x] !== 0) continue;
      const box = Math.floor(y / 3) * 3 + Math.floor(x / 3);
      const used = rowMask[y] | colMask[x] | boxMask[box];
      const allowed = (~used) & 0x1FF;
      if (allowed === 0) return false;
      const cnt = sudokuBitCount(allowed);
      if (cnt < bestCount) {
        bestCount = cnt;
        bestMask = allowed;
        bestX = x;
        bestY = y;
        if (cnt === 1) break;
      }
    }
    if (bestCount === 1) break;
  }

  if (bestX === -1) return true;
  const bestBox = Math.floor(bestY / 3) * 3 + Math.floor(bestX / 3);
  for (let d = 1; d <= 9; d++) {
    const bit = 1 << (d - 1);
    if ((bestMask & bit) === 0) continue;
    boardArr[bestY][bestX] = d;
    rowMask[bestY] |= bit;
    colMask[bestX] |= bit;
    boxMask[bestBox] |= bit;
    if (sudokuSolveMrv(boardArr, rowMask, colMask, boxMask)) return true;
    boardArr[bestY][bestX] = 0;
    rowMask[bestY] &= ~bit;
    colMask[bestX] &= ~bit;
    boxMask[bestBox] &= ~bit;
  }
  return false;
}

function sudokuCanSolveWithPlacement(grid, targetX, targetY, digit) {
  const boardArr = Array.from({ length: 9 }, () => new Array(9).fill(0));
  const rowMask = new Array(9).fill(0);
  const colMask = new Array(9).fill(0);
  const boxMask = new Array(9).fill(0);

  for (let y = 0; y < 9; y++) {
    for (let x = 0; x < 9; x++) {
      const v = (x === targetX && y === targetY) ? digit : sudokuGetDigitAt(grid, x, y);
      boardArr[y][x] = v;
      if (v !== 0) {
        const bit = 1 << (v - 1);
        const box = Math.floor(y / 3) * 3 + Math.floor(x / 3);
        if ((rowMask[y] & bit) || (colMask[x] & bit) || (boxMask[box] & bit)) return false;
        rowMask[y] |= bit;
        colMask[x] |= bit;
        boxMask[box] |= bit;
      }
    }
  }
  return sudokuSolveMrv(boardArr, rowMask, colMask, boxMask);
}

function sudokuCalcPlacementPoints(grid, placedX, placedY) {
  let pts = 10;
  let rowFull = true;
  for (let x = 0; x < 9; x++) if (sudokuGetDigitAt(grid, x, placedY) === 0) { rowFull = false; break; }
  if (rowFull) pts += 20;

  let colFull = true;
  for (let y = 0; y < 9; y++) if (sudokuGetDigitAt(grid, placedX, y) === 0) { colFull = false; break; }
  if (colFull) pts += 20;

  let boxFull = true;
  const bx = Math.floor(placedX / 3) * 3;
  const by = Math.floor(placedY / 3) * 3;
  for (let dy = 0; dy < 3 && boxFull; dy++) {
    for (let dx = 0; dx < 3; dx++) {
      if (sudokuGetDigitAt(grid, bx + dx, by + dy) === 0) { boxFull = false; break; }
    }
  }
  if (boxFull) pts += 20;
  return pts;
}

// --- Minesweeper ---
function msPlaceMines(s, safeX, safeY) {
  const w = s.width;
  const h = s.height;
  const totalCells = w * h;
  const targetMines = Math.min(s.custom.mineCount, Math.max(1, totalCells - 1));
  const mines = Array.from({ length: h }, () => new Array(w).fill(false));

  if (s.custom.fixedSeed !== null) {
    const candidates = [];
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) candidates.push([x, y]);
    }
    const rng = createSeededRng(s.custom.fixedSeed);
    shuffleArray(candidates, rng);

    let safeHadMine = false;
    for (let i = 0; i < targetMines && i < candidates.length; i++) {
      const [mx, my] = candidates[i];
      if (mx === safeX && my === safeY) {
        safeHadMine = true;
      } else {
        mines[my][mx] = true;
      }
    }
    if (safeHadMine && targetMines < candidates.length) {
      const [rx, ry] = candidates[targetMines];
      mines[ry][rx] = true;
    }
  } else {
    const candidates = [];
    for (let x = 0; x < w; x++) {
      for (let y = 0; y < h; y++) {
        if (x === safeX && y === safeY) continue;
        candidates.push([x, y]);
      }
    }
    shuffleArray(candidates, Math.random);
    for (let i = 0; i < targetMines && i < candidates.length; i++) {
      const [mx, my] = candidates[i];
      mines[my][mx] = true;
    }
  }

  s.custom.mines = mines;
  s.custom.minesPlaced = true;
}

function msCountAdjacent(grid, mines, cx, cy) {
  let cnt = 0;
  for (let dx = -1; dx <= 1; dx++) {
    for (let dy = -1; dy <= 1; dy++) {
      if (dx === 0 && dy === 0) continue;
      const nx = cx + dx;
      const ny = cy + dy;
      if (checkBounds(grid, nx, ny) && mines[ny][nx]) cnt++;
    }
  }
  return cnt;
}

function msCountRevealedSafe(grid) {
  let cnt = 0;
  for (let y = 0; y < grid.length; y++) {
    for (let x = 0; x < grid[0].length; x++) {
      const v = grid[y][x];
      if (v.length === 1 && v >= '0' && v <= '8') cnt++;
    }
  }
  return cnt;
}

// ============================================================================
// Game Config & Initialization
// ============================================================================

export function normalizeGameConfig(req = {}) {
  const rawKey = (req.gameType ? String(req.gameType) : 'connect4').trim().toLowerCase();
  let normVariant = (req.variant ? String(req.variant) : 'standard').trim().toLowerCase();
  let customWidth = req.customWidth != null ? Number(req.customWidth) : null;
  let customHeight = req.customHeight != null ? Number(req.customHeight) : null;
  let gameType = resolveGameId(rawKey) || 'connect4';

  if (rawKey === 'gomoku' || rawKey === 'five-in-a-row') {
    gameType = 'tictactoe';
    if (normVariant === 'standard') normVariant = 'gomoku';
    customWidth = customWidth ?? 15;
    customHeight = customHeight ?? 15;
  } else if (rawKey === 'nim') {
    gameType = 'chomp';
    normVariant = (normVariant === 'misere' || normVariant === 'nim_misere') ? 'nim_misere' : 'nim';
  } else if (rawKey === 'breakthrough' || rawKey === 'bt') {
    gameType = 'checkers';
    normVariant = (normVariant === 'misere' || normVariant === 'breakthrough_misere') ? 'breakthrough_misere' : 'breakthrough';
  }

  let mode = (req.mode ? String(req.mode) : 'pass-and-play').trim().toLowerCase();
  if (gameType === 'sudoku' || gameType === 'wordle' || gameType === 'minesweeper') {
    if (mode !== 'daily' && mode !== 'solo') mode = 'solo';
  } else if (mode === 'room') {
    // Offline engine converts room mode to local Pass & Play
    mode = 'pass-and-play';
  }

  const aiDifficulty = (req.aiDifficulty ? String(req.aiDifficulty) : 'smart').trim().toLowerCase();

  let width;
  let height;
  switch (gameType) {
    case 'connect4':
      width = (customWidth >= 4 && customWidth <= 10) ? customWidth : 7;
      height = (customHeight >= 4 && customHeight <= 10) ? customHeight : 6;
      break;
    case 'chomp':
      if (normVariant === 'nim' || normVariant === 'nim_misere') {
        width = 7;
        height = 4;
      } else {
        width = (customWidth >= 2 && customWidth <= 10) ? customWidth : 5;
        height = (customHeight >= 2 && customHeight <= 10) ? customHeight : 4;
      }
      break;
    case 'othello':
      width = 8;
      height = 8;
      break;
    case 'hex':
      width = (customWidth >= 5 && customWidth <= 11) ? customWidth : 7;
      height = width;
      break;
    case 'checkers': {
      const isBt = normVariant === 'breakthrough' || normVariant === 'breakthrough_misere';
      const sz = (isBt && customWidth >= 6 && customWidth <= 10) ? customWidth : 8;
      width = sz;
      height = sz;
      break;
    }
    case 'scrabble':
      width = 15;
      height = 15;
      break;
    case 'sudoku':
      width = 9;
      height = 9;
      break;
    case 'mancala':
      width = 6;
      height = 2;
      break;
    case 'wordle':
      width = 5;
      height = 6;
      break;
    case 'minesweeper':
      width = (customWidth >= 6 && customWidth <= 12) ? customWidth : 9;
      height = (customHeight >= 6 && customHeight <= 12) ? customHeight : width;
      break;
    case 'tictactoe':
    default: {
      gameType = 'tictactoe';
      const defSz = (normVariant === 'gomoku' || normVariant === 'exact5') ? 15 : 3;
      const sz = (customWidth >= 3 && customWidth <= 19) ? customWidth : defSz;
      width = sz;
      height = sz;
      break;
    }
  }

  return { gameType, mode, aiDifficulty, variant: normVariant, width, height };
}

function initializeGameBoard(s) {
  const { gameType, variant, mode, aiDifficulty, width, height } = s;
  s.grid = createBlankGrid(width, height, ' ');
  s.p1GamePoints = 0;
  s.p2GamePoints = 0;
  s.custom = {};

  switch (gameType) {
    case 'chomp':
      if (variant === 'nim' || variant === 'nim_misere') {
        for (let y = 0; y < height; y++) {
          const stonesInRow = Math.min(width, 1 + y * 2);
          for (let x = 0; x < width; x++) {
            s.grid[y][x] = x < stonesInRow ? 'S' : ' ';
          }
        }
      } else {
        for (let y = 0; y < height; y++) {
          for (let x = 0; x < width; x++) {
            s.grid[y][x] = (x === 0 && y === 0) ? 'P' : 'C';
          }
        }
      }
      s.custom = { poisonEaten: false, lastPlayerIdx: -1 };
      break;

    case 'othello': {
      const midX = Math.floor(width / 2);
      const midY = Math.floor(height / 2);
      s.grid[midY - 1][midX - 1] = 'W';
      s.grid[midY][midX] = 'W';
      s.grid[midY - 1][midX] = 'B';
      s.grid[midY][midX - 1] = 'B';
      break;
    }

    case 'checkers':
      if (variant === 'breakthrough' || variant === 'breakthrough_misere') {
        for (let y = 0; y < 2 && y < height; y++) {
          for (let x = 0; x < width; x++) s.grid[y][x] = 'B';
        }
        for (let y = Math.max(0, height - 2); y < height; y++) {
          for (let x = 0; x < width; x++) s.grid[y][x] = 'R';
        }
      } else {
        for (let y = 0; y < 3 && y < height; y++) {
          for (let x = 0; x < width; x++) {
            if ((x + y) % 2 === 1) s.grid[y][x] = 'B';
          }
        }
        for (let y = Math.max(0, height - 3); y < height; y++) {
          for (let x = 0; x < width; x++) {
            if ((x + y) % 2 === 1) s.grid[y][x] = 'R';
          }
        }
      }
      s.custom = { noProgressMoves: 0, lastMovedSide: '' };
      break;

    case 'mancala': {
      const initStr = variant === 'quick' ? '3' : '4';
      for (let x = 0; x < 6; x++) {
        s.grid[0][x] = initStr;
        s.grid[1][x] = initStr;
      }
      s.custom = { extraTurn: false };
      break;
    }

    case 'scrabble': {
      const bag = [];
      for (const [letter, count] of SCRABBLE_TILE_DISTRIBUTION) {
        for (let i = 0; i < count; i++) bag.push(letter);
      }
      shuffleArray(bag, Math.random);
      const draw7 = () => {
        const rack = [];
        while (rack.length < 7 && bag.length > 0) rack.push(bag.pop());
        return rack;
      };
      const p1Rack = draw7();
      const p2Rack = draw7();
      if (variant === 'blitz' && bag.length > 22) {
        bag.length = 22;
      }
      s.custom = {
        tileBag: bag,
        p1Rack,
        p2Rack,
        consecutivePasses: 0
      };
      break;
    }

    case 'sudoku': {
      const isDaily = mode === 'daily';
      const emptyCells = variant === 'easy_puzzle' ? 28 : (variant === 'hard_puzzle' ? 50 : (isDaily ? 40 : (aiDifficulty === 'easy' ? 32 : 42)));
      const rng = isDaily ? createSeededRng(getDailySeedInt()) : Math.random;
      const digits = shuffleArray([1, 2, 3, 4, 5, 6, 7, 8, 9], rng);
      const rowOrder = sudokuBuildGroupedOrder(rng);
      const colOrder = sudokuBuildGroupedOrder(rng);
      const solution = Array.from({ length: 9 }, () => new Array(9).fill(0));
      const coords = [];

      for (let y = 0; y < 9; y++) {
        for (let x = 0; x < 9; x++) {
          const srcY = rowOrder[y];
          const srcX = colOrder[x];
          const baseVal = (srcY * 3 + Math.floor(srcY / 3) + srcX) % 9;
          const digit = digits[baseVal];
          solution[y][x] = digit;
          s.grid[y][x] = `G${digit}`;
          coords.push([x, y]);
        }
      }
      shuffleArray(coords, rng);
      for (let i = 0; i < emptyCells && i < coords.length; i++) {
        const [bx, by] = coords[i];
        s.grid[by][bx] = ' ';
      }
      s.custom = { solution };
      break;
    }

    case 'wordle': {
      const secretWord = mode === 'daily'
        ? getDailyWordleAnswer()
        : (WORDLE_ANSWERS.length > 0 ? WORDLE_ANSWERS[randInt(WORDLE_ANSWERS.length)] : 'CRANE');
      s.custom = {
        secretWord,
        currentRow: 0,
        isSolved: false
      };
      break;
    }

    case 'minesweeper': {
      s.grid = createBlankGrid(width, height, 'H');
      const defMines = width <= 6 ? 5 : (width >= 12 ? 22 : 10);
      const mineCount = variant === 'hard_puzzle'
        ? Math.round(defMines * 1.5)
        : (variant === 'easy_puzzle' ? Math.max(3, Math.floor(defMines / 2)) : defMines);
      const fixedSeed = mode === 'daily' ? (getDailySeedInt() + 777) : null;
      s.custom = {
        mineCount,
        fixedSeed,
        mines: null,
        minesPlaced: false,
        exploded: false,
        won: false
      };
      break;
    }

    default:
      break;
  }
}

function getInvalidMoveMessage(gameType, variant) {
  if (gameType === 'checkers') {
    return (variant === 'breakthrough' || variant === 'breakthrough_misere')
      ? 'Invalid move. Pawns move 1 square forward or diagonally forward.'
      : 'Invalid move. Captures are mandatory when available!';
  }
  if (gameType === 'scrabble') return 'Invalid word placement. Check dictionary, center/connection, and rack tiles.';
  if (gameType === 'wordle') {
    return variant === 'any_word'
      ? 'Enter any 5 letters (A-Z).'
      : 'Not in word list. Enter a valid 5-letter English word.';
  }
  if (gameType === 'sudoku') return 'Invalid digit placement. Conflicts with row/column/box or breaks solvability.';
  if (gameType === 'mancala') return 'Select a non-empty pit on your own side.';
  return 'Invalid move.';
}

// ============================================================================
// OfflineSessionManager
// ============================================================================

const STORAGE_SESSIONS_KEY = 'bg_offline_sessions';
const STORAGE_LEADERBOARD_KEY = 'bg_offline_leaderboard';

export class OfflineSessionManager {
  constructor() {
    this.sessions = new Map();
    this.leaderboard = [];
    this._loadFromStorage();
  }

  _loadFromStorage() {
    try {
      const rawSess = readStorage(STORAGE_SESSIONS_KEY);
      if (rawSess) {
        const parsed = JSON.parse(rawSess);
        if (parsed && typeof parsed === 'object') {
          for (const [id, sess] of Object.entries(parsed)) {
            if (sess && sess.id) this.sessions.set(id, sess);
          }
        }
      }
    } catch (_) { }

    try {
      const rawLb = readStorage(STORAGE_LEADERBOARD_KEY);
      if (rawLb) {
        const parsed = JSON.parse(rawLb);
        if (Array.isArray(parsed)) this.leaderboard = parsed;
      }
    } catch (_) { }
  }

  _saveSessions() {
    try {
      // Keep only the most recent 10 offline sessions to stay compact in localStorage
      const entries = Array.from(this.sessions.entries()).slice(-10);
      const obj = Object.fromEntries(entries);
      writeStorage(STORAGE_SESSIONS_KEY, JSON.stringify(obj));
    } catch (_) { }
  }

  _saveLeaderboard() {
    try {
      writeStorage(STORAGE_LEADERBOARD_KEY, JSON.stringify(this.leaderboard.slice(-200)));
    } catch (_) { }
  }

  createSession(req = {}) {
    const cfg = normalizeGameConfig(req);
    const p1Name = (req.player1Name && String(req.player1Name).trim()) || 'Player 1';
    const rawP2 = (req.player2Name && String(req.player2Name).trim()) || '';
    const p2Name = rawP2 || (
      cfg.mode === 'vs-ai' ? (cfg.aiDifficulty === 'smart' ? 'AI (Smart)' : 'AI (Easy)') :
      cfg.mode === 'ai-vs-ai' ? 'AI Bot 2' :
      cfg.mode === 'daily' ? 'Daily Challenge' :
      cfg.mode === 'solo' ? 'Solo' : 'Player 2'
    );
    const timerSeconds = (Number(req.timerSeconds) > 0) ? Number(req.timerSeconds) : 0;

    const s = {
      id: generateId('offline'),
      roomCode: generateRoomCode(),
      gameType: cfg.gameType,
      mode: cfg.mode,
      aiDifficulty: cfg.aiDifficulty,
      variant: cfg.variant,
      width: cfg.width,
      height: cfg.height,
      player1Name: cfg.mode === 'ai-vs-ai' ? `${p1Name} (Bot 1)` : p1Name,
      player2Name: cfg.mode === 'ai-vs-ai' ? 'AI Bot 2' : p2Name,
      player1Token: generateId('tok1'),
      player2Token: generateId('tok2'),
      currentTurnIndex: 0,
      status: 'InProgress',
      winner: null,
      lastMoveText: null,
      lastMoveX: null,
      lastMoveY: null,
      moveCount: 0,
      player1Score: 0,
      player2Score: 0,
      drawScore: 0,
      gameNumber: 1,
      startingPlayerIndex: 0,
      timerSeconds,
      turnExpiresAt: null,
      createdAt: new Date().toISOString(),
      updatedAt: new Date().toISOString(),
      grid: [],
      p1GamePoints: 0,
      p2GamePoints: 0,
      custom: {},
      moveHistory: [],
      undoStack: [],
      isOffline: true
    };

    initializeGameBoard(s);
    s.moveHistory.push({
      moveNumber: 0,
      playerName: 'Game Start',
      x: null,
      y: null,
      grid: cloneGrid(s.grid),
      lastMoveText: 'Game started'
    });
    this._resetTurnTimer(s);
    this.sessions.set(s.id, s);
    this._saveSessions();

    return {
      session: this.toDto(s),
      playerToken: s.player1Token
    };
  }

  getSession(id) {
    const s = this.sessions.get(id);
    if (!s) return null;
    if (this._checkTimerExpiredInternal(s)) {
      this._onSessionFinished(s);
      this._saveSessions();
    }
    return this.toDto(s);
  }

  checkTimerExpired(id) {
    const s = this.sessions.get(id);
    if (!s) return null;
    if (this._checkTimerExpiredInternal(s)) {
      this._onSessionFinished(s);
      this._saveSessions();
    }
    return this.toDto(s);
  }

  _resetTurnTimer(s) {
    if (s.timerSeconds > 0 && s.status === 'InProgress') {
      s.turnExpiresAt = Date.now() + s.timerSeconds * 1000;
    } else {
      s.turnExpiresAt = null;
    }
  }

  _checkTimerExpiredInternal(s) {
    if (s.timerSeconds > 0 && s.status === 'InProgress' && s.turnExpiresAt && Date.now() > s.turnExpiresAt) {
      const timedOutName = s.currentTurnIndex === 0 ? s.player1Name : s.player2Name;
      const otherIdx = 1 - s.currentTurnIndex;
      const otherName = otherIdx === 0 ? s.player1Name : s.player2Name;
      s.status = 'Finished';
      s.winner = otherName;
      s.lastMoveText = `${timedOutName} ran out of time! ${otherName} wins.`;
      if (otherIdx === 0) s.player1Score++;
      else s.player2Score++;
      s.turnExpiresAt = null;
      s.updatedAt = new Date().toISOString();
      return true;
    }
    return false;
  }

  _saveSnapshot(s) {
    s.undoStack.push({
      grid: cloneGrid(s.grid),
      currentTurnIndex: s.currentTurnIndex,
      moveCount: s.moveCount,
      status: s.status,
      winner: s.winner,
      lastMoveText: s.lastMoveText,
      lastMoveX: s.lastMoveX,
      lastMoveY: s.lastMoveY,
      p1GamePoints: s.p1GamePoints,
      p2GamePoints: s.p2GamePoints,
      custom: deepCloneCustomState(s.custom),
      player1Score: s.player1Score,
      player2Score: s.player2Score,
      drawScore: s.drawScore
    });
  }

  _restoreSnapshot(s, snap) {
    s.grid = cloneGrid(snap.grid);
    s.currentTurnIndex = snap.currentTurnIndex;
    s.moveCount = snap.moveCount;
    s.status = snap.status;
    s.winner = snap.winner;
    s.lastMoveText = snap.lastMoveText;
    s.lastMoveX = snap.lastMoveX;
    s.lastMoveY = snap.lastMoveY;
    s.p1GamePoints = snap.p1GamePoints;
    s.p2GamePoints = snap.p2GamePoints;
    s.custom = deepCloneCustomState(snap.custom);
    s.player1Score = snap.player1Score;
    s.player2Score = snap.player2Score;
    s.drawScore = snap.drawScore;
  }

  makeMove(id, req = {}) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };

    if (this._checkTimerExpiredInternal(s)) {
      this._onSessionFinished(s);
      this._saveSessions();
    }

    if (s.status !== 'InProgress') {
      return { success: false, error: 'Game is already over.', session: this.toDto(s) };
    }
    if (s.mode === 'vs-ai' && s.currentTurnIndex === 1) {
      return { success: false, error: "It is the AI's turn.", session: this.toDto(s) };
    }
    if (s.mode === 'ai-vs-ai') {
      return { success: false, error: 'AI vs AI exhibition is running automatically.', session: this.toDto(s) };
    }

    const res = this._validateAndPrepareMove(s, s.currentTurnIndex, req);
    if (!res.valid) {
      return { success: false, error: res.error, session: this.toDto(s) };
    }

    if (res.immediateDone) {
      s.updatedAt = new Date().toISOString();
      this._saveSessions();
      return { success: true, session: this.toDto(s) };
    }

    this._saveSnapshot(s);
    this._applyPreparedMove(s, s.currentTurnIndex, res.move);
    s.moveCount++;
    s.lastMoveText = res.moveText;
    s.lastMoveX = res.isWordPass ? null : res.actualX;
    s.lastMoveY = res.isWordPass ? null : res.actualY;

    s.moveHistory.push({
      moveNumber: s.moveCount,
      playerName: s.currentTurnIndex === 0 ? s.player1Name : s.player2Name,
      x: s.lastMoveX,
      y: s.lastMoveY,
      grid: cloneGrid(s.grid),
      lastMoveText: s.lastMoveText
    });

    this._checkGameState(s);
    this._advanceTurn(s, true);

    if (s.status === 'InProgress' && s.mode === 'vs-ai' && s.currentTurnIndex === 1) {
      let guard = 0;
      while (s.status === 'InProgress' && s.currentTurnIndex === 1 && guard++ < 20) {
        this._executeAiMove(s, 1);
      }
    }

    s.updatedAt = new Date().toISOString();
    if (s.status === 'Finished' && s.winner) {
      this._onSessionFinished(s);
    }
    this._saveSessions();
    return { success: true, session: this.toDto(s) };
  }

  stepAiMove(id) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };
    if (s.mode !== 'ai-vs-ai') return { success: false, error: 'AI step is only available in AI vs AI mode.', session: this.toDto(s) };
    if (s.status !== 'InProgress') return { success: false, error: 'Game is already over.', session: this.toDto(s) };

    this._executeAiMove(s, s.currentTurnIndex);
    s.updatedAt = new Date().toISOString();
    if (s.status === 'Finished' && s.winner) {
      this._onSessionFinished(s);
    }
    this._saveSessions();
    return { success: true, session: this.toDto(s) };
  }

  undo(id) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };
    if (s.gameType === 'wordle') return { success: false, error: 'Undo is not allowed in Wordle.', session: this.toDto(s) };
    if (!['pass-and-play', 'vs-ai', 'daily', 'solo'].includes(s.mode)) {
      return { success: false, error: 'Undo is only supported in Pass & Play, vs AI, and Solo/Daily modes.', session: this.toDto(s) };
    }
    if (s.undoStack.length === 0) {
      return { success: false, error: 'No moves to undo.', session: this.toDto(s) };
    }

    if (s.mode === 'vs-ai') {
      let target = null;
      let poppedCount = 0;
      while (s.undoStack.length > 0) {
        const candidate = s.undoStack.pop();
        poppedCount++;
        if (candidate.currentTurnIndex === 0) {
          target = candidate;
          break;
        }
      }
      if (!target) {
        return { success: false, error: 'No moves to undo.', session: this.toDto(s) };
      }
      while (poppedCount > 0 && s.moveHistory.length > 1) {
        s.moveHistory.pop();
        poppedCount--;
      }
      this._restoreSnapshot(s, target);
    } else {
      const snap = s.undoStack.pop();
      if (s.moveHistory.length > 1) s.moveHistory.pop();
      this._restoreSnapshot(s, snap);
    }

    this._resetTurnTimer(s);
    s.updatedAt = new Date().toISOString();
    this._saveSessions();
    return { success: true, session: this.toDto(s) };
  }

  reset(id, isRematch = false) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };
    this._resetInternal(s, Boolean(isRematch));
    this._saveSessions();
    return { success: true, session: this.toDto(s) };
  }

  resetSeries(id) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };
    s.player1Score = 0;
    s.player2Score = 0;
    s.drawScore = 0;
    s.gameNumber = 1;
    s.startingPlayerIndex = 0;
    this._resetInternal(s, false);
    this._saveSessions();
    return { success: true, session: this.toDto(s) };
  }

  _resetInternal(s, isRematch) {
    initializeGameBoard(s);
    if (isRematch) {
      s.gameNumber++;
      s.startingPlayerIndex = (s.mode === 'daily' || s.mode === 'solo') ? 0 : (s.gameNumber - 1) % 2;
    } else if (s.gameType === 'wordle' && s.mode === 'daily' && (s.moveCount > 0 || s.status !== 'InProgress')) {
      s.gameNumber++;
      s.startingPlayerIndex = 0;
    }
    s.currentTurnIndex = s.startingPlayerIndex;
    s.moveCount = 0;
    s.winner = null;
    s.lastMoveText = null;
    s.lastMoveX = null;
    s.lastMoveY = null;
    s.undoStack = [];
    s.moveHistory = [{
      moveNumber: 0,
      playerName: 'Game Start',
      x: null,
      y: null,
      grid: cloneGrid(s.grid),
      lastMoveText: 'Game started'
    }];
    s.status = 'InProgress';
    this._resetTurnTimer(s);

    if (s.mode === 'vs-ai' && s.currentTurnIndex === 1) {
      let guard = 0;
      while (s.status === 'InProgress' && s.currentTurnIndex === 1 && guard++ < 20) {
        this._executeAiMove(s, 1);
      }
      // Opening AI moves before the human's first move should not be undoable
      s.undoStack = [];
    }
    s.updatedAt = new Date().toISOString();
  }

  _validateAndPrepareMove(s, playerIndex, req) {
    const playerName = playerIndex === 0 ? s.player1Name : s.player2Name;
    const x = Number(req.x ?? 0);
    const y = Number(req.y ?? 0);
    const toX = req.toX !== undefined && req.toX !== null ? Number(req.toX) : null;
    const toY = req.toY !== undefined && req.toY !== null ? Number(req.toY) : null;
    const placements = Array.isArray(req.placements) ? req.placements : null;
    const isPass = Boolean(req.isPass);
    const digit = req.digit !== undefined && req.digit !== null ? Number(req.digit) : null;

    if (toX !== null || toY !== null) {
      if (s.gameType !== 'checkers') {
        return { valid: false, error: 'Two-square piece moves are only valid in Checkers / Breakthrough.' };
      }
      if (toX === null || toY === null) {
        return { valid: false, error: 'Select a piece and a destination square.' };
      }
      const side = playerIndex === 0 ? 'R' : 'B';
      const mandatory = s.variant !== 'casual';
      const isBt = s.variant === 'breakthrough' || s.variant === 'breakthrough_misere';
      const resolved = checkersResolveMove(s.grid, side, x, y, toX, toY, mandatory, isBt);
      if (!resolved) {
        return { valid: false, error: getInvalidMoveMessage(s.gameType, s.variant) };
      }
      return {
        valid: true,
        move: { type: 'piece', ...resolved },
        actualX: resolved.toX,
        actualY: resolved.toY,
        moveText: `${playerName} moved (${x}, ${y}) to (${resolved.toX}, ${resolved.toY})`
      };
    }

    if (isPass || (placements && placements.length > 0)) {
      if (isPass) {
        if (s.gameType !== 'scrabble') return { valid: false, error: 'Passing is only supported in Scrabble.' };
        return {
          valid: true,
          move: { type: 'word', isPass: true, placements: [] },
          actualX: null,
          actualY: null,
          isWordPass: true,
          moveText: `${playerName} passed their turn`
        };
      }
      if (s.gameType !== 'scrabble' && s.gameType !== 'wordle') {
        return { valid: false, error: 'Tile placements are only valid in Scrabble and Wordle.' };
      }
      const normPlacements = [];
      for (const p of placements) {
        const letter = String(p.letter || '').trim().toUpperCase();
        if (letter.length !== 1 || letter < 'A' || letter > 'Z') {
          return { valid: false, error: 'Invalid tile letter.' };
        }
        normPlacements.push({ x: Number(p.x), y: Number(p.y), letter });
      }

      if (s.gameType === 'wordle') {
        if (s.custom.isSolved || s.custom.currentRow >= 6 || normPlacements.length !== 5) {
          return { valid: false, error: getInvalidMoveMessage('wordle', s.variant) };
        }
        const ordered = [...normPlacements].sort((a, b) => a.x - b.x);
        for (let i = 0; i < 5; i++) {
          if (ordered[i].x !== i || ordered[i].y !== s.custom.currentRow) {
            return { valid: false, error: getInvalidMoveMessage('wordle', s.variant) };
          }
        }
        const guess = ordered.map(p => p.letter).join('');
        if (s.variant !== 'any_word' && !isValidWordleGuess(guess)) {
          return { valid: false, error: getInvalidMoveMessage('wordle', s.variant) };
        }
        return {
          valid: true,
          move: { type: 'word', isPass: false, placements: ordered, guess },
          actualX: ordered[0].x,
          actualY: ordered[0].y,
          moveText: `${playerName} guessed ${guess}`
        };
      }

      const rack = playerIndex === 0 ? s.custom.p1Rack : s.custom.p2Rack;
      if (!scrabbleIsValidWordMove(s.grid, rack, normPlacements, false)) {
        return { valid: false, error: getInvalidMoveMessage('scrabble', s.variant) };
      }
      return {
        valid: true,
        move: { type: 'word', isPass: false, placements: normPlacements },
        actualX: normPlacements[0].x,
        actualY: normPlacements[0].y,
        moveText: `${playerName} played ${normPlacements.length} tile(s)`
      };
    }

    if (digit !== null) {
      if (s.gameType === 'minesweeper') {
        if (digit !== 1) return { valid: false, error: 'Use digit 1 to toggle a Minesweeper flag.' };
        if (!checkBounds(s.grid, x, y) || (s.grid[y][x] !== 'H' && s.grid[y][x] !== 'F')) {
          return { valid: false, error: getInvalidMoveMessage('minesweeper', s.variant) };
        }
        s.grid[y][x] = s.grid[y][x] === 'F' ? 'H' : 'F';
        s.lastMoveText = `${playerName} toggled flag at (${x}, ${y})`;
        s.lastMoveX = x;
        s.lastMoveY = y;
        return { valid: true, immediateDone: true };
      }

      if (s.gameType !== 'sudoku') return { valid: false, error: 'Digit moves are only supported in Sudoku and Minesweeper.' };
      if (!Number.isInteger(digit) || digit < 1 || digit > 9) return { valid: false, error: 'Select a number from 1 to 9.' };
      if (!checkBounds(s.grid, x, y) || sudokuGetDigitAt(s.grid, x, y) !== 0 || sudokuHasConflict(s.grid, x, y, digit)) {
        return { valid: false, error: getInvalidMoveMessage('sudoku', s.variant) };
      }
      const sol = s.custom.solution;
      let consistent = true;
      for (let ry = 0; ry < 9 && consistent; ry++) {
        for (let rx = 0; rx < 9; rx++) {
          const v = sudokuGetDigitAt(s.grid, rx, ry);
          if (v !== 0 && v !== sol[ry][rx]) { consistent = false; break; }
        }
      }
      const solvable = (sol[y][x] === digit && consistent) || sudokuCanSolveWithPlacement(s.grid, x, y, digit);
      if (!solvable) {
        return { valid: false, error: getInvalidMoveMessage('sudoku', s.variant) };
      }
      return {
        valid: true,
        move: { type: 'sudoku', x, y, digit },
        actualX: x,
        actualY: y,
        moveText: `${playerName} placed ${digit} at (${x}, ${y})`
      };
    }

    if (['checkers', 'scrabble', 'wordle', 'sudoku'].includes(s.gameType)) {
      const msgs = {
        checkers: 'Select a piece and a destination square.',
        scrabble: 'Place at least one tile to form a valid word.',
        wordle: 'Submit a 5-letter word.',
        sudoku: 'Select a number from 1 to 9.'
      };
      return { valid: false, error: msgs[s.gameType] };
    }

    if (!checkBounds(s.grid, x, y)) return { valid: false, error: getInvalidMoveMessage(s.gameType, s.variant) };

    let actualY = y;
    let isValid = false;
    switch (s.gameType) {
      case 'connect4':
        isValid = s.grid[0][x] === ' ';
        if (isValid) {
          for (let r = s.height - 1; r >= 0; r--) {
            if (s.grid[r][x] === ' ') { actualY = r; break; }
          }
        }
        break;
      case 'tictactoe':
      case 'hex':
        isValid = s.grid[y][x] === ' ';
        break;
      case 'chomp':
        isValid = s.grid[y][x] !== ' ';
        break;
      case 'othello': {
        const sym = playerIndex === 0 ? 'B' : 'W';
        isValid = s.grid[y][x] === ' ' && othelloGetFlips(s.grid, x, y, sym).length > 0;
        break;
      }
      case 'mancala': {
        const expectedY = playerIndex === 0 ? 1 : 0;
        isValid = y === expectedY && mancalaGetPitCount(s.grid, x, y) > 0;
        break;
      }
      case 'minesweeper':
        isValid = !s.custom.exploded && !s.custom.won && s.grid[y][x] === 'H';
        break;
    }

    if (!isValid) {
      return { valid: false, error: getInvalidMoveMessage(s.gameType, s.variant) };
    }

    return {
      valid: true,
      move: { type: 'loc', x, y },
      actualX: x,
      actualY,
      moveText: `${playerName} played at (${x}, ${actualY})`
    };
  }

  _applyPreparedMove(s, playerIndex, move) {
    switch (s.gameType) {
      case 'connect4':
        c4ApplyGravity(s.grid, move.x, playerIndex === 0 ? 'R' : 'Y');
        break;
      case 'tictactoe':
        s.grid[move.y][move.x] = playerIndex === 0 ? 'X' : 'O';
        break;
      case 'hex':
        s.grid[move.y][move.x] = playerIndex === 0 ? 'B' : 'W';
        break;
      case 'chomp': {
        const isNim = s.variant === 'nim' || s.variant === 'nim_misere';
        s.custom.lastPlayerIdx = playerIndex;
        if (isNim) {
          for (let rx = move.x; rx < s.width; rx++) s.grid[move.y][rx] = ' ';
          let any = false;
          for (let ry = 0; ry < s.height && !any; ry++) {
            for (let rx = 0; rx < s.width; rx++) {
              if (s.grid[ry][rx] !== ' ') { any = true; break; }
            }
          }
          s.custom.poisonEaten = !any;
        } else {
          s.custom.poisonEaten = (move.x === 0 && move.y === 0) || s.grid[0][0] === ' ';
          for (let rx = move.x; rx < s.width; rx++) {
            for (let ry = move.y; ry < s.height; ry++) {
              s.grid[ry][rx] = ' ';
            }
          }
        }
        break;
      }
      case 'othello': {
        const sym = playerIndex === 0 ? 'B' : 'W';
        const flips = othelloGetFlips(s.grid, move.x, move.y, sym);
        s.grid[move.y][move.x] = sym;
        for (const [fx, fy] of flips) s.grid[fy][fx] = sym;
        break;
      }
      case 'checkers': {
        const side = playerIndex === 0 ? 'R' : 'B';
        const isBt = s.variant === 'breakthrough' || s.variant === 'breakthrough_misere';
        if (isBt) {
          const isDiagCap = s.grid[move.toY][move.toX] !== ' ';
          checkersSimulateMove(s.grid, move, side, true);
          s.custom.noProgressMoves = isDiagCap ? 0 : (s.custom.noProgressMoves + 1);
        } else {
          const pieceBefore = s.grid[move.fromY][move.fromX];
          const isCapture = Math.abs(move.path[1].x - move.path[0].x) === 2;
          checkersSimulateMove(s.grid, move, side, false);
          const pieceAfter = s.grid[move.toY][move.toX];
          s.custom.noProgressMoves = (isCapture || pieceAfter !== pieceBefore) ? 0 : (s.custom.noProgressMoves + 1);
        }
        s.custom.lastMovedSide = side;
        break;
      }
      case 'mancala': {
        const isP1 = playerIndex === 0;
        let stones = mancalaGetPitCount(s.grid, move.x, move.y);
        s.grid[move.y][move.x] = '0';
        let pos = isP1 ? move.x : (12 - move.x);
        const skipStore = isP1 ? 13 : 6;
        const ownStore = isP1 ? 6 : 13;

        while (stones > 0) {
          pos = (pos + 1) % 14;
          if (pos === skipStore) continue;
          stones--;
          if (pos === 6) s.p1GamePoints++;
          else if (pos === 13) s.p2GamePoints++;
          else if (pos <= 5) {
            s.grid[1][pos] = String(mancalaGetPitCount(s.grid, pos, 1) + 1);
          } else {
            const pitX = 12 - pos;
            s.grid[0][pitX] = String(mancalaGetPitCount(s.grid, pitX, 0) + 1);
          }
        }

        s.custom.extraTurn = (pos === ownStore);
        if (isP1 && pos >= 0 && pos <= 5 && mancalaGetPitCount(s.grid, pos, 1) === 1) {
          const opp = mancalaGetPitCount(s.grid, pos, 0);
          if (opp > 0) {
            s.grid[1][pos] = '0';
            s.grid[0][pos] = '0';
            s.p1GamePoints += 1 + opp;
          }
        } else if (!isP1 && pos >= 7 && pos <= 12) {
          const pitX = 12 - pos;
          if (mancalaGetPitCount(s.grid, pitX, 0) === 1) {
            const opp = mancalaGetPitCount(s.grid, pitX, 1);
            if (opp > 0) {
              s.grid[0][pitX] = '0';
              s.grid[1][pitX] = '0';
              s.p2GamePoints += 1 + opp;
            }
          }
        }

        let p1Sum = 0;
        let p2Sum = 0;
        for (let px = 0; px < 6; px++) {
          p1Sum += mancalaGetPitCount(s.grid, px, 1);
          p2Sum += mancalaGetPitCount(s.grid, px, 0);
        }
        if (p1Sum === 0 || p2Sum === 0) {
          s.p1GamePoints += p1Sum;
          s.p2GamePoints += p2Sum;
          for (let px = 0; px < 6; px++) {
            s.grid[1][px] = '0';
            s.grid[0][px] = '0';
          }
          s.custom.extraTurn = false;
        }
        break;
      }
      case 'scrabble': {
        if (move.isPass) {
          s.custom.consecutivePasses++;
          break;
        }
        s.custom.consecutivePasses = 0;
        const pts = scrabbleCalculateMoveScore(s.grid, move.placements, s.variant === 'double_bonus');
        for (const p of move.placements) {
          s.grid[p.y][p.x] = p.letter;
        }
        if (playerIndex === 0) s.p1GamePoints += pts;
        else s.p2GamePoints += pts;

        const rack = playerIndex === 0 ? s.custom.p1Rack : s.custom.p2Rack;
        for (const p of move.placements) {
          const idx = rack.indexOf(p.letter);
          if (idx >= 0) rack.splice(idx, 1);
        }
        while (rack.length < 7 && s.custom.tileBag.length > 0) {
          rack.push(s.custom.tileBag.pop());
        }
        break;
      }
      case 'sudoku': {
        s.grid[move.y][move.x] = String(move.digit);
        const earned = sudokuCalcPlacementPoints(s.grid, move.x, move.y);
        if (playerIndex === 0) s.p1GamePoints += earned;
        else s.p2GamePoints += earned;
        break;
      }
      case 'wordle': {
        const guess = move.guess;
        const secret = s.custom.secretWord;
        const status = new Array(5).fill('B');
        const rem = new Array(26).fill(0);
        for (let i = 0; i < 5; i++) {
          if (guess[i] === secret[i]) status[i] = 'G';
          else rem[secret.charCodeAt(i) - 65]++;
        }
        for (let i = 0; i < 5; i++) {
          if (status[i] === 'G') continue;
          const idx = guess.charCodeAt(i) - 65;
          if (rem[idx] > 0) {
            status[i] = 'Y';
            rem[idx]--;
          }
        }
        const r = s.custom.currentRow;
        for (let i = 0; i < 5; i++) {
          s.grid[r][i] = `${status[i]}${guess[i]}`;
        }
        s.custom.currentRow++;
        if (guess === secret) {
          s.custom.isSolved = true;
          const pts = Math.max(250, 1000 - (s.custom.currentRow - 1) * 150);
          if (playerIndex === 0) s.p1GamePoints += pts;
          else s.p2GamePoints += pts;
        }
        break;
      }
      case 'minesweeper': {
        if (!s.custom.minesPlaced) {
          msPlaceMines(s, move.x, move.y);
        }
        const mines = s.custom.mines;
        if (mines[move.y][move.x]) {
          s.custom.exploded = true;
          for (let ry = 0; ry < s.height; ry++) {
            for (let rx = 0; rx < s.width; rx++) {
              if (mines[ry][rx]) {
                s.grid[ry][rx] = (rx === move.x && ry === move.y) ? 'M' : '*';
              }
            }
          }
          break;
        }
        let newlyRevealed = 0;
        const visited = Array.from({ length: s.height }, () => new Array(s.width).fill(false));
        const queue = [[move.x, move.y]];
        visited[move.y][move.x] = true;
        let head = 0;
        while (head < queue.length) {
          const [cx, cy] = queue[head++];
          if (s.grid[cy][cx] !== 'H' || mines[cy][cx]) continue;
          const adj = msCountAdjacent(s.grid, mines, cx, cy);
          s.grid[cy][cx] = String(adj);
          newlyRevealed++;
          if (adj === 0) {
            for (let dx = -1; dx <= 1; dx++) {
              for (let dy = -1; dy <= 1; dy++) {
                if (dx === 0 && dy === 0) continue;
                const nx = cx + dx;
                const ny = cy + dy;
                if (checkBounds(s.grid, nx, ny) && !visited[ny][nx]) {
                  visited[ny][nx] = true;
                  queue.push([nx, ny]);
                }
              }
            }
          }
        }
        let pts = newlyRevealed * 10;
        const safeTotal = s.width * s.height - Math.min(s.custom.mineCount, s.width * s.height - 1);
        if (msCountRevealedSafe(s.grid) >= safeTotal) {
          s.custom.won = true;
          pts += 200;
        }
        if (playerIndex === 0) s.p1GamePoints += pts;
        else s.p2GamePoints += pts;
        break;
      }
    }
  }

  _getWinners(s) {
    const p1 = 0;
    const p2 = 1;
    switch (s.gameType) {
      case 'connect4': {
        const target = s.variant === 'connect5' ? 5 : 4;
        const isMisere = s.variant === 'misere';
        if (c4HasWon(s.grid, 'R', target)) return isMisere ? [p2] : [p1];
        if (c4HasWon(s.grid, 'Y', target)) return isMisere ? [p1] : [p2];
        let full = true;
        for (let x = 0; x < s.width; x++) if (s.grid[0][x] === ' ') { full = false; break; }
        return full ? [p1, p2] : [];
      }
      case 'tictactoe': {
        const target = tttEffectiveTarget(s);
        const exactOnly = s.variant === 'exact5';
        const isMisere = s.variant === 'misere';
        if (tttHasWon(s.grid, 'X', target, exactOnly)) return isMisere ? [p2] : [p1];
        if (tttHasWon(s.grid, 'O', target, exactOnly)) return isMisere ? [p1] : [p2];
        return tttIsFull(s.grid) ? [p1, p2] : [];
      }
      case 'hex': {
        const isMisere = s.variant === 'misere';
        if (hexHasConnectedPath(s.grid, 'B', true)) return isMisere ? [p2] : [p1];
        if (hexHasConnectedPath(s.grid, 'W', false)) return isMisere ? [p1] : [p2];
        return [];
      }
      case 'chomp': {
        const isNim = s.variant === 'nim' || s.variant === 'nim_misere';
        const isMisere = isNim ? (s.variant === 'nim_misere') : (s.variant !== 'normal');
        const lastIdx = s.custom.lastPlayerIdx;
        if (lastIdx < 0) return [];
        if (isNim) {
          let any = false;
          for (let y = 0; y < s.height && !any; y++) {
            for (let x = 0; x < s.width; x++) if (s.grid[y][x] !== ' ') { any = true; break; }
          }
          if (any) return [];
          return isMisere ? [1 - lastIdx] : [lastIdx];
        }
        if (s.custom.poisonEaten && s.grid[0][0] === ' ') {
          return isMisere ? [1 - lastIdx] : [lastIdx];
        }
        return [];
      }
      case 'othello': {
        if (othelloHasValidMoves(s.grid, 'B') || othelloHasValidMoves(s.grid, 'W')) return [];
        let p1Count = 0;
        let p2Count = 0;
        for (let y = 0; y < s.height; y++) {
          for (let x = 0; x < s.width; x++) {
            if (s.grid[y][x] === 'B') p1Count++;
            else if (s.grid[y][x] === 'W') p2Count++;
          }
        }
        if (p1Count === p2Count) return [p1, p2];
        const fewer = s.variant === 'reversed';
        return (fewer ? p1Count < p2Count : p1Count > p2Count) ? [p1] : [p2];
      }
      case 'checkers': {
        const isBt = s.variant === 'breakthrough' || s.variant === 'breakthrough_misere';
        const isGiveaway = s.variant === 'giveaway' || s.variant === 'breakthrough_misere';
        const mandatory = s.variant !== 'casual';
        let redPieces = 0, blackPieces = 0, redMat = 0, blackMat = 0;
        let redHome = false, blackHome = false;
        for (let x = 0; x < s.width; x++) {
          for (let y = 0; y < s.height; y++) {
            const v = s.grid[y][x];
            if (v === 'R') { redPieces++; redMat++; if (y === 0) redHome = true; }
            else if (v === 'RK') { redPieces++; redMat += 2; }
            else if (v === 'B') { blackPieces++; blackMat++; if (y === s.height - 1) blackHome = true; }
            else if (v === 'BK') { blackPieces++; blackMat += 2; }
          }
        }
        if (isBt) {
          if (redHome || blackPieces === 0) return isGiveaway ? [p2] : [p1];
          if (blackHome || redPieces === 0) return isGiveaway ? [p1] : [p2];
        } else {
          if (blackPieces === 0) return isGiveaway ? [p2] : [p1];
          if (redPieces === 0) return isGiveaway ? [p1] : [p2];
        }
        if (s.custom.lastMovedSide === 'R') {
          if (!checkersHasValidMoves(s.grid, 'B', mandatory, isBt)) return isGiveaway ? [p2] : [p1];
        } else if (s.custom.lastMovedSide === 'B') {
          if (!checkersHasValidMoves(s.grid, 'R', mandatory, isBt)) return isGiveaway ? [p1] : [p2];
        }
        if (s.custom.noProgressMoves >= 80) {
          if (redMat > blackMat) return isGiveaway ? [p2] : [p1];
          if (blackMat > redMat) return isGiveaway ? [p1] : [p2];
          return [p1, p2];
        }
        return [];
      }
      case 'mancala': {
        let hasMoves = false;
        for (let x = 0; x < 6; x++) {
          if (mancalaGetPitCount(s.grid, x, 0) > 0 || mancalaGetPitCount(s.grid, x, 1) > 0) {
            hasMoves = true;
            break;
          }
        }
        if (hasMoves) return [];
        if (s.p1GamePoints === s.p2GamePoints) return [p1, p2];
        const misere = s.variant === 'misere';
        return (misere ? s.p1GamePoints < s.p2GamePoints : s.p1GamePoints > s.p2GamePoints) ? [p1] : [p2];
      }
      case 'scrabble': {
        const rackEmptied = s.custom.tileBag.length === 0 && (s.custom.p1Rack.length === 0 || s.custom.p2Rack.length === 0);
        if (s.custom.consecutivePasses < 2 && !rackEmptied) return [];
        if (s.p1GamePoints > s.p2GamePoints) return [p1];
        if (s.p2GamePoints > s.p1GamePoints) return [p2];
        return [p1, p2];
      }
      case 'sudoku': {
        for (let y = 0; y < 9; y++) {
          for (let x = 0; x < 9; x++) {
            if (sudokuGetDigitAt(s.grid, x, y) === 0) return [];
          }
        }
        return [p1];
      }
      case 'wordle':
        return s.custom.isSolved ? [p1] : [];
      case 'minesweeper':
        if (s.custom.won) return [p1];
        if (s.custom.exploded) return [p1, p2];
        return [];
      default:
        return [];
    }
  }

  _checkGameState(s) {
    if (s.gameType === 'wordle' && !s.custom.isSolved && s.custom.currentRow >= 6) {
      s.winner = null;
      s.status = 'Draw';
      s.lastMoveText = `Out of guesses! The word was ${s.custom.secretWord}.`;
      s.drawScore++;
      s.turnExpiresAt = null;
      return;
    }
    if (s.gameType === 'minesweeper' && s.custom.exploded) {
      s.winner = null;
      s.status = 'Draw';
      s.lastMoveText = '💥 Boom! Hit a mine.';
      s.drawScore++;
      s.turnExpiresAt = null;
      return;
    }

    const winners = this._getWinners(s);
    if (winners.length >= 1 && (s.mode === 'daily' || s.mode === 'solo')) {
      s.winner = s.player1Name;
      s.status = 'Finished';
      s.player1Score++;
      s.turnExpiresAt = null;
      return;
    }
    if (winners.length === 1) {
      const idx = winners[0];
      s.winner = idx === 0 ? s.player1Name : s.player2Name;
      s.status = 'Finished';
      if (idx === 0) s.player1Score++;
      else s.player2Score++;
      s.turnExpiresAt = null;
      return;
    }
    if (winners.length > 1) {
      s.winner = null;
      s.status = 'Draw';
      s.drawScore++;
      s.turnExpiresAt = null;
    }
  }

  _advanceTurn(s, allowSinglePlayerKeepTurn) {
    if (s.status !== 'InProgress') {
      s.turnExpiresAt = null;
      return;
    }
    let keepTurn = (allowSinglePlayerKeepTurn && (s.mode === 'daily' || s.mode === 'solo'))
      || (s.gameType === 'mancala' && Boolean(s.custom.extraTurn));

    if (!keepTurn && s.gameType === 'othello') {
      const activeSym = s.currentTurnIndex === 0 ? 'B' : 'W';
      const nextSym = s.currentTurnIndex === 0 ? 'W' : 'B';
      const nextName = s.currentTurnIndex === 0 ? s.player2Name : s.player1Name;
      if (!othelloHasValidMoves(s.grid, nextSym) && othelloHasValidMoves(s.grid, activeSym)) {
        keepTurn = true;
        s.lastMoveText = `${s.lastMoveText} (${nextName} has no valid moves — turn passed)`;
      }
    }

    if (!keepTurn) {
      s.currentTurnIndex = 1 - s.currentTurnIndex;
    }
    this._resetTurnTimer(s);
  }

  _selectAiMove(s, playerIndex) {
    const isSmart = s.aiDifficulty === 'smart';
    if (s.gameType === 'scrabble') {
      const mv = scrabbleGetAiMove(s, playerIndex, isSmart);
      return { type: 'word', ...mv };
    }
    if (s.gameType === 'checkers') {
      if (isSmart) {
        const mv = checkersGetSmartAiMove(s, playerIndex);
        return mv ? { type: 'piece', ...mv } : null;
      }
      const side = playerIndex === 0 ? 'R' : 'B';
      const isBt = s.variant === 'breakthrough' || s.variant === 'breakthrough_misere';
      const valid = checkersGetValidMoves(s.grid, side, s.variant !== 'casual', isBt);
      return valid.length > 0 ? { type: 'piece', ...valid[randInt(valid.length)] } : null;
    }
    if (isSmart) {
      switch (s.gameType) {
        case 'connect4': return { type: 'loc', ...c4GetSmartAiMove(s, playerIndex) };
        case 'tictactoe': return { type: 'loc', ...tttGetSmartAiMove(s, playerIndex) };
        case 'hex': return { type: 'loc', ...hexGetSmartAiMove(s, playerIndex) };
        case 'chomp': return { type: 'loc', ...chompGetSmartAiMove(s) };
        case 'othello': {
          const mv = othelloGetSmartAiMove(s, playerIndex);
          return mv ? { type: 'loc', ...mv } : null;
        }
        case 'mancala': return { type: 'loc', ...mancalaGetSmartAiMove(s, playerIndex) };
      }
    }

    // Casual / Random fallback across all valid grid locations
    const validLocs = [];
    const nonPoison = [];
    for (let x = 0; x < s.width; x++) {
      for (let y = 0; y < s.height; y++) {
        const check = this._validateAndPrepareMove(s, playerIndex, { x, y });
        if (check.valid) {
          validLocs.push({ x, y });
          if (x !== 0 || y !== 0) nonPoison.push({ x, y });
        }
      }
    }
    if (s.gameType === 'chomp' && s.variant !== 'normal' && s.variant !== 'nim' && nonPoison.length > 0) {
      return { type: 'loc', ...nonPoison[randInt(nonPoison.length)] };
    }
    if (validLocs.length > 0) {
      return { type: 'loc', ...validLocs[randInt(validLocs.length)] };
    }
    return null;
  }

  _executeAiMove(s, playerIndex) {
    let aiMove = this._selectAiMove(s, playerIndex);
    if (!aiMove) return;

    const aiName = playerIndex === 0 ? s.player1Name : s.player2Name;
    let aiX = null;
    let aiY = null;
    let moveText = `${aiName} moved`;

    if (aiMove.type === 'piece') {
      aiX = aiMove.toX;
      aiY = aiMove.toY;
      moveText = `${aiName} moved (${aiMove.fromX}, ${aiMove.fromY}) to (${aiMove.toX}, ${aiMove.toY})`;
    } else if (aiMove.type === 'word') {
      if (aiMove.isPass) {
        moveText = `${aiName} passed their turn`;
      } else {
        aiX = aiMove.placements.length > 0 ? aiMove.placements[0].x : null;
        aiY = aiMove.placements.length > 0 ? aiMove.placements[0].y : null;
        moveText = `${aiName} played ${aiMove.placements.length} tile(s)`;
      }
    } else {
      let resolvedY = aiMove.y;
      if (s.gameType === 'connect4') {
        for (let r = s.height - 1; r >= 0; r--) {
          if (s.grid[r][aiMove.x] === ' ') { resolvedY = r; break; }
        }
      }
      aiX = aiMove.x;
      aiY = resolvedY;
      moveText = `${aiName} played at (${aiMove.x}, ${resolvedY})`;
    }

    this._saveSnapshot(s);
    this._applyPreparedMove(s, playerIndex, aiMove);
    s.moveCount++;
    s.lastMoveText = moveText;
    s.lastMoveX = aiX;
    s.lastMoveY = aiY;

    s.moveHistory.push({
      moveNumber: s.moveCount,
      playerName: aiName,
      x: aiX,
      y: aiY,
      grid: cloneGrid(s.grid),
      lastMoveText: s.lastMoveText
    });

    this._checkGameState(s);
    this._advanceTurn(s, false);
  }

  _calculateWinnerScore(s) {
    const winnerIdx = s.winner === s.player1Name ? 0 : 1;
    if (['scrabble', 'sudoku', 'mancala', 'wordle', 'minesweeper'].includes(s.gameType)) {
      return winnerIdx === 0 ? s.p1GamePoints : s.p2GamePoints;
    }
    if (s.gameType === 'othello') {
      const sym = winnerIdx === 0 ? 'B' : 'W';
      let count = 0;
      for (let y = 0; y < s.height; y++) {
        for (let x = 0; x < s.width; x++) {
          if (s.grid[y][x] === sym) count++;
        }
      }
      return count * 10;
    }
    return Math.max(10, 200 - s.moveCount * 2);
  }

  _onSessionFinished(s) {
    if (s.status !== 'Finished' || !s.winner) return;
    const playerName = s.winner;
    const puzzleDate = getUtcDateString();
    let entryKey = `${s.id}_g${s.gameNumber}`;

    if (s.gameType === 'wordle' && s.mode === 'daily') {
      if (s.gameNumber > 1) return;
      entryKey = `daily_wordle_${puzzleDate}_${playerName.trim().toLowerCase()}`;
    }
    if (this.leaderboard.some(e => e.entryKey === entryKey)) return;

    const createdMs = Date.parse(s.createdAt) || Date.now();
    const durationSeconds = Math.max(1, Math.round((Date.now() - createdMs) / 1000));
    const score = this._calculateWinnerScore(s);

    this.leaderboard.push({
      entryKey,
      playerName,
      gameType: s.gameType,
      mode: s.mode,
      score,
      durationSeconds,
      moves: s.moveCount,
      puzzleDate,
      createdAt: new Date().toISOString()
    });
    this._saveLeaderboard();
  }

  getLeaderboard(gameType = 'all', mode = 'all', limit = 25) {
    const normGame = (gameType || 'all').trim().toLowerCase();
    const normMode = (mode || 'all').trim().toLowerCase();
    const filterGame = normGame !== 'all' && normGame !== '';
    const filterMode = normMode !== 'all' && normMode !== '';

    const filtered = this.leaderboard.filter(e =>
      (!filterGame || e.gameType === normGame) &&
      (!filterMode || e.mode === normMode)
    );

    const isPuzzleOrder = normMode === 'daily' || ['sudoku', 'wordle', 'minesweeper'].includes(normGame);
    const sorted = [...filtered].sort((a, b) => {
      if (b.score !== a.score) return b.score - a.score;
      if (a.durationSeconds !== b.durationSeconds) return a.durationSeconds - b.durationSeconds;
      if (isPuzzleOrder) return a.moves - b.moves;
      return (b.createdAt || '').localeCompare(a.createdAt || '');
    });

    const entries = sorted.slice(0, Math.min(100, Math.max(1, limit))).map((e, idx) => ({
      rank: idx + 1,
      playerName: e.playerName,
      gameType: e.gameType,
      mode: e.mode,
      score: e.score,
      durationSeconds: e.durationSeconds,
      moves: e.moves,
      puzzleDate: e.puzzleDate,
      timeAgo: formatTimeAgo(e.createdAt)
    }));

    const byPlayer = new Map();
    for (const e of this.leaderboard) {
      if (filterGame && e.gameType !== normGame) continue;
      const cur = byPlayer.get(e.playerName) || {
        playerName: e.playerName,
        wins: 0,
        gamesPlayed: 0,
        bestScore: 0,
        totalScore: 0,
        fastestWinSeconds: e.durationSeconds
      };
      cur.wins += 1;
      cur.gamesPlayed += 1;
      if (e.score > cur.bestScore) cur.bestScore = e.score;
      cur.totalScore += e.score;
      if (e.durationSeconds < cur.fastestWinSeconds) cur.fastestWinSeconds = e.durationSeconds;
      byPlayer.set(e.playerName, cur);
    }

    const standings = Array.from(byPlayer.values())
      .sort((a, b) => {
        if (b.wins !== a.wins) return b.wins - a.wins;
        if (b.totalScore !== a.totalScore) return b.totalScore - a.totalScore;
        return a.fastestWinSeconds - b.fastestWinSeconds;
      })
      .slice(0, 15)
      .map((p, idx) => ({ rank: idx + 1, ...p }));

    return {
      entries,
      standings,
      dailyDate: getUtcDateString()
    };
  }

  toDto(s) {
    let timeRemaining = null;
    if (s.timerSeconds > 0 && s.status === 'InProgress' && s.turnExpiresAt) {
      timeRemaining = Math.max(0, Math.ceil((s.turnExpiresAt - Date.now()) / 1000));
    }

    let currentPlayerRack = null;
    let p1Rack = null;
    let p2Rack = null;
    let tileBagCount = 0;
    let bonusGrid = null;

    if (s.gameType === 'scrabble') {
      p1Rack = [...(s.custom.p1Rack || [])];
      p2Rack = [...(s.custom.p2Rack || [])];
      currentPlayerRack = s.currentTurnIndex === 0 ? p1Rack : p2Rack;
      tileBagCount = (s.custom.tileBag || []).length;
      bonusGrid = SCRABBLE_BONUS_GRID.map(r => [...r]);
    }

    const canUndo = s.gameType !== 'wordle' &&
      ['pass-and-play', 'vs-ai', 'daily', 'solo'].includes(s.mode) &&
      s.undoStack.length > 0 &&
      s.status === 'InProgress';

    return {
      id: s.id,
      roomCode: s.roomCode,
      gameType: s.gameType,
      mode: s.mode,
      width: s.width,
      height: s.height,
      grid: cloneGrid(s.grid),
      status: s.status,
      currentTurnPlayer: s.currentTurnIndex === 0 ? s.player1Name : s.player2Name,
      currentTurnIndex: s.currentTurnIndex,
      winner: s.winner,
      lastMoveText: s.lastMoveText,
      moveCount: s.moveCount,
      player1Name: s.player1Name,
      player2Name: s.player2Name,
      isAiTurn: (s.mode === 'vs-ai' && s.currentTurnIndex === 1) || s.mode === 'ai-vs-ai',
      lastMoveX: s.lastMoveX,
      lastMoveY: s.lastMoveY,
      spectatorCount: 0,
      player1Score: s.player1Score,
      player2Score: s.player2Score,
      drawScore: s.drawScore,
      gameNumber: s.gameNumber,
      canUndo,
      timerSeconds: s.timerSeconds,
      turnTimeRemaining: timeRemaining,
      player1Predictions: 0,
      player2Predictions: 0,
      moveHistory: s.moveHistory.map(m => ({ ...m, grid: cloneGrid(m.grid) })),
      player1GamePoints: s.p1GamePoints,
      player2GamePoints: s.p2GamePoints,
      currentPlayerRack,
      player1Rack: p1Rack,
      player2Rack: p2Rack,
      tileBagCount,
      bonusGrid,
      variant: s.variant,
      isOffline: true
    };
  }
}

export const offlineEngine = new OfflineSessionManager();
