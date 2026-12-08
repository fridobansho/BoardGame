import { LINE_4_DIRS, checkBounds, cloneGrid, hasTargetInARow, getDrawScore, combineStanceHeuristic } from './shared.js';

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

function tttGetSmartAiMove(s, playerIndex, stance = 'neutral') {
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
      totalScore = attackScore >= 100000
        ? (stance === 'counter' ? 400000 : 1000000)
        : (defenseScore >= 100000
          ? ((stance === 'counter' || stance === 'passive') ? 900000 : 500000)
          : combineStanceHeuristic(attackScore * 2, -defenseScore, stance));
    }
    if (totalScore > bestScore || (totalScore === bestScore && Math.random() < 0.5)) {
      bestScore = totalScore;
      bestMove = move;
    }
  }
  return bestMove;
}

function renderGomoku(session, ctx) {
  const grid = document.createElement('div');
  grid.className = 'gomoku-grid';
  grid.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;

  const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

  for (let y = 0; y < session.height; y++) {
    for (let x = 0; x < session.width; x++) {
      const val = session.grid[y] && session.grid[y][x] ? session.grid[y][x] : '';
      const isLastMove = session.lastMoveX === x && session.lastMoveY === y;
      const isHint = ctx.activeHint && ctx.activeHint.x === x && ctx.activeHint.y === y;
      const cell = document.createElement('button');
      cell.className = 'gomoku-cell' + (isLastMove ? ' last-move' : '') + (isHint ? ' hint-cell' : '');
      cell.disabled = !canPlay || (val !== '' && val !== ' ');
      cell.setAttribute('aria-label', `Row ${y + 1}, Column ${x + 1}`);

      if (val === 'B' || val === 'X') {
        const stone = document.createElement('span');
        stone.className = 'gomoku-stone-b';
        cell.appendChild(stone);
      } else if (val === 'W' || val === 'O') {
        const stone = document.createElement('span');
        stone.className = 'gomoku-stone-w';
        cell.appendChild(stone);
      }

      if (canPlay && (val === '' || val === ' ')) {
        cell.addEventListener('click', () => ctx.submitMove(x, y));
      }

      grid.appendChild(cell);
    }
  }

  ctx.boardContainer.appendChild(grid);
}

export default {
  meta: {
    id: 'tictactoe',
    name: 'Tic-Tac-Toe & Gomoku',
    shortName: 'Tic-Tac-Toe',
    icon: '❌',
    category: 'alignment',
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    defaultWidth: 3,
    defaultHeight: 3,
    aliases: ['ttt', 'tic-tac-toe', 'tic', 'gomoku', 'five-in-a-row'],
    variants: [
      { id: 'standard', icon: '❌', label: 'Classic', desc: 'Align 3 (on 3×3), 4 (on 4×4/5×5), or 5 (on 9×9+) in a row to win.' },
      { id: 'gomoku', icon: '⚫', label: 'Gomoku (5-in-a-Row)', desc: 'Classic 5-in-a-row stone alignment (best on 9×9, 15×15, or 19×19).' },
      { id: 'exact5', icon: '🎯', label: 'Exact Line Only', desc: 'Exact target length wins; overlines of 6+ do not count.' },
      { id: 'misere', icon: '🔄', label: 'Misère', desc: 'Reverse rules: completing a line loses!' }
    ],
    gridOptions: [
      { label: '3×3 (Classic 3)', width: 3, height: 3 },
      { label: '4×4 (4-in-a-row)', width: 4, height: 4 },
      { label: '5×5 (4-in-a-row)', width: 5, height: 5 },
      { label: '9×9 (Gomoku 5)', width: 9, height: 9 },
      { label: '15×15 (Gomoku 5)', width: 15, height: 15 },
      { label: '19×19 (Pro Gomoku 5)', width: 19, height: 19 }
    ],
    rules: '❌ TIC-TAC-TOE & GOMOKU:\nTake turns placing marks or stones on the grid.\nAlign 3 on 3×3, 4 on 4×4/5×5, or 5 on 9×9+ Gomoku boards to win!'
  },
  engine: {
    resolveAlias({ rawKey, variant, customWidth, customHeight }) {
      if (rawKey === 'gomoku' || rawKey === 'five-in-a-row') {
        return {
          variant: variant === 'standard' ? 'gomoku' : variant,
          customWidth: customWidth ?? 15,
          customHeight: customHeight ?? 15
        };
      }
      return { variant, customWidth, customHeight };
    },
    normalizeConfig({ variant, customWidth }) {
      const defSz = (variant === 'gomoku' || variant === 'exact5') ? 15 : 3;
      const sz = (customWidth >= 3 && customWidth <= 19) ? customWidth : defSz;
      return { variant, width: sz, height: sz };
    },
    isValidLoc(s, x, y) {
      return { valid: s.grid[y][x] === ' ', actualY: y };
    },
    applyPreparedMove(s, playerIndex, move) {
      s.grid[move.y][move.x] = playerIndex === 0 ? 'X' : 'O';
    },
    getWinners(s) {
      const target = tttEffectiveTarget(s);
      const exactOnly = s.variant === 'exact5';
      const isMisere = s.variant === 'misere';
      if (tttHasWon(s.grid, 'X', target, exactOnly)) return isMisere ? [1] : [0];
      if (tttHasWon(s.grid, 'O', target, exactOnly)) return isMisere ? [0] : [1];
      return tttIsFull(s.grid) ? [0, 1] : [];
    },
    selectAiMove(s, playerIndex, isSmart, stance = 'neutral') {
      return isSmart ? { type: 'loc', ...tttGetSmartAiMove(s, playerIndex, stance) } : null;
    }
  },
  render(session, ctx) {
    if (session.width >= 9 || session.variant === 'gomoku' || session.variant === 'exact5') {
      renderGomoku(session, ctx);
      return;
    }

    const grid = document.createElement('div');
    grid.className = 'ttt-grid';
    grid.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;
    grid.style.gridTemplateRows = `repeat(${session.height}, 1fr)`;
    if (session.width >= 5) {
      grid.classList.add('ttt-5x5');
    } else if (session.width >= 4) {
      grid.classList.add('ttt-4x4');
    }

    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

    for (let y = 0; y < session.height; y++) {
      for (let x = 0; x < session.width; x++) {
        const cell = document.createElement('div');
        const isLastMove = (session.lastMoveX !== null && session.lastMoveY !== null &&
                            x === session.lastMoveX && y === session.lastMoveY);
        const isHint = ctx.activeHint && ctx.activeHint.x === x && ctx.activeHint.y === y;
        cell.className = 'ttt-cell' + (isLastMove ? ' last-move' : '') + (isHint ? ' hint-cell' : '');
        const piece = (session.grid && session.grid[y] && session.grid[y][x]) || ' ';

        if (piece === 'X') {
          cell.innerHTML = '<span class="ttt-x">✕</span>';
        } else if (piece === 'O') {
          cell.innerHTML = '<span class="ttt-o">◯</span>';
        } else {
          cell.addEventListener('click', () => {
            if (canPlay) ctx.submitMove(x, y);
          });
        }

        grid.appendChild(cell);
      }
    }
    ctx.boardContainer.appendChild(grid);
  }
};
