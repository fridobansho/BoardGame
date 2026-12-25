import { LINE_4_DIRS, cloneGrid, hasTargetInARow, alphaBetaSearch, getDrawScore, combineStanceHeuristic } from './shared.js';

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

function c4GetSmartAiMove(s, playerIndex, stance = 'neutral') {
  const grid = cloneGrid(s.grid);
  const width = s.width;
  const height = s.height;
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

  for (const col of validCols) {
    const row = c4ApplyGravity(grid, col, mySym);
    if (row >= 0) {
      const wins = c4HasWon(grid, mySym, target);
      grid[row][col] = ' ';
      if (wins) return { x: col, y: 0 };
    }
  }
  for (const col of validCols) {
    const row = c4ApplyGravity(grid, col, oppSym);
    if (row >= 0) {
      const oppWins = c4HasWon(grid, oppSym, target);
      grid[row][col] = ' ';
      if (oppWins) return { x: col, y: 0 };
    }
  }
  function evaluateBoard(g) {
    let myAdv = 0;
    let oppThreat = 0;
    for (let y = 0; y < height; y++) {
      if (g[y][center] === mySym) myAdv += 4;
      else if (g[y][center] === oppSym) oppThreat += 4;
    }
    for (let x = 0; x < width; x++) {
      for (let y = 0; y < height; y++) {
        for (const [dx, dy] of LINE_4_DIRS) {
          const endX = x + (target - 1) * dx;
          const endY = y + (target - 1) * dy;
          if (endX < 0 || endX >= width || endY < 0 || endY >= height) continue;
          let myCnt = 0, oppCnt = 0;
          for (let k = 0; k < target; k++) {
            const v = g[y + k * dy][x + k * dx];
            if (v === mySym) myCnt++;
            else if (v === oppSym) oppCnt++;
          }
          if (oppCnt === 0 && myCnt > 0) myAdv += myCnt === target - 1 ? 50 : myCnt === target - 2 ? 10 : 2;
          else if (myCnt === 0 && oppCnt > 0) oppThreat += oppCnt === target - 1 ? 55 : oppCnt === target - 2 ? 11 : 2;
        }
      }
    }
    return combineStanceHeuristic(myAdv, oppThreat, stance);
  }

  const depth = width * height <= 42 ? 5 : 4;
  const { bestMove } = alphaBetaSearch({
    state: grid,
    maxDepth: depth,
    stance,
    getMoves: (g) => colPref.filter(c => g[0][c] === ' '),
    applyMove: (g, col, side) => c4ApplyGravity(g, col, side === 1 ? mySym : oppSym),
    undoMove: (g, col, row) => { if (row >= 0) g[row][col] = ' '; },
    evaluateTerminal: (g, ply) => {
      if (c4HasWon(g, mySym, target)) return 100000 - ply;
      if (c4HasWon(g, oppSym, target)) return -(100000 - ply);
      for (let x = 0; x < width; x++) if (g[0][x] === ' ') return null;
      return getDrawScore(stance);
    },
    evaluateHeuristic: (g) => evaluateBoard(g)
  });

  return { x: bestMove !== null ? bestMove : validCols[0], y: 0 };
}

