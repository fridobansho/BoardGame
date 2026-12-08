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

function renderNim(session, ctx) {
  const grid = document.createElement('div');
  grid.className = 'nim-grid';
  grid.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;

  const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

  for (let y = 0; y < session.height; y++) {
    for (let x = 0; x < session.width; x++) {
      const val = session.grid[y] && session.grid[y][x] ? session.grid[y][x] : '';
      const hasStone = val === 'S';
      const cell = document.createElement('button');
      cell.className = 'nim-cell' + (hasStone ? '' : ' nim-empty');
      cell.disabled = !canPlay || !hasStone;
      cell.setAttribute('aria-label', `Row ${y + 1}, Stone ${x + 1}`);

      if (canPlay && hasStone) {
        cell.addEventListener('click', () => ctx.submitMove(x, y));
      }

      grid.appendChild(cell);
    }
  }

  ctx.boardContainer.appendChild(grid);
}

export default {
  meta: {
    id: 'chomp',
    name: 'Nim & Chomp',
    shortName: 'Chomp / Nim',
    icon: '🍫',
    category: 'strategy',
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    defaultWidth: 5,
    defaultHeight: 4,
    aliases: ['nim', 'takeaway'],
    variants: [
      { id: 'standard', icon: '☠️', label: 'Chomp (Misère)', desc: '2D chocolate grid: eating the top-left poison block loses.' },
      { id: 'normal', icon: '🍫', label: 'Chomp (Normal)', desc: '2D chocolate grid: eating the last block wins!' },
      { id: 'nim', icon: '🪨', label: 'Nim Heaps (Normal)', desc: '1D stone rows (1-3-5-7): taking the last stone wins!' },
      { id: 'nim_misere', icon: '🔄', label: 'Misère Nim', desc: '1D stone rows (1-3-5-7): player forced to take the last stone loses!' }
    ],
    gridOptions: [
      { label: '5×4 (Standard)', width: 5, height: 4 },
      { label: '4×3 (Bite-sized)', width: 4, height: 3 },
      { label: '6×5 (Large)', width: 6, height: 5 },
      { label: '7×4 (Wide)', width: 7, height: 4 }
    ],
    rules: '🍫 NIM & CHOMP:\nIn Chomp, eating a block removes everything down & right—avoid the top-left poison block ☠️!\nIn Nim Heaps, click any stone to remove it and all stones to its right in that row.'
  },
  engine: {
    resolveAlias({ rawKey, variant, customWidth, customHeight }) {
      if (rawKey === 'nim') {
        return {
          variant: (variant === 'misere' || variant === 'nim_misere') ? 'nim_misere' : 'nim',
          customWidth,
          customHeight
        };
      }
      return { variant, customWidth, customHeight };
    },
    normalizeConfig({ variant, customWidth, customHeight }) {
      if (variant === 'nim' || variant === 'nim_misere') {
        return { variant, width: 7, height: 4 };
      }
      const width = (customWidth >= 2 && customWidth <= 10) ? customWidth : 5;
      const height = (customHeight >= 2 && customHeight <= 10) ? customHeight : 4;
      return { variant, width, height };
    },
    initializeBoard(s) {
      if (s.variant === 'nim' || s.variant === 'nim_misere') {
        for (let y = 0; y < s.height; y++) {
          const stonesInRow = Math.min(s.width, 1 + y * 2);
          for (let x = 0; x < s.width; x++) {
            s.grid[y][x] = x < stonesInRow ? 'S' : ' ';
          }
        }
      } else {
        for (let y = 0; y < s.height; y++) {
          for (let x = 0; x < s.width; x++) {
            s.grid[y][x] = (x === 0 && y === 0) ? 'P' : 'C';
          }
        }
      }
      s.custom = { poisonEaten: false, lastPlayerIdx: -1 };
    },
    isValidLoc(s, x, y) {
      return { valid: s.grid[y][x] !== ' ', actualY: y };
    },
    applyPreparedMove(s, playerIndex, move) {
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
    },
    getWinners(s) {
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
    },
    selectAiMove(s, playerIndex, isSmart, stance = 'neutral') {
      return isSmart ? { type: 'loc', ...chompGetSmartAiMove(s, stance) } : null;
    },
    avoidOriginInRandom(s) {
      return s.variant !== 'normal' && s.variant !== 'nim';
    }
  },
  render(session, ctx) {
    if (session.variant === 'nim' || session.variant === 'nim_misere' ||
        (Array.isArray(session.grid) && session.grid.some(row => Array.isArray(row) && row.includes('S')))) {
      renderNim(session, ctx);
      return;
    }

    const grid = document.createElement('div');
    grid.className = 'chomp-grid';
    grid.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;
    grid.style.gridTemplateRows = `repeat(${session.height}, 1fr)`;

    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

    for (let y = 0; y < session.height; y++) {
      for (let x = 0; x < session.width; x++) {
        const block = document.createElement('div');
        const isLastMove = (session.lastMoveX !== null && session.lastMoveY !== null &&
                            x === session.lastMoveX && y === session.lastMoveY);
        const isHint = ctx.activeHint && ctx.activeHint.x === x && ctx.activeHint.y === y;
        block.className = 'chomp-block' + (isLastMove ? ' last-move' : '') + (isHint ? ' hint-cell' : '');
        const piece = (session.grid && session.grid[y] && session.grid[y][x]) || ' ';

        if (piece === 'P') {
          block.classList.add('chomp-poison');
          block.innerHTML = '☠️';
          block.title = 'Poison Block! (Eating this loses the game)';
          block.addEventListener('click', () => {
            if (canPlay) ctx.submitMove(x, y);
          });
        } else if (piece === 'C') {
          block.title = `Chomp at (${x}, ${y})`;
          block.addEventListener('click', () => {
            if (canPlay) ctx.submitMove(x, y);
          });
        } else {
          block.classList.add('chomp-eaten');
        }

        grid.appendChild(block);
      }
    }
    ctx.boardContainer.appendChild(grid);
  }
};
