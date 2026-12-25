import { createSeededRng, getDailySeedInt } from './shared.js';

const TILE_INFO = {
  WE: { main: '東', sub: 'E', cls: 'mj-wind' },
  WS: { main: '南', sub: 'S', cls: 'mj-wind' },
  WW: { main: '西', sub: 'W', cls: 'mj-wind' },
  WN: { main: '北', sub: 'N', cls: 'mj-wind' },
  DR: { main: '中', sub: 'Red', cls: 'mj-red' },
  DG: { main: '發', sub: 'Grn', cls: 'mj-green' },
  DW: { main: '白', sub: 'Wht', cls: 'mj-blue' },
  FL1: { main: '🌸', sub: 'Flw', cls: 'mj-flower' },
  FL2: { main: '🌺', sub: 'Flw', cls: 'mj-flower' },
  FL3: { main: '🌻', sub: 'Flw', cls: 'mj-flower' },
  FL4: { main: '🌷', sub: 'Flw', cls: 'mj-flower' },
  SN1: { main: '🌱', sub: 'Spr', cls: 'mj-season' },
  SN2: { main: '☀️', sub: 'Sum', cls: 'mj-season' },
  SN3: { main: '🍂', sub: 'Aut', cls: 'mj-season' },
  SN4: { main: '❄️', sub: 'Win', cls: 'mj-season' }
};

function getTileDisplay(face) {
  if (TILE_INFO[face]) return TILE_INFO[face];
  const suit = face[0];
  const num = face.slice(1);
  if (suit === 'B') return { main: `🎋${num}`, sub: 'Bam', cls: 'mj-green' };
  if (suit === 'C') return { main: `${num}萬`, sub: 'Chr', cls: 'mj-red' };
  if (suit === 'D') return { main: `●${num}`, sub: 'Dot', cls: 'mj-blue' };
  return { main: face, sub: '', cls: '' };
}

function getMahjongState(s) {
  if (s.customState && Array.isArray(s.customState.tiles)) return s.customState;
  if (s.extraState && s.extraState.tiles) {
    const raw = JSON.parse(s.extraState.tiles);
    return {
      tiles: raw.map(t => ({
        id: t.Id ?? t.id,
        hx: t.Hx ?? t.hx,
        hy: t.Hy ?? t.hy,
        z: t.Z ?? t.z,
        face: t.Face ?? t.face,
        removed: t.Removed ?? t.removed
      })),
      score: Number(s.extraState.score || 0),
      shuffles: Number(s.extraState.shuffles || 0),
      layout: s.extraState.layout || 'turtle'
    };
  }
  return { tiles: [], score: 0, shuffles: 0, layout: 'turtle' };
}

function buildMiniPositions() {
  const pos = [];
  for (let r = 0; r < 6; r++) for (let c = 0; c < 6; c++) pos.push({ hx: c * 2, hy: r * 2, z: 0 });
  for (let r = 1; r < 5; r++) for (let c = 1; c < 5; c++) pos.push({ hx: c * 2, hy: r * 2, z: 1 });
  for (let r = 1; r < 5; r++) for (let c = 0; c < 3; c++) pos.push({ hx: 3 + c * 2, hy: r * 2, z: 2 });
  for (let r = 1; r < 5; r++) for (let c = 0; c < 2; c++) pos.push({ hx: 4 + c * 2, hy: r * 2, z: 3 });
  return pos;
}

function buildTurtlePositions() {
  const pos = [];
  const rowLens = [12, 8, 10, 12, 12, 10, 8, 12];
  for (let r = 0; r < 8; r++) {
    const len = rowLens[r];
    const startC = (12 - len) / 2;
    for (let i = 0; i < len; i++) pos.push({ hx: (startC + i + 1) * 2, hy: r * 2, z: 0 });
  }
  pos.push({ hx: 0, hy: 7, z: 0 });
  pos.push({ hx: 26, hy: 7, z: 0 });
  pos.push({ hx: 28, hy: 7, z: 0 });
  for (let r = 1; r <= 6; r++) for (let c = 4; c <= 9; c++) pos.push({ hx: c * 2, hy: r * 2, z: 1 });
  for (let r = 2; r <= 5; r++) for (let c = 5; c <= 8; c++) pos.push({ hx: c * 2, hy: r * 2, z: 2 });
  for (let r = 3; r <= 4; r++) for (let c = 6; c <= 7; c++) pos.push({ hx: c * 2, hy: r * 2, z: 3 });
  pos.push({ hx: 13, hy: 7, z: 4 });
  return pos;
}

