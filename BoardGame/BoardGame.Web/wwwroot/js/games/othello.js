import { ALL_8_DIRS, checkBounds, cloneGrid, alphaBetaSearch, getDrawScore, combineStanceHeuristic } from './shared.js';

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

function othelloGetLegalMoves(grid, sym) {
  const moves = [];
  for (let x = 0; x < grid[0].length; x++) {
    for (let y = 0; y < grid.length; y++) {
      if (grid[y][x] === ' ' && othelloGetFlips(grid, x, y, sym).length > 0) {
        moves.push({ x, y });
      }
    }
  }
  return moves;
}

function othelloGetSmartAiMove(s, playerIndex, stance = 'neutral') {
  const mySym = playerIndex === 0 ? 'B' : 'W';
  const oppSym = mySym === 'B' ? 'W' : 'B';
  const fewerDiscsWins = s.variant === 'reversed';
  const legal = othelloGetLegalMoves(s.grid, mySym);
  if (legal.length === 0) return null;

  let empties = 0;
  for (let y = 0; y < s.height; y++)
    for (let x = 0; x < s.width; x++)
      if (s.grid[y][x] === ' ') empties++;

  const depth = empties <= 8 ? empties : 4;
  const sim = cloneGrid(s.grid);

  const { bestMove } = alphaBetaSearch({
    state: sim,
    maxDepth: depth,
    stance,
    getMoves: (g, side) => othelloGetLegalMoves(g, side === 1 ? mySym : oppSym),
    applyMove: (g, mv, side) => {
      const sym = side === 1 ? mySym : oppSym;
      const flips = othelloGetFlips(g, mv.x, mv.y, sym);
      g[mv.y][mv.x] = sym;
      for (const [fx, fy] of flips) g[fy][fx] = sym;
      return flips;
    },
    undoMove: (g, mv, flips) => {
      g[mv.y][mv.x] = ' ';
      if (flips.length > 0) {
        const orig = g[flips[0][1]][flips[0][0]] === 'B' ? 'W' : 'B';
        for (const [fx, fy] of flips) g[fy][fx] = orig;
      }
    },
    evaluateTerminal: (g, ply) => {
      if (othelloGetLegalMoves(g, mySym).length > 0 || othelloGetLegalMoves(g, oppSym).length > 0) return null;
      let my = 0, opp = 0;
      for (let y = 0; y < g.length; y++)
        for (let x = 0; x < g[0].length; x++) {
          if (g[y][x] === mySym) my++;
          else if (g[y][x] === oppSym) opp++;
        }
      let diff = my - opp;
      if (fewerDiscsWins) diff = -diff;
      if (diff > 0) return 100000 - ply + diff;
      if (diff < 0) return -(100000 - ply) + diff;
      return getDrawScore(stance);
    },
    evaluateHeuristic: (g) => {
      let myScore = 0, oppScore = 0;
      for (let y = 0; y < g.length; y++) {
        for (let x = 0; x < g[0].length; x++) {
          const v = g[y][x];
          if (v === ' ') continue;
          const w = (g[0].length === 8 && g.length === 8) ? OTHELLO_WEIGHTS[y][x] : 1;
          const val = w * 10 + 1;
          if (v === mySym) myScore += val;
          else if (v === oppSym) oppScore += val;
        }
      }
      if (fewerDiscsWins) [myScore, oppScore] = [oppScore, myScore];
      return combineStanceHeuristic(myScore, oppScore, stance);
    }
  });

  return bestMove || legal[0];
}

