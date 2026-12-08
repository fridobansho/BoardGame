import { HEX_NEIGHBORS, checkBounds, cloneGrid, alphaBetaSearch, combineStanceHeuristic } from './shared.js';

function hexHasConnectedPath(grid, symbol, topToBottom) {
  const height = grid.length;
  const width = grid[0].length;
  const queue = [];
  const visited = new Set();

  if (topToBottom) {
    for (let x = 0; x < width; x++) {
      if (grid[0][x] === symbol) {
        queue.push([x, 0]);
        visited.add(`${x},0`);
      }
    }
  } else {
    for (let y = 0; y < height; y++) {
      if (grid[y][0] === symbol) {
        queue.push([0, y]);
        visited.add(`0,${y}`);
      }
    }
  }

  let head = 0;
  while (head < queue.length) {
    const [cx, cy] = queue[head++];
    if (topToBottom && cy === height - 1) return true;
    if (!topToBottom && cx === width - 1) return true;

    for (const [dx, dy] of HEX_NEIGHBORS) {
      const nx = cx + dx;
      const ny = cy + dy;
      const key = `${nx},${ny}`;
      if (checkBounds(grid, nx, ny) && !visited.has(key) && grid[ny][nx] === symbol) {
        visited.add(key);
        queue.push([nx, ny]);
      }
    }
  }
  return false;
}

function hexShortestDist(grid, sym, topToBottom) {
  const h = grid.length, w = grid[0].length;
  const dist = Array.from({ length: h }, () => new Array(w).fill(999));
  const q = [];
  if (topToBottom) {
    for (let x = 0; x < w; x++) {
      const v = grid[0][x];
      const c = v === sym ? 0 : (v === ' ' ? 1 : 999);
      if (c < 999) {
        dist[0][x] = c;
        if (c === 0) q.unshift([x, 0]); else q.push([x, 0]);
      }
    }
  } else {
    for (let y = 0; y < h; y++) {
      const v = grid[y][0];
      const c = v === sym ? 0 : (v === ' ' ? 1 : 999);
      if (c < 999) {
        dist[y][0] = c;
        if (c === 0) q.unshift([0, y]); else q.push([0, y]);
      }
    }
  }
  while (q.length > 0) {
    const [cx, cy] = q.shift();
    const d = dist[cy][cx];
    for (const [dx, dy] of HEX_NEIGHBORS) {
      const nx = cx + dx, ny = cy + dy;
      if (!checkBounds(grid, nx, ny)) continue;
      const v = grid[ny][nx];
      if (v !== sym && v !== ' ') continue;
      const nd = d + (v === sym ? 0 : 1);
      if (nd < dist[ny][nx]) {
        dist[ny][nx] = nd;
        if (v === sym) q.unshift([nx, ny]); else q.push([nx, ny]);
      }
    }
  }
  let best = 999;
  if (topToBottom) {
    for (let x = 0; x < w; x++) if (dist[h - 1][x] < best) best = dist[h - 1][x];
  } else {
    for (let y = 0; y < h; y++) if (dist[y][w - 1] < best) best = dist[y][w - 1];
  }
  return best;
}

