import { createSeededRng, getDailySeedInt } from './shared.js';
import { SUITS, SUIT_SYMBOLS, parseCard, renderCardEl } from './card-ui.js';

function getSpiderState(s) {
  if (s.customState && Array.isArray(s.customState.tableau)) return s.customState;
  if (s.extraState && s.extraState.tableau) {
    return {
      stock: JSON.parse(s.extraState.stock),
      tableau: JSON.parse(s.extraState.tableau),
      completedSuits: JSON.parse(s.extraState.completedSuits || '[]'),
      score: Number(s.extraState.score || 500),
      suitCount: Number(s.extraState.suitCount || 1)
    };
  }
  return {
    stock: [],
    tableau: Array.from({ length: 10 }, () => []),
    completedSuits: [],
    score: 500,
    suitCount: 1
  };
}

function createSpiderDeck(suitCount, rng) {
  const deck = [];
  const decksPerSuit = 8 / suitCount;
  for (let s = 0; s < suitCount; s++) {
    for (let d = 0; d < decksPerSuit; d++) {
      for (let r = 1; r <= 13; r++) {
        deck.push(`${SUITS[s]}${String(r).padStart(2, '0')}D`);
      }
    }
  }
  for (let i = deck.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [deck[i], deck[j]] = [deck[j], deck[i]];
  }
  return deck;
}

function isMovableRun(col, startIdx) {
  if (startIdx < 0 || startIdx >= col.length) return false;
  const first = parseCard(col[startIdx]);
  if (!first.faceUp) return false;
  let prevRank = first.rank;
  for (let i = startIdx + 1; i < col.length; i++) {
    const c = parseCard(col[i]);
    if (!c.faceUp || c.suit !== first.suit || c.rank !== prevRank - 1) return false;
    prevRank = c.rank;
  }
  return true;
}

function canMoveToCol(st, leadCode, destColIdx) {
  const dest = st.tableau[destColIdx];
  if (dest.length === 0) return true;
  const lead = parseCard(leadCode);
  const top = parseCard(dest[dest.length - 1]);
  return top.faceUp && lead.rank === top.rank - 1;
}

function checkCompletedRun(st, colIdx) {
  const col = st.tableau[colIdx];
  if (col.length < 13) return false;
  const start = col.length - 13;
  const first = parseCard(col[start]);
  if (!first.faceUp || first.rank !== 13) return false;
  for (let i = 0; i < 13; i++) {
    const c = parseCard(col[start + i]);
    if (!c.faceUp || c.suit !== first.suit || c.rank !== 13 - i) return false;
  }
  col.splice(start, 13);
  st.completedSuits.push(first.suit);
  st.score += 100;
  if (col.length > 0 && !parseCard(col[col.length - 1]).faceUp) {
    col[col.length - 1] = col[col.length - 1].slice(0, 3) + 'U';
  }
  return true;
}

