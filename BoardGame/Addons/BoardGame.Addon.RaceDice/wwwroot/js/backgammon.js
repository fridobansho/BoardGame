import { randInt } from './shared.js';

const POINT_COUNT = 24;

function initBackgammonState() {
  const points = new Array(POINT_COUNT).fill(0);
  points[0] = 2; points[11] = 5; points[16] = 3; points[18] = 5;
  points[23] = -2; points[12] = -5; points[7] = -3; points[5] = -5;
  const d1 = randInt(6) + 1;
  const d2 = randInt(6) + 1;
  const remainingDice = d1 === d2 ? [d1, d1, d1, d1] : [d1, d2];
  return { points, bar: [0, 0], off: [0, 0], dice: [d1, d2], remainingDice, turnIdx: 0 };
}

function getBgState(s) {
  if (s.customState && s.customState.points) {
    return typeof s.customState.points === 'string'
      ? {
          points: JSON.parse(s.customState.points),
          bar: JSON.parse(s.customState.bar),
          off: JSON.parse(s.customState.off),
          dice: JSON.parse(s.customState.dice),
          remainingDice: JSON.parse(s.customState.remainingDice),
          turnIdx: Number(s.customState.turnIdx || 0)
        }
      : s.customState;
  }
  if (s.extraState && s.extraState.points) {
    return {
      points: JSON.parse(s.extraState.points),
      bar: JSON.parse(s.extraState.bar),
      off: JSON.parse(s.extraState.off),
      dice: JSON.parse(s.extraState.dice),
      remainingDice: JSON.parse(s.extraState.remainingDice),
      turnIdx: Number(s.extraState.turnIdx || 0)
    };
  }
  return initBackgammonState();
}

function isAllInHome(st, pIdx) {
  if (st.bar[pIdx] > 0) return false;
  if (pIdx === 0) {
    for (let i = 0; i < 18; i++) if (st.points[i] > 0) return false;
    return true;
  }
  for (let i = 6; i < 24; i++) if (st.points[i] < 0) return false;
  return true;
}

function canLand(st, pIdx, pt) {
  if (pt < 0 || pt >= POINT_COUNT) return false;
  const v = st.points[pt];
  return pIdx === 0 ? v >= -1 : v <= 1;
}

function isFurthestHome(st, pIdx, pt) {
  if (pIdx === 0) {
    for (let i = 18; i < pt; i++) if (st.points[i] > 0) return false;
    return true;
  }
  for (let i = 5; i > pt; i--) if (st.points[i] < 0) return false;
  return true;
}

function getLegalBgMoves(st, pIdx) {
  const dice = [...new Set(st.remainingDice || [])];
  if (dice.length === 0) return [];
  const moves = [];
  const seen = new Set();

  if (st.bar[pIdx] > 0) {
    for (const d of dice) {
      const target = pIdx === 0 ? d - 1 : 24 - d;
      if (canLand(st, pIdx, target) && !seen.has(`-1:${target}`)) {
        seen.add(`-1:${target}`);
        moves.push({ fromX: -1, fromY: 0, toX: target, toY: 0 });
      }
    }
    return moves;
  }

  const bearOk = isAllInHome(st, pIdx);
  const bearTarget = pIdx === 0 ? 24 : -1;
  for (let pt = 0; pt < POINT_COUNT; pt++) {
    const own = pIdx === 0 ? st.points[pt] > 0 : st.points[pt] < 0;
    if (!own) continue;
    for (const d of dice) {
      const target = pIdx === 0 ? pt + d : pt - d;
      if (target >= 0 && target < POINT_COUNT) {
        if (canLand(st, pIdx, target) && !seen.has(`${pt}:${target}`)) {
          seen.add(`${pt}:${target}`);
          moves.push({ fromX: pt, fromY: 0, toX: target, toY: 0 });
        }
      } else if (bearOk) {
        const exact = pIdx === 0 ? target === 24 : target === -1;
        if (exact || isFurthestHome(st, pIdx, pt)) {
          if (!seen.has(`${pt}:${bearTarget}`)) {
            seen.add(`${pt}:${bearTarget}`);
            moves.push({ fromX: pt, fromY: 0, toX: bearTarget, toY: 0 });
          }
        }
      }
    }
  }
  return moves;
}