function buildFacePairs(count) {
  const faces = [];
  if (count === 72) {
    const pool = ['B1', 'B2', 'B3', 'B4', 'B5', 'B6', 'C1', 'C2', 'C3', 'C4', 'C5', 'C6', 'D1', 'D2', 'D3', 'D4', 'DR', 'DG'];
    for (const f of pool) for (let k = 0; k < 4; k++) faces.push(f);
    return faces;
  }
  for (let n = 1; n <= 9; n++) {
    for (let k = 0; k < 4; k++) { faces.push(`B${n}`); faces.push(`C${n}`); faces.push(`D${n}`); }
  }
  for (const w of ['WE', 'WS', 'WW', 'WN', 'DR', 'DG', 'DW']) {
    for (let k = 0; k < 4; k++) faces.push(w);
  }
  faces.push('FL1', 'FL2', 'FL3', 'FL4', 'SN1', 'SN2', 'SN3', 'SN4');
  return faces;
}

function isFreeInSet(tile, active) {
  let blockedLeft = false;
  let blockedRight = false;
  for (const other of active) {
    if (other.id === tile.id) continue;
    if (other.z === tile.z + 1 && Math.abs(other.hx - tile.hx) < 2 && Math.abs(other.hy - tile.hy) < 2) return false;
    if (other.z === tile.z && Math.abs(other.hy - tile.hy) < 2) {
      if (other.hx === tile.hx - 2) blockedLeft = true;
      if (other.hx === tile.hx + 2) blockedRight = true;
    }
  }
  return !(blockedLeft && blockedRight);
}

function facesMatch(f1, f2) {
  if (!f1 || !f2) return false;
  if (f1 === f2) return true;
  if (f1.startsWith('FL') && f2.startsWith('FL')) return true;
  if (f1.startsWith('SN') && f2.startsWith('SN')) return true;
  return false;
}

