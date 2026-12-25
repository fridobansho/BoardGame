import { randInt } from './shared.js';

function isEdge(x, y, w, h) {
  if (x < 0 || x >= w || y < 0 || y >= h) return false;
  return (x % 2 === 1 && y % 2 === 0) || (x % 2 === 0 && y % 2 === 1);
}

export default {
  meta: {
    id: 'dotsandboxes',
    name: 'Dots & Boxes',
    shortName: 'Dots & Boxes',
    icon: '🟦',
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
    defaultWidth: 7,
    defaultHeight: 7,
    aliases: ['dots'],
    variants: [
      { id: 'standard', icon: '🟦', label: 'Standard', desc: 'Connect dots to claim boxes; completing a box grants an extra turn.' }
    ],
    gridOptions: [
      { label: '3×3 Boxes', width: 7, height: 7 },
      { label: '4×4 Boxes', width: 9, height: 9 },
      { label: '5×5 Boxes', width: 11, height: 11 }
    ],
    rules: '🟦 DOTS & BOXES:\nDraw lines between dots. Complete the 4th side of a box to claim it and earn an extra turn!'
  },
  engine: {
    normalizeConfig({ customWidth }) {
      const size = (customWidth === 7 || customWidth === 9 || customWidth === 11) ? customWidth : 7;
      return { variant: 'standard', width: size, height: size };
    },
    initializeBoard(s) {
      for (let y = 0; y < s.height; y++)
        for (let x = 0; x < s.width; x++)
          s.grid[y][x] = (x % 2 === 0 && y % 2 === 0) ? '•' : ' ';
      s.customState = { scores: [0, 0] };
    },
    isValidLoc(s, x, y) {
      if (!isEdge(x, y, s.width, s.height)) return { valid: false };
      return { valid: s.grid[y][x] === ' ', actualY: y };
    },
    applyPreparedMove(s, playerIndex, move) {
      s.grid[move.y][move.x] = move.y % 2 === 0 ? '-' : '|';
      let claimed = 0;
      for (const [dx, dy] of [[0, -1], [0, 1], [-1, 0], [1, 0]]) {
        const bx = move.x + dx;
        const by = move.y + dy;
        if (bx % 2 === 1 && by % 2 === 1 && bx > 0 && bx < s.width - 1 && by > 0 && by < s.height - 1) {
          if (s.grid[by][bx] === ' ' &&
              s.grid[by - 1][bx] !== ' ' && s.grid[by + 1][bx] !== ' ' &&
              s.grid[by][bx - 1] !== ' ' && s.grid[by][bx + 1] !== ' ') {
            s.grid[by][bx] = playerIndex === 0 ? '1' : '2';
            s.customState.scores[playerIndex]++;
            claimed++;
          }
        }
      }
      s.p1GamePoints = s.customState.scores[0];
      s.p2GamePoints = s.customState.scores[1];
      let anyLeft = false;
      for (let y = 0; y < s.height; y++)
        for (let x = 0; x < s.width; x++)
          if (isEdge(x, y, s.width, s.height) && s.grid[y][x] === ' ') anyLeft = true;
      s.customState._keepTurn = claimed > 0 && anyLeft;
    },
    shouldKeepTurn(s) {
      return { keepTurn: !!s.customState?._keepTurn };
    },
    getWinners(s) {
      for (let y = 0; y < s.height; y++)
        for (let x = 0; x < s.width; x++)
          if (isEdge(x, y, s.width, s.height) && s.grid[y][x] === ' ') return [];
      const [s1, s2] = s.customState.scores;
      if (s1 > s2) return [0];
      if (s2 > s1) return [1];
      return [0, 1];
    },
    selectAiMove(s, _playerIndex, isSmart = true) {
      const legal = [];
      for (let y = 0; y < s.height; y++)
        for (let x = 0; x < s.width; x++)
          if (isEdge(x, y, s.width, s.height) && s.grid[y][x] === ' ') legal.push({ x, y });
      if (legal.length === 0) return null;
      if (!isSmart) return { type: 'loc', ...legal[randInt(legal.length)] };

      const adjMaxSides = (ex, ey) => {
        let max = 0;
        for (const [dx, dy] of [[0, -1], [0, 1], [-1, 0], [1, 0]]) {
          const bx = ex + dx, by = ey + dy;
          if (bx % 2 === 1 && by % 2 === 1 && bx > 0 && bx < s.width - 1 && by > 0 && by < s.height - 1) {
            let sides = 0;
            if (s.grid[by - 1][bx] !== ' ') sides++;
            if (s.grid[by + 1][bx] !== ' ') sides++;
            if (s.grid[by][bx - 1] !== ' ') sides++;
            if (s.grid[by][bx + 1] !== ' ') sides++;
            if (sides > max) max = sides;
          }
        }
        return max;
      };

      const safe = [];
      for (const mv of legal) {
        const ms = adjMaxSides(mv.x, mv.y);
        if (ms === 3) return { type: 'loc', ...mv };
        if (ms < 2) safe.push(mv);
      }
      if (safe.length > 0) return { type: 'loc', ...safe[randInt(safe.length)] };
      return { type: 'loc', ...legal[randInt(legal.length)] };
    }
  },
  render(session, ctx) {
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;
    const grid = document.createElement('div');
    grid.className = 'dab-grid';
    const cols = [];
    for (let x = 0; x < session.width; x++) cols.push(x % 2 === 0 ? '12px' : '44px');
    grid.style.gridTemplateColumns = cols.join(' ');

    for (let y = 0; y < session.height; y++) {
      for (let x = 0; x < session.width; x++) {
        const val = session.grid?.[y]?.[x] || ' ';
        if (x % 2 === 0 && y % 2 === 0) {
          const dot = document.createElement('div');
          dot.className = 'dab-dot';
          grid.appendChild(dot);
        } else if (x % 2 === 1 && y % 2 === 1) {
          const box = document.createElement('div');
          box.className = 'dab-box' + (val === '1' ? ' p1' : val === '2' ? ' p2' : '');
          box.textContent = val === '1' ? 'P1' : val === '2' ? 'P2' : '';
          grid.appendChild(box);
        } else {
          const btn = document.createElement('button');
          btn.type = 'button';
          btn.className = (y % 2 === 0 ? 'dab-edge-h' : 'dab-edge-v') + (val !== ' ' ? ' drawn' : '');
          btn.disabled = !canPlay || val !== ' ';
          btn.addEventListener('click', () => {
            if (canPlay && val === ' ') ctx.submitMove(x, y);
          });
          grid.appendChild(btn);
        }
      }
    }
    ctx.boardContainer.appendChild(grid);
  }
};