function syncBgGrid(s, st) {
  for (let x = 0; x < 24; x++) {
    const v = st.points[x];
    s.grid[0][x] = v > 0 ? 'W' : (v < 0 ? 'B' : ' ');
    s.grid[1][x] = v === 0 ? ' ' : String(Math.abs(v));
  }
}

export default {
  meta: {
    id: 'backgammon',
    name: 'Backgammon',
    shortName: 'Backgammon',
    icon: '🎲',
    category: 'race',
    categoryLabel: 'Race & Dice',
    categoryIcon: '🎲',
    packId: 'race-dice',
    packName: 'Race & Dice Pack',
    isBuiltIn: false,
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    defaultWidth: 24,
    defaultHeight: 2,
    aliases: ['bg'],
    variants: [
      { id: 'standard', icon: '🎲', label: 'Standard Backgammon', desc: 'Classic 24-point race with 2d6 dice, hitting blots, and bearing off.' }
    ],
    rules: '🎲 BACKGAMMON:\nRoll 2d6 and move checkers around the 24 points toward your home board, then bear all 15 off!'
  },
  engine: {
    normalizeConfig({ variant }) {
      return { variant: 'standard', width: 24, height: 2 };
    },
    initializeBoard(s) {
      s.customState = initBackgammonState();
      syncBgGrid(s, s.customState);
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const st = s.customState;
      const legal = getLegalBgMoves(st, playerIndex);
      const match = legal.find(m => m.fromX === req.x && m.toX === req.toX);
      if (!match) return { valid: false, error: 'Invalid Backgammon move for current dice.' };
      return { valid: true, move: { type: 'piece', ...match }, actualX: match.toX, actualY: 0, moveText: `${playerName} moved` };
    },
    applyPreparedMove(s, playerIndex, move) {
      const st = s.customState;
      const sign = playerIndex === 0 ? 1 : -1;
      let usedDie;
      if (move.fromX === -1) {
        usedDie = playerIndex === 0 ? move.toX + 1 : 24 - move.toX;
        st.bar[playerIndex]--;
      } else if (move.toX === 24 || move.toX === -1) {
        const exact = playerIndex === 0 ? 24 - move.fromX : move.fromX + 1;
        usedDie = st.remainingDice.includes(exact)
          ? exact
          : st.remainingDice.filter(d => d >= exact).sort((a, b) => a - b)[0];
        st.points[move.fromX] -= sign;
        st.off[playerIndex]++;
      } else {
        usedDie = Math.abs(move.toX - move.fromX);
        st.points[move.fromX] -= sign;
      }

      const dIdx = st.remainingDice.indexOf(usedDie);
      if (dIdx >= 0) st.remainingDice.splice(dIdx, 1);

      if (move.toX >= 0 && move.toX < POINT_COUNT) {
        if (playerIndex === 0 && st.points[move.toX] === -1) {
          st.points[move.toX] = 1;
          st.bar[1]++;
        } else if (playerIndex === 1 && st.points[move.toX] === 1) {
          st.points[move.toX] = -1;
          st.bar[0]++;
        } else {
          st.points[move.toX] += sign;
        }
      }

      if (st.remainingDice.length > 0 && getLegalBgMoves(st, playerIndex).length === 0) {
        st.remainingDice = [];
      }

      let keepTurn = false;
      if (st.off[0] < 15 && st.off[1] < 15) {
        if (st.remainingDice.length > 0 && getLegalBgMoves(st, playerIndex).length > 0) {
          keepTurn = true;
        } else {
          const nextIdx = 1 - playerIndex;
          const d1 = randInt(6) + 1;
          const d2 = randInt(6) + 1;
          st.dice = [d1, d2];
          st.remainingDice = d1 === d2 ? [d1, d1, d1, d1] : [d1, d2];
          st.turnIdx = nextIdx;
          if (getLegalBgMoves(st, nextIdx).length === 0) {
            let resolved = false;
            for (let retry = 0; retry < 20; retry++) {
              const r1 = randInt(6) + 1;
              const r2 = randInt(6) + 1;
              st.dice = [r1, r2];
              st.remainingDice = r1 === r2 ? [r1, r1, r1, r1] : [r1, r2];
              st.turnIdx = playerIndex;
              if (getLegalBgMoves(st, playerIndex).length > 0) {
                keepTurn = true;
                resolved = true;
                break;
              }
              const n1 = randInt(6) + 1;
              const n2 = randInt(6) + 1;
              st.dice = [n1, n2];
              st.remainingDice = n1 === n2 ? [n1, n1, n1, n1] : [n1, n2];
              st.turnIdx = nextIdx;
              if (getLegalBgMoves(st, nextIdx).length > 0) {
                keepTurn = false;
                resolved = true;
                break;
              }
            }
            if (!resolved) {
              st.remainingDice = [];
              keepTurn = false;
            }
          }
        }
      }

      syncBgGrid(s, st);
      st._keepTurn = keepTurn;
    },
    shouldKeepTurn(s) {
      return { keepTurn: !!s.customState?._keepTurn };
    },
    getWinners(s) {
      const st = s.customState;
      if (st.off[0] >= 15) return [0];
      if (st.off[1] >= 15) return [1];
      return [];
    },
    selectAiMove(s, playerIndex, isSmart = true, stance = 'neutral') {
      const legal = getLegalBgMoves(s.customState, playerIndex);
      if (legal.length === 0) return null;
      if (!isSmart) return { type: 'piece', ...legal[randInt(legal.length)] };
      const pts = s.customState.points;
      const sign = playerIndex === 0 ? 1 : -1;
      let best = legal[0], bestScore = -Infinity;
      for (const pm of legal) {
        let sc = 0;
        if (pm.toX === 24 || pm.toX === -1) sc += 40;
        else {
          const dv = pts[pm.toX];
          if (dv === -sign) sc += stance === 'aggressive' ? 55 : 35;
          if (dv === sign) sc += (stance === 'passive' || stance === 'counter') ? 45 : 25;
          if (pm.fromX >= 0 && pts[pm.fromX] === sign) sc += 10;
          if (pm.fromX >= 0 && pts[pm.fromX] === 2 * sign) sc -= (stance === 'passive' || stance === 'counter') ? 28 : 12;
          const adv = playerIndex === 0 ? (pm.toX - pm.fromX) : (pm.fromX - pm.toX);
          sc += stance === 'aggressive' ? adv * 2 : adv;
        }
        if (sc > bestScore) { bestScore = sc; best = pm; }
      }
      return { type: 'piece', ...best };
    }
  },
  render(session, ctx) {
    const st = getBgState(session);
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;
    const pIdx = session.currentTurnIndex;
    const legal = canPlay ? getLegalBgMoves(st, pIdx) : [];

    const wrap = document.createElement('div');
    wrap.className = 'bg-board-wrap';

    const hud = document.createElement('div');
    hud.className = 'bg-hud-bar';
    const remCopy = [...st.remainingDice];
    const diceHtml = st.dice.map(d => {
      const idx = remCopy.indexOf(d);
      const isAvail = idx >= 0;
      if (isAvail) remCopy.splice(idx, 1);
      return `<span class="bg-die${isAvail ? '' : ' used'}">${d}</span>`;
    }).join('');
    hud.innerHTML = `
      <span>⚪ Off: <strong>${st.off[0]}</strong> | ⚫ Off: <strong>${st.off[1]}</strong></span>
      <div class="bg-dice-row">🎲 ${diceHtml} (${st.remainingDice.length} left)</div>
    `;
    wrap.appendChild(hud);

    let selectedFrom = ctx.bgSelectedFrom ?? null;
    if (canPlay && st.bar[pIdx] > 0) selectedFrom = -1;

    const legalDests = new Set(legal.filter(m => m.fromX === selectedFrom).map(m => m.toX));

    const selectOrMove = (pt, isSource) => {
      if (!canPlay) return;
      if (selectedFrom !== null && legalDests.has(pt)) {
        ctx.bgSelectedFrom = null;
        ctx.submitMove(selectedFrom, 0, { toX: pt, toY: 0 });
        return;
      }
      if (isSource && legal.some(m => m.fromX === pt)) {
        ctx.bgSelectedFrom = selectedFrom === pt ? null : pt;
        ctx.renderBoard(session);
      }
    };

    const renderPoint = (pt, isBottom) => {
      const el = document.createElement('div');
      el.className = `bg-point${isBottom ? ' bottom' : ''}${pt % 2 === 1 ? ' alt' : ''}`;
      const val = st.points[pt];
      const isOwn = pIdx === 0 ? val > 0 : val < 0;
      const canSource = canPlay && isOwn && legal.some(m => m.fromX === pt);
      if (selectedFrom === pt) el.classList.add('selected');
      if (legalDests.has(pt)) el.classList.add('legal-dest');

      const num = document.createElement('span');
      num.className = 'bg-pt-num';
      num.textContent = String(pt + 1);
      if (!isBottom) el.appendChild(num);

      const count = Math.min(Math.abs(val), 5);
      for (let i = 0; i < count; i++) {
        const chk = document.createElement('div');
        chk.className = `bg-checker ${val > 0 ? 'p1' : 'p2'}`;
        if (i === count - 1 && Math.abs(val) > 5) chk.textContent = String(Math.abs(val));
        el.appendChild(chk);
      }
      if (isBottom) el.appendChild(num);

      el.addEventListener('click', () => selectOrMove(pt, canSource));
      return el;
    };

    const table = document.createElement('div');
    table.className = 'bg-table';

    // Left half (Top: 12..17, Bottom: 11..6)
    const leftHalf = document.createElement('div');
    leftHalf.className = 'bg-half';
    const topL = document.createElement('div');
    topL.className = 'bg-quadrant';
    for (let pt = 12; pt <= 17; pt++) topL.appendChild(renderPoint(pt, false));
    const botL = document.createElement('div');
    botL.className = 'bg-quadrant';
    for (let pt = 11; pt >= 6; pt--) botL.appendChild(renderPoint(pt, true));
    leftHalf.appendChild(topL);
    leftHalf.appendChild(botL);
    table.appendChild(leftHalf);

    // Bar
    const barEl = document.createElement('div');
    barEl.className = 'bg-bar';
    const barP1 = document.createElement('div');
    barP1.className = 'bg-bar-slot' + (selectedFrom === -1 && pIdx === 0 ? ' selected' : '');
    barP1.innerHTML = `<small>Bar</small><div class="bg-checker p1">${st.bar[0]}</div>`;
    barP1.addEventListener('click', () => selectOrMove(-1, pIdx === 0 && st.bar[0] > 0));
    const barP2 = document.createElement('div');
    barP2.className = 'bg-bar-slot' + (selectedFrom === -1 && pIdx === 1 ? ' selected' : '');
    barP2.innerHTML = `<div class="bg-checker p2">${st.bar[1]}</div><small>Bar</small>`;
    barP2.addEventListener('click', () => selectOrMove(-1, pIdx === 1 && st.bar[1] > 0));
    barEl.appendChild(barP1);
    barEl.appendChild(barP2);
    table.appendChild(barEl);

    // Right half (Top: 18..23, Bottom: 5..0)
    const rightHalf = document.createElement('div');
    rightHalf.className = 'bg-half';
    const topR = document.createElement('div');
    topR.className = 'bg-quadrant';
    for (let pt = 18; pt <= 23; pt++) topR.appendChild(renderPoint(pt, false));
    const botR = document.createElement('div');
    botR.className = 'bg-quadrant';
    for (let pt = 5; pt >= 0; pt--) botR.appendChild(renderPoint(pt, true));
    rightHalf.appendChild(topR);
    rightHalf.appendChild(botR);
    table.appendChild(rightHalf);

    // Bear-off tray
    const trayEl = document.createElement('div');
    trayEl.className = 'bg-tray';
    const offP1 = document.createElement('div');
    offP1.className = 'bg-tray-slot' + (legalDests.has(24) ? ' legal-dest' : '');
    offP1.innerHTML = `<small>⚪ Off</small><strong>${st.off[0]}/15</strong>`;
    offP1.addEventListener('click', () => selectOrMove(24, false));

    const offP2 = document.createElement('div');
    offP2.className = 'bg-tray-slot' + (legalDests.has(-1) ? ' legal-dest' : '');
    offP2.innerHTML = `<strong>${st.off[1]}/15</strong><small>⚫ Off</small>`;
    offP2.addEventListener('click', () => selectOrMove(-1, false));

    trayEl.appendChild(offP1);
    trayEl.appendChild(offP2);
    table.appendChild(trayEl);

    wrap.appendChild(table);
    ctx.boardContainer.appendChild(wrap);
  }
};
