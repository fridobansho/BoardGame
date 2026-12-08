import { checkBounds, createBlankGrid, createSeededRng, getDailySeedInt, shuffleArray } from './shared.js';

function msPlaceMines(s, safeX, safeY) {
  const w = s.width;
  const h = s.height;
  const totalCells = w * h;
  const targetMines = Math.min(s.custom.mineCount, Math.max(1, totalCells - 1));
  const mines = Array.from({ length: h }, () => new Array(w).fill(false));

  if (s.custom.fixedSeed !== null) {
    const candidates = [];
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) candidates.push([x, y]);
    }
    const rng = createSeededRng(s.custom.fixedSeed);
    shuffleArray(candidates, rng);

    let safeHadMine = false;
    for (let i = 0; i < targetMines && i < candidates.length; i++) {
      const [mx, my] = candidates[i];
      if (mx === safeX && my === safeY) {
        safeHadMine = true;
      } else {
        mines[my][mx] = true;
      }
    }
    if (safeHadMine && targetMines < candidates.length) {
      const [rx, ry] = candidates[targetMines];
      mines[ry][rx] = true;
    }
  } else {
    const candidates = [];
    for (let x = 0; x < w; x++) {
      for (let y = 0; y < h; y++) {
        if (x === safeX && y === safeY) continue;
        candidates.push([x, y]);
      }
    }
    shuffleArray(candidates, Math.random);
    for (let i = 0; i < targetMines && i < candidates.length; i++) {
      const [mx, my] = candidates[i];
      mines[my][mx] = true;
    }
  }

  s.custom.mines = mines;
  s.custom.minesPlaced = true;
}

function msCountAdjacent(grid, mines, cx, cy) {
  let cnt = 0;
  for (let dx = -1; dx <= 1; dx++) {
    for (let dy = -1; dy <= 1; dy++) {
      if (dx === 0 && dy === 0) continue;
      const nx = cx + dx;
      const ny = cy + dy;
      if (checkBounds(grid, nx, ny) && mines[ny][nx]) cnt++;
    }
  }
  return cnt;
}

function msCountRevealedSafe(grid) {
  let cnt = 0;
  for (let y = 0; y < grid.length; y++) {
    for (let x = 0; x < grid[0].length; x++) {
      const v = grid[y][x];
      if (v.length === 1 && v >= '0' && v <= '8') cnt++;
    }
  }
  return cnt;
}

