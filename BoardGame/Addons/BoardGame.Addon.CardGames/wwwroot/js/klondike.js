import { createSeededRng, getDailySeedInt } from './shared.js';
import { SUIT_SYMBOLS, createShuffledDeck, parseCard, renderCardEl } from './card-ui.js';

function getKlondikeState(s) {
  if (s.customState && Array.isArray(s.customState.stock)) return s.customState;
  if (s.extraState && s.extraState.stock) {
    return {
      stock: JSON.parse(s.extraState.stock),
      waste: JSON.parse(s.extraState.waste),
      foundations: JSON.parse(s.extraState.foundations),
      tableau: JSON.parse(s.extraState.tableau),
      score: Number(s.extraState.score || 0),
      drawCount: Number(s.extraState.drawCount || 1)
    };
  }
  return { stock: [], waste: [], foundations: [[], [], [], []], tableau: [[], [], [], [], [], [], []], score: 0, drawCount: 1 };
}

function canMoveToFoundation(st, cardCode, fIdx) {
  const c = parseCard(cardCode);
  const pile = st.foundations[fIdx];
  if (pile.length === 0) return c.rank === 1 && c.suitIndex === fIdx;
  const top = parseCard(pile[pile.length - 1]);
  return c.suit === top.suit && c.rank === top.rank + 1;
}

function canMoveToTableau(st, leadCode, destCol) {
  const c = parseCard(leadCode);
  const pile = st.tableau[destCol];
  if (pile.length === 0) return c.rank === 13;
  const top = parseCard(pile[pile.length - 1]);
  return top.faceUp && c.isRed !== top.isRed && c.rank === top.rank - 1;
}

