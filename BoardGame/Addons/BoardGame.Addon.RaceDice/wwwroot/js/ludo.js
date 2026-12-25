import { randInt } from './shared.js';

const TOKENS_PER_PLAYER = 4;
const FINISH_PROGRESS = 57;
const SAFE_SQUARES = new Set([0, 8, 13, 21, 26, 34, 39, 47]);

function toGlobalSquare(pIdx, prog) {
  if (prog < 0 || prog > 50) return -1;
  return pIdx === 0 ? prog : (prog + 26) % 52;
}

function canMoveToken(st, pIdx, tIdx, roll) {
  const prog = pIdx === 0 ? st.p1Tokens[tIdx] : st.p2Tokens[tIdx];
  if (prog === FINISH_PROGRESS) return false;
  if (prog === -1) return roll === 6;
  return prog + roll <= FINISH_PROGRESS;
}

function getLudoState(s) {
  if (s.customState && Array.isArray(s.customState.p1Tokens)) {
    return s.customState;
  }
  if (s.extraState && s.extraState.p1Tokens) {
    return {
      p1Tokens: JSON.parse(s.extraState.p1Tokens),
      p2Tokens: JSON.parse(s.extraState.p2Tokens),
      roll: Number(s.extraState.roll || 1),
      turnIdx: Number(s.extraState.turnIdx || 0),
      bonus: s.extraState.bonus === '1'
    };
  }
  return { p1Tokens: [-1, -1, -1, -1], p2Tokens: [-1, -1, -1, -1], roll: 1, turnIdx: 0, bonus: false };
}

function syncLudoGrid(s, st) {
  for (let t = 0; t < TOKENS_PER_PLAYER; t++) {
    s.grid[0][t] = String(st.p1Tokens[t]);
    s.grid[1][t] = String(st.p2Tokens[t]);
  }
}

// 52-cell perimeter coordinates on a 15x15 cross grid
const TRACK_COORDS = [
  [1, 6], [2, 6], [3, 6], [4, 6], [5, 6],
  [6, 5], [6, 4], [6, 3], [6, 2], [6, 1], [6, 0], [7, 0], [8, 0],
  [8, 1], [8, 2], [8, 3], [8, 4], [8, 5],
  [9, 6], [10, 6], [11, 6], [12, 6], [13, 6], [14, 6], [14, 7], [14, 8],
  [13, 8], [12, 8], [11, 8], [10, 8], [9, 8],
  [8, 9], [8, 10], [8, 11], [8, 12], [8, 13], [8, 14], [7, 14], [6, 14],
  [6, 13], [6, 12], [6, 11], [6, 10], [6, 9],
  [5, 8], [4, 8], [3, 8], [2, 8], [1, 8], [0, 8], [0, 7], [0, 6]
];

function getTokenBoardPos(pIdx, tIdx, prog) {
  if (prog === -1) {
    const base = pIdx === 0 ? [[1.5, 1.5], [3.5, 1.5], [1.5, 3.5], [3.5, 3.5]] : [[10.5, 10.5], [12.5, 10.5], [10.5, 12.5], [12.5, 12.5]];
    return base[tIdx];
  }
  if (prog === FINISH_PROGRESS) {
    return pIdx === 0 ? [6.5, 7] : [7.5, 7];
  }
  if (prog > 50) {
    const step = prog - 50; // 1..6
    return pIdx === 0 ? [step, 7] : [14 - step, 7];
  }
  const gSq = toGlobalSquare(pIdx, prog);
  return TRACK_COORDS[gSq] || [7, 7];
}