export default {
  meta: {
    id: 'connect4',
    name: 'Connect Four',
    shortName: 'Connect 4',
    icon: '🔴',
    category: 'alignment',
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    defaultWidth: 7,
    defaultHeight: 6,
    aliases: ['connectfour', 'connect-four', 'connect-4', 'c4'],
    variants: [
      { id: 'standard', icon: '🔴', label: 'Standard (4)', desc: 'Connect 4 discs horizontally, vertically, or diagonally.' },
      { id: 'connect5', icon: '5️⃣', label: 'Connect 5', desc: 'Align 5 discs in a row to win (great on 7×6 or 8×7).' },
      { id: 'misere', icon: '🔄', label: 'Misère', desc: 'Avoid 4-in-a-row! First player to align 4 loses.' }
    ],
    gridOptions: [
      { label: '7×6 (Standard)', width: 7, height: 6 },
      { label: '6×5 (Quick)', width: 6, height: 5 },
      { label: '8×7 (Expanded)', width: 8, height: 7 }
    ],
    rules: '🔴 CONNECT FOUR:\nTake turns dropping discs into columns.\nFirst player to connect 4 discs horizontally, vertically, or diagonally wins!'
  },
  engine: {
    normalizeConfig({ variant, customWidth, customHeight }) {
      const width = (customWidth >= 4 && customWidth <= 10) ? customWidth : 7;
      const height = (customHeight >= 4 && customHeight <= 10) ? customHeight : 6;
      return { variant, width, height };
    },
    isValidLoc(s, x, y) {
      if (s.grid[0][x] !== ' ') return { valid: false };
      let actualY = y;
      for (let r = s.height - 1; r >= 0; r--) {
        if (s.grid[r][x] === ' ') { actualY = r; break; }
      }
      return { valid: true, actualY };
    },
    resolveDisplayY(s, x, y) {
      for (let r = s.height - 1; r >= 0; r--) {
        if (s.grid[r][x] === ' ') return r;
      }
      return y;
    },
    applyPreparedMove(s, playerIndex, move) {
      c4ApplyGravity(s.grid, move.x, playerIndex === 0 ? 'R' : 'Y');
    },
    getWinners(s) {
      const target = s.variant === 'connect5' ? 5 : 4;
      const isMisere = s.variant === 'misere';
      if (c4HasWon(s.grid, 'R', target)) return isMisere ? [1] : [0];
      if (c4HasWon(s.grid, 'Y', target)) return isMisere ? [0] : [1];
      let full = true;
      for (let x = 0; x < s.width; x++) if (s.grid[0][x] === ' ') { full = false; break; }
      return full ? [0, 1] : [];
    },
    selectAiMove(s, playerIndex, isSmart, stance = 'neutral') {
      return isSmart ? { type: 'loc', ...c4GetSmartAiMove(s, playerIndex, stance) } : null;
    }
  },
  render(session, ctx) {
    const wrapper = document.createElement('div');
    wrapper.className = 'c4-wrapper';
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

    const btnRow = document.createElement('div');
    btnRow.className = 'c4-column-buttons';
    btnRow.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;
    for (let col = 0; col < session.width; col++) {
      const btn = document.createElement('button');
      btn.className = 'c4-col-btn';
      btn.innerHTML = '▼';
      btn.title = `Drop in column ${col + 1}`;
      btn.disabled = !canPlay;
      btn.addEventListener('click', (e) => {
        e.stopPropagation();
        if (canPlay) ctx.submitMove(col, 0);
      });
      btnRow.appendChild(btn);
    }
    wrapper.appendChild(btnRow);

    const rack = document.createElement('div');
    rack.className = 'c4-grid-rack';
    rack.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;
    rack.style.gridTemplateRows = `repeat(${session.height}, 1fr)`;

    for (let y = 0; y < session.height; y++) {
      for (let x = 0; x < session.width; x++) {
        const slot = document.createElement('div');
        slot.className = 'c4-slot';
        slot.dataset.col = x;
        slot.addEventListener('click', () => {
          if (canPlay) ctx.submitMove(x, 0);
        });

        const isLastMove = (session.lastMoveX !== null && session.lastMoveY !== null &&
                            x === session.lastMoveX && y === session.lastMoveY);
        const isHint = ctx.activeHint && ctx.activeHint.x === x && ctx.activeHint.y === y;
        if (isHint) slot.classList.add('hint-cell');

        const piece = (session.grid && session.grid[y] && session.grid[y][x]) || ' ';
        if (piece === 'R') {
          const chip = document.createElement('div');
          chip.className = 'c4-chip red' + (isLastMove ? ' last-move' : '');
          slot.appendChild(chip);
        } else if (piece === 'Y') {
          const chip = document.createElement('div');
          chip.className = 'c4-chip yellow' + (isLastMove ? ' last-move' : '');
          slot.appendChild(chip);
        }

        rack.appendChild(slot);
      }
    }
    wrapper.appendChild(rack);
    ctx.boardContainer.appendChild(wrapper);
  }
};
