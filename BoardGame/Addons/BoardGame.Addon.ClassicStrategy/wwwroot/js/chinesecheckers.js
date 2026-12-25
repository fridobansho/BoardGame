const GRID_SIZE = 17;
const OFFSET = 8;
const DIRS = [[1, 0], [-1, 0], [0, 1], [0, -1], [1, -1], [-1, 1]];

function isStarCell(x, y) {
  const q = x - OFFSET;
  const r = y - OFFSET;
  const s = -q - r;
  const inBounds = (Math.abs(q) <= 4 ? 1 : 0) + (Math.abs(r) <= 4 ? 1 : 0) + (Math.abs(s) <= 4 ? 1 : 0);
  return inBounds >= 2;
}

function isSouthTriangle(x, y) {
  return isStarCell(x, y) && (y - OFFSET) >= 5;
}

function isNorthTriangle(x, y) {
  return isStarCell(x, y) && (y - OFFSET) <= -5;
}

function inBounds(grid, x, y) {
  return y >= 0 && y < grid.length && x >= 0 && x < grid[0].length;
}

function getReachableDestinations(grid, fromX, fromY, isFast) {
  const dests = new Set();
  if (!isStarCell(fromX, fromY)) return dests;

  for (const [dq, dr] of DIRS) {
    const nx = fromX + dq;
    const ny = fromY + dr;
    if (inBounds(grid, nx, ny) && isStarCell(nx, ny) && grid[ny][nx] === ' ') {
      dests.add(`${nx},${ny}`);
    }
  }

  const visited = new Set([`${fromX},${fromY}`]);
  const queue = [[fromX, fromY]];
  while (queue.length > 0) {
    const [cx, cy] = queue.shift();
    const isOccupied = (x, y) => !(x === fromX && y === fromY) && grid[y][x] !== ' ';
    for (const [dq, dr] of DIRS) {
      if (!isFast) {
        const mx = cx + dq;
        const my = cy + dr;
        const jx = cx + dq * 2;
        const jy = cy + dr * 2;
        const key = `${jx},${jy}`;
        if (inBounds(grid, jx, jy) && isStarCell(mx, my) && isStarCell(jx, jy)
          && isOccupied(mx, my) && !isOccupied(jx, jy) && !visited.has(key)) {
          visited.add(key);
          dests.add(key);
          queue.push([jx, jy]);
        }
      } else {
        let dist = 1;
        while (true) {
          const mx = cx + dq * dist;
          const my = cy + dr * dist;
          if (!inBounds(grid, mx, my) || !isStarCell(mx, my)) break;
          if (isOccupied(mx, my)) {
            let clearAfter = true;
            for (let k = 1; k < dist; k++) {
              const tx = mx + dq * k;
              const ty = my + dr * k;
              if (!inBounds(grid, tx, ty) || !isStarCell(tx, ty) || isOccupied(tx, ty)) {
                clearAfter = false;
                break;
              }
            }
            const jx = cx + dq * dist * 2;
            const jy = cy + dr * dist * 2;
            const key = `${jx},${jy}`;
            if (clearAfter && inBounds(grid, jx, jy) && isStarCell(jx, jy) && !isOccupied(jx, jy) && !visited.has(key)) {
              visited.add(key);
              dests.add(key);
              queue.push([jx, jy]);
            }
            break;
          }
          dist++;
        }
      }
    }
  }
  return dests;
}

function getAllLegalMoves(grid, piece, isFast) {
  const moves = [];
  for (let y = 0; y < grid.length; y++) {
    for (let x = 0; x < grid[y].length; x++) {
      if (!isStarCell(x, y) || grid[y][x] !== piece) continue;
      for (const key of getReachableDestinations(grid, x, y, isFast)) {
        const [tx, ty] = key.split(',').map(Number);
        moves.push({ fromX: x, fromY: y, toX: tx, toY: ty });
      }
    }
  }
  return moves;
}

