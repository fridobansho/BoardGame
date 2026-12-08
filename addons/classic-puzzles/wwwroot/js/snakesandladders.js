import { checkBounds, randInt } from './shared.js';

const LADDERS = {
  4: 25,
  13: 46,
  33: 49,
  42: 63,
  50: 69,
  62: 81,
  74: 92
};

const SNAKES = {
  27: 5,
  40: 3,
  43: 18,
  54: 31,
  66: 45,
  76: 58,
  89: 53,
  99: 41
};

function squareToCoords(square) {
  const clamped = Math.max(1, Math.min(100, square));
  const zeroBased = clamped - 1;
  const rowFromBottom = Math.floor(zeroBased / 10);
  const y = 9 - rowFromBottom;
  const colInRow = zeroBased % 10;
  const x = rowFromBottom % 2 === 0 ? colInRow : 9 - colInRow;
  return { x, y };
}

function coordsToSquare(x, y) {
  const rowFromBottom = 9 - y;
  const col = rowFromBottom % 2 === 0 ? x : 9 - x;
  return rowFromBottom * 10 + col + 1;
}

function syncGrid(s) {
  for (let y = 0; y < 10; y++) {
    for (let x = 0; x < 10; x++) {
      s.grid[y][x] = ' ';
    }
  }
  const p1 = s.custom.p1Pos || 0;
  const p2 = s.custom.p2Pos || 0;
  if (p1 >= 1 && p1 <= 100 && p1 === p2) {
    const { x, y } = squareToCoords(p1);
    s.grid[y][x] = 'P12';
    return;
  }
  if (p1 >= 1 && p1 <= 100) {
    const { x, y } = squareToCoords(p1);
    s.grid[y][x] = 'P1';
  }
  if (p2 >= 1 && p2 <= 100) {
    const { x, y } = squareToCoords(p2);
    s.grid[y][x] = 'P2';
  }
}

