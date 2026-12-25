import { createSeededRng, getDailySeedInt } from './shared.js';
import { SUIT_SYMBOLS, createShuffledDeck, parseCard, renderCardEl } from './card-ui.js';

function getFreeCellState(s) {
  if (s.customState && Array.isArray(s.customState.freeCells)) return s.customState;
  if (s.extraState && s.extraState.freeCells) {
    return {
      freeCells: JSON.parse(s.extraState.freeCells),
      foundations: JSON.parse(s.extraState.foundations),
      tableau: JSON.parse(s.extraState.tableau),
      score: Number(s.extraState.score || 0)
    };
  }
  return { freeCells: ['', '', '', ''], foundations: [[], [], [], []], tableau: [[], [], [], [], [], [], [], []], score: 0 };
}

function isValidRun(col, startIdx) {
  for (let i = startIdx; i < col.length - 1; i++) {
    const a = parseCard(col[i]);
    const b = parseCard(col[i + 1]);
    if (a.isRed === b.isRed || a.rank !== b.rank + 1) return false;
  }
  return true;
}

function maxSupermove(st, destIsEmpty) {
  const emptyFree = st.freeCells.filter(c => !c).length;
  let emptyCols = st.tableau.filter(c => c.length === 0).length;
  if (destIsEmpty && emptyCols > 0) emptyCols--;
  return (1 + emptyFree) * (1 << Math.min(emptyCols, 6));
}

function canMoveToFoundation(st, cardCode, fIdx) {
  const c = parseCard(cardCode);
  const pile = st.foundations[fIdx];
  if (pile.length === 0) return c.rank === 1 && c.suitIndex === fIdx;
  const top = parseCard(pile[pile.length - 1]);
  return c.suit === top.suit && c.rank === top.rank + 1;
}

function canMoveToTableau(st, cards, destCol) {
  const dest = st.tableau[destCol];
  if (cards.length > maxSupermove(st, dest.length === 0)) return false;
  if (dest.length === 0) return true;
  const lead = parseCard(cards[0]);
  const top = parseCard(dest[dest.length - 1]);
  return lead.isRed !== top.isRed && lead.rank === top.rank - 1;
}