export default {
  meta: {
    id: 'minesweeper',
    name: 'Minesweeper',
    shortName: 'Minesweeper',
    icon: '💣',
    category: 'puzzles',
    supportsDaily: true,
    supportsSolo: true,
    supportsAiVsAi: false,
    supportsHeadToHead: false,
    isScoredGame: true,
    defaultWidth: 9,
    defaultHeight: 9,
    aliases: ['mines'],
    variants: [
      { id: 'standard', icon: '💣', label: 'Standard', desc: 'Balanced minefield density.' },
      { id: 'easy_puzzle', icon: '⚡', label: 'Light Mines', desc: 'Half as many mines for a relaxed clear.' },
      { id: 'hard_puzzle', icon: '🔥', label: 'Dense Mines', desc: '50% more mines for an intense challenge!' }
    ],
    gridOptions: [
      { label: '9×9 (Standard)', width: 9, height: 9 },
      { label: '6×6 (Quick)', width: 6, height: 6 },
      { label: '12×12 (Large)', width: 12, height: 12 }
    ],
    rules: '💣 MINESWEEPER:\nTap squares to reveal safe cells and clear the board without hitting a mine.\nNumbers show how many mines touch that square. Use Flag Mode (or right-click) to mark mines!'
  },
  engine: {
    normalizeConfig({ variant, customWidth, customHeight }) {
      const width = (customWidth >= 6 && customWidth <= 12) ? customWidth : 9;
      const height = (customHeight >= 6 && customHeight <= 12) ? customHeight : width;
      return { variant, width, height };
    },
    initializeBoard(s) {
      s.grid = createBlankGrid(s.width, s.height, 'H');
      const defMines = s.width <= 6 ? 5 : (s.width >= 12 ? 22 : 10);
      const mineCount = s.variant === 'hard_puzzle'
        ? Math.round(defMines * 1.5)
        : (s.variant === 'easy_puzzle' ? Math.max(3, Math.floor(defMines / 2)) : defMines);
      const fixedSeed = s.mode === 'daily' ? (getDailySeedInt() + 777) : null;
      s.custom = {
        mineCount,
        fixedSeed,
        mines: null,
        minesPlaced: false,
        exploded: false,
        won: false
      };
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const digit = req.digit !== undefined && req.digit !== null ? Number(req.digit) : null;
      if (digit === null) return null;
      if (digit !== 1) return { valid: false, error: 'Use digit 1 to toggle a Minesweeper flag.' };
      const x = Number(req.x ?? 0);
      const y = Number(req.y ?? 0);
      if (!checkBounds(s.grid, x, y) || (s.grid[y][x] !== 'H' && s.grid[y][x] !== 'F')) {
        return { valid: false, error: 'Invalid move.' };
      }
      s.grid[y][x] = s.grid[y][x] === 'F' ? 'H' : 'F';
      s.lastMoveText = `${playerName} toggled flag at (${x}, ${y})`;
      s.lastMoveX = x;
      s.lastMoveY = y;
      return { valid: true, immediateDone: true };
    },
    isValidLoc(s, x, y) {
      return { valid: !s.custom.exploded && !s.custom.won && s.grid[y][x] === 'H', actualY: y };
    },
    applyPreparedMove(s, playerIndex, move) {
      if (!s.custom.minesPlaced) {
        msPlaceMines(s, move.x, move.y);
      }
      const mines = s.custom.mines;
      if (mines[move.y][move.x]) {
        s.custom.exploded = true;
        for (let ry = 0; ry < s.height; ry++) {
          for (let rx = 0; rx < s.width; rx++) {
            if (mines[ry][rx]) {
              s.grid[ry][rx] = (rx === move.x && ry === move.y) ? 'M' : '*';
            }
          }
        }
        return;
      }
      let newlyRevealed = 0;
      const visited = Array.from({ length: s.height }, () => new Array(s.width).fill(false));
      const queue = [[move.x, move.y]];
      visited[move.y][move.x] = true;
      let head = 0;
      while (head < queue.length) {
        const [cx, cy] = queue[head++];
        if (s.grid[cy][cx] !== 'H' || mines[cy][cx]) continue;
        const adj = msCountAdjacent(s.grid, mines, cx, cy);
        s.grid[cy][cx] = String(adj);
        newlyRevealed++;
        if (adj === 0) {
          for (let dx = -1; dx <= 1; dx++) {
            for (let dy = -1; dy <= 1; dy++) {
              if (dx === 0 && dy === 0) continue;
              const nx = cx + dx;
              const ny = cy + dy;
              if (checkBounds(s.grid, nx, ny) && !visited[ny][nx]) {
                visited[ny][nx] = true;
                queue.push([nx, ny]);
              }
            }
          }
        }
      }
      let pts = newlyRevealed * 10;
      const safeTotal = s.width * s.height - Math.min(s.custom.mineCount, s.width * s.height - 1);
      if (msCountRevealedSafe(s.grid) >= safeTotal) {
        s.custom.won = true;
        pts += 200;
      }
      if (playerIndex === 0) s.p1GamePoints += pts;
      else s.p2GamePoints += pts;
    },
    checkPreWinTerminal(s) {
      if (s.custom.exploded) {
        return { isDraw: true, message: '💥 Boom! Hit a mine.' };
      }
      return null;
    },
    getWinners(s) {
      if (s.custom.won) return [0];
      if (s.custom.exploded) return [0, 1];
      return [];
    },
    getHint(s, _playerIndex, stance) {
      let anyRevealed = false;
      let bestGuess = null;
      let bestRisk = 2.0;
      for (let y = 0; y < s.height; y++) {
        for (let x = 0; x < s.width; x++) {
          const v = (s.grid[y] && s.grid[y][x]) || 'H';
          if (v !== 'H' && v !== 'F') anyRevealed = true;
          if (v >= '1' && v <= '8') {
            const clue = Number(v);
            let flagged = 0;
            const hidden = [];
            for (let dy = -1; dy <= 1; dy++) {
              for (let dx = -1; dx <= 1; dx++) {
                if (dx === 0 && dy === 0) continue;
                const nx = x + dx, ny = y + dy;
                if (nx < 0 || nx >= s.width || ny < 0 || ny >= s.height) continue;
                const nv = (s.grid[ny] && s.grid[ny][nx]) || 'H';
                if (nv === 'F') flagged++;
                else if (nv === 'H') hidden.push({ x: nx, y: ny });
              }
            }
            if (hidden.length > 0) {
              if (flagged === clue) {
                return { x: hidden[0].x, y: hidden[0].y, hintType: 'solve', reason: `Guaranteed safe cell at (${hidden[0].x}, ${hidden[0].y}).`, stance: stance || 'neutral' };
              }
              if (flagged + hidden.length === clue) {
                return { x: hidden[0].x, y: hidden[0].y, digit: 1, hintType: 'solve', reason: `Guaranteed mine at (${hidden[0].x}, ${hidden[0].y}) — flag it!`, stance: stance || 'neutral' };
              }
              const risk = (clue - flagged) / hidden.length;
              if (risk < bestRisk) { bestRisk = risk; bestGuess = hidden[0]; }
            }
          }
        }
      }
      if (!anyRevealed) {
        const cx = Math.floor(s.width / 2), cy = Math.floor(s.height / 2);
        return { x: cx, y: cy, hintType: 'solve', reason: `First click is always safe — start near center (${cx}, ${cy}).`, stance: stance || 'neutral' };
      }
      if (bestGuess) {
        return { x: bestGuess.x, y: bestGuess.y, hintType: 'solve', reason: `Lowest-risk frontier cell at (${bestGuess.x}, ${bestGuess.y}) (~${Math.round(bestRisk * 100)}% mine chance).`, stance: stance || 'neutral' };
      }
      for (let y = 0; y < s.height; y++) {
        for (let x = 0; x < s.width; x++) {
          if ((s.grid[y][x] || 'H') === 'H') return { x, y, hintType: 'solve', reason: `Explore cell (${x}, ${y}).`, stance: stance || 'neutral' };
        }
      }
      return null;
    }
  },
  render(session, ctx) {
    const wrapper = document.createElement('div');
    wrapper.className = 'ms-wrapper';
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

    const toolbar = document.createElement('div');
    toolbar.className = 'ms-toolbar';

    const scorePill = document.createElement('span');
    scorePill.className = 'scrabble-score-pill active';
    scorePill.innerHTML = `Score: <strong>${session.player1GamePoints || 0}</strong>`;

    const btnFlag = document.createElement('button');
    btnFlag.type = 'button';
    btnFlag.className = `btn btn-xs ${ctx.minesweeperFlagMode ? 'btn-primary' : 'btn-secondary'}`;
    btnFlag.textContent = ctx.minesweeperFlagMode ? '🚩 Flag Mode: ON' : '⛏️ Reveal Mode';
    btnFlag.disabled = !canPlay;
    btnFlag.addEventListener('click', () => {
      ctx.minesweeperFlagMode = !ctx.minesweeperFlagMode;
      ctx.playSound('tap');
      ctx.renderBoard(session);
    });

    const btnLb = document.createElement('button');
    btnLb.type = 'button';
    btnLb.className = 'btn btn-xs btn-secondary';
    btnLb.textContent = '🏆 Ranks';
    btnLb.addEventListener('click', () => ctx.openLeaderboard('minesweeper', session.mode === 'daily' ? 'daily' : 'all'));

    toolbar.appendChild(scorePill);
    toolbar.appendChild(btnFlag);
    toolbar.appendChild(btnLb);
    wrapper.appendChild(toolbar);

    const grid = document.createElement('div');
    grid.className = 'ms-grid';
    grid.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;

    for (let y = 0; y < session.height; y++) {
      for (let x = 0; x < session.width; x++) {
        const val = (session.grid[y] && session.grid[y][x]) ? session.grid[y][x].trim() : 'H';
        const cell = document.createElement('button');
        cell.type = 'button';
        const isHint = ctx.activeHint && ctx.activeHint.x === x && ctx.activeHint.y === y;
        cell.className = 'ms-cell' + (isHint ? ' hint-cell' : '');

        if (val === 'H') {
          cell.textContent = '';
        } else if (val === 'F') {
          cell.textContent = '🚩';
        } else if (val === 'M' || val === '*') {
          cell.classList.add('revealed', 'mine');
          cell.textContent = val === 'M' ? '💥' : '💣';
        } else {
          cell.classList.add('revealed');
          if (val !== '0') {
            cell.classList.add(`n${val}`);
            cell.textContent = val;
          }
        }

        if (canPlay && (val === 'H' || val === 'F')) {
          cell.addEventListener('click', () => {
            if (ctx.minesweeperFlagMode) {
              ctx.submitSudokuMove(x, y, 1);
            } else if (val === 'H') {
              ctx.submitMove(x, y);
            }
          });
          cell.addEventListener('contextmenu', (e) => {
            e.preventDefault();
            ctx.submitSudokuMove(x, y, 1);
          });
        } else {
          cell.disabled = true;
        }

        grid.appendChild(cell);
      }
    }

    wrapper.appendChild(grid);
    ctx.boardContainer.appendChild(wrapper);
  }
};
