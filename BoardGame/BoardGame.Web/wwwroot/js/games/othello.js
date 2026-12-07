import { ALL_8_DIRS, checkBounds } from './shared.js';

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
    selectAiMove(s, playerIndex, isSmart) {
      if (!isSmart) return null;
      const mv = othelloGetSmartAiMove(s, playerIndex);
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
        const cell = document.createElement('button');
        cell.className = 'othello-cell' + (isLastMove ? ' last-move' : '');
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