export default {
  meta: {
    id: 'freecell',
    name: 'FreeCell',
    shortName: 'FreeCell',
    icon: '♠️',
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
    defaultWidth: 8,
    defaultHeight: 1,
    aliases: [],
    variants: [
      { id: 'standard', icon: '♠️', label: 'Standard', desc: 'Classic 8-column FreeCell with 4 free cells and 4 suit foundations.' }
    ],
    rules: '♠️ FREECELL:\nUse the 4 free cells to temporarily hold cards while building all 4 suit foundations Ace→King.'
  },
  engine: {
    normalizeConfig() {
      return { variant: 'standard', width: 8, height: 1 };
    },
    initializeBoard(s) {
      const rng = s.mode === 'daily' ? createSeededRng(getDailySeedInt(new Date(), 202)) : Math.random;
      const deck = createShuffledDeck(rng, true);
      const tableau = [[], [], [], [], [], [], [], []];
      deck.forEach((c, i) => tableau[i % 8].push(c));
      s.customState = { freeCells: ['', '', '', ''], foundations: [[], [], [], []], tableau, score: 0 };
      for (let x = 0; x < 8; x++) s.grid[0][x] = tableau[x][tableau[x].length - 1] || ' ';
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const st = s.customState;
      let cards = [];
      if (req.x === 1) {
        if (req.y < 0 || req.y >= 4 || !st.freeCells[req.y]) return { valid: false, error: 'Free cell empty.' };
        cards = [st.freeCells[req.y]];
      } else if (req.x >= 3 && req.x <= 10) {
        const col = st.tableau[req.x - 3];
        if (req.y < 0 || req.y >= col.length || !isValidRun(col, req.y)) return { valid: false, error: 'Invalid card run.' };
        cards = col.slice(req.y);
      } else {
        return { valid: false, error: 'Invalid source.' };
      }

      if (req.toX === 1) {
        if (cards.length !== 1 || req.toY < 0 || req.toY >= 4 || st.freeCells[req.toY]) {
          return { valid: false, error: 'Free cell occupied.' };
        }
        return { valid: true, move: { type: 'piece', fromX: req.x, fromY: req.y, toX: 1, toY: req.toY }, actualX: 1, actualY: req.toY, moveText: `${playerName} moved card to free cell` };
      }
      if (req.toX === 2) {
        if (cards.length !== 1) return { valid: false, error: 'Single card only.' };
        const fIdx = (req.toY != null && req.toY >= 0 && req.toY < 4) ? req.toY : parseCard(cards[0]).suitIndex;
        if (!canMoveToFoundation(st, cards[0], fIdx)) return { valid: false, error: 'Cannot place on foundation.' };
        return { valid: true, move: { type: 'piece', fromX: req.x, fromY: req.y, toX: 2, toY: fIdx }, actualX: 2, actualY: fIdx, moveText: `${playerName} moved card to foundation` };
      }
      if (req.toX >= 3 && req.toX <= 10 && req.toX !== req.x) {
        if (!canMoveToTableau(st, cards, req.toX - 3)) return { valid: false, error: 'Invalid FreeCell move.' };
        return { valid: true, move: { type: 'piece', fromX: req.x, fromY: req.y, toX: req.toX, toY: 0 }, actualX: req.toX, actualY: 0, moveText: `${playerName} moved card(s) to column ${req.toX - 2}` };
      }
      return { valid: false, error: 'Invalid destination.' };
    },
    applyPreparedMove(s, playerIndex, move) {
      const st = s.customState;
      let cards = [];
      if (move.fromX === 1) {
        cards = [st.freeCells[move.fromY]];
        st.freeCells[move.fromY] = '';
      } else {
        cards = st.tableau[move.fromX - 3].splice(move.fromY);
      }

      if (move.toX === 1) st.freeCells[move.toY] = cards[0];
      else if (move.toX === 2) { st.foundations[move.toY].push(cards[0]); st.score += 10; }
      else st.tableau[move.toX - 3].push(...cards);

      s.p1GamePoints = st.score;
      for (let x = 0; x < 8; x++) s.grid[0][x] = st.tableau[x][st.tableau[x].length - 1] || ' ';
    },
    getWinners(s) {
      return s.customState.foundations.every(f => f.length === 13) ? [0] : [];
    },
    getHint(s, _playerIndex, stance) {
      const st = s.customState;
      const valid = (fx, fy, tx, ty) => this.validateSpecialMove(s, 0, { x: fx, y: fy, toX: tx, toY: ty }, 'Hint').valid;
      for (let fc = 0; fc < 4; fc++) {
        if (!st.freeCells[fc]) continue;
        for (let f = 0; f < 4; f++) {
          if (valid(1, fc, 2, f)) return { x: 1, y: fc, toX: 2, toY: f, hintType: 'solve', reason: 'Move FreeCell card to Foundation.', stance: stance || 'neutral' };
        }
      }
      for (let col = 0; col < 8; col++) {
        const pile = st.tableau[col];
        if (!pile.length) continue;
        const ty = pile.length - 1;
        for (let f = 0; f < 4; f++) {
          if (valid(3 + col, ty, 2, f)) return { x: 3 + col, y: ty, toX: 2, toY: f, hintType: 'solve', reason: `Move top card of column ${col + 1} to Foundation.`, stance: stance || 'neutral' };
        }
      }
      for (let fc = 0; fc < 4; fc++) {
        if (!st.freeCells[fc]) continue;
        for (let d = 0; d < 8; d++) {
          if (st.tableau[d].length > 0 && valid(1, fc, 3 + d, 0)) return { x: 1, y: fc, toX: 3 + d, toY: 0, hintType: 'solve', reason: `Place FreeCell card onto column ${d + 1}.`, stance: stance || 'neutral' };
        }
      }
      for (let col = 0; col < 8; col++) {
        const pile = st.tableau[col];
        for (let y = 0; y < pile.length; y++) {
          for (let d = 0; d < 8; d++) {
            if (d === col || (y === 0 && st.tableau[d].length === 0)) continue;
            if (valid(3 + col, y, 3 + d, 0)) return { x: 3 + col, y, toX: 3 + d, toY: 0, hintType: 'solve', reason: `Move stack from column ${col + 1} to column ${d + 1}.`, stance: stance || 'neutral' };
          }
        }
      }
      for (let fc = 0; fc < 4; fc++) {
        if (st.freeCells[fc]) continue;
        for (let col = 0; col < 8; col++) {
          if (st.tableau[col].length > 1 && valid(3 + col, st.tableau[col].length - 1, 1, fc)) {
            return { x: 3 + col, y: st.tableau[col].length - 1, toX: 1, toY: fc, hintType: 'solve', reason: `Park top card of column ${col + 1} in FreeCell ${fc + 1}.`, stance: stance || 'neutral' };
          }
        }
      }
      return null;
    }
  },
  render(session, ctx) {
    const st = getFreeCellState(session);
    const canPlay = session.status === 'InProgress' && !ctx.isSpectator && ctx.replayIndex === null;
    const sel = ctx.cardSelection || null;

    const table = document.createElement('div');
    table.className = 'card-table';

    const topRow = document.createElement('div');
    topRow.className = 'card-top-row';

    // 4 Free Cells
    const freeGroup = document.createElement('div');
    freeGroup.className = 'card-group';
    for (let i = 0; i < 4; i++) {
      const cellEl = document.createElement('div');
      cellEl.className = 'card-pile';
      const cardCode = st.freeCells[i];
      if (sel && sel.cards.length === 1 && !cardCode) cellEl.classList.add('legal-dest');

      if (cardCode) {
        cellEl.appendChild(renderCardEl(cardCode, { selected: sel && sel.fromX === 1 && sel.fromY === i }));
      } else {
        cellEl.innerHTML = `<div class="card-center" style="color:rgba(255,255,255,0.25);padding-top:24px;">FREE</div>`;
      }
      cellEl.addEventListener('click', () => {
        if (!canPlay) return;
        if (sel && !cardCode) {
          ctx.cardSelection = null;
          ctx.submitMove(sel.fromX, sel.fromY, { toX: 1, toY: i });
        } else if (cardCode) {
          ctx.cardSelection = (sel && sel.fromX === 1 && sel.fromY === i) ? null : { fromX: 1, fromY: i, cards: [cardCode] };
          ctx.renderBoard(session);
        }
      });
      freeGroup.appendChild(cellEl);
    }
    topRow.appendChild(freeGroup);

    // 4 Foundations
    const foundGroup = document.createElement('div');
    foundGroup.className = 'card-group';
    const suits = ['S', 'H', 'D', 'C'];
    for (let f = 0; f < 4; f++) {
      const fPile = document.createElement('div');
      fPile.className = 'card-pile';
      const pile = st.foundations[f];
      if (sel && sel.cards.length === 1 && canMoveToFoundation(st, sel.cards[0], f)) fPile.classList.add('legal-dest');
      if (pile.length > 0) fPile.appendChild(renderCardEl(pile[pile.length - 1]));
      else fPile.innerHTML = `<div class="card-center" style="color:rgba(255,255,255,0.45);padding-top:24px;">${SUIT_SYMBOLS[suits[f]]}</div>`;
      fPile.addEventListener('click', () => {
        if (!canPlay || !sel) return;
        ctx.cardSelection = null;
        ctx.submitMove(sel.fromX, sel.fromY, { toX: 2, toY: f });
      });
      foundGroup.appendChild(fPile);
    }
    topRow.appendChild(foundGroup);
    table.appendChild(topRow);

    // 8 Tableau columns
    const tab = document.createElement('div');
    tab.className = 'card-tableau';
    tab.style.gridTemplateColumns = 'repeat(8, 1fr)';

    for (let c = 0; c < 8; c++) {
      const colEl = document.createElement('div');
      colEl.className = 'card-col';
      const pile = st.tableau[c];
      if (sel && sel.fromX !== 3 + c && canMoveToTableau(st, sel.cards, c)) colEl.classList.add('legal-dest');

      if (pile.length === 0) {
        colEl.addEventListener('click', () => {
          if (!canPlay || !sel) return;
          ctx.cardSelection = null;
          ctx.submitMove(sel.fromX, sel.fromY, { toX: 3 + c, toY: 0 });
        });
      } else {
        pile.forEach((code, rIdx) => {
          const isSel = sel && sel.fromX === 3 + c && rIdx >= sel.fromY;
          const cardEl = renderCardEl(code, { stacked: true, selected: isSel });
          cardEl.addEventListener('click', (e) => {
            e.stopPropagation();
            if (!canPlay) return;
            if (sel && sel.fromX !== 3 + c) {
              ctx.cardSelection = null;
              ctx.submitMove(sel.fromX, sel.fromY, { toX: 3 + c, toY: 0 });
              return;
            }
            if (!isValidRun(pile, rIdx)) return;
            ctx.cardSelection = (sel && sel.fromX === 3 + c && sel.fromY === rIdx)
              ? null
              : { fromX: 3 + c, fromY: rIdx, cards: pile.slice(rIdx) };
            ctx.renderBoard(session);
          });
          if (rIdx === pile.length - 1) {
            cardEl.addEventListener('dblclick', (e) => {
              e.stopPropagation();
              if (!canPlay) return;
              ctx.cardSelection = null;
              ctx.submitMove(3 + c, rIdx, { toX: 2, toY: parseCard(code).suitIndex });
            });
          }
          colEl.appendChild(cardEl);
        });
      }
      tab.appendChild(colEl);
    }

    table.appendChild(tab);
    ctx.boardContainer.appendChild(table);
  }
};