function hexGetSmartAiMove(s, playerIndex, stance = 'neutral') {
  const mySym = playerIndex === 0 ? 'B' : 'W';
  const oppSym = mySym === 'B' ? 'W' : 'B';
  const topToBottom = mySym === 'B';
  const isMisere = s.variant === 'misere';
  const centerX = Math.floor(s.width / 2);
  const centerY = Math.floor(s.height / 2);

  const candidates = [];
  for (let x = 0; x < s.width; x++) {
    for (let y = 0; y < s.height; y++) {
      if (s.grid[y][x] !== ' ') continue;
      let ownN = 0, oppN = 0, bridge = false;
      for (const [dx, dy] of HEX_NEIGHBORS) {
        const nx = x + dx, ny = y + dy;
        if (!checkBounds(s.grid, nx, ny)) continue;
        const val = s.grid[ny][nx];
        if (val === mySym) { ownN++; if ((topToBottom && ny !== y) || (!topToBottom && nx !== x)) bridge = true; }
        else if (val === oppSym) oppN++;
      }
      let score = ownN * 15 + oppN * 6 + (bridge ? 12 : 0);
      if (topToBottom && (y === 0 || y === s.height - 1)) score += 8;
      if (!topToBottom && (x === 0 || x === s.width - 1)) score += 8;
      score -= Math.abs(x - centerX) + Math.abs(y - centerY);
      candidates.push({ x, y, score });
    }
  }
  if (candidates.length === 0) return { x: 0, y: 0 };
  candidates.sort((a, b) => b.score - a.score);
  const topMoves = candidates.slice(0, 14).map(c => ({ x: c.x, y: c.y }));
  const sim = cloneGrid(s.grid);

  const { bestMove } = alphaBetaSearch({
    state: sim,
    maxDepth: 2,
    stance,
    getMoves: (g) => topMoves.filter(m => g[m.y][m.x] === ' '),
    applyMove: (g, m, side) => { g[m.y][m.x] = side === 1 ? mySym : oppSym; },
    undoMove: (g, m) => { g[m.y][m.x] = ' '; },
    evaluateTerminal: (g, ply) => {
      if (hexHasConnectedPath(g, mySym, topToBottom)) return isMisere ? -(100000 - ply) : (100000 - ply);
      if (hexHasConnectedPath(g, oppSym, !topToBottom)) return isMisere ? (100000 - ply) : -(100000 - ply);
      return null;
    },
    evaluateHeuristic: (g) => {
      const myD = hexShortestDist(g, mySym, topToBottom);
      const oppD = hexShortestDist(g, oppSym, !topToBottom);
      const evalVal = combineStanceHeuristic((s.width + 2 - myD) * 20, (s.width + 2 - oppD) * 20, stance);
      return isMisere ? -evalVal : evalVal;
    }
  });
  return bestMove || topMoves[0];
}

function findHexConnectedPath(grid, width, height, symbols, topToBottom) {
  const dirs = [[-1, 0], [1, 0], [0, -1], [0, 1], [1, -1], [-1, 1]];
  const queue = [];
  const visited = new Set();
  const parent = new Map();

  const matches = (x, y) => {
    const val = grid[y] && grid[y][x] ? grid[y][x] : '';
    return symbols.includes(val);
  };

  if (topToBottom) {
    for (let x = 0; x < width; x++) {
      if (matches(x, 0)) {
        const key = `${x},0`;
        queue.push([x, 0]);
        visited.add(key);
      }
    }
  } else {
    for (let y = 0; y < height; y++) {
      if (matches(0, y)) {
        const key = `0,${y}`;
        queue.push([0, y]);
        visited.add(key);
      }
    }
  }

  let endKey = null;
  while (queue.length > 0) {
    const [cx, cy] = queue.shift();
    const key = `${cx},${cy}`;
    if ((topToBottom && cy === height - 1) || (!topToBottom && cx === width - 1)) {
      endKey = key;
      break;
    }

    for (const [dx, dy] of dirs) {
      const nx = cx + dx;
      const ny = cy + dy;
      const nKey = `${nx},${ny}`;
      if (nx >= 0 && nx < width && ny >= 0 && ny < height && !visited.has(nKey) && matches(nx, ny)) {
        visited.add(nKey);
        parent.set(nKey, key);
        queue.push([nx, ny]);
      }
    }
  }

  const path = new Set();
  let curr = endKey;
  while (curr) {
    path.add(curr);
    curr = parent.get(curr) || null;
  }
  return path;
}

