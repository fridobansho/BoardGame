import { randInt, shuffleArray } from './shared.js';
import { createShuffledDeck, parseCard } from './card-ui.js';

function getMemoryState(s) {
  if (s.customState && Array.isArray(s.customState.matched)) return s.customState;
  if (s.extraState && s.extraState.matched) {
    return {
      visible: JSON.parse(s.extraState.visible),
      matched: JSON.parse(s.extraState.matched),
      firstPick: Number(s.extraState.firstPick ?? -1),
      secondPick: Number(s.extraState.secondPick ?? -1),
      scores: JSON.parse(s.extraState.scores || '[0,0]')
    };
  }
  return { visible: [], matched: [], firstPick: -1, secondPick: -1, scores: [0, 0] };
}

export default {
  meta: {
    id: 'memory',
    name: 'Memory / Concentration',
    shortName: 'Memory',
    icon: '🎴',
    category: 'card',
    categoryLabel: 'Card Games',
    categoryIcon: '🃏',
    packId: 'card-games',
    packName: 'Card Games Pack',
    isBuiltIn: false,
    supportsDaily: false,
    supportsSolo: true,
    supportsHeadToHead: true,
    isScoredGame: true,
    defaultWidth: 4,
    defaultHeight: 4,
    aliases: ['concentration'],
    variants: [
      { id: 'standard', icon: '🎴', label: 'Standard Pairs', desc: 'Flip two cards per turn; matching pairs score a point and grant another turn.' }
    ],
    gridOptions: [
      { label: '4×4 (8 Pairs)', width: 4, height: 4 },
      { label: '6×4 (12 Pairs)', width: 6, height: 4 }
    ],
    rules: '🎴 MEMORY / CONCENTRATION:\nFlip 2 cards per turn to find matching pairs. Match a pair to score and go again!'
  },
  engine: {
    normalizeConfig({ customWidth }) {
      const w = customWidth === 6 ? 6 : 4;
      return { variant: 'standard', width: w, height: 4 };
    },
    initializeBoard(s) {
      const total = s.width * s.height;
      const pairs = total / 2;
      const base = createShuffledDeck(Math.random, true).slice(0, pairs);
      const hidden = shuffleArray([...base, ...base]);
      s.customState = {
        hidden,
        matched: new Array(total).fill(false),
        firstPick: -1,
        secondPick: -1,
        scores: [0, 0]
      };
      for (let y = 0; y < s.height; y++)
        for (let x = 0; x < s.width; x++)
          s.grid[y][x] = '?';
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const st = s.customState;
      if (req.x < 0 || req.x >= s.width || req.y < 0 || req.y >= s.height) return { valid: false, error: 'Out of bounds.' };
      const idx = req.y * s.width + req.x;
      if (st.matched[idx] || idx === st.firstPick) return { valid: false, error: 'Card already revealed.' };
      return { valid: true, move: { type: 'loc', x: req.x, y: req.y }, actualX: req.x, actualY: req.y, moveText: `${playerName} flipped (${req.x}, ${req.y})` };
    },
    applyPreparedMove(s, playerIndex, move) {
      const st = s.customState;
      const idx = move.y * s.width + move.x;
      let keepTurn = false;

      if (st.firstPick === -1) {
        st.secondPick = -1;
        st.firstPick = idx;
        keepTurn = true;
      } else {
        st.secondPick = idx;
        if (st.hidden[st.firstPick] === st.hidden[st.secondPick]) {
          st.matched[st.firstPick] = true;
          st.matched[st.secondPick] = true;
          st.scores[playerIndex]++;
          st.firstPick = -1;
          st.secondPick = -1;
          keepTurn = !st.matched.every(Boolean);
        } else {
          st.firstPick = -1;
          st.secondPick = -1;
          keepTurn = false;
        }
      }

      s.p1GamePoints = st.scores[0];
      s.p2GamePoints = st.scores[1];
      for (let y = 0; y < s.height; y++) {
        for (let x = 0; x < s.width; x++) {
          const i = y * s.width + x;
          const show = st.matched[i] || i === st.firstPick || i === st.secondPick;
          s.grid[y][x] = show ? st.hidden[i] : '?';
        }
      }
      st._keepTurn = keepTurn;
    },
    shouldKeepTurn(s) {
      return { keepTurn: !!s.customState?._keepTurn };
    },
    getWinners(s) {
      const st = s.customState;
      if (!st.matched.every(Boolean)) return [];
      if (s.mode === 'solo') return [0];
      if (st.scores[0] > st.scores[1]) return [0];
      if (st.scores[1] > st.scores[0]) return [1];
      return [0, 1];
    },
    selectAiMove(s) {
      const st = s.customState;
      const legal = [];
      for (let y = 0; y < s.height; y++) {
        for (let x = 0; x < s.width; x++) {
          const i = y * s.width + x;
          if (!st.matched[i] && i !== st.firstPick) legal.push({ x, y });
        }
      }
      if (legal.length === 0) return null;
      return { type: 'loc', ...legal[randInt(legal.length)] };
    }
  },
  render(session, ctx) {
    const st = getMemoryState(session);
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

    const grid = document.createElement('div');
    grid.className = 'memory-grid';
    grid.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;

    for (let y = 0; y < session.height; y++) {
      for (let x = 0; x < session.width; x++) {
        const idx = y * session.width + x;
        const isMatched = st.matched[idx];
        const isShown = isMatched || idx === st.firstPick || idx === st.secondPick;
        const code = (st.visible && st.visible[idx]) || (session.grid?.[y]?.[x]) || '?';
        const info = (isShown && code !== '?' && code !== 'BACK') ? parseCard(code) : null;

        const card = document.createElement('button');
        card.type = 'button';
        card.className = 'memory-card' +
          (info ? ` revealed${info.isRed ? ' red' : ''}` : ' face-down') +
          (isMatched ? ' matched' : '');

        card.textContent = info ? info.label : '🎴';
        card.disabled = !canPlay || isMatched || idx === st.firstPick;
        card.addEventListener('click', () => {
          if (canPlay && !isMatched && idx !== st.firstPick) {
            ctx.submitMove(x, y);
          }
        });
        grid.appendChild(card);
      }
    }
    ctx.boardContainer.appendChild(grid);
  }
};
