import { randInt } from './shared.js';

const GRID_SIZE = 10;
const SHIP_LENGTHS = [5, 4, 3, 3, 2];
const TOTAL_SHIP_CELLS = 17;

function placeFleet() {
  const arr = new Array(100).fill(0);
  for (const len of SHIP_LENGTHS) {
    for (let a = 0; a < 200; a++) {
      const horiz = randInt(2) === 0;
      const x = randInt(horiz ? GRID_SIZE - len + 1 : GRID_SIZE);
      const y = randInt(horiz ? GRID_SIZE : GRID_SIZE - len + 1);
      let ok = true;
      for (let i = 0; i < len; i++) {
        const cx = horiz ? x + i : x;
        const cy = horiz ? y : y + i;
        if (arr[cy * GRID_SIZE + cx] !== 0) { ok = false; break; }
      }
      if (!ok) continue;
      for (let i = 0; i < len; i++) {
        const cx = horiz ? x + i : x;
        const cy = horiz ? y : y + i;
        arr[cy * GRID_SIZE + cx] = 1;
      }
      break;
    }
  }
  return arr;
}

function fmtCell(v, showShip) {
  if (v === 3) return 'X';
  if (v === 2) return 'O';
  if (v === 1 && showShip) return 'S';
  return '~';
}

export default {
  meta: {
    id: 'battleship',
    name: 'Battleship',
    shortName: 'Battleship',
    icon: '🚢',
    category: 'deduction',
    categoryLabel: 'Deduction',
    categoryIcon: '🔍',
    packId: 'deduction',
    packName: 'Deduction Pack',
    isBuiltIn: false,
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    isScoredGame: true,
    defaultWidth: 20,
    defaultHeight: 10,
    aliases: [],
    variants: [
      { id: 'standard', icon: '🚢', label: 'Standard 10×10', desc: 'Classic 5-ship fleet (5, 4, 3, 3, 2) with hidden opponent ships.' }
    ],
    rules: '🚢 BATTLESHIP:\nFire shots at the opponent\'s 10×10 ocean grid to sink all 5 hidden ships!'
  },
  engine: {
    normalizeConfig() {
      return { variant: 'standard', width: 20, height: 10 };
    },
    initializeBoard(s) {
      s.customState = { fleets: [placeFleet(), placeFleet()], hits: [0, 0] };
      const showP1Fleet = s.mode === 'vs-ai';
      for (let y = 0; y < 10; y++) {
        for (let x = 0; x < 10; x++) {
          s.grid[y][x] = fmtCell(s.customState.fleets[0][y * 10 + x], showP1Fleet);
          s.grid[y][10 + x] = '~';
        }
      }
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      if (s.customState.hits[0] >= TOTAL_SHIP_CELLS || s.customState.hits[1] >= TOTAL_SHIP_CELLS) {
        return { valid: false, error: 'Game is already over.' };
      }
      if (req.x < 0 || req.x >= 10 || req.y < 0 || req.y >= 10) return { valid: false, error: 'Out of bounds.' };
      const opp = 1 - playerIndex;
      const v = s.customState.fleets[opp][req.y * 10 + req.x];
      if (v !== 0 && v !== 1) return { valid: false, error: 'Already fired there.' };
      const willHit = v === 1;
      return {
        valid: true,
        move: { type: 'loc', x: req.x, y: req.y },
        actualX: req.x,
        actualY: req.y,
        moveText: `${playerName} fired at (${req.x + 1}, ${req.y + 1}) — ${willHit ? 'HIT!' : 'Miss'}`
      };
    },
    applyPreparedMove(s, playerIndex, move) {
      const opp = 1 - playerIndex;
      const idx = move.y * 10 + move.x;
      const hit = s.customState.fleets[opp][idx] === 1;
      s.customState.fleets[opp][idx] = hit ? 3 : 2;
      if (hit) s.customState.hits[playerIndex]++;
      s.p1GamePoints = s.customState.hits[0] * 10;
      s.p2GamePoints = s.customState.hits[1] * 10;
      const showP1Fleet = s.mode === 'vs-ai';
      for (let y = 0; y < 10; y++) {
        for (let x = 0; x < 10; x++) {
          s.grid[y][x] = fmtCell(s.customState.fleets[0][y * 10 + x], showP1Fleet);
          s.grid[y][10 + x] = fmtCell(s.customState.fleets[1][y * 10 + x], false);
        }
      }
    },
    getWinners(s) {
      if (s.customState.hits[0] >= TOTAL_SHIP_CELLS) return [0];
      if (s.customState.hits[1] >= TOTAL_SHIP_CELLS) return [1];
      return [];
    },
    selectAiMove(s, playerIndex) {
      const opp = 1 - playerIndex;
      const legal = [];
      for (let y = 0; y < 10; y++)
        for (let x = 0; x < 10; x++) {
          const v = s.customState.fleets[opp][y * 10 + x];
          if (v === 0 || v === 1) legal.push({ x, y });
        }
      if (legal.length === 0) return null;
      return { type: 'loc', ...legal[randInt(legal.length)] };
    }
  },
  render(session, ctx) {
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;
    const pIdx = session.currentTurnIndex;

    const wrap = document.createElement('div');
    wrap.className = 'bs-wrap';

    const fleets = document.createElement('div');
    fleets.className = 'bs-fleets';

    for (let side = 0; side < 2; side++) {
      const panel = document.createElement('div');
      panel.className = 'bs-panel';
      const isTarget = canPlay && side !== pIdx;
      const title = document.createElement('div');
      const ownerName = ctx.escapeHtml(side === 0 ? session.player1Name : session.player2Name);
      title.innerHTML = `<strong>${ownerName}'s Waters</strong>${isTarget ? ' 🎯' : ''}`;
      panel.appendChild(title);

      const grid = document.createElement('div');
      grid.className = 'bs-grid';
      for (let y = 0; y < 10; y++) {
        for (let x = 0; x < 10; x++) {
          const val = session.grid?.[y]?.[side * 10 + x] || '~';
          const btn = document.createElement('button');
          btn.type = 'button';
          btn.className = 'bs-cell' + (val === 'S' ? ' ship' : val === 'X' ? ' hit' : val === 'O' ? ' miss' : '');
          btn.textContent = val === 'X' ? '💥' : val === 'O' ? '•' : val === 'S' ? '🚢' : '';
          btn.disabled = !isTarget || val === 'X' || val === 'O';
          btn.addEventListener('click', () => {
            if (isTarget) ctx.submitMove(x, y);
          });
          grid.appendChild(btn);
        }
      }
      panel.appendChild(grid);
      fleets.appendChild(panel);
    }

    wrap.appendChild(fleets);
    ctx.boardContainer.appendChild(wrap);
  }
};