export default {
  meta: {
    id: 'snakesandladders',
    name: 'Snakes & Ladders',
    shortName: 'Snakes',
    icon: '🐍',
    category: 'race',
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    isScoredGame: true,
    defaultWidth: 10,
    defaultHeight: 10,
    aliases: ['snakes', 'chutes'],
    variants: [
      { id: 'standard', icon: '🎲', label: 'Classic', desc: 'Roll 1–6 to race to 100. Exact roll required to finish.' },
      { id: 'bounce', icon: '↩️', label: 'Bounce-Back', desc: 'Overshooting 100 bounces your token backward.' },
      { id: 'roll6', icon: '6️⃣', label: 'Roll-6 Extra Turn', desc: 'Rolling a 6 grants an immediate bonus roll!' }
    ],
    gridOptions: null,
    rules: '🐍 SNAKES & LADDERS:\nTake turns rolling a 6-sided die to race from square 1 to 100.\n🪜 Land at the bottom of a ladder to climb up!\n🐍 Land on a snake head to slide down!\nFirst player to reach square 100 wins.'
  },
  engine: {
    normalizeConfig({ variant }) {
      const norm = (variant === 'bounce' || variant === 'roll6') ? variant : 'standard';
      return { variant: norm, width: 10, height: 10 };
    },
    initializeBoard(s) {
      s.custom = { p1Pos: 0, p2Pos: 0, lastRoll: 0, lastEvent: '', extraTurn: false };
      s.p1GamePoints = 0;
      s.p2GamePoints = 0;
      syncGrid(s);
    },
    getInvalidMoveMessage() {
      return 'Game is already over or move is out of bounds.';
    },
    isValidLoc(s, x, y) {
      if ((s.custom.p1Pos || 0) >= 100 || (s.custom.p2Pos || 0) >= 100) {
        return { valid: false, actualY: y };
      }
      return { valid: checkBounds(s.grid, x, y), actualY: y };
    },
    applyPreparedMove(s, playerIndex) {
      const roll = randInt(1, 6);
      const isP1 = playerIndex === 0;
      const currentPos = isP1 ? (s.custom.p1Pos || 0) : (s.custom.p2Pos || 0);
      let target = currentPos + roll;
      let evt = `Rolled ${roll}`;

      if (target > 100) {
        if (s.variant === 'bounce') {
          target = 100 - (target - 100);
          evt = `Rolled ${roll} -> bounced back to ${target}`;
        } else {
          target = currentPos;
          evt = `Rolled ${roll} -> stayed at ${currentPos} (need exact ${100 - currentPos})`;
        }
      } else {
        evt = `Rolled ${roll} -> moved to ${target}`;
      }

      if (LADDERS[target]) {
        const top = LADDERS[target];
        evt = `Rolled ${roll} -> climbed ladder ${target} to ${top}!`;
        target = top;
      } else if (SNAKES[target]) {
        const tail = SNAKES[target];
        evt = `Rolled ${roll} -> slid down snake ${target} to ${tail}!`;
        target = tail;
      }

      if (isP1) {
        s.custom.p1Pos = target;
        s.p1GamePoints = target;
      } else {
        s.custom.p2Pos = target;
        s.p2GamePoints = target;
      }

      s.custom.lastRoll = roll;
      s.custom.lastEvent = evt;
      s.custom.extraTurn = s.variant === 'roll6' && roll === 6 && target < 100;
      syncGrid(s);
    },
    getPostMoveInfo(s, playerIndex) {
      const name = playerIndex === 0 ? s.player1Name : s.player2Name;
      const pos = playerIndex === 0 ? (s.custom.p1Pos || 0) : (s.custom.p2Pos || 0);
      const coords = pos >= 1 ? squareToCoords(pos) : { x: null, y: null };
      return {
        moveText: s.custom.lastEvent ? `${name}: ${s.custom.lastEvent}` : `${name} rolled`,
        x: coords.x,
        y: coords.y
      };
    },
    shouldKeepTurn(s) {
      if (s.custom && s.custom.extraTurn) {
        return { keep: true, message: 'Rolled 6 — extra turn!' };
      }
      return { keep: false, message: null };
    },
    getWinners(s) {
      const winners = [];
      if ((s.custom.p1Pos || 0) >= 100) winners.push(s.player1Name);
      if ((s.custom.p2Pos || 0) >= 100) winners.push(s.player2Name);
      return winners;
    },
    getEasyAiMove() {
      return { x: 0, y: 0 };
    },
    getSmartAiMove() {
      return { x: 0, y: 0 };
    },
    getHint(s, playerIndex, stance) {
      const pos = playerIndex === 0 ? (s.custom.p1Pos || 1) : (s.custom.p2Pos || 1);
      const rem = Math.max(0, 100 - pos);
      return {
        x: 0, y: 0, hintType: 'info',
        reason: `Roll the dice! Currently on square ${pos} (${rem} square${rem === 1 ? '' : 's'} to 100).`,
        stance: stance || 'neutral'
      };
    }
  },
  render(session, ctx) {
    const { isSpectator, replayIndex } = ctx;
    const canInteract = session.status === 'InProgress' && !session.isAiTurn && !isSpectator && replayIndex === null;

    const wrap = document.createElement('div');
    wrap.className = 'sl-wrapper';

    // Top Roll Controls
    const controls = document.createElement('div');
    controls.className = 'sl-controls';

    const p1Sq = session.player1GamePoints || 0;
    const p2Sq = session.player2GamePoints || 0;
    const statusPill = document.createElement('div');
    statusPill.className = 'sl-positions';
    statusPill.innerHTML =
      `<span class="sl-pos-tag p1"><span class="sl-token p1"></span> ${p1Sq > 0 ? 'Sq ' + p1Sq : 'Start'}</span>` +
      `<span class="sl-pos-tag p2"><span class="sl-token p2"></span> ${p2Sq > 0 ? 'Sq ' + p2Sq : 'Start'}</span>`;
    controls.appendChild(statusPill);

    const rollBtn = document.createElement('button');
    rollBtn.type = 'button';
    rollBtn.className = 'btn btn-primary sl-roll-btn';
    rollBtn.textContent = session.status === 'InProgress'
      ? (session.isAiTurn ? '🎲 AI Rolling...' : '🎲 Roll Dice')
      : '🏁 Finished';
    rollBtn.disabled = !canInteract;
    rollBtn.addEventListener('click', () => {
      if (canInteract) ctx.submitMove(0, 0);
    });
    controls.appendChild(rollBtn);
    wrap.appendChild(controls);

    // 10x10 Board + SVG Overlay
    const boardWrap = document.createElement('div');
    boardWrap.className = 'sl-board-wrap';

    const gridEl = document.createElement('div');
    gridEl.className = 'sl-board';

    for (let y = 0; y < 10; y++) {
      for (let x = 0; x < 10; x++) {
        const sq = coordsToSquare(x, y);
        const cell = document.createElement('div');
        const isDark = (x + y) % 2 === 1;
        cell.className = 'sl-cell' + (isDark ? ' sl-cell-alt' : '');

        if (sq === 100) cell.classList.add('sl-finish');
        else if (sq === 1) cell.classList.add('sl-start');
        if (LADDERS[sq]) cell.classList.add('sl-ladder-start');
        if (SNAKES[sq]) cell.classList.add('sl-snake-start');
        if (session.lastMoveX === x && session.lastMoveY === y) {
          cell.classList.add('last-move');
        }

        const numSpan = document.createElement('span');
        numSpan.className = 'sl-sq-num';
        numSpan.textContent = sq === 100 ? '🏁100' : (sq === 1 ? '🚩1' : String(sq));
        cell.appendChild(numSpan);

        const val = session.grid[y] ? session.grid[y][x] : ' ';
        if (val === 'P1' || val === 'P2' || val === 'P12') {
          const tokens = document.createElement('div');
          tokens.className = 'sl-tokens';
          if (val === 'P1' || val === 'P12') {
            const t1 = document.createElement('span');
            t1.className = 'sl-token p1';
            t1.title = session.player1Name || 'Player 1';
            tokens.appendChild(t1);
          }
          if (val === 'P2' || val === 'P12') {
            const t2 = document.createElement('span');
            t2.className = 'sl-token p2';
            t2.title = session.player2Name || 'Player 2';
            tokens.appendChild(t2);
          }
          cell.appendChild(tokens);
        }

        if (canInteract) {
          cell.style.cursor = 'pointer';
          cell.addEventListener('click', () => ctx.submitMove(0, 0));
        }
        gridEl.appendChild(cell);
      }
    }
    boardWrap.appendChild(gridEl);

    // SVG Overlay for Snakes & Ladders
    const svgNS = 'http://www.w3.org/2000/svg';
    const svg = document.createElementNS(svgNS, 'svg');
    svg.setAttribute('class', 'sl-svg-overlay');
    svg.setAttribute('viewBox', '0 0 100 100');
    svg.setAttribute('preserveAspectRatio', 'none');

    // Draw Ladders
    for (const [startStr, endSq] of Object.entries(LADDERS)) {
      const a = squareToCoords(Number(startStr));
      const b = squareToCoords(endSq);
      const x1 = a.x * 10 + 5, y1 = a.y * 10 + 5;
      const x2 = b.x * 10 + 5, y2 = b.y * 10 + 5;
      const dx = x2 - x1, dy = y2 - y1;
      const len = Math.hypot(dx, dy) || 1;
      const nx = (-dy / len) * 1.4, ny = (dx / len) * 1.4;

      const rail1 = document.createElementNS(svgNS, 'line');
      rail1.setAttribute('x1', x1 + nx); rail1.setAttribute('y1', y1 + ny);
      rail1.setAttribute('x2', x2 + nx); rail1.setAttribute('y2', y2 + ny);
      rail1.setAttribute('class', 'sl-ladder-rail');
      svg.appendChild(rail1);

      const rail2 = document.createElementNS(svgNS, 'line');
      rail2.setAttribute('x1', x1 - nx); rail2.setAttribute('y1', y1 - ny);
      rail2.setAttribute('x2', x2 - nx); rail2.setAttribute('y2', y2 - ny);
      rail2.setAttribute('class', 'sl-ladder-rail');
      svg.appendChild(rail2);

      const steps = Math.max(3, Math.floor(len / 5));
      for (let i = 1; i < steps; i++) {
        const t = i / steps;
        const rx = x1 + dx * t, ry = y1 + dy * t;
        const rung = document.createElementNS(svgNS, 'line');
        rung.setAttribute('x1', rx + nx); rung.setAttribute('y1', ry + ny);
        rung.setAttribute('x2', rx - nx); rung.setAttribute('y2', ry - ny);
        rung.setAttribute('class', 'sl-ladder-rung');
        svg.appendChild(rung);
      }
    }

    // Draw Snakes
    for (const [startStr, endSq] of Object.entries(SNAKES)) {
      const a = squareToCoords(Number(startStr));
      const b = squareToCoords(endSq);
      const x1 = a.x * 10 + 5, y1 = a.y * 10 + 5;
      const x2 = b.x * 10 + 5, y2 = b.y * 10 + 5;
      const mx = (x1 + x2) / 2, my = (y1 + y2) / 2;
      const dx = x2 - x1, dy = y2 - y1;
      const cx1 = x1 + dx * 0.25 - dy * 0.18;
      const cy1 = y1 + dy * 0.25 + dx * 0.18;
      const cx2 = x1 + dx * 0.75 + dy * 0.18;
      const cy2 = y1 + dy * 0.75 - dx * 0.18;

      const path = document.createElementNS(svgNS, 'path');
      path.setAttribute('d', `M ${x1} ${y1} Q ${cx1} ${cy1} ${mx} ${my} Q ${cx2} ${cy2} ${x2} ${y2}`);
      path.setAttribute('class', 'sl-snake-body');
      svg.appendChild(path);

      const head = document.createElementNS(svgNS, 'circle');
      head.setAttribute('cx', x1); head.setAttribute('cy', y1);
      head.setAttribute('r', '1.8');
      head.setAttribute('class', 'sl-snake-head');
      svg.appendChild(head);
    }

    boardWrap.appendChild(svg);
    wrap.appendChild(boardWrap);
    ctx.boardContainer.appendChild(wrap);
  }
};