function evaluateMove(m, isBlack) {
  const progress = isBlack ? (m.fromY - m.toY) : (m.toY - m.fromY);
  let score = progress * 10;
  const toGoal = isBlack ? isNorthTriangle(m.toX, m.toY) : isSouthTriangle(m.toX, m.toY);
  const fromGoal = isBlack ? isNorthTriangle(m.fromX, m.fromY) : isSouthTriangle(m.fromX, m.fromY);
  if (toGoal && !fromGoal) score += 18;
  if (fromGoal && !toGoal) score -= 25;
  const fromDist = isBlack ? m.fromY : (16 - m.fromY);
  score += fromDist * 0.35;
  const centerOff = Math.abs((m.toX - OFFSET) + (m.toY - OFFSET) * 0.5);
  score -= centerOff * 0.4;
  return score;
}

export default {
  meta: {
    id: 'chinesecheckers',
    name: 'Chinese Checkers',
    shortName: 'Ch. Checkers',
    icon: '⭐',
    category: 'strategy',
    categoryLabel: 'Strategy & Capture',
    categoryIcon: '♟️',
    packId: 'classic-strategy',
    packName: 'Classic Strategy Pack',
    isBuiltIn: false,
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    supportsAiVsAi: true,
    defaultWidth: GRID_SIZE,
    defaultHeight: GRID_SIZE,
    aliases: [],
    variants: [
      { id: 'standard', icon: '⭐', label: 'Standard', desc: 'Step 1 space or chain hops over adjacent marbles to fill the opposite star point.' },
      { id: 'fast', icon: '⚡', label: 'Fast (Super-Hops)', desc: 'Allow long-range symmetric jumps over marbles for rapid cross-board leaps.' }
    ],
    rules: '⭐ CHINESE CHECKERS:\nRace all 10 of your marbles across the 6-pointed star into the opposite triangle. Chain hops over any marble!'
  },
  engine: {
    normalizeConfig({ variant }) {
      return { variant: variant === 'fast' ? 'fast' : 'standard', width: GRID_SIZE, height: GRID_SIZE };
    },
    initializeBoard(s) {
      for (let y = 0; y < GRID_SIZE; y++) {
        for (let x = 0; x < GRID_SIZE; x++) {
          if (isSouthTriangle(x, y)) s.grid[y][x] = 'B';
          else if (isNorthTriangle(x, y)) s.grid[y][x] = 'W';
          else s.grid[y][x] = ' ';
        }
      }
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      if (req.toX == null || req.toY == null) return { valid: false, error: 'Select a marble and a destination.' };
      const piece = playerIndex === 0 ? 'B' : 'W';
      const isFast = s.variant === 'fast';
      if (!isStarCell(req.x, req.y) || !isStarCell(req.toX, req.toY)) return { valid: false, error: 'Invalid star cell.' };
      if (s.grid[req.y][req.x] !== piece || s.grid[req.toY][req.toX] !== ' ') {
        return { valid: false, error: 'Invalid marble or occupied destination.' };
      }
      const reach = getReachableDestinations(s.grid, req.x, req.y, isFast);
      if (!reach.has(`${req.toX},${req.toY}`)) return { valid: false, error: 'Destination is not reachable.' };
      return {
        valid: true,
        move: { type: 'piece', fromX: req.x, fromY: req.y, toX: req.toX, toY: req.toY },
        actualX: req.toX,
        actualY: req.toY,
        moveText: `${playerName} moved (${req.x},${req.y})→(${req.toX},${req.toY})`
      };
    },
    applyPreparedMove(s, playerIndex, move) {
      const piece = playerIndex === 0 ? 'B' : 'W';
      s.grid[move.fromY][move.fromX] = ' ';
      s.grid[move.toY][move.toX] = piece;
    },
    getWinners(s) {
      let p1Won = true;
      let p2Won = true;
      for (let y = 0; y < GRID_SIZE; y++) {
        for (let x = 0; x < GRID_SIZE; x++) {
          if (isNorthTriangle(x, y) && s.grid[y][x] !== 'B') p1Won = false;
          if (isSouthTriangle(x, y) && s.grid[y][x] !== 'W') p2Won = false;
        }
      }
      if (p1Won) return [0];
      if (p2Won) return [1];
      return [];
    },
    selectAiMove(s, playerIndex, isSmart = true) {
      const piece = playerIndex === 0 ? 'B' : 'W';
      const isBlack = playerIndex === 0;
      const moves = getAllLegalMoves(s.grid, piece, s.variant === 'fast');
      if (moves.length === 0) return null;
      if (!isSmart) {
        const pick = moves[Math.floor(Math.random() * moves.length)];
        return { type: 'piece', fromX: pick.fromX, fromY: pick.fromY, toX: pick.toX, toY: pick.toY };
      }
      let best = moves[0];
      let bestScore = -Infinity;
      for (const m of moves) {
        const sc = evaluateMove(m, isBlack);
        if (sc > bestScore) { bestScore = sc; best = m; }
      }
      return { type: 'piece', fromX: best.fromX, fromY: best.fromY, toX: best.toX, toY: best.toY };
    },
    getSmartMove(s, playerIndex) {
      const m = this.selectAiMove(s, playerIndex, true);
      return m ? { x: m.fromX, y: m.fromY, toX: m.toX, toY: m.toY } : null;
    },
    getHint(s, playerIndex, stance) {
      const m = this.getSmartMove(s, playerIndex);
      if (!m) return null;
      return { x: m.x, y: m.y, toX: m.toX, toY: m.toY, hintType: 'tactical', reason: `Advance marble from (${m.x},${m.y}) to (${m.toX},${m.toY}).`, stance: stance || 'neutral' };
    }
  },
  render(session, ctx) {
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;
    const activePiece = session.currentTurnIndex === 0 ? 'B' : 'W';
    const isFast = session.variant === 'fast';
    const sel = ctx.ccSelection || null;
    const legalDests = (canPlay && sel) ? getReachableDestinations(session.grid, sel.x, sel.y, isFast) : new Set();

    const boardEl = document.createElement('div');
    boardEl.className = 'cc-board';

    for (let y = 0; y < GRID_SIZE; y++) {
      for (let x = 0; x < GRID_SIZE; x++) {
        if (!isStarCell(x, y)) continue;
        const val = session.grid[y][x];
        const q = x - OFFSET;
        const r = y - OFFSET;
        const px = q + r * 0.5;
        const py = r * 0.8660254;
        const leftPct = 50 + (px / 13.5) * 86;
        const topPct = 50 + (py / 15.2) * 86;

        const hole = document.createElement('button');
        hole.type = 'button';
        let cls = 'cc-hole';
        if (isSouthTriangle(x, y)) cls += ' zone-p1';
        else if (isNorthTriangle(x, y)) cls += ' zone-p2';
        if (val === 'B') cls += ' piece-b';
        else if (val === 'W') cls += ' piece-w';
        if (sel && sel.x === x && sel.y === y) cls += ' selected';
        if (legalDests.has(`${x},${y}`)) cls += ' legal-dest';
        hole.className = cls;
        hole.style.left = `${leftPct}%`;
        hole.style.top = `${topPct}%`;

        hole.addEventListener('click', () => {
          if (!canPlay) return;
          if (val === activePiece) {
            ctx.ccSelection = (sel && sel.x === x && sel.y === y) ? null : { x, y };
            ctx.renderBoard(session);
          } else if (sel && legalDests.has(`${x},${y}`)) {
            ctx.ccSelection = null;
            ctx.submitMove(sel.x, sel.y, { toX: x, toY: y });
          }
        });

        boardEl.appendChild(hole);
      }
    }

    ctx.boardContainer.appendChild(boardEl);
  }
};
