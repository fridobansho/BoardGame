import { checkBounds, alphaBetaSearch, getDrawScore, combineStanceHeuristic } from './shared.js';

function mancalaGetPitCount(grid, x, y) {
  if (!checkBounds(grid, x, y)) return 0;
  const n = parseInt(grid[y][x], 10);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

function mancalaSimulateArr(s, pitX, playerIdx) {
  const idx = playerIdx === 0 ? pitX : (7 + (5 - pitX));
  let stones = s[idx];
  s[idx] = 0;
  const ownStore = playerIdx === 0 ? 6 : 13;
  const oppStore = playerIdx === 0 ? 13 : 6;
  let cur = idx;
  while (stones > 0) {
    cur = (cur + 1) % 14;
    if (cur === oppStore) continue;
    s[cur]++;
    stones--;
  }
  if (cur === ownStore) return true;
  if (s[cur] === 1) {
    const isOwn = (playerIdx === 0 && cur >= 0 && cur < 6) || (playerIdx === 1 && cur >= 7 && cur < 13);
    if (isOwn) {
      const oppIdx = 12 - cur;
      if (s[oppIdx] > 0) {
        s[ownStore] += s[oppIdx] + 1;
        s[oppIdx] = 0;
        s[cur] = 0;
      }
    }
  }
  return false;
}

function mancalaGetSmartAiMove(s, playerIndex, stance = 'neutral') {
  const y = playerIndex === 0 ? 1 : 0;
  const isMisere = s.variant === 'misere';
  const state = new Array(14).fill(0);
  for (let x = 0; x < 6; x++) {
    state[x] = mancalaGetPitCount(s.grid, x, 1);
    state[7 + (5 - x)] = mancalaGetPitCount(s.grid, x, 0);
  }
  state[6] = Number(s.p1GamePoints || 0);
  state[13] = Number(s.p2GamePoints || 0);

  const mySide = playerIndex === 0 ? 1 : -1;
  function search(arr, depth, side, alpha, beta) {
    let p1Sum = 0, p2Sum = 0;
    for (let i = 0; i < 6; i++) { p1Sum += arr[i]; p2Sum += arr[7 + i]; }
    if (p1Sum === 0 || p2Sum === 0) {
      const p1Tot = arr[6] + p1Sum, p2Tot = arr[13] + p2Sum;
      let diff = mySide === 1 ? (p1Tot - p2Tot) : (p2Tot - p1Tot);
      if (isMisere) diff = -diff;
      if (diff > 0) return side * (100000 + diff);
      if (diff < 0) return side * (-100000 + diff);
      return side * getDrawScore(stance);
    }
    if (depth <= 0) {
      let myStore = mySide === 1 ? arr[6] : arr[13];
      let oppStore = mySide === 1 ? arr[13] : arr[6];
      if (isMisere) [myStore, oppStore] = [oppStore, myStore];
      const evalVal = stance === 'counter' ? -Math.abs(myStore - oppStore) * 20 : combineStanceHeuristic(myStore * 15, oppStore * 15, stance);
      return side * evalVal;
    }
    const actualPIdx = (side === 1 ? mySide : -mySide) === 1 ? 0 : 1;
    let best = -Infinity;
    for (let x = 0; x < 6; x++) {
      const idx = actualPIdx === 0 ? x : (7 + (5 - x));
      if (arr[idx] <= 0) continue;
      const next = [...arr];
      const extra = mancalaSimulateArr(next, x, actualPIdx);
      const val = extra ? search(next, depth - 1, side, alpha, beta) : -search(next, depth - 1, -side, -beta, -alpha);
      if (val > best) best = val;
      if (val > alpha) alpha = val;
      if (alpha >= beta) break;
    }
    return best;
  }

  let bestPitX = 0, bestScore = -Infinity;
  for (let x = 0; x < 6; x++) {
    const idx = playerIndex === 0 ? x : (7 + (5 - x));
    if (state[idx] <= 0) continue;
    const next = [...state];
    const extra = mancalaSimulateArr(next, x, playerIndex);
    let sc = search(next, 4, extra ? 1 : -1, -Infinity, Infinity);
    if (extra && !isMisere) sc += 80;
    if (sc > bestScore) { bestScore = sc; bestPitX = x; }
  }
  return { x: bestPitX, y };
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
    selectAiMove(s, playerIndex, isSmart, stance = 'neutral') {
      return isSmart ? { type: 'loc', ...mancalaGetSmartAiMove(s, playerIndex, stance) } : null;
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
        const isHint = ctx.activeHint && ctx.activeHint.x === x && ctx.activeHint.y === y;
        btn.className = 'mancala-pit' + (isHint ? ' hint-cell' : '');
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