export default {
  meta: {
    id: 'ludo',
    name: 'Ludo (2-Player)',
    shortName: 'Ludo',
    icon: '🎯',
    category: 'race',
    categoryLabel: 'Race & Dice',
    categoryIcon: '🎲',
    packId: 'race-dice',
    packName: 'Race & Dice Pack',
    isBuiltIn: false,
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    isScoredGame: true,
    defaultWidth: 4,
    defaultHeight: 2,
    aliases: [],
    variants: [
      { id: 'standard', icon: '🎯', label: 'Standard 2-Player', desc: 'Roll 6 to enter, land on star squares for safety, capture opponents, and reach Home!' }
    ],
    rules: '🎯 LUDO (2-PLAYER):\nRoll 6 to enter a token from your yard. Capture opponent tokens on non-star squares and race all 4 tokens home!'
  },
  engine: {
    normalizeConfig() {
      return { variant: 'standard', width: 4, height: 2 };
    },
    initializeBoard(s) {
      s.customState = {
        p1Tokens: [-1, -1, -1, -1],
        p2Tokens: [-1, -1, -1, -1],
        roll: randInt(6) + 1,
        turnIdx: 0,
        bonus: false
      };
      syncLudoGrid(s, s.customState);
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const st = s.customState;
      if (req.x === -1) {
        for (let t = 0; t < TOKENS_PER_PLAYER; t++) {
          if (canMoveToken(st, playerIndex, t, st.roll)) {
            return { valid: false, error: 'You have a legal token move!' };
          }
        }
        return { valid: true, move: { type: 'loc', x: -1, y: 0 }, actualX: -1, actualY: 0, moveText: `${playerName} passed` };
      }
      if (!canMoveToken(st, playerIndex, req.x, st.roll)) {
        return { valid: false, error: 'That token cannot move with the current roll.' };
      }
      return { valid: true, move: { type: 'loc', x: req.x, y: 0 }, actualX: req.x, actualY: 0, moveText: `${playerName} moved token #${req.x + 1}` };
    },
    applyPreparedMove(s, playerIndex, move) {
      const st = s.customState;
      st.bonus = false;
      if (move.x !== -1) {
        const arr = playerIndex === 0 ? st.p1Tokens : st.p2Tokens;
        const opp = playerIndex === 0 ? st.p2Tokens : st.p1Tokens;
        const oldProg = arr[move.x];
        const newProg = oldProg === -1 ? 0 : oldProg + st.roll;
        arr[move.x] = newProg;

        let captured = false;
        const gSq = toGlobalSquare(playerIndex, newProg);
        if (gSq >= 0 && !SAFE_SQUARES.has(gSq)) {
          for (let ot = 0; ot < TOKENS_PER_PLAYER; ot++) {
            if (toGlobalSquare(1 - playerIndex, opp[ot]) === gSq) {
              opp[ot] = -1;
              captured = true;
            }
          }
        }
        const won = arr.every(p => p === FINISH_PROGRESS);
        st.bonus = (st.roll === 6 || captured || newProg === FINISH_PROGRESS) && !won;
      }

      const gameWon = st.p1Tokens.every(p => p === FINISH_PROGRESS) || st.p2Tokens.every(p => p === FINISH_PROGRESS);
      let keepTurn = false;
      if (!gameWon) {
        st.roll = randInt(6) + 1;
        if (st.bonus) {
          keepTurn = true;
          st.turnIdx = playerIndex;
        } else {
          st.turnIdx = 1 - playerIndex;
        }
      }
      syncLudoGrid(s, st);
      const calcScore = arr => arr.filter(p => p === FINISH_PROGRESS).length * 100 + arr.filter(p => p >= 0).reduce((a, b) => a + b, 0);
      s.p1GamePoints = calcScore(st.p1Tokens);
      s.p2GamePoints = calcScore(st.p2Tokens);
      st._keepTurn = keepTurn;
    },
    shouldKeepTurn(s) {
      return { keepTurn: !!s.customState?._keepTurn };
    },
    getWinners(s) {
      const st = s.customState;
      if (st.p1Tokens.every(p => p === FINISH_PROGRESS)) return [0];
      if (st.p2Tokens.every(p => p === FINISH_PROGRESS)) return [1];
      return [];
    },
    selectAiMove(s, playerIndex, isSmart = true, stance = 'neutral') {
      const st = s.customState;
      const legal = [];
      for (let t = 0; t < TOKENS_PER_PLAYER; t++) {
        if (canMoveToken(st, playerIndex, t, st.roll)) legal.push(t);
      }
      if (legal.length === 0) return { type: 'loc', x: -1, y: 0 };
      if (!isSmart) return { type: 'loc', x: legal[randInt(legal.length)], y: 0 };
      const myTokens = playerIndex === 0 ? st.p1Tokens : st.p2Tokens;
      let best = legal[0], bestScore = -Infinity;
      for (const t of legal) {
        const prog = myTokens[t];
        const nextProg = prog === -1 ? 0 : prog + st.roll;
        let sc = nextProg;
        if (nextProg === FINISH_PROGRESS) sc += 200;
        if (prog === -1) sc += 90;
        if (stance === 'passive' || stance === 'counter') sc += 20;
        if (sc > bestScore) { bestScore = sc; best = t; }
      }
      return { type: 'loc', x: best, y: 0 };
    }
  },
  render(session, ctx) {
    const st = getLudoState(session);
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;
    const pIdx = session.currentTurnIndex;

    const wrap = document.createElement('div');
    wrap.className = 'ludo-wrap';

    const hud = document.createElement('div');
    hud.className = 'bg-hud-bar';
    const p1Done = st.p1Tokens.filter(p => p === FINISH_PROGRESS).length;
    const p2Done = st.p2Tokens.filter(p => p === FINISH_PROGRESS).length;
    hud.innerHTML = `
      <span>🔴 Home: <strong>${p1Done}/4</strong> | 🟡 Home: <strong>${p2Done}/4</strong></span>
      <div class="bg-dice-row">🎲 Roll: <span class="bg-die">${st.roll}</span></div>
    `;
    wrap.appendChild(hud);

    const svgNS = 'http://www.w3.org/2000/svg';
    const svg = document.createElementNS(svgNS, 'svg');
    svg.setAttribute('viewBox', '0 0 15 15');
    svg.classList.add('ludo-svg');

    const addRect = (x, y, w, h, fill, stroke = '#334155', sw = 0.06) => {
      const r = document.createElementNS(svgNS, 'rect');
      r.setAttribute('x', x);
      r.setAttribute('y', y);
      r.setAttribute('width', w);
      r.setAttribute('height', h);
      r.setAttribute('fill', fill);
      r.setAttribute('stroke', stroke);
      r.setAttribute('stroke-width', sw);
      svg.appendChild(r);
    };

    // Yards
    addRect(0, 0, 6, 6, 'rgba(239,68,68,0.22)');
    addRect(9, 9, 6, 6, 'rgba(234,179,8,0.22)');
    addRect(9, 0, 6, 6, 'rgba(59,130,246,0.12)');
    addRect(0, 9, 6, 6, 'rgba(34,197,94,0.12)');
    addRect(6, 6, 3, 3, '#0f172a');

    // Track cells
    TRACK_COORDS.forEach(([x, y], idx) => {
      let fill = '#e2e8f0';
      if (idx === 0) fill = '#fca5a5';
      else if (idx === 26) fill = '#fde047';
      else if (SAFE_SQUARES.has(idx)) fill = '#bae6fd';
      addRect(x, y, 1, 1, fill, '#64748b', 0.05);
    });

    // Home stretches
    for (let i = 1; i <= 6; i++) {
      addRect(i, 7, 1, 1, '#f87171', '#64748b', 0.05);
      addRect(14 - i, 7, 1, 1, '#facc15', '#64748b', 0.05);
    }

    // Tokens
    const drawTokens = (tokens, playerIdx, fill, stroke) => {
      tokens.forEach((prog, tIdx) => {
        const [tx, ty] = getTokenBoardPos(playerIdx, tIdx, prog);
        const cx = tx + 0.5 + (tIdx % 2 === 0 ? -0.1 : 0.1);
        const cy = ty + 0.5 + (tIdx < 2 ? -0.1 : 0.1);
        const c = document.createElementNS(svgNS, 'circle');
        c.setAttribute('cx', cx);
        c.setAttribute('cy', cy);
        c.setAttribute('r', '0.32');
        c.setAttribute('fill', fill);
        c.setAttribute('stroke', stroke);
        c.setAttribute('stroke-width', '0.08');
        if (canPlay && playerIdx === pIdx && canMoveToken(st, pIdx, tIdx, st.roll)) {
          c.style.cursor = 'pointer';
          c.addEventListener('click', () => ctx.submitMove(tIdx, 0));
        }
        svg.appendChild(c);

        const txt = document.createElementNS(svgNS, 'text');
        txt.setAttribute('x', cx);
        txt.setAttribute('y', cy + 0.12);
        txt.setAttribute('text-anchor', 'middle');
        txt.setAttribute('font-size', '0.35');
        txt.setAttribute('font-weight', 'bold');
        txt.setAttribute('fill', '#0f172a');
        txt.setAttribute('pointer-events', 'none');
        txt.textContent = String(tIdx + 1);
        svg.appendChild(txt);
      });
    };

    drawTokens(st.p1Tokens, 0, '#ef4444', '#ffffff');
    drawTokens(st.p2Tokens, 1, '#eab308', '#ffffff');

    wrap.appendChild(svg);

    // Token action buttons
    const controls = document.createElement('div');
    controls.className = 'ludo-controls';
    let anyLegal = false;
    for (let t = 0; t < TOKENS_PER_PLAYER; t++) {
      const legal = canPlay && canMoveToken(st, pIdx, t, st.roll);
      if (legal) anyLegal = true;
      const prog = (pIdx === 0 ? st.p1Tokens : st.p2Tokens)[t];
      const label = prog === -1 ? 'Yard' : (prog === FINISH_PROGRESS ? 'Home' : `${prog}/57`);
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'ludo-token-btn' + (legal ? ' can-move' : '');
      btn.textContent = `#${t + 1} (${label})`;
      btn.disabled = !legal;
      btn.addEventListener('click', () => {
        if (legal) ctx.submitMove(t, 0);
      });
      controls.appendChild(btn);
    }

    if (canPlay && !anyLegal) {
      const passBtn = document.createElement('button');
      passBtn.type = 'button';
      passBtn.className = 'ludo-token-btn can-move';
      passBtn.textContent = '⏭ No Legal Move (Pass)';
      passBtn.addEventListener('click', () => ctx.submitMove(-1, 0));
      controls.appendChild(passBtn);
    }

    wrap.appendChild(controls);
    ctx.boardContainer.appendChild(wrap);
  }
};
