import { randInt, shuffleArray } from './shared.js';

function parseTile(t) {
  const [a, b] = t.split('-').map(Number);
  return [a, b];
}

function canPlayOnEnd(st, tile, end) {
  if (st.chain.length === 0) return true;
  const [a, b] = parseTile(tile);
  const target = end === 0 ? st.leftEnd : st.rightEnd;
  return a === target || b === target;
}

function getDomState(s) {
  if (s.customState && Array.isArray(s.customState.chain)) return s.customState;
  const ex = s.extraState || {};
  return {
    chain: ex.chain ? JSON.parse(ex.chain) : [],
    leftEnd: Number(ex.leftEnd ?? -1),
    rightEnd: Number(ex.rightEnd ?? -1),
    p1Count: Number(ex.p1Count ?? 0),
    p2Count: Number(ex.p2Count ?? 0),
    hand: s.currentPlayerRack || s.player1Rack || s.player2Rack || []
  };
}

export default {
  meta: {
    id: 'dominoes',
    name: 'Dominoes',
    shortName: 'Dominoes',
    icon: '🁣',
    category: 'territory',
    categoryLabel: 'Territory & Tile',
    categoryIcon: '🗺️',
    packId: 'territory-tile',
    packName: 'Territory & Tile Pack',
    isBuiltIn: false,
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    isScoredGame: true,
    defaultWidth: 28,
    defaultHeight: 1,
    aliases: [],
    variants: [
      { id: 'standard', icon: '🁣', label: 'Draw Dominoes', desc: 'Double-6 set; match pips on either end or draw from the boneyard.' }
    ],
    rules: '🁣 DOMINOES:\nMatch tile pips to either open end of the chain. First player to empty their hand wins!'
  },
  engine: {
    normalizeConfig() {
      return { variant: 'standard', width: 28, height: 1 };
    },
    initializeBoard(s) {
      const tiles = [];
      for (let a = 0; a <= 6; a++)
        for (let b = a; b <= 6; b++) tiles.push(`${a}-${b}`);
      shuffleArray(tiles);
      s.customState = {
        hands: [tiles.slice(0, 7), tiles.slice(7, 14)],
        boneyard: tiles.slice(14),
        chain: [],
        leftEnd: -1,
        rightEnd: -1,
        passes: 0
      };
      s.tileBagCount = s.customState.boneyard.length;
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const st = s.customState;
      const hand = st.hands[playerIndex];
      if (req.isPass || req.x === -1) {
        if (hand.some(t => canPlayOnEnd(st, t, 0) || canPlayOnEnd(st, t, 1))) {
          return { valid: false, error: 'You have a playable domino!' };
        }
        return { valid: true, move: { type: 'loc', x: -1, y: 0 }, actualX: -1, actualY: 0, moveText: `${playerName} drew / passed` };
      }
      if (req.x < 0 || req.x >= hand.length || (req.y !== 0 && req.y !== 1)) {
        return { valid: false, error: 'Invalid domino selection.' };
      }
      if (!canPlayOnEnd(st, hand[req.x], req.y)) {
        return { valid: false, error: 'Tile pips do not match that end.' };
      }
      return { valid: true, move: { type: 'loc', x: req.x, y: req.y }, actualX: req.x, actualY: req.y, moveText: `${playerName} played [${hand[req.x]}]` };
    },
    applyPreparedMove(s, playerIndex, move) {
      const st = s.customState;
      const hand = st.hands[playerIndex];
      if (move.x === -1) {
        if (st.boneyard.length > 0) {
          hand.push(st.boneyard.pop());
          st.passes = 0;
        } else {
          st.passes++;
        }
      } else {
        const [tile] = hand.splice(move.x, 1);
        const [a, b] = parseTile(tile);
        if (st.chain.length === 0) {
          st.chain.push(tile);
          st.leftEnd = a;
          st.rightEnd = b;
        } else if (move.y === 0) {
          if (b === st.leftEnd) { st.chain.unshift(`${a}-${b}`); st.leftEnd = a; }
          else { st.chain.unshift(`${b}-${a}`); st.leftEnd = b; }
        } else {
          if (a === st.rightEnd) { st.chain.push(`${a}-${b}`); st.rightEnd = b; }
          else { st.chain.push(`${b}-${a}`); st.rightEnd = a; }
        }
        st.passes = 0;
      }
      s.tileBagCount = st.boneyard.length;
      const sumPips = h => h.reduce((acc, t) => { const [a, b] = parseTile(t); return acc + a + b; }, 0);
      s.p1GamePoints = st.hands[0].length === 0 ? sumPips(st.hands[1]) : Math.max(0, 50 - sumPips(st.hands[0]));
      s.p2GamePoints = st.hands[1].length === 0 ? sumPips(st.hands[0]) : Math.max(0, 50 - sumPips(st.hands[1]));
      for (let x = 0; x < 28; x++) s.grid[0][x] = st.chain[x] || ' ';
    },
    getViewState(s) {
      const st = s.customState;
      if (!st) return {};
      return {
        tileBagCount: st.boneyard.length,
        extraState: {
          chain: JSON.stringify(st.chain),
          leftEnd: String(st.leftEnd),
          rightEnd: String(st.rightEnd),
          p1Count: String(st.hands[0].length),
          p2Count: String(st.hands[1].length)
        }
      };
    },
    getWinners(s) {
      const st = s.customState;
      if (st.hands[0].length === 0) return [0];
      if (st.hands[1].length === 0) return [1];
      if (st.passes >= 2) {
        const sum = h => h.reduce((acc, t) => { const [a, b] = parseTile(t); return acc + a + b; }, 0);
        const p1 = sum(st.hands[0]);
        const p2 = sum(st.hands[1]);
        if (p1 < p2) return [0];
        if (p2 < p1) return [1];
        return [0, 1];
      }
      return [];
    },
    selectAiMove(s, playerIndex, isSmart = true) {
      const st = s.customState;
      const hand = st.hands[playerIndex];
      const legal = [];
      hand.forEach((t, i) => {
        if (st.chain.length === 0) legal.push({ x: i, y: 0 });
        else {
          if (canPlayOnEnd(st, t, 0)) legal.push({ x: i, y: 0 });
          if (st.leftEnd !== st.rightEnd && canPlayOnEnd(st, t, 1)) legal.push({ x: i, y: 1 });
        }
      });
      if (legal.length === 0) return { type: 'loc', x: -1, y: 0 };
      if (!isSmart) return { type: 'loc', ...legal[randInt(legal.length)] };
      let best = legal[0], bestPips = -1;
      for (const mv of legal) {
        const [a, b] = hand[mv.x].split('-').map(Number);
        if (a + b > bestPips) { bestPips = a + b; best = mv; }
      }
      return { type: 'loc', ...best };
    }
  },
  render(session, ctx) {
    const st = getDomState(session);
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;
    const pIdx = session.currentTurnIndex;
    const hand = session.customState ? session.customState.hands[pIdx] : st.hand;

    const wrap = document.createElement('div');
    wrap.className = 'dom-wrap';

    const info = document.createElement('div');
    info.className = 'dom-hud-bar';
    info.innerHTML = `<span>Boneyard: <strong>${session.tileBagCount ?? 0}</strong></span>` +
      (st.chain.length > 0 ? `<span>Ends: <strong>${st.leftEnd}</strong> … <strong>${st.rightEnd}</strong></span>` : '<span>Play any domino to start</span>');
    wrap.appendChild(info);

    const chainEl = document.createElement('div');
    chainEl.className = 'dom-chain';
    if (st.chain.length === 0) {
      chainEl.textContent = 'Board is empty';
    } else {
      st.chain.forEach(t => {
        const el = document.createElement('div');
        el.className = 'dom-tile';
        el.textContent = t.replace('-', ' | ');
        chainEl.appendChild(el);
      });
    }
    wrap.appendChild(chainEl);

    const handEl = document.createElement('div');
    handEl.className = 'dom-hand';
    let anyPlayable = false;

    (hand || []).forEach((tile, idx) => {
      const canLeft = canPlayOnEnd(st, tile, 0);
      const canRight = st.chain.length > 0 && st.leftEnd !== st.rightEnd && canPlayOnEnd(st, tile, 1);
      if (canLeft || canRight) anyPlayable = true;

      if (canLeft && canRight) {
        const bL = document.createElement('button');
        bL.type = 'button';
        bL.className = 'dom-tile dom-tile-btn';
        bL.textContent = `⬅ ${tile.replace('-', '|')}`;
        bL.disabled = !canPlay;
        bL.addEventListener('click', () => { if (canPlay) ctx.submitMove(idx, 0); });
        handEl.appendChild(bL);

        const bR = document.createElement('button');
        bR.type = 'button';
        bR.className = 'dom-tile dom-tile-btn';
        bR.textContent = `${tile.replace('-', '|')} ➡`;
        bR.disabled = !canPlay;
        bR.addEventListener('click', () => { if (canPlay) ctx.submitMove(idx, 1); });
        handEl.appendChild(bR);
      } else {
        const end = canRight ? 1 : 0;
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'dom-tile dom-tile-btn';
        btn.textContent = tile.replace('-', ' | ');
        btn.disabled = !canPlay || (!canLeft && !canRight);
        btn.addEventListener('click', () => { if (canPlay && (canLeft || canRight)) ctx.submitMove(idx, end); });
        handEl.appendChild(btn);
      }
    });

    if (canPlay && !anyPlayable) {
      const drawBtn = document.createElement('button');
      drawBtn.type = 'button';
      drawBtn.className = 'btn btn-primary btn-sm';
      drawBtn.textContent = (session.tileBagCount ?? 0) > 0 ? '🎲 Draw from Boneyard' : '⏭ Pass';
      drawBtn.addEventListener('click', () => ctx.submitMove(-1, 0, { isPass: true }));
      handEl.appendChild(drawBtn);
    }

    wrap.appendChild(handEl);
    ctx.boardContainer.appendChild(wrap);
  }
};
