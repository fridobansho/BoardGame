import { checkBounds } from './shared.js';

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

export default {
  meta: {
    id: 'mancala',
    name: 'Mancala',
    shortName: 'Mancala',
    icon: '🥣',
    category: 'strategy',
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    isScoredGame: true,
    defaultWidth: 6,
    defaultHeight: 2,
    aliases: ['kalah'],
    variants: [
      { id: 'standard', icon: '🥣', label: 'Standard (4 Stones)', desc: 'Classic Kalah: 4 stones per pit, most in store wins.' },
      { id: 'quick', icon: '⚡', label: 'Quick (3 Stones)', desc: 'Faster match with 3 stones per pit.' },
      { id: 'misere', icon: '🔄', label: 'Misère', desc: 'Fewest stones in your store at the end wins!' }
    ],
    gridOptions: null,
    rules: '🥣 MANCALA (Kalah):\nPick any non-empty pit on your side to sow stones counter-clockwise.\nLand your last stone in your own store for an extra turn, or in an empty own pit to capture opposite stones!'
  },
  engine: {
    normalizeConfig({ variant }) {
      return { variant, width: 6, height: 2 };
    },
    initializeBoard(s) {
      const initStr = s.variant === 'quick' ? '3' : '4';
      for (let x = 0; x < 6; x++) {
        s.grid[0][x] = initStr;
        s.grid[1][x] = initStr;
      }
      s.custom = { extraTurn: false };
    },
    getInvalidMoveMessage() {
      return 'Select a non-empty pit on your own side.';
    },
    isValidLoc(s, x, y, playerIndex) {
      const expectedY = playerIndex === 0 ? 1 : 0;
      return { valid: y === expectedY && mancalaGetPitCount(s.grid, x, y) > 0, actualY: y };
    },
    applyPreparedMove(s, playerIndex, move) {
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
    },
    getWinners(s) {
      let hasMoves = false;
      for (let x = 0; x < 6; x++) {
        if (mancalaGetPitCount(s.grid, x, 0) > 0 || mancalaGetPitCount(s.grid, x, 1) > 0) {
          hasMoves = true;
          break;
        }
      }
      if (hasMoves) return [];
      if (s.p1GamePoints === s.p2GamePoints) return [0, 1];
      const misere = s.variant === 'misere';
      return (misere ? s.p1GamePoints < s.p2GamePoints : s.p1GamePoints > s.p2GamePoints) ? [0] : [1];
    },
    shouldKeepTurn(s) {
      return { keepTurn: Boolean(s.custom.extraTurn) };
    },
    selectAiMove(s, playerIndex, isSmart) {
      return isSmart ? { type: 'loc', ...mancalaGetSmartAiMove(s, playerIndex) } : null;
    }
  },
  render(session, ctx) {
    const wrapper = document.createElement('div');
    wrapper.className = 'checkers-wrapper';
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

    const hint = document.createElement('div');
    hint.className = 'checkers-hint';
    hint.textContent = session.lastMoveText || 'Tap a pit on your row to sow stones counter-clockwise';
    wrapper.appendChild(hint);

    const board = document.createElement('div');
    board.className = 'mancala-board';

    const p2Store = document.createElement('div');
    p2Store.className = 'mancala-store';
    p2Store.innerHTML = `<span class="mancala-store-name">${ctx.escapeHtml(session.player2Name)}</span><span class="mancala-store-val">${session.player2GamePoints || 0}</span>`;
    board.appendChild(p2Store);

    const pitsWrap = document.createElement('div');
    pitsWrap.className = 'mancala-pits';
    for (let y = 0; y < 2; y++) {
      for (let x = 0; x < 6; x++) {
        const count = Number((session.grid[y] && session.grid[y][x]) || 0);
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'mancala-pit';
        btn.textContent = String(count);
        const isOwnRow = (session.currentTurnIndex === 0 && y === 1) || (session.currentTurnIndex === 1 && y === 0);
        btn.disabled = !canPlay || !isOwnRow || count <= 0;
        btn.addEventListener('click', () => ctx.submitMove(x, y));
        pitsWrap.appendChild(btn);
      }
    }
    board.appendChild(pitsWrap);

    const p1Store = document.createElement('div');
    p1Store.className = 'mancala-store';
    p1Store.innerHTML = `<span class="mancala-store-name">${ctx.escapeHtml(session.player1Name)}</span><span class="mancala-store-val">${session.player1GamePoints || 0}</span>`;
    board.appendChild(p1Store);

    wrapper.appendChild(board);
    ctx.boardContainer.appendChild(wrapper);
  }
};
