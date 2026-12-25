import { createSeededRng, getDailySeedInt } from './shared.js';

const COLORS = ['R', 'G', 'B', 'Y', 'O', 'P'];
const CODE_LEN = 4;
const MAX_ROWS = 10;

function getMmState(s) {
  if (s.customState && Array.isArray(s.customState.feedback)) return s.customState;
  if (s.extraState && s.extraState.feedback) {
    return {
      feedback: JSON.parse(s.extraState.feedback),
      currentRow: Number(s.extraState.currentRow || 0),
      solved: s.extraState.solved === '1',
      secret: s.extraState.secret || ''
    };
  }
  return { feedback: [], currentRow: 0, solved: false, secret: '' };
}

export default {
  meta: {
    id: 'mastermind',
    name: 'Mastermind',
    shortName: 'Mastermind',
    icon: '🔍',
    category: 'deduction',
    categoryLabel: 'Deduction',
    categoryIcon: '🔍',
    packId: 'deduction',
    packName: 'Deduction Pack',
    isBuiltIn: false,
    supportsDaily: true,
    supportsSolo: true,
    supportsHeadToHead: false,
    supportsAiVsAi: false,
    supportsUndo: false,
    isScoredGame: true,
    defaultWidth: 4,
    defaultHeight: 10,
    aliases: [],
    variants: [
      { id: 'standard', icon: '🔍', label: 'Standard (6 Colors)', desc: 'Crack the 4-peg secret code in 10 guesses.' }
    ],
    rules: '🔍 MASTERMIND:\nGuess the 4-color secret code in 10 tries. ⚫ = right color & spot, ⚪ = right color, wrong spot.'
  },
  engine: {
    normalizeConfig() {
      return { variant: 'standard', width: 4, height: 10 };
    },
    initializeBoard(s) {
      const rng = s.mode === 'daily' ? createSeededRng(getDailySeedInt(new Date(), 303)) : Math.random;
      let secret = '';
      for (let i = 0; i < CODE_LEN; i++) secret += COLORS[Math.floor(rng() * COLORS.length)];
      s.customState = { secret, currentRow: 0, solved: false, feedback: [] };
      for (let y = 0; y < MAX_ROWS; y++)
        for (let x = 0; x < CODE_LEN; x++) s.grid[y][x] = ' ';
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const st = s.customState;
      if (st.solved || st.currentRow >= MAX_ROWS) return { valid: false, error: 'Game over.' };
      const pls = req.placements;
      if (!Array.isArray(pls) || pls.length !== CODE_LEN) return { valid: false, error: 'Submit 4 color pegs.' };
      const ordered = [...pls].sort((a, b) => a.x - b.x);
      for (let i = 0; i < CODE_LEN; i++) {
        if (ordered[i].x !== i || ordered[i].y !== st.currentRow || !COLORS.includes(String(ordered[i].letter).toUpperCase())) {
          return { valid: false, error: 'Invalid Mastermind guess.' };
        }
      }
      return {
        valid: true,
        move: { type: 'word', placements: ordered },
        actualX: 0,
        actualY: st.currentRow,
        moveText: `${playerName} guessed ${ordered.map(p => String(p.letter).toUpperCase()).join('')}`
      };
    },
    applyPreparedMove(s, playerIndex, move) {
      const st = s.customState;
      const guess = move.placements.map(p => String(p.letter).toUpperCase());
      guess.forEach((ch, x) => { s.grid[st.currentRow][x] = ch; });

      let exact = 0;
      const secRem = {};
      const gRem = {};
      for (let i = 0; i < CODE_LEN; i++) {
        if (guess[i] === st.secret[i]) exact++;
        else {
          secRem[st.secret[i]] = (secRem[st.secret[i]] || 0) + 1;
          gRem[guess[i]] = (gRem[guess[i]] || 0) + 1;
        }
      }
      let colorOnly = 0;
      for (const k of Object.keys(gRem)) {
        colorOnly += Math.min(gRem[k], secRem[k] || 0);
      }
      st.feedback.push([exact, colorOnly]);
      st.solved = exact === CODE_LEN;
      st.currentRow++;
      s.p1GamePoints = st.solved ? Math.max(100, 1000 - (st.currentRow - 1) * 90) : 0;
    },
    checkPreWinTerminal(s) {
      const st = s.customState;
      if (!st.solved && st.currentRow >= MAX_ROWS) {
        return { isDraw: true, precedesWinCheck: true, message: `Out of guesses! Secret code was ${st.secret}.` };
      }
      return null;
    },
    getWinners(s) {
      const st = s.customState;
      if (st.solved) return [0];
      if (st.currentRow >= MAX_ROWS) return [0, 1];
      return [];
    },
    getHint(s, _playerIndex, stance) {
      const st = s.customState;
      if (st.solved || st.currentRow >= MAX_ROWS) return null;
      const colors = ['R', 'G', 'B', 'Y', 'O', 'P'];
      if (st.currentRow === 0) {
        const opener = 'RRGB';
        return {
          x: 0, y: 0,
          placements: opener.split('').map((l, i) => ({ x: i, y: 0, letter: l })),
          suggestedText: opener,
          hintType: 'solve',
          reason: "Strong opening guess 'RRGB' (tests 3 colors with a pair).",
          stance: stance || 'neutral'
        };
      }
      const history = [];
      for (let r = 0; r < st.currentRow; r++) {
        let g = '';
        for (let c = 0; c < CODE_LEN; c++) g += (s.grid[r][c] || 'R');
        history.push({ g, ex: st.feedback[r][0], co: st.feedback[r][1] });
      }
      function matches(cand, guess, ex, co) {
        let exact = 0;
        const cRem = {}, gRem = {};
        for (let i = 0; i < CODE_LEN; i++) {
          if (cand[i] === guess[i]) exact++;
          else { cRem[cand[i]] = (cRem[cand[i]] || 0) + 1; gRem[guess[i]] = (gRem[guess[i]] || 0) + 1; }
        }
        if (exact !== ex) return false;
        let color = 0;
        for (const k of Object.keys(gRem)) color += Math.min(gRem[k], cRem[k] || 0);
        return color === co;
      }
      const cands = [];
      for (const a of colors) for (const b of colors) for (const c of colors) for (const d of colors) {
        const cand = a + b + c + d;
        if (history.every(h => matches(cand, h.g, h.ex, h.co))) cands.push(cand);
      }
      const best = cands[0] || 'RRGB';
      return {
        x: 0, y: st.currentRow,
        placements: best.split('').map((l, i) => ({ x: i, y: st.currentRow, letter: l })),
        suggestedText: best,
        hintType: 'solve',
        reason: `Try '${best}' (${cands.length} consistent code${cands.length === 1 ? '' : 's'} remaining).`,
        stance: stance || 'neutral'
      };
    }
  },
  render(session, ctx) {
    const st = getMmState(session);
    const canPlay = session.status === 'InProgress' && !ctx.isSpectator && ctx.replayIndex === null;
    if (!ctx.mmDraft || ctx.mmDraftRow !== st.currentRow) {
      ctx.mmDraft = ['R', 'G', 'B', 'Y'];
      ctx.mmDraftRow = st.currentRow;
    }

    const wrap = document.createElement('div');
    wrap.className = 'mm-wrap';

    const rowsEl = document.createElement('div');
    rowsEl.className = 'mm-rows';

    for (let r = 0; r < MAX_ROWS; r++) {
      const rowEl = document.createElement('div');
      const isCurrent = canPlay && r === st.currentRow;
      rowEl.className = 'mm-row' + (isCurrent ? ' active' : '');

      const num = document.createElement('span');
      num.textContent = String(r + 1);
      num.style.fontSize = '0.78rem';
      num.style.opacity = '0.65';
      rowEl.appendChild(num);

      for (let c = 0; c < CODE_LEN; c++) {
        const peg = document.createElement('button');
        peg.type = 'button';
        const val = isCurrent ? ctx.mmDraft[c] : (session.grid?.[r]?.[c] || ' ');
        peg.className = 'mm-peg' + (val && val !== ' ' ? ` ${val}` : '');
        peg.disabled = !isCurrent;
        if (isCurrent) {
          peg.title = 'Click to cycle color';
          peg.addEventListener('click', () => {
            const idx = COLORS.indexOf(ctx.mmDraft[c]);
            ctx.mmDraft[c] = COLORS[(idx + 1) % COLORS.length];
            ctx.renderBoard(session);
          });
        }
        rowEl.appendChild(peg);
      }

      const fb = document.createElement('div');
      fb.className = 'mm-feedback';
      if (st.feedback[r]) {
        const [exact, colorOnly] = st.feedback[r];
        fb.textContent = '⚫'.repeat(exact) + '⚪'.repeat(colorOnly);
      }
      rowEl.appendChild(fb);
      rowsEl.appendChild(rowEl);
    }

    wrap.appendChild(rowsEl);

    if (canPlay) {
      const palette = document.createElement('div');
      palette.className = 'mm-palette';
      const btnSubmit = document.createElement('button');
      btnSubmit.type = 'button';
      btnSubmit.className = 'btn btn-primary btn-sm';
      btnSubmit.textContent = '✓ Submit Guess';
      btnSubmit.addEventListener('click', () => {
        const placements = ctx.mmDraft.map((letter, x) => ({ x, y: st.currentRow, letter }));
        ctx.submitMove(0, st.currentRow, { placements });
      });
      palette.appendChild(btnSubmit);
      wrap.appendChild(palette);
    } else if (st.secret) {
      const rev = document.createElement('div');
      rev.textContent = `Secret Code: ${st.secret}`;
      wrap.appendChild(rev);
    }

    ctx.boardContainer.appendChild(wrap);
  }
};
