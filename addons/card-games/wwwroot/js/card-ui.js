export const SUITS = ['S', 'H', 'D', 'C'];
export const SUIT_SYMBOLS = { S: '♠', H: '♥', D: '♦', C: '♣' };
export const RANK_LABELS = { 1: 'A', 11: 'J', 12: 'Q', 13: 'K' };

export function parseCard(code) {
  if (!code || code === 'BACK') return { faceUp: false, suit: '?', rank: 0, isRed: false, label: '?' };
  const suit = code[0];
  const rank = parseInt(code.slice(1, 3), 10);
  const faceUp = code.length < 4 || code[3] === 'U';
  const rLabel = RANK_LABELS[rank] || String(rank);
  const sSymbol = SUIT_SYMBOLS[suit] || suit;
  return {
    code,
    suit,
    suitIndex: SUITS.indexOf(suit),
    rank,
    faceUp,
    isRed: suit === 'H' || suit === 'D',
    label: `${rLabel}${sSymbol}`,
    rLabel,
    sSymbol
  };
}

export function renderCardEl(code, { stacked = false, selected = false } = {}) {
  const info = parseCard(code);
  const el = document.createElement('div');
  el.className = 'playing-card' +
    (info.isRed ? ' red' : '') +
    (!info.faceUp ? ' face-down' : '') +
    (stacked ? ' stacked' : '') +
    (selected ? ' selected' : '');

  if (info.faceUp) {
    el.innerHTML = `
      <div class="card-corner"><span>${info.rLabel}</span><span>${info.sSymbol}</span></div>
      <div class="card-center">${info.sSymbol}</div>
    `;
  } else {
    el.innerHTML = `<div class="card-center">🂠</div>`;
  }
  return el;
}

export function createShuffledDeck(rng = Math.random, faceUp = false) {
  const deck = [];
  for (let s = 0; s < 4; s++) {
    for (let r = 1; r <= 13; r++) {
      deck.push(`${SUITS[s]}${String(r).padStart(2, '0')}${faceUp ? 'U' : 'D'}`);
    }
  }
  for (let i = deck.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [deck[i], deck[j]] = [deck[j], deck[i]];
  }
  return deck;
}