export default {
  meta: {
    id: 'spider',
    name: 'Spider Solitaire',
    shortName: 'Spider',
    icon: '🕷️',
    category: 'card',
    categoryLabel: 'Card Games',
    categoryIcon: '🃏',
    packId: 'card-games',
    packName: 'Card Games Pack',
    isBuiltIn: false,
    supportsDaily: true,
    supportsSolo: true,
    supportsHeadToHead: false,
    supportsAiVsAi: false,
    isScoredGame: true,
    defaultWidth: 10,
    defaultHeight: 1,
    aliases: [],
    variants: [
      { id: '1suit', icon: '♠️', label: '1 Suit (♠)', desc: 'All 8 decks in Spades—ideal for learning Spider strategy.' },
      { id: '2suit', icon: '♥️', label: '2 Suits (♠ ♥)', desc: 'Four decks each of Spades and Hearts for balanced challenge.' },
      { id: '4suit', icon: '🃏', label: '4 Suits (♠ ♥ ♦ ♣)', desc: 'Two full 52-card decks—the classic master Spider challenge.' }
    ],
    rules: '🕷️ SPIDER SOLITAIRE:\nBuild 8 complete K→A same-suit runs in the tableau to clear them. Deal 10 cards from stock when stuck.'
  },
  engine: {
    normalizeConfig({ variant }) {
      const v = variant === '2suit' || variant === '4suit' ? variant : '1suit';
      return { variant: v, width: 10, height: 1 };
    },
    initializeBoard(s) {
      const suitCount = s.variant === '2suit' ? 2 : (s.variant === '4suit' ? 4 : 1);
      const rng = s.mode === 'daily' ? createSeededRng(getDailySeedInt(new Date(), 150 + suitCount)) : Math.random;
      const deck = createSpiderDeck(suitCount, rng);
      const tableau = Array.from({ length: 10 }, () => []);
      let idx = 0;
      for (let col = 0; col < 10; col++) {
        const count = col < 4 ? 6 : 5;
        for (let r = 0; r < count; r++) {
          const c = deck[idx++];
          tableau[col].push(c.slice(0, 3) + (r === count - 1 ? 'U' : 'D'));
        }
      }
      const stock = deck.slice(idx);
      s.customState = { stock, tableau, completedSuits: [], score: 500, suitCount };
      s.p1GamePoints = 500;
      for (let x = 0; x < 10; x++) s.grid[0][x] = tableau[x][tableau[x].length - 1] || ' ';
    },
    validateSpecialMove(s, _playerIndex, req, playerName = 'Player') {
      const st = s.customState;
      if (req.toX == null) {
        if (st.stock.length < 10) return { valid: false, error: 'No more deals left in stock.' };
        const total = st.tableau.reduce((sum, c) => sum + c.length, 0);
        if (total >= 10 && st.tableau.some(c => c.length === 0)) {
          return { valid: false, error: 'Fill all empty columns before dealing from stock.' };
        }
        return { valid: true, move: { type: 'loc', x: 0, y: 0 }, actualX: 0, actualY: 0, moveText: `${playerName} dealt 10 cards` };
      }
      if (req.x < 0 || req.x >= 10 || req.toX < 0 || req.toX >= 10 || req.x === req.toX) {
        return { valid: false, error: 'Invalid column.' };
      }
      const src = st.tableau[req.x];
      if (req.y < 0 || req.y >= src.length || !isMovableRun(src, req.y)) {
        return { valid: false, error: 'Select a face-up same-suit descending run.' };
      }
      if (!canMoveToCol(st, src[req.y], req.toX)) {
        return { valid: false, error: 'Card must be one rank lower than destination.' };
      }
      return { valid: true, move: { type: 'piece', fromX: req.x, fromY: req.y, toX: req.toX, toY: 0 }, actualX: req.toX, actualY: 0, moveText: `${playerName} moved run to column ${req.toX + 1}` };
    },
    applyPreparedMove(s, _playerIndex, move) {
      const st = s.customState;
      if (move.type === 'loc') {
        for (let col = 0; col < 10 && st.stock.length > 0; col++) {
          const c = st.stock.pop();
          st.tableau[col].push(c.slice(0, 3) + 'U');
          checkCompletedRun(st, col);
        }
        st.score = Math.max(0, st.score - 1);
      } else {
        const src = st.tableau[move.fromX];
        const cards = src.splice(move.fromY);
        if (src.length > 0 && !parseCard(src[src.length - 1]).faceUp) {
          src[src.length - 1] = src[src.length - 1].slice(0, 3) + 'U';
        }
        st.tableau[move.toX].push(...cards);
        st.score = Math.max(0, st.score - 1);
        checkCompletedRun(st, move.toX);
      }
      s.p1GamePoints = st.score;
      for (let x = 0; x < 10; x++) s.grid[0][x] = st.tableau[x][st.tableau[x].length - 1] || ' ';
    },
    getWinners(s) {
      return s.customState.completedSuits.length === 8 ? [0] : [];
    },
    getHint(s, _playerIndex, stance) {
      const st = s.customState;
      const valid = (fx, fy, tx) => this.validateSpecialMove(s, 0, { x: fx, y: fy, toX: tx, toY: 0 }).valid;
      for (let col = 0; col < 10; col++) {
        const pile = st.tableau[col];
        for (let y = 0; y < pile.length; y++) {
          if (!isMovableRun(pile, y)) continue;
          const suit = parseCard(pile[y]).suit;
          for (let d = 0; d < 10; d++) {
            if (d === col || st.tableau[d].length === 0) continue;
            if (valid(col, y, d) && parseCard(st.tableau[d][st.tableau[d].length - 1]).suit === suit) {
              return { x: col, y, toX: d, toY: 0, hintType: 'solve', reason: `Build same-suit run from column ${col + 1} onto column ${d + 1}.`, stance: stance || 'neutral' };
            }
          }
        }
      }
      for (let col = 0; col < 10; col++) {
        const pile = st.tableau[col];
        for (let y = 0; y < pile.length; y++) {
          for (let d = 0; d < 10; d++) {
            if (d === col || (y === 0 && st.tableau[d].length === 0)) continue;
            if (valid(col, y, d)) {
              return { x: col, y, toX: d, toY: 0, hintType: 'solve', reason: `Move card(s) from column ${col + 1} to column ${d + 1}.`, stance: stance || 'neutral' };
            }
          }
        }
      }
      if (this.validateSpecialMove(s, 0, { x: 0, y: 0 }).valid) {
        return { x: 0, y: 0, hintType: 'solve', reason: 'Deal 10 cards from the Stock.', stance: stance || 'neutral' };
      }
      return null;
    }
  },
  render(session, ctx) {
    const st = getSpiderState(session);
    const canPlay = session.status === 'InProgress' && !ctx.isSpectator && ctx.replayIndex === null;
    const sel = ctx.cardSelection || null;

    const table = document.createElement('div');
    table.className = 'card-table spider-table';

    const topRow = document.createElement('div');
    topRow.className = 'card-top-row';

    // Stock pile
    const leftGroup = document.createElement('div');
    leftGroup.className = 'card-group';
    const stockPile = document.createElement('div');
    stockPile.className = 'card-pile';
    const dealsLeft = Math.floor(st.stock.length / 10);
    stockPile.title = dealsLeft > 0 ? `Deal 10 cards (${dealsLeft} deals left)` : 'Stock empty';
    if (st.stock.length > 0) {
      const back = renderCardEl('BACK');
      back.innerHTML = `<div class="card-center">↻ ${dealsLeft}</div>`;
      stockPile.appendChild(back);
    } else {
      stockPile.innerHTML = `<div class="card-center" style="color:#94a3b8;padding-top:24px;">∅</div>`;
    }
    stockPile.addEventListener('click', () => {
      if (!canPlay) return;
      ctx.cardSelection = null;
      ctx.submitMove(0, 0);
    });
    leftGroup.appendChild(stockPile);
    topRow.appendChild(leftGroup);

    // 8 Completed Run Foundations
    const foundGroup = document.createElement('div');
    foundGroup.className = 'card-group spider-foundations';
    for (let f = 0; f < 8; f++) {
      const fPile = document.createElement('div');
      fPile.className = 'card-pile spider-found-slot';
      if (f < st.completedSuits.length) {
        const suit = st.completedSuits[f];
        const cardEl = renderCardEl(`${suit}13U`);
        fPile.appendChild(cardEl);
      } else {
        fPile.innerHTML = `<div class="card-center" style="color:rgba(255,255,255,0.35);padding-top:22px;font-size:0.9rem;">K→A</div>`;
      }
      foundGroup.appendChild(fPile);
    }
    topRow.appendChild(foundGroup);
    table.appendChild(topRow);

    // 10-column Tableau
    const tab = document.createElement('div');
    tab.className = 'card-tableau spider-tableau';
    tab.style.gridTemplateColumns = 'repeat(10, minmax(0, 1fr))';

    for (let c = 0; c < 10; c++) {
      const colEl = document.createElement('div');
      colEl.className = 'card-col';
      const pile = st.tableau[c];
      if (sel && sel.fromX !== c && canMoveToCol(st, sel.code, c)) {
        colEl.classList.add('legal-dest');
      }

      if (pile.length === 0) {
        colEl.addEventListener('click', () => {
          if (!canPlay || !sel) return;
          ctx.cardSelection = null;
          ctx.submitMove(sel.fromX, sel.fromY, { toX: c, toY: 0 });
        });
      } else {
        pile.forEach((code, rIdx) => {
          const isSel = sel && sel.fromX === c && rIdx >= sel.fromY;
          const cardEl = renderCardEl(code, { stacked: true, selected: isSel });
          cardEl.addEventListener('click', (e) => {
            e.stopPropagation();
            if (!canPlay) return;
            if (sel && sel.fromX !== c) {
              ctx.cardSelection = null;
              ctx.submitMove(sel.fromX, sel.fromY, { toX: c, toY: 0 });
              return;
            }
            if (!isMovableRun(pile, rIdx)) return;
            ctx.cardSelection = (sel && sel.fromX === c && sel.fromY === rIdx)
              ? null
              : { fromX: c, fromY: rIdx, code };
            ctx.renderBoard(session);
          });
          colEl.appendChild(cardEl);
        });
      }
      tab.appendChild(colEl);
    }

    table.appendChild(tab);
    ctx.boardContainer.appendChild(table);
  }
};
