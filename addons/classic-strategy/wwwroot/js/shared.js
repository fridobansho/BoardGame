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

export function getDailySeedInt(dateObj = new Date()) {
  const y = dateObj.getUTCFullYear();
  const m = dateObj.getUTCMonth() + 1;
  const d = dateObj.getUTCDate();
  return y * 10000 + m * 100 + d;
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