export default {
  meta: {
    id: 'mahjong',
    name: 'Mahjong Solitaire',
    shortName: 'Mahjong',
    icon: '🀄',
    category: 'puzzles',
    categoryLabel: 'Word & Puzzles',
    categoryIcon: '🧩',
    packId: 'classic-puzzles',
    packName: 'Classic Puzzles & Board Pack',
    isBuiltIn: false,
    supportsDaily: true,
    supportsSolo: true,
    supportsHeadToHead: false,
    supportsAiVsAi: false,
    isScoredGame: true,
    defaultWidth: 12,
    defaultHeight: 12,
    aliases: [],
    variants: [
      { id: 'turtle', icon: '🐢', label: 'Classic Turtle (144)', desc: 'Traditional 5-layer 144-tile Mahjong Solitaire pyramid.' },
      { id: 'mini', icon: '🔺', label: 'Quick Pyramid (72)', desc: 'Compact 72-tile 4-layer pyramid for faster games.' }
    ],
    rules: '🀄 MAHJONG SOLITAIRE:\nMatch identical free tiles (open on top and at least one side) to clear the board. Flowers and Seasons match within their group.'
  },
  engine: {
    normalizeConfig({ variant }) {
      const layout = variant === 'mini' ? 'mini' : 'turtle';
      return { variant: layout, width: 12, height: layout === 'mini' ? 6 : 12 };
    },
    initializeBoard(s) {
      const layout = s.variant === 'mini' ? 'mini' : 'turtle';
      const positions = layout === 'mini' ? buildMiniPositions() : buildTurtlePositions();
      const faces = buildFacePairs(positions.length);
      const rng = s.mode === 'daily' ? createSeededRng(getDailySeedInt(new Date(), layout === 'mini' ? 211 : 212)) : Math.random;

      const pairs = [];
      for (let i = 0; i + 1 < faces.length; i += 2) pairs.push([faces[i], faces[i + 1]]);
      for (let i = pairs.length - 1; i > 0; i--) {
        const j = Math.floor(rng() * (i + 1));
        [pairs[i], pairs[j]] = [pairs[j], pairs[i]];
      }

      const tiles = positions.map((p, id) => ({ id, hx: p.hx, hy: p.hy, z: p.z, face: '', removed: false }));
      const remaining = [...tiles];
      let pairIdx = 0;
      while (remaining.length >= 2 && pairIdx < pairs.length) {
        let free = remaining.filter(t => isFreeInSet(t, remaining));
        if (free.length < 2) free = remaining;
        const aIdx = Math.floor(rng() * free.length);
        const t1 = free[aIdx];
        let bIdx = Math.floor(rng() * (free.length - 1));
        if (bIdx >= aIdx) bIdx++;
        const t2 = free[bIdx];
        t1.face = pairs[pairIdx][0];
        t2.face = pairs[pairIdx][1];
        pairIdx++;
        remaining.splice(remaining.indexOf(t1), 1);
        remaining.splice(remaining.indexOf(t2), 1);
      }

      s.customState = { tiles, score: 0, shuffles: 0, layout };
      s.p1GamePoints = 0;
      for (let y = 0; y < s.height; y++) {
        for (let x = 0; x < s.width; x++) {
          const idx = y * s.width + x;
          s.grid[y][x] = idx < tiles.length ? tiles[idx].face : ' ';
        }
      }
    },
    validateSpecialMove(s, _playerIndex, req, playerName = 'Player') {
      const st = s.customState;
      const active = st.tiles.filter(t => !t.removed);
      if (req.toX == null) {
        if (active.length < 2) return { valid: false, error: 'No tiles left to shuffle.' };
        return { valid: true, move: { type: 'loc', x: 0, y: 0 }, actualX: 0, actualY: 0, moveText: `${playerName} shuffled remaining tiles` };
      }
      const id1 = req.x;
      const id2 = req.toX;
      if (id1 === id2 || id1 < 0 || id1 >= st.tiles.length || id2 < 0 || id2 >= st.tiles.length) {
        return { valid: false, error: 'Select two different tiles.' };
      }
      const t1 = st.tiles[id1];
      const t2 = st.tiles[id2];
      if (t1.removed || t2.removed || !isFreeInSet(t1, active) || !isFreeInSet(t2, active)) {
        return { valid: false, error: 'Both tiles must be free (open on top and left or right).' };
      }
      if (!facesMatch(t1.face, t2.face)) {
        return { valid: false, error: 'Tiles do not match.' };
      }
      return { valid: true, move: { type: 'piece', fromX: id1, fromY: 0, toX: id2, toY: 0 }, actualX: id2, actualY: 0, moveText: `${playerName} matched ${t1.face}` };
    },
    applyPreparedMove(s, _playerIndex, move) {
      const st = s.customState;
      if (move.type === 'loc') {
        const active = st.tiles.filter(t => !t.removed);
        const faces = active.map(t => t.face);
        for (let i = faces.length - 1; i > 0; i--) {
          const j = Math.floor(Math.random() * (i + 1));
          [faces[i], faces[j]] = [faces[j], faces[i]];
        }
        active.forEach((t, i) => { t.face = faces[i]; });
        st.shuffles += 1;
        st.score = Math.max(0, st.score - 20);
      } else {
        st.tiles[move.fromX].removed = true;
        st.tiles[move.toX].removed = true;
        st.score += 20;
      }
      s.p1GamePoints = st.score;
      for (let y = 0; y < s.height; y++) {
        for (let x = 0; x < s.width; x++) {
          const idx = y * s.width + x;
          s.grid[y][x] = idx < st.tiles.length && !st.tiles[idx].removed ? st.tiles[idx].face : ' ';
        }
      }
    },
    getWinners(s) {
      return s.customState.tiles.every(t => t.removed) ? [0] : [];
    },
    getHint(s, _playerIndex, stance) {
      const st = s.customState;
      const active = st.tiles.filter(t => !t.removed);
      const free = active.filter(t => isFreeInSet(t, active));
      for (let i = 0; i < free.length; i++) {
        for (let j = i + 1; j < free.length; j++) {
          if (facesMatch(free[i].face, free[j].face)) {
            return { x: free[i].id, y: 0, toX: free[j].id, toY: 0, hintType: 'solve', reason: `Match the two free ${free[i].face} tiles.`, stance: stance || 'neutral' };
          }
        }
      }
      if (active.length >= 2) {
        return { x: 0, y: 0, hintType: 'solve', reason: 'No free pairs left—shuffle remaining tiles.', stance: stance || 'neutral' };
      }
      return null;
    }
  },
  render(session, ctx) {
    const st = getMahjongState(session);
    const canPlay = session.status === 'InProgress' && !ctx.isSpectator && ctx.replayIndex === null;
    const active = st.tiles.filter(t => !t.removed);
    const freeSet = new Set(active.filter(t => isFreeInSet(t, active)).map(t => t.id));
    const selId = ctx.mahjongSelection ?? null;

    // Count available matching pairs among free tiles
    let freePairs = 0;
    const freeList = active.filter(t => freeSet.has(t.id));
    for (let i = 0; i < freeList.length; i++) {
      for (let j = i + 1; j < freeList.length; j++) {
        if (facesMatch(freeList[i].face, freeList[j].face)) freePairs++;
      }
    }

    const wrap = document.createElement('div');
    wrap.className = 'mj-wrap';

    const hud = document.createElement('div');
    hud.className = 'mj-hud';
    hud.innerHTML = `<span>Tiles: <b>${active.length}</b></span><span>Free Pairs: <b>${freePairs}</b></span>`;
    const shuffleBtn = document.createElement('button');
    shuffleBtn.type = 'button';
    shuffleBtn.className = 'btn btn-secondary mj-shuffle-btn';
    shuffleBtn.textContent = '🔀 Shuffle (-20)';
    shuffleBtn.disabled = !canPlay || active.length < 2;
    shuffleBtn.addEventListener('click', () => {
      if (!canPlay) return;
      ctx.mahjongSelection = null;
      ctx.submitMove(0, 0);
    });
    hud.appendChild(shuffleBtn);
    wrap.appendChild(hud);

    const isMini = st.layout === 'mini';
    const maxHx = isMini ? 12 : 30;
    const maxHy = isMini ? 12 : 16;

    const boardEl = document.createElement('div');
    boardEl.className = `mj-board ${isMini ? 'mj-mini' : 'mj-turtle'}`;
    boardEl.style.aspectRatio = `${maxHx} / ${maxHy * 1.28}`;

    const stageEl = document.createElement('div');
    stageEl.className = 'mj-stage';

    // Sort by Z, then Hy, then Hx so upper/lower-right tiles paint cleanly on top
    const ordered = [...active].sort((a, b) => (a.z - b.z) || (a.hy - b.hy) || (a.hx - b.hx));
    for (const tile of ordered) {
      const free = freeSet.has(tile.id);
      const disp = getTileDisplay(tile.face);
      const el = document.createElement('button');
      el.type = 'button';
      el.className = `mj-tile ${disp.cls}` + (free ? ' free' : ' blocked') + (selId === tile.id ? ' selected' : '');
      const zShiftX = tile.z * -0.4;
      const zShiftY = tile.z * -0.55;
      el.style.left = `calc(${(tile.hx / maxHx) * 100}% + ${zShiftX}%)`;
      el.style.top = `calc(${(tile.hy / maxHy) * 100}% + ${zShiftY}%)`;
      el.style.width = `${(2 / maxHx) * 95}%`;
      el.style.height = `${(2 / maxHy) * 95}%`;
      el.style.zIndex = String(tile.z * 100 + tile.hy * 2 + tile.hx);
      el.innerHTML = `<span class="mj-main">${disp.main}</span><span class="mj-sub">${disp.sub}</span>`;

      el.addEventListener('click', () => {
        if (!canPlay || !free) return;
        if (selId === null) {
          ctx.mahjongSelection = tile.id;
          ctx.renderBoard(session);
        } else if (selId === tile.id) {
          ctx.mahjongSelection = null;
          ctx.renderBoard(session);
        } else {
          const prev = st.tiles[selId];
          if (prev && facesMatch(prev.face, tile.face)) {
            ctx.mahjongSelection = null;
            ctx.submitMove(selId, 0, { toX: tile.id, toY: 0 });
          } else {
            ctx.mahjongSelection = tile.id;
            ctx.renderBoard(session);
          }
        }
      });
      stageEl.appendChild(el);
    }

    boardEl.appendChild(stageEl);
    wrap.appendChild(boardEl);
    ctx.boardContainer.appendChild(wrap);
  }
};
