import { checkBounds, createSeededRng, getDailySeedInt, shuffleArray } from './shared.js';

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

export default {
  meta: {
    id: 'sudoku',
    name: 'Sudoku',
    shortName: 'Sudoku',
    icon: '🔢',
    category: 'puzzles',
    supportsDaily: true,
    supportsSolo: true,
    supportsAiVsAi: false,
    supportsHeadToHead: false,
    isScoredGame: true,
    defaultWidth: 9,
    defaultHeight: 9,
    aliases: [],
    variants: [
      { id: 'standard', icon: '🔢', label: 'Standard', desc: 'Balanced 9×9 Sudoku puzzle.' },
      { id: 'easy_puzzle', icon: '⚡', label: 'Easy Puzzle', desc: 'More pre-filled clues for a relaxed solve.' },
      { id: 'hard_puzzle', icon: '🔥', label: 'Hard Puzzle', desc: 'Fewer clues for a challenging solve.' }
    ],
    gridOptions: null,
    rules: '🔢 SUDOKU:\nFill every empty square with digits 1–9 so each row, column, and 3×3 box contains 1–9 without repeating.\nTap a cell, then tap a number on the pad (or press keys 1–9)!'
  },
  engine: {
    normalizeConfig({ variant }) {
      return { variant, width: 9, height: 9 };
    },
    initializeBoard(s) {
      const isDaily = s.mode === 'daily';
      const emptyCells = s.variant === 'easy_puzzle' ? 28 : (s.variant === 'hard_puzzle' ? 50 : (isDaily ? 40 : (s.aiDifficulty === 'easy' ? 32 : 42)));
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
    },
    getInvalidMoveMessage() {
      return 'Invalid digit placement. Conflicts with row/column/box or breaks solvability.';
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const digit = req.digit !== undefined && req.digit !== null ? Number(req.digit) : null;
      if (digit === null) {
        return { valid: false, error: 'Select a number from 1 to 9.' };
      }
      if (!Number.isInteger(digit) || digit < 1 || digit > 9) {
        return { valid: false, error: 'Select a number from 1 to 9.' };
      }
      const x = Number(req.x ?? 0);
      const y = Number(req.y ?? 0);
      if (!checkBounds(s.grid, x, y) || sudokuGetDigitAt(s.grid, x, y) !== 0 || sudokuHasConflict(s.grid, x, y, digit)) {
        return { valid: false, error: this.getInvalidMoveMessage() };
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
        return { valid: false, error: this.getInvalidMoveMessage() };
      }
      return {
        valid: true,
        move: { type: 'sudoku', x, y, digit },
        actualX: x,
        actualY: y,
        moveText: `${playerName} placed ${digit} at (${x}, ${y})`
      };
    },
    applyPreparedMove(s, playerIndex, move) {
      s.grid[move.y][move.x] = String(move.digit);
      const earned = sudokuCalcPlacementPoints(s.grid, move.x, move.y);
      if (playerIndex === 0) s.p1GamePoints += earned;
      else s.p2GamePoints += earned;
    },
    getWinners(s) {
      for (let y = 0; y < 9; y++) {
        for (let x = 0; x < 9; x++) {
          if (sudokuGetDigitAt(s.grid, x, y) === 0) return [];
        }
      }
      return [0];
    },
    getHint(s, _playerIndex, stance) {
      const sol = (s.custom && s.custom.solution) || (s.customState && s.customState.solution) || [];
      let fallback = null;
      for (let y = 0; y < 9; y++) {
        for (let x = 0; x < 9; x++) {
          if (sudokuGetDigitAt(s.grid, x, y) !== 0) continue;
          let solDigit = (sol[y] && sol[y][x]) ? sol[y][x] : 0;
          if (!solDigit || !sudokuCanSolveWithPlacement(s.grid, x, y, solDigit)) {
            for (let d = 1; d <= 9; d++) {
              if (sudokuCanSolveWithPlacement(s.grid, x, y, d)) {
                solDigit = d;
                break;
              }
            }
          }
          if (!solDigit) continue;
          if (!fallback) fallback = { x, y, digit: solDigit };
          let candidates = 0;
          for (let d = 1; d <= 9; d++) {
            const box = Math.floor(y / 3) * 3 + Math.floor(x / 3);
            let ok = true;
            for (let i = 0; i < 9 && ok; i++) {
              if (sudokuGetDigitAt(s.grid, i, y) === d || sudokuGetDigitAt(s.grid, x, i) === d) ok = false;
              const bx = Math.floor(box % 3) * 3 + (i % 3);
              const by = Math.floor(box / 3) * 3 + Math.floor(i / 3);
              if (sudokuGetDigitAt(s.grid, bx, by) === d) ok = false;
            }
            if (ok) candidates++;
          }
          if (candidates === 1) {
            return {
              x, y, digit: solDigit,
              hintType: 'solve',
              reason: `Naked single: only ${solDigit} fits at (${x}, ${y}).`,
              stance: stance || 'neutral'
            };
          }
        }
      }
      if (fallback) {
        return {
          x: fallback.x, y: fallback.y, digit: fallback.digit,
          hintType: 'solve',
          reason: `Next solvable cell: place ${fallback.digit} at (${fallback.x}, ${fallback.y}).`,
          stance: stance || 'neutral'
        };
      }
      return null;
    }
  },
  render(session, ctx) {
    const wrapper = document.createElement('div');
    wrapper.className = 'sudoku-wrapper';

    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

    const hud = document.createElement('div');
    hud.className = 'sudoku-hud';
    hud.innerHTML = `
      <span class="scrabble-score-pill active">${ctx.escapeHtml(session.player1Name)}: <strong>${session.player1GamePoints || 0} pts</strong></span>
      <button type="button" class="btn btn-xs btn-secondary sudoku-lb-btn">🏆 Leaderboard</button>
    `;
    const lbShortcut = hud.querySelector('.sudoku-lb-btn');
    if (lbShortcut) {
      lbShortcut.addEventListener('click', () => {
        ctx.openLeaderboard('sudoku', session.mode === 'daily' ? 'daily' : 'all');
      });
    }
    wrapper.appendChild(hud);

    const grid = document.createElement('div');
    grid.className = 'sudoku-grid';

    for (let y = 0; y < 9; y++) {
      for (let x = 0; x < 9; x++) {
        const rawVal = (session.grid[y] && session.grid[y][x]) ? session.grid[y][x] : ' ';
        const isGiven = typeof rawVal === 'string' && rawVal.startsWith('G') && rawVal.length === 2;
        const digit = isGiven ? rawVal[1] : (rawVal && rawVal !== ' ' ? rawVal : '');
        const isSelected = ctx.selectedSudokuCell && ctx.selectedSudokuCell.x === x && ctx.selectedSudokuCell.y === y;
        const isSameDigit = ctx.highlightedSudokuDigit && digit === ctx.highlightedSudokuDigit;
        const isLastMove = session.lastMoveX === x && session.lastMoveY === y;
        const isHint = ctx.activeHint && ctx.activeHint.x === x && ctx.activeHint.y === y;

        const cell = document.createElement('button');
        cell.type = 'button';
        cell.className = 'sudoku-cell' +
          (isGiven ? ' given' : (digit ? ' placed' : '')) +
          (x === 2 || x === 5 ? ' subgrid-right' : '') +
          (y === 2 || y === 5 ? ' subgrid-bottom' : '') +
          (isSelected ? ' selected' : '') +
          (isSameDigit ? ' same-digit' : '') +
          (isLastMove ? ' last-move' : '') +
          (isHint ? ' hint-cell' : '');
        cell.textContent = digit;
        cell.setAttribute('aria-label', `Row ${y + 1}, Column ${x + 1}${digit ? `, ${digit}` : ''}`);

        cell.addEventListener('click', () => {
          if (digit) {
            ctx.highlightedSudokuDigit = ctx.highlightedSudokuDigit === digit ? null : digit;
            ctx.selectedSudokuCell = null;
            ctx.playSound('tap');
            ctx.renderBoard(session);
          } else if (canPlay) {
            ctx.selectedSudokuCell = { x, y };
            ctx.highlightedSudokuDigit = null;
            ctx.playSound('tap');
            ctx.renderBoard(session);
          }
        });

        grid.appendChild(cell);
      }
    }
    wrapper.appendChild(grid);

    const numpad = document.createElement('div');
    numpad.className = 'sudoku-numpad';
    for (let d = 1; d <= 9; d++) {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'sudoku-num-btn';
      btn.textContent = String(d);
      btn.disabled = !canPlay || !ctx.selectedSudokuCell;
      btn.addEventListener('click', () => {
        if (!canPlay || !ctx.selectedSudokuCell) return;
        const { x, y } = ctx.selectedSudokuCell;
        ctx.submitSudokuMove(x, y, d);
      });
      numpad.appendChild(btn);
    }
    wrapper.appendChild(numpad);

    ctx.boardContainer.appendChild(wrapper);
  }
};