export default {
  meta: {
    id: 'hex',
    name: 'Hex',
    shortName: 'Hex',
    icon: '⬡',
    category: 'alignment',
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    defaultWidth: 7,
    defaultHeight: 7,
    aliases: [],
    variants: [
      { id: 'standard', icon: '⬡', label: 'Standard', desc: 'First player to connect their two opposite sides wins.' },
      { id: 'misere', icon: '🔄', label: 'Misère', desc: 'Avoid connecting your sides—completing a path loses!' }
    ],
    gridOptions: [
      { label: '7×7 (Standard)', width: 7, height: 7 },
      { label: '5×5 (Quick)', width: 5, height: 5 },
      { label: '11×11 (Pro)', width: 11, height: 11 }
    ],
    rules: '⬡ HEX:\nBlack connects Top-to-Bottom; White connects Left-to-Right.\nTake turns placing stones on the skewed hex grid. First player to form an unbroken chain wins!'
  },
  engine: {
    normalizeConfig({ variant, customWidth }) {
      const width = (customWidth >= 5 && customWidth <= 11) ? customWidth : 7;
      return { variant, width, height: width };
    },
    isValidLoc(s, x, y) {
      return { valid: s.grid[y][x] === ' ', actualY: y };
    },
    applyPreparedMove(s, playerIndex, move) {
      s.grid[move.y][move.x] = playerIndex === 0 ? 'B' : 'W';
    },
    getWinners(s) {
      const isMisere = s.variant === 'misere';
      if (hexHasConnectedPath(s.grid, 'B', true)) return isMisere ? [1] : [0];
      if (hexHasConnectedPath(s.grid, 'W', false)) return isMisere ? [0] : [1];
      return [];
    },
    selectAiMove(s, playerIndex, isSmart, stance = 'neutral') {
      return isSmart ? { type: 'loc', ...hexGetSmartAiMove(s, playerIndex, stance) } : null;
    }
  },
  render(session, ctx) {
    const SVG_NS = 'http://www.w3.org/2000/svg';
    const svgEl = (tag, attrs = {}) => {
      const el = document.createElementNS(SVG_NS, tag);
      for (const [k, v] of Object.entries(attrs)) {
        el.setAttribute(k, String(v));
      }
      return el;
    };

    const width = Number(session.width) || 7;
    const height = Number(session.height) || 7;
    const grid = Array.isArray(session.grid) ? session.grid : [];
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

    const wrapper = document.createElement('div');
    wrapper.className = 'hex-wrapper';

    const legend = document.createElement('div');
    legend.className = 'hex-legend';

    const p1Pill = document.createElement('span');
    p1Pill.className = 'hex-legend-pill' + (session.status === 'InProgress' && session.currentTurnIndex === 0 ? ' active' : '');
    p1Pill.innerHTML = `<span class="hex-swatch hex-swatch-b"></span><span>${ctx.escapeHtml(session.player1Name || 'Player 1')}</span><span class="hex-dir">Top ↕ Bottom</span>`;

    const p2Pill = document.createElement('span');
    p2Pill.className = 'hex-legend-pill' + (session.status === 'InProgress' && session.currentTurnIndex === 1 ? ' active' : '');
    p2Pill.innerHTML = `<span class="hex-swatch hex-swatch-w"></span><span>${ctx.escapeHtml(session.player2Name || 'Player 2')}</span><span class="hex-dir">Left ↔ Right</span>`;

    legend.appendChild(p1Pill);
    legend.appendChild(p2Pill);
    wrapper.appendChild(legend);

    if (session.variant === 'misere') {
      const hint = document.createElement('div');
      hint.className = 'hex-variant-hint';
      hint.textContent = '🔄 Misère: avoid connecting your opposite sides!';
      wrapper.appendChild(hint);
    }

    const sizeClass = width <= 5 ? 'hex-size-sm' : width <= 8 ? 'hex-size-md' : 'hex-size-lg';
    const frame = document.createElement('div');
    frame.className = `hex-board-frame ${sizeClass}`;

    const R = 24;
    const SQRT3 = Math.sqrt(3);
    const hexW = SQRT3 * R;
    const rowStep = 1.5 * R;
    const borderM = 13;
    const pad = 8;

    const cellCenter = (x, y) => [(x + 0.5 * y) * hexW, y * rowStep];
    const hexPoints = (cx, cy, r) => {
      const pts = [];
      for (let k = 0; k < 6; k++) {
        const angle = (k * 60 - 90) * (Math.PI / 180);
        pts.push([cx + r * Math.cos(angle), cy + r * Math.sin(angle)]);
      }
      return pts;
    };
    const cellVertex = (x, y, k) => {
      const [cx, cy] = cellCenter(x, y);
      const angle = (k * 60 - 90) * (Math.PI / 180);
      return [cx + R * Math.cos(angle), cy + R * Math.sin(angle)];
    };
    const midpoint = (a, b) => [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2];
    const ptsAttr = (pts) => pts.map(([px, py]) => `${px.toFixed(2)},${py.toFixed(2)}`).join(' ');

    const yTop = -(R + borderM);
    const yBot = (height - 1) * rowStep + R + borderM;
    const tlOut = [-SQRT3 * (R + borderM), yTop];
    const trOut = [((3 * width - 2) * R + borderM) / SQRT3, yTop];
    const blOut = [((height - 1) * rowStep - R - borderM) / SQRT3, yBot];
    const brOut = [((height - 1) * rowStep + 3 * width * R + 3 * borderM) / SQRT3, yBot];

    const mTR = midpoint(cellVertex(width - 1, 0, 0), cellVertex(width - 1, 0, 1));
    const mBL = midpoint(cellVertex(0, height - 1, 4), cellVertex(0, height - 1, 3));

    const topBorderPts = [tlOut, trOut, mTR];
    for (let x = width - 1; x >= 0; x--) {
      topBorderPts.push(cellVertex(x, 0, 0), cellVertex(x, 0, 5));
    }

    const rightBorderPts = [trOut, brOut];
    for (let y = height - 1; y >= 0; y--) {
      rightBorderPts.push(cellVertex(width - 1, y, 2), cellVertex(width - 1, y, 1));
    }
    rightBorderPts.push(mTR);

    const bottomBorderPts = [brOut, blOut, mBL];
    for (let x = 0; x < width; x++) {
      bottomBorderPts.push(cellVertex(x, height - 1, 3), cellVertex(x, height - 1, 2));
    }

    const leftBorderPts = [blOut, tlOut];
    for (let y = 0; y < height; y++) {
      leftBorderPts.push(cellVertex(0, y, 5), cellVertex(0, y, 4));
    }
    leftBorderPts.push(mBL);

    const vbX = tlOut[0] - pad;
    const vbY = yTop - pad;
    const vbW = (brOut[0] - tlOut[0]) + 2 * pad;
    const vbH = (yBot - yTop) + 2 * pad;

    const svg = svgEl('svg', {
      class: 'hex-board-svg',
      viewBox: `${vbX.toFixed(2)} ${vbY.toFixed(2)} ${vbW.toFixed(2)} ${vbH.toFixed(2)}`,
      role: 'grid',
      'aria-label': `Hex board (${width} by ${height})`
    });

    const defs = svgEl('defs');
    const gradBorderB = svgEl('linearGradient', { id: 'hex-grad-border-b', x1: '0%', y1: '0%', x2: '0%', y2: '100%' });
    gradBorderB.appendChild(svgEl('stop', { offset: '0%', 'stop-color': '#2d3a4f' }));
    gradBorderB.appendChild(svgEl('stop', { offset: '100%', 'stop-color': '#0f172a' }));
    defs.appendChild(gradBorderB);

    const gradBorderW = svgEl('linearGradient', { id: 'hex-grad-border-w', x1: '0%', y1: '0%', x2: '0%', y2: '100%' });
    gradBorderW.appendChild(svgEl('stop', { offset: '0%', 'stop-color': '#ffffff' }));
    gradBorderW.appendChild(svgEl('stop', { offset: '100%', 'stop-color': '#cbd5e1' }));
    defs.appendChild(gradBorderW);

    const gradBlack = svgEl('radialGradient', { id: 'hex-grad-black', cx: '32%', cy: '30%', r: '68%' });
    gradBlack.appendChild(svgEl('stop', { offset: '0%', 'stop-color': '#64748b' }));
    gradBlack.appendChild(svgEl('stop', { offset: '55%', 'stop-color': '#1e293b' }));
    gradBlack.appendChild(svgEl('stop', { offset: '100%', 'stop-color': '#090d16' }));
    defs.appendChild(gradBlack);

    const gradWhite = svgEl('radialGradient', { id: 'hex-grad-white', cx: '32%', cy: '30%', r: '68%' });
    gradWhite.appendChild(svgEl('stop', { offset: '0%', 'stop-color': '#ffffff' }));
    gradWhite.appendChild(svgEl('stop', { offset: '65%', 'stop-color': '#e2e8f0' }));
    gradWhite.appendChild(svgEl('stop', { offset: '100%', 'stop-color': '#94a3b8' }));
    defs.appendChild(gradWhite);
    svg.appendChild(defs);

    const bordersGroup = svgEl('g', { class: 'hex-borders' });
    bordersGroup.appendChild(svgEl('polygon', { class: 'hex-border-black', points: ptsAttr(topBorderPts) }));
    bordersGroup.appendChild(svgEl('polygon', { class: 'hex-border-black', points: ptsAttr(bottomBorderPts) }));
    bordersGroup.appendChild(svgEl('polygon', { class: 'hex-border-white', points: ptsAttr(leftBorderPts) }));
    bordersGroup.appendChild(svgEl('polygon', { class: 'hex-border-white', points: ptsAttr(rightBorderPts) }));
    bordersGroup.appendChild(svgEl('polygon', {
      class: 'hex-frame-outline',
      points: ptsAttr([tlOut, trOut, brOut, blOut])
    }));
    svg.appendChild(bordersGroup);

    const cellsGroup = svgEl('g', { class: 'hex-cells' });
    for (let y = 0; y < height; y++) {
      for (let x = 0; x < width; x++) {
        const val = grid[y] && grid[y][x] ? grid[y][x] : '';
        const isBlack = val === 'B' || val === 'X';
        const isWhite = val === 'W' || val === 'O';
        const isEmpty = !isBlack && !isWhite;
        const isPlayable = canPlay && isEmpty;
        const isLastMove = session.lastMoveX === x && session.lastMoveY === y;

        const [cx, cy] = cellCenter(x, y);
        const stateLabel = isBlack ? 'Black stone' : isWhite ? 'White stone' : 'empty';
        const cellClasses = ['hex-cell'];
        if (isPlayable) cellClasses.push('playable');
        if (!isEmpty) cellClasses.push('occupied');
        if (isLastMove) cellClasses.push('last-move');
        if (ctx.activeHint && ctx.activeHint.x === x && ctx.activeHint.y === y) cellClasses.push('hint-cell');

        const cellG = svgEl('g', {
          class: cellClasses.join(' '),
          'data-x': x,
          'data-y': y,
          role: 'button',
          'aria-label': `Row ${y + 1}, Column ${x + 1}, ${stateLabel}`,
          'aria-disabled': String(!isPlayable)
        });

        cellG.appendChild(svgEl('polygon', {
          class: 'hex-poly',
          points: ptsAttr(hexPoints(cx, cy, R))
        }));

        if (isBlack || isWhite) {
          cellG.appendChild(svgEl('circle', {
            class: 'hex-stone-shadow',
            cx: cx.toFixed(2),
            cy: (cy + 1.6).toFixed(2),
            r: (R * 0.62).toFixed(2)
          }));
          cellG.appendChild(svgEl('circle', {
            class: `hex-stone ${isBlack ? 'hex-stone-b' : 'hex-stone-w'}${isLastMove ? ' last-move-stone' : ''}`,
            cx: cx.toFixed(2),
            cy: cy.toFixed(2),
            r: (R * 0.62).toFixed(2)
          }));
        }

        if (isPlayable) {
          cellG.setAttribute('tabindex', '0');
          cellG.addEventListener('click', () => ctx.submitMove(x, y));
          cellG.addEventListener('keydown', (e) => {
            if (e.key === 'Enter' || e.key === ' ') {
              e.preventDefault();
              ctx.submitMove(x, y);
            }
          });
        }

        cellsGroup.appendChild(cellG);
      }
    }
    svg.appendChild(cellsGroup);

    const overlayGroup = svgEl('g', { class: 'hex-overlay', 'pointer-events': 'none' });

    if (session.status === 'Finished') {
      let connectedPath = findHexConnectedPath(grid, width, height, ['B', 'X'], true);
      if (connectedPath.size === 0) {
        connectedPath = findHexConnectedPath(grid, width, height, ['W', 'O'], false);
      }
      for (const key of connectedPath) {
        const [wx, wy] = key.split(',').map(Number);
        const [cx, cy] = cellCenter(wx, wy);
        overlayGroup.appendChild(svgEl('polygon', {
          class: 'hex-win-ring' + (session.variant === 'misere' ? ' misere' : ''),
          points: ptsAttr(hexPoints(cx, cy, R - 2.1))
        }));
      }
    }

    if (session.lastMoveX !== null && session.lastMoveX !== undefined &&
        session.lastMoveY !== null && session.lastMoveY !== undefined &&
        session.lastMoveX >= 0 && session.lastMoveX < width &&
        session.lastMoveY >= 0 && session.lastMoveY < height) {
      const [lx, ly] = cellCenter(session.lastMoveX, session.lastMoveY);
      overlayGroup.appendChild(svgEl('polygon', {
        class: 'hex-last-move-ring',
        points: ptsAttr(hexPoints(lx, ly, R - 1.8))
      }));
      overlayGroup.appendChild(svgEl('circle', {
        class: 'hex-last-move-dot',
        cx: lx.toFixed(2),
        cy: ly.toFixed(2),
        r: (R * 0.28).toFixed(2)
      }));
    }

    svg.appendChild(overlayGroup);
    frame.appendChild(svg);
    wrapper.appendChild(frame);
    ctx.boardContainer.appendChild(wrapper);
  }
};
