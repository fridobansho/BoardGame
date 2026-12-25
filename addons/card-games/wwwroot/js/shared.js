// Shared utilities for modular per-game ES module plugins

export function cloneGrid(grid) {
  return grid.map(row => [...row]);
}

export function createBlankGrid(width, height, fill = ' ') {
  const g = new Array(height);
  for (let y = 0; y < height; y++) {
    g[y] = new Array(width).fill(fill);
  }
  return g;
}

export function checkBounds(grid, x, y) {
  return y >= 0 && y < grid.length && x >= 0 && x < grid[0].length;
}

export function deepCloneCustomState(state) {
  return state ? JSON.parse(JSON.stringify(state)) : {};
}

export function createSeededRng(seed) {
  let a = (Number(seed) >>> 0) || 1;
  return function nextFloat() {
    a = (a + 0x6D2B79F5) >>> 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export function getUtcDateString(dateObj = new Date()) {
  const y = dateObj.getUTCFullYear();
  const m = String(dateObj.getUTCMonth() + 1).padStart(2, '0');
  const d = String(dateObj.getUTCDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function getDailySeedInt(dateObj = new Date(), salt = 0) {
  const y = dateObj.getUTCFullYear();
  const m = dateObj.getUTCMonth() + 1;
  const d = dateObj.getUTCDate();
  const base = y * 10000 + m * 100 + d;
  if (!salt) return base;
  let h = (2166136261 ^ base) >>> 0;
  h = Math.imul(h, 16777619) >>> 0;
  const saltStr = String(salt);
  for (let i = 0; i < saltStr.length; i++) {
    h = Math.imul(h ^ saltStr.charCodeAt(i), 16777619) >>> 0;
  }
  return (h & 0x7FFFFFFF) || 1;
}

export function shuffleArray(arr, randFn = Math.random) {
  for (let i = arr.length - 1; i > 0; i--) {
    const j = Math.floor(randFn() * (i + 1));
    [arr[i], arr[j]] = [arr[j], arr[i]];
  }
  return arr;
}

export function randInt(max, randFn = Math.random) {
  return Math.floor(randFn() * max);
}

export const ALL_8_DIRS = [
  [-1, -1], [0, -1], [1, -1],
  [-1, 0],           [1, 0],
  [-1, 1],  [0, 1],  [1, 1]
];

export const LINE_4_DIRS = [
  [1, 0], [0, 1], [1, 1], [1, -1]
];

export const HEX_NEIGHBORS = [
  [-1, 0], [1, 0], [0, -1], [0, 1], [1, -1], [-1, 1]
];

export function hasTargetInARow(grid, startX, startY, dx, dy, value, target, exactOnly) {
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

export function normalizeAiStance(stance) {
  const s = (stance ? String(stance) : 'neutral').trim().toLowerCase();
  if (s === 'aggressive' || s === 'offense' || s === 'attack') return 'aggressive';
  if (s === 'passive' || s === 'defensive' || s === 'defense') return 'passive';
  if (s === 'counter' || s === 'counterdraw' || s === 'counter-draw' || s === 'draw' || s === 'stalemate') return 'counter';
  return 'neutral';
}

export function getDrawScore(stance) {
  const s = normalizeAiStance(stance);
  if (s === 'counter') return 250;
  if (s === 'passive') return 50;
  if (s === 'aggressive') return -150;
  return 0;
}

export function combineStanceHeuristic(myAdvantage, oppThreat, stance) {
  const s = normalizeAiStance(stance);
  if (s === 'aggressive') return Math.floor((myAdvantage * 3) / 2) - oppThreat;
  if (s === 'passive') return myAdvantage - Math.floor((oppThreat * 3) / 2);
  if (s === 'counter') return Math.floor(myAdvantage / 2) - oppThreat * 2;
  return myAdvantage - oppThreat;
}

export function alphaBetaSearch({
  state,
  maxDepth,
  stance = 'neutral',
  getMoves,
  applyMove,
  undoMove,
  evaluateTerminal,
  evaluateHeuristic
}) {
  const moves = getMoves(state, 1);
  if (!moves || moves.length === 0) return { bestMove: null, score: 0 };

  let bestMove = moves[0];
  let bestScore = -Infinity;
  let alpha = -Infinity;
  const beta = Infinity;

  function negamax(depth, ply, a, b, side) {
    const term = evaluateTerminal(state, ply);
    if (term !== null && term !== undefined) return side * term;
    if (depth <= 0) return side * evaluateHeuristic(state, ply);

    const mvs = getMoves(state, side);
    if (!mvs || mvs.length === 0) return side * evaluateHeuristic(state, ply);

    let best = -Infinity;
    for (const mv of mvs) {
      const undo = applyMove(state, mv, side);
      const val = -negamax(depth - 1, ply + 1, -b, -a, -side);
      undoMove(state, mv, undo);
      if (val > best) best = val;
      if (val > a) a = val;
      if (a >= b) break;
    }
    return best;
  }

  for (const mv of moves) {
    const undo = applyMove(state, mv, 1);
    const score = -negamax(maxDepth - 1, 1, -beta, -alpha, -1);
    undoMove(state, mv, undo);
    if (score > bestScore) {
      bestScore = score;
      bestMove = mv;
    }
    if (score > alpha) alpha = score;
  }

  return { bestMove, score: bestScore };
}