export default {
  meta: {
    id: 'othello',
    name: 'Othello',
    shortName: 'Othello',
    icon: '⚪',
    category: 'strategy',
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    defaultWidth: 8,
    defaultHeight: 8,
    aliases: ['reversi'],
    variants: [
      { id: 'standard', icon: '⚪', label: 'Classic (Most)', desc: 'Player with the most discs when no moves remain wins.' },
      { id: 'reversed', icon: '🔄', label: 'Anti-Reversi', desc: 'Reverse Othello: fewest discs at the end wins!' }
    ],
    gridOptions: null,
    rules: '⚪ OTHELLO (Reversi):\nTwo players place black and white discs on an 8×8 board.\nOutflank opponent discs in any direction to flip them to your color. Most discs when no moves remain wins!'
  },
  engine: {
    normalizeConfig({ variant }) {
      return { variant, width: 8, height: 8 };
    },
    initializeBoard(s) {
      const midX = Math.floor(s.width / 2);
      const midY = Math.floor(s.height / 2);
      s.grid[midY - 1][midX - 1] = 'W';
      s.grid[midY][midX] = 'W';
      s.grid[midY - 1][midX] = 'B';
      s.grid[midY][midX - 1] = 'B';
    },
    isValidLoc(s, x, y, playerIndex) {
      const sym = playerIndex === 0 ? 'B' : 'W';
      return { valid: s.grid[y][x] === ' ' && othelloGetFlips(s.grid, x, y, sym).length > 0, actualY: y };
    },
    applyPreparedMove(s, playerIndex, move) {
      const sym = playerIndex === 0 ? 'B' : 'W';
      const flips = othelloGetFlips(s.grid, move.x, move.y, sym);
      s.grid[move.y][move.x] = sym;
      for (const [fx, fy] of flips) s.grid[fy][fx] = sym;
    },
    getWinners(s) {
      if (othelloHasValidMoves(s.grid, 'B') || othelloHasValidMoves(s.grid, 'W')) return [];
      let p1Count = 0;
      let p2Count = 0;
      for (let y = 0; y < s.height; y++) {
        for (let x = 0; x < s.width; x++) {
          if (s.grid[y][x] === 'B') p1Count++;
          else if (s.grid[y][x] === 'W') p2Count++;
        }
      }
      if (p1Count === p2Count) return [0, 1];
      const fewer = s.variant === 'reversed';
      return (fewer ? p1Count < p2Count : p1Count > p2Count) ? [0] : [1];
    },
    shouldKeepTurn(s) {
      const activeSym = s.currentTurnIndex === 0 ? 'B' : 'W';
      const nextSym = s.currentTurnIndex === 0 ? 'W' : 'B';
      const nextName = s.currentTurnIndex === 0 ? s.player2Name : s.player1Name;
      if (!othelloHasValidMoves(s.grid, nextSym) && othelloHasValidMoves(s.grid, activeSym)) {
        return { keepTurn: true, message: `${nextName} has no valid moves — turn passed` };
      }
      return { keepTurn: false };
    },
    selectAiMove(s, playerIndex, isSmart, stance = 'neutral') {
      if (!isSmart) return null;
      const mv = othelloGetSmartAiMove(s, playerIndex, stance);
      return mv ? { type: 'loc', ...mv } : null;
    },
    calculateWinnerScore(s, winnerIdx) {
      const sym = winnerIdx === 0 ? 'B' : 'W';
      let count = 0;
      for (let y = 0; y < s.height; y++) {
        for (let x = 0; x < s.width; x++) {
          if (s.grid[y][x] === sym) count++;
        }
      }
      return count * 10;
    }
  },
  render(session, ctx) {
    const grid = document.createElement('div');
    grid.className = 'othello-grid';
    grid.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;

    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

    for (let y = 0; y < session.height; y++) {
      for (let x = 0; x < session.width; x++) {
        const val = session.grid[y] && session.grid[y][x] ? session.grid[y][x] : '';
        const isLastMove = session.lastMoveX === x && session.lastMoveY === y;
        const isHint = ctx.activeHint && ctx.activeHint.x === x && ctx.activeHint.y === y;
        const cell = document.createElement('button');
        cell.className = 'othello-cell' + (isLastMove ? ' last-move' : '') + (isHint ? ' hint-cell' : '');
        cell.disabled = !canPlay || (val !== '' && val !== ' ');
        cell.setAttribute('aria-label', `Row ${y + 1}, Column ${x + 1}`);

        if (val === 'B') {
          const disc = document.createElement('span');
          disc.className = 'gomoku-stone-b';
          cell.appendChild(disc);
        } else if (val === 'W') {
          const disc = document.createElement('span');
          disc.className = 'gomoku-stone-w';
          cell.appendChild(disc);
        }

        if (canPlay && (val === '' || val === ' ')) {
          cell.addEventListener('click', () => ctx.submitMove(x, y));
        }

        grid.appendChild(cell);
      }
    }

    ctx.boardContainer.appendChild(grid);
  }
};
