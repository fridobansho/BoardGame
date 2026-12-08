import { WORDLE_ANSWERS, getDailyWordleAnswer, isValidWordleGuess } from '../offline-dictionaries.js';
import { randInt } from './shared.js';

export default {
  meta: {
    id: 'wordle',
    name: 'Wordle',
    shortName: 'Wordle',
    icon: '🟩',
    category: 'puzzles',
    supportsDaily: true,
    supportsSolo: true,
    supportsAiVsAi: false,
    supportsHeadToHead: false,
    supportsUndo: false,
    incrementGameNumberOnDailyReset: true,
    dedupeDailyLeaderboard: true,
    isScoredGame: true,
    defaultWidth: 5,
    defaultHeight: 6,
    aliases: ['wordguess'],
    variants: [
      { id: 'standard', icon: '🟩', label: 'Standard', desc: 'Guess the 5-letter English word in 6 tries.' },
      { id: 'any_word', icon: '🔤', label: 'Any 5 Letters', desc: 'Allow any 5-letter A–Z combination as a guess.' }
    ],
    gridOptions: null,
    rules: '🟩 WORDLE:\nGuess the secret 5-letter word in 6 tries.\n🟩 Green = right letter, right spot.\n🟨 Yellow = right letter, wrong spot.\n⬛ Gray = letter not in word.'
  },
  engine: {
    normalizeConfig({ variant }) {
      return { variant, width: 5, height: 6 };
    },
    initializeBoard(s) {
      const secretWord = s.mode === 'daily'
        ? getDailyWordleAnswer()
        : (WORDLE_ANSWERS.length > 0 ? WORDLE_ANSWERS[randInt(WORDLE_ANSWERS.length)] : 'CRANE');
      s.custom = {
        secretWord,
        currentRow: 0,
        isSolved: false
      };
    },
    getInvalidMoveMessage(variant) {
      return variant === 'any_word'
        ? 'Enter any 5 letters (A-Z).'
        : 'Not in word list. Enter a valid 5-letter English word.';
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const placements = Array.isArray(req.placements) ? req.placements : null;
      if (!placements || placements.length === 0) {
        return { valid: false, error: 'Submit a 5-letter word.' };
      }
      const normPlacements = [];
      for (const p of placements) {
        const letter = String(p.letter || '').trim().toUpperCase();
        if (letter.length !== 1 || letter < 'A' || letter > 'Z') {
          return { valid: false, error: 'Invalid tile letter.' };
        }
        normPlacements.push({ x: Number(p.x), y: Number(p.y), letter });
      }
      if (s.custom.isSolved || s.custom.currentRow >= 6 || normPlacements.length !== 5) {
        return { valid: false, error: this.getInvalidMoveMessage(s.variant) };
      }
      const ordered = [...normPlacements].sort((a, b) => a.x - b.x);
      for (let i = 0; i < 5; i++) {
        if (ordered[i].x !== i || ordered[i].y !== s.custom.currentRow) {
          return { valid: false, error: this.getInvalidMoveMessage(s.variant) };
        }
      }
      const guess = ordered.map(p => p.letter).join('');
      if (s.variant !== 'any_word' && !isValidWordleGuess(guess)) {
        return { valid: false, error: this.getInvalidMoveMessage(s.variant) };
      }
      return {
        valid: true,
        move: { type: 'word', isPass: false, placements: ordered, guess },
        actualX: ordered[0].x,
        actualY: ordered[0].y,
        moveText: `${playerName} guessed ${guess}`
      };
    },
    applyPreparedMove(s, playerIndex, move) {
      const guess = move.guess;
      const secret = s.custom.secretWord;
      const status = new Array(5).fill('B');
      const rem = new Array(26).fill(0);
      for (let i = 0; i < 5; i++) {
        if (guess[i] === secret[i]) status[i] = 'G';
        else rem[secret.charCodeAt(i) - 65]++;
      }
      for (let i = 0; i < 5; i++) {
        if (status[i] === 'G') continue;
        const idx = guess.charCodeAt(i) - 65;
        if (rem[idx] > 0) {
          status[i] = 'Y';
          rem[idx]--;
        }
      }
      const r = s.custom.currentRow;
      for (let i = 0; i < 5; i++) {
        s.grid[r][i] = `${status[i]}${guess[i]}`;
      }
      s.custom.currentRow++;
      if (guess === secret) {
        s.custom.isSolved = true;
        const pts = Math.max(250, 1000 - (s.custom.currentRow - 1) * 150);
        if (playerIndex === 0) s.p1GamePoints += pts;
        else s.p2GamePoints += pts;
      }
    },
    checkPreWinTerminal(s) {
      if (!s.custom.isSolved && s.custom.currentRow >= 6) {
        return { isDraw: true, message: `Out of guesses! The word was ${s.custom.secretWord}.` };
      }
      return null;
    },
    getWinners(s) {
      return s.custom.isSolved ? [0] : [];
    },
    getHint(s, _playerIndex, stance) {
      let nextRow = 0;
      const constraints = [];
      for (let y = 0; y < s.height; y++) {
        let g = '', fb = '', ok = true;
        for (let x = 0; x < 5; x++) {
          const v = (s.grid[y] && s.grid[y][x]) || '';
          if (v.length < 2) { ok = false; break; }
          fb += v[0]; g += v[1];
        }
        if (ok) { constraints.push({ g, fb }); nextRow = y + 1; }
        else break;
      }
      if (nextRow >= s.height) return null;

      function matches(cand, guess, feedback) {
        const rem = new Array(26).fill(0);
        for (let i = 0; i < 5; i++) {
          if (feedback[i] === 'G') { if (cand[i] !== guess[i]) return false; }
          else { if (cand[i] === guess[i]) return false; rem[cand.charCodeAt(i) - 65]++; }
        }
        for (let i = 0; i < 5; i++) {
          if (feedback[i] === 'Y') {
            const idx = guess.charCodeAt(i) - 65;
            if (rem[idx] <= 0) return false;
            rem[idx]--;
          }
        }
        for (let i = 0; i < 5; i++) {
          if (feedback[i] === 'B' && rem[guess.charCodeAt(i) - 65] > 0) return false;
        }
        return true;
      }

      const cands = WORDLE_ANSWERS.filter(w => constraints.every(c => matches(w, c.g, c.fb)));
      if (cands.length === 0) {
        return { suggestedText: 'CRANE', hintType: 'solve', reason: "Try 'CRANE' to gather clues.", stance: stance || 'neutral' };
      }
      const freq = new Array(26).fill(0);
      for (const w of cands) for (let i = 0; i < 5; i++) freq[w.charCodeAt(i) - 65]++;
      let best = cands[0], bestScore = -1;
      for (const w of cands) {
        let mask = 0, sc = 0;
        for (let i = 0; i < 5; i++) {
          const idx = w.charCodeAt(i) - 65;
          if ((mask & (1 << idx)) === 0) { mask |= (1 << idx); sc += freq[idx]; }
        }
        if (sc > bestScore) { bestScore = sc; best = w; }
      }
      const placements = [];
      for (let i = 0; i < 5; i++) placements.push({ x: i, y: nextRow, letter: best[i] });
      return {
        x: 0, y: nextRow, placements, suggestedText: best,
        hintType: 'solve',
        reason: `Try '${best}' (${cands.length} possible answer${cands.length === 1 ? '' : 's'} remaining).`,
        stance: stance || 'neutral'
      };
    }
  },
  render(session, ctx) {
    const wrapper = document.createElement('div');
    wrapper.className = 'wordle-wrapper';
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;

    const hud = document.createElement('div');
    hud.className = 'sudoku-hud';
    hud.innerHTML = `
      <span class="scrabble-score-pill active">${ctx.escapeHtml(session.player1Name)}: <strong>${session.player1GamePoints || 0} pts</strong></span>
      <button type="button" class="btn btn-xs btn-secondary wordle-lb-btn">🏆 Leaderboard</button>
    `;
    const lbBtn = hud.querySelector('.wordle-lb-btn');
    if (lbBtn) {
      lbBtn.addEventListener('click', () => ctx.openLeaderboard('wordle', session.mode === 'daily' ? 'daily' : 'all'));
    }
    wrapper.appendChild(hud);

    if (session.status === 'Draw' && session.lastMoveText) {
      const revealBanner = document.createElement('div');
      revealBanner.className = 'wordle-reveal-banner';
      revealBanner.textContent = `📖 ${session.lastMoveText}`;
      wrapper.appendChild(revealBanner);
    }

    let activeRow = session.height;
    const keyStates = {};
    const priority = { green: 3, yellow: 2, gray: 1 };

    for (let y = 0; y < session.height; y++) {
      const first = (session.grid[y] && session.grid[y][0]) ? session.grid[y][0].trim() : '';
      if (!first && activeRow === session.height) {
        activeRow = y;
      }
    }

    const grid = document.createElement('div');
    grid.className = 'wordle-grid';
    for (let y = 0; y < session.height; y++) {
      for (let x = 0; x < session.width; x++) {
        const raw = (session.grid[y] && session.grid[y][x]) ? session.grid[y][x].trim() : '';
        const cell = document.createElement('div');
        cell.className = 'wordle-cell';
        if (raw.length === 2) {
          const code = raw[0];
          const ch = raw[1];
          const cls = code === 'G' ? 'green' : (code === 'Y' ? 'yellow' : 'gray');
          cell.classList.add(cls);
          cell.textContent = ch;
          if (!keyStates[ch] || priority[cls] > priority[keyStates[ch]]) {
            keyStates[ch] = cls;
          }
        } else if (canPlay && y === activeRow && x < ctx.wordleCurrentGuess.length) {
          cell.classList.add('filled');
          cell.textContent = ctx.wordleCurrentGuess[x];
        }
        grid.appendChild(cell);
      }
    }
    wrapper.appendChild(grid);

    const kbRows = [
      ['Q', 'W', 'E', 'R', 'T', 'Y', 'U', 'I', 'O', 'P'],
      ['A', 'S', 'D', 'F', 'G', 'H', 'J', 'K', 'L'],
      ['ENTER', 'Z', 'X', 'C', 'V', 'B', 'N', 'M', '⌫']
    ];
    const kb = document.createElement('div');
    kb.className = 'wordle-keyboard';

    const submitWordleGuess = () => {
      if (!canPlay || ctx.moveInFlight || activeRow >= session.height) return;
      if (ctx.wordleCurrentGuess.length < 5) {
        ctx.showSpeechBubble?.('Not enough letters (need 5).', 'Rules');
        ctx.triggerHaptic?.([20, 20]);
        return;
      }
      const placements = Array.from(ctx.wordleCurrentGuess).map((ch, x) => ({ x, y: activeRow, letter: ch }));
      ctx.submitWordMove(placements, false);
    };

    kbRows.forEach(rowKeys => {
      const rowEl = document.createElement('div');
      rowEl.className = 'wordle-kb-row';
      rowKeys.forEach(k => {
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'wordle-key' + (k.length > 1 || k === '⌫' ? ' wide' : '');
        if (k.length === 1 && keyStates[k]) {
          btn.classList.add(keyStates[k]);
        }
        btn.textContent = k;
        btn.disabled = !canPlay;
        btn.addEventListener('click', () => {
          if (!canPlay || ctx.moveInFlight) return;
          if (k === 'ENTER') {
            submitWordleGuess();
          } else if (k === '⌫') {
            if (ctx.wordleCurrentGuess.length > 0) {
              ctx.wordleCurrentGuess = ctx.wordleCurrentGuess.slice(0, -1);
              ctx.playSound('tap');
              ctx.renderBoard(session);
            }
          } else if (ctx.wordleCurrentGuess.length < 5) {
            ctx.wordleCurrentGuess += k;
            ctx.playSound('tap');
            ctx.renderBoard(session);
          }
        });
        rowEl.appendChild(btn);
      });
      kb.appendChild(rowEl);
    });
    wrapper.appendChild(kb);
    ctx.boardContainer.appendChild(wrapper);
  }
};