export default {
  meta: {
    id: 'klondike',
    name: 'Klondike Solitaire',
    shortName: 'Klondike',
    icon: '🃏',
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
    defaultWidth: 7,
    defaultHeight: 1,
    aliases: ['solitaire'],
    variants: [
      { id: 'draw1', icon: '🃏', label: 'Draw 1', desc: 'Turn 1 card at a time from the stock.' },
      { id: 'draw3', icon: '🃏', label: 'Draw 3', desc: 'Turn 3 cards at a time from the stock for a classic challenge.' }
    ],
    rules: '🃏 KLONDIKE SOLITAIRE:\nBuild 4 suit foundations Ace→King. Stack tableau cards in alternating colors descending.'
  },
  engine: {
    normalizeConfig({ variant }) {
      return { variant: variant === 'draw3' ? 'draw3' : 'draw1', width: 7, height: 1 };
    },
    initializeBoard(s) {
      const drawCount = s.variant === 'draw3' ? 3 : 1;
      const rng = s.mode === 'daily' ? createSeededRng(getDailySeedInt(new Date(), 101 + drawCount)) : Math.random;
      const deck = createShuffledDeck(rng, false);
      const tableau = [[], [], [], [], [], [], []];
      let idx = 0;
      for (let col = 0; col < 7; col++) {
        for (let r = 0; r <= col; r++) {
          const c = deck[idx++];
          tableau[col].push(c.slice(0, 3) + (r === col ? 'U' : 'D'));
        }
      }
      const stock = deck.slice(idx).map(c => c.slice(0, 3) + 'D');
      s.customState = { stock, waste: [], foundations: [[], [], [], []], tableau, score: 0, drawCount };
      for (let x = 0; x < 7; x++) s.grid[0][x] = tableau[x][tableau[x].length - 1] || ' ';
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const st = s.customState;
      if (req.toX == null) {
        if (st.stock.length === 0 && st.waste.length === 0) return { valid: false, error: 'Stock and waste are empty.' };
        return { valid: true, move: { type: 'loc', x: 0, y: 0 }, actualX: 0, actualY: 0, moveText: `${playerName} drew from stock` };
      }
      let cards = [];
      if (req.x === 1) {
        if (st.waste.length === 0) return { valid: false, error: 'Waste is empty.' };
        cards = [st.waste[st.waste.length - 1]];
      } else if (req.x === 2) {
        if (req.y < 0 || req.y >= 4 || st.foundations[req.y].length === 0) return { valid: false, error: 'Foundation empty.' };
        cards = [st.foundations[req.y][st.foundations[req.y].length - 1]];
      } else if (req.x >= 3 && req.x <= 9) {
        const col = st.tableau[req.x - 3];
        if (req.y < 0 || req.y >= col.length || !parseCard(col[req.y]).faceUp) return { valid: false, error: 'Invalid card.' };
        cards = col.slice(req.y);
      } else {
        return { valid: false, error: 'Invalid source.' };
      }

      if (req.toX === 2) {
        if (cards.length !== 1) return { valid: false, error: 'Only single cards can move to foundations.' };
        const fIdx = (req.toY != null && req.toY >= 0 && req.toY < 4) ? req.toY : parseCard(cards[0]).suitIndex;
        if (!canMoveToFoundation(st, cards[0], fIdx)) return { valid: false, error: 'Cannot place on foundation.' };
        return { valid: true, move: { type: 'piece', fromX: req.x, fromY: req.y, toX: 2, toY: fIdx }, actualX: 2, actualY: fIdx, moveText: `${playerName} moved card to foundation` };
      }
      if (req.toX >= 3 && req.toX <= 9 && req.toX !== req.x) {
        if (!canMoveToTableau(st, cards[0], req.toX - 3)) return { valid: false, error: 'Cannot place on tableau column.' };
        return { valid: true, move: { type: 'piece', fromX: req.x, fromY: req.y, toX: req.toX, toY: req.toY ?? 0 }, actualX: req.toX, actualY: req.toY ?? 0, moveText: `${playerName} moved card to column ${req.toX - 2}` };
      }
      return { valid: false, error: 'Invalid destination.' };
    },
    applyPreparedMove(s, playerIndex, move) {
      const st = s.customState;
      if (move.type === 'loc') {
        if (st.stock.length > 0) {
          const take = Math.min(st.drawCount, st.stock.length);
          for (let i = 0; i < take; i++) {
            const c = st.stock.pop();
            st.waste.push(c.slice(0, 3) + 'U');
          }
        } else {
          while (st.waste.length > 0) st.stock.push(st.waste.pop().slice(0, 3) + 'D');
          if (st.drawCount === 1) st.score = Math.max(0, st.score - 20);
        }
      } else {
        let cards = [];
        if (move.fromX === 1) cards = [st.waste.pop()];
        else if (move.fromX === 2) { cards = [st.foundations[move.fromY].pop()]; st.score = Math.max(0, st.score - 15); }
        else {
          const col = st.tableau[move.fromX - 3];
          cards = col.splice(move.fromY);
          if (col.length > 0 && !parseCard(col[col.length - 1]).faceUp) {
            col[col.length - 1] = col[col.length - 1].slice(0, 3) + 'U';
            st.score += 5;
          }
        }
        if (move.toX === 2) {
          st.foundations[move.toY].push(cards[0]);
          st.score += 10;
        } else {
          st.tableau[move.toX - 3].push(...cards);
          if (move.fromX === 1) st.score += 5;
        }
      }
      s.p1GamePoints = st.score;
      for (let x = 0; x < 7; x++) s.grid[0][x] = st.tableau[x][st.tableau[x].length - 1] || ' ';
    },
    getWinners(s) {
      const st = s.customState;
      return st.foundations.every(f => f.length === 13) ? [0] : [];
    },
    getHint(s, _playerIndex, stance) {
      const st = s.customState;
      const valid = (fx, fy, tx, ty) => this.validateSpecialMove(s, 0, { x: fx, y: fy, toX: tx, toY: ty }, 'Hint').valid;
      for (let f = 0; f < 4; f++) {
        if (valid(1, 0, 2, f)) return { x: 1, y: 0, toX: 2, toY: f, hintType: 'solve', reason: 'Move Waste card to Foundation.', stance: stance || 'neutral' };
        for (let col = 0; col < 7; col++) {
          const pile = st.tableau[col];
          if (pile.length > 0 && valid(3 + col, pile.length - 1, 2, f)) {
            return { x: 3 + col, y: pile.length - 1, toX: 2, toY: f, hintType: 'solve', reason: `Move top card of column ${col + 1} to Foundation.`, stance: stance || 'neutral' };
          }
        }
      }
      for (let col = 0; col < 7; col++) {
        const pile = st.tableau[col];
        for (let y = 0; y < pile.length; y++) {
          for (let d = 0; d < 7; d++) {
            if (d === col || (y === 0 && st.tableau[d].length === 0)) continue;
            if (valid(3 + col, y, 3 + d, 0)) return { x: 3 + col, y, toX: 3 + d, toY: 0, hintType: 'solve', reason: `Move card(s) from column ${col + 1} to column ${d + 1}.`, stance: stance || 'neutral' };
          }
        }
      }
      for (let d = 0; d < 7; d++) {
        if (valid(1, 0, 3 + d, 0)) return { x: 1, y: 0, toX: 3 + d, toY: 0, hintType: 'solve', reason: `Play Waste card onto column ${d + 1}.`, stance: stance || 'neutral' };
      }
      if (st.stock.length > 0 || st.waste.length > 0) {
        return { x: 0, y: 0, hintType: 'solve', reason: 'Draw from the Stock pile.', stance: stance || 'neutral' };
      }
      return null;
    }
  },
  render(session, ctx) {
    const st = getKlondikeState(session);
    const canPlay = session.status === 'InProgress' && !ctx.isSpectator && ctx.replayIndex === null;
    const sel = ctx.cardSelection || null;

    const table = document.createElement('div');
    table.className = 'card-table';

    const topRow = document.createElement('div');
    topRow.className = 'card-top-row';

    // Stock + Waste
    const leftGroup = document.createElement('div');
    leftGroup.className = 'card-group';

    const stockPile = document.createElement('div');
    stockPile.className = 'card-pile';
    stockPile.title = st.stock.length > 0 ? `Draw (${st.stock.length})` : 'Recycle Waste';
    if (st.stock.length > 0) {
      const back = renderCardEl('BACK');
      back.innerHTML = `<div class="card-center">↻ ${st.stock.length}</div>`;
      stockPile.appendChild(back);
    } else {
      stockPile.innerHTML = `<div class="card-center" style="color:#94a3b8;padding-top:24px;">↻</div>`;
    }
    stockPile.addEventListener('click', () => {
      if (!canPlay) return;
      ctx.cardSelection = null;
      ctx.submitMove(0, 0);
    });
    leftGroup.appendChild(stockPile);

    const wastePile = document.createElement('div');
    wastePile.className = 'card-pile';
    if (st.waste.length > 0) {
      const topW = st.waste[st.waste.length - 1];
      const wCard = renderCardEl(topW, { selected: sel && sel.fromX === 1 });
      wCard.addEventListener('click', () => {
        if (!canPlay) return;
        ctx.cardSelection = (sel && sel.fromX === 1) ? null : { fromX: 1, fromY: 0, code: topW };
        ctx.renderBoard(session);
      });
      wCard.addEventListener('dblclick', () => {
        if (!canPlay) return;
        ctx.cardSelection = null;
        ctx.submitMove(1, 0, { toX: 2, toY: parseCard(topW).suitIndex });
      });
      wastePile.appendChild(wCard);
    }
    leftGroup.appendChild(wastePile);
    topRow.appendChild(leftGroup);

    // 4 Foundations
    const foundGroup = document.createElement('div');
    foundGroup.className = 'card-group';
    const suits = ['S', 'H', 'D', 'C'];
    for (let f = 0; f < 4; f++) {
      const fPile = document.createElement('div');
      fPile.className = 'card-pile';
      const pile = st.foundations[f];
      if (sel && canMoveToFoundation(st, sel.code, f)) fPile.classList.add('legal-dest');

      if (pile.length > 0) {
        const topF = pile[pile.length - 1];
        const cardEl = renderCardEl(topF, { selected: sel && sel.fromX === 2 && sel.fromY === f });
        fPile.appendChild(cardEl);
      } else {
        fPile.innerHTML = `<div class="card-center" style="color:rgba(255,255,255,0.45);padding-top:24px;">${SUIT_SYMBOLS[suits[f]]}</div>`;
      }

      fPile.addEventListener('click', () => {
        if (!canPlay) return;
        if (sel) {
          ctx.cardSelection = null;
          ctx.submitMove(sel.fromX, sel.fromY, { toX: 2, toY: f });
        } else if (pile.length > 0) {
          ctx.cardSelection = { fromX: 2, fromY: f, code: pile[pile.length - 1] };
          ctx.renderBoard(session);
        }
      });
      foundGroup.appendChild(fPile);
    }
    topRow.appendChild(foundGroup);
    table.appendChild(topRow);

    // 7 Tableau columns
    const tab = document.createElement('div');
    tab.className = 'card-tableau';
    tab.style.gridTemplateColumns = 'repeat(7, 1fr)';

    for (let c = 0; c < 7; c++) {
      const colEl = document.createElement('div');
      colEl.className = 'card-col';
      const pile = st.tableau[c];
      if (sel && sel.fromX !== 3 + c && canMoveToTableau(st, sel.code, c)) {
        colEl.classList.add('legal-dest');
      }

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
            if (!parseCard(code).faceUp) return;
            ctx.cardSelection = (sel && sel.fromX === 3 + c && sel.fromY === rIdx)
              ? null
              : { fromX: 3 + c, fromY: rIdx, code };
            ctx.renderBoard(session);
          });
          if (rIdx === pile.length - 1 && parseCard(code).faceUp) {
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
