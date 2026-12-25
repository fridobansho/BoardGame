import test from 'node:test';
import assert from 'node:assert/strict';
import { loadAllNodeAddons } from './load-node-addons.mjs';
import { GAME_PLUGINS } from '../../BoardGame.Web/wwwroot/js/game-registry.js';
import { OfflineSessionManager } from '../../BoardGame.Web/wwwroot/js/offline-engine.js';
import { renderSimpleQR } from '../../BoardGame.Web/wwwroot/js/qr.js';
import { getStats, saveStats } from '../../BoardGame.Web/wwwroot/js/stats.js';
import { playSoundEffect } from '../../BoardGame.Web/wwwroot/js/audio-fx.js';
import { parseCard, renderCardEl, createShuffledDeck } from '../../Addons/BoardGame.Addon.CardGames/wwwroot/js/card-ui.js';

await loadAllNodeAddons();

class FakeClassList {
  constructor(el) { this.el = el; this.set = new Set(); }
  _sync() { this.el._className = [...this.set].join(' '); }
  add(...names) { names.filter(Boolean).forEach(n => this.set.add(n)); this._sync(); }
  remove(...names) { names.forEach(n => this.set.delete(n)); this._sync(); }
  toggle(name, force) {
    if (force === true) this.set.add(name);
    else if (force === false) this.set.delete(name);
    else if (this.set.has(name)) this.set.delete(name);
    else this.set.add(name);
    this._sync();
  }
  contains(name) { return this.set.has(name); }
}

class FakeElement {
  constructor(tag = 'div') {
    this.tagName = String(tag).toUpperCase();
    this.children = [];
    this.attributes = {};
    this.dataset = {};
    this.style = { setProperty(k, v) { this[k] = v; } };
    this.listeners = {};
    this._innerHTML = '';
    this._textContent = '';
    this._className = '';
    this.disabled = false;
    this.value = '';
    this.classList = new FakeClassList(this);
  }
  get className() { return this._className; }
  set className(v) {
    this._className = String(v || '');
    this.classList.set = new Set(this._className.split(/\s+/).filter(Boolean));
  }
  get innerHTML() { return this._innerHTML; }
  set innerHTML(v) {
    this._innerHTML = String(v ?? '');
    if (this._innerHTML === '') this.children = [];
  }
  get textContent() { return this._textContent; }
  set textContent(v) { this._textContent = String(v ?? ''); }
  setAttribute(k, v) { this.attributes[k] = String(v); }
  getAttribute(k) { return this.attributes[k] ?? null; }
  appendChild(child) {
    if (child) this.children.push(child);
    return child;
  }
  append(...nodes) { nodes.forEach(n => this.appendChild(n)); }
  addEventListener(type, fn) {
    if (!this.listeners[type]) this.listeners[type] = [];
    this.listeners[type].push(fn);
  }
  click() {
    (this.listeners.click || []).forEach(fn => fn({ target: this, currentTarget: this, preventDefault() {}, stopPropagation() {} }));
    if (typeof this.onclick === 'function') this.onclick({ target: this, currentTarget: this, preventDefault() {}, stopPropagation() {} });
  }
  querySelector() { return null; }
  querySelectorAll() { return []; }
  closest() { return null; }
  collectHtml() {
    return [this._innerHTML, this._textContent, ...this.children.map(c => c.collectHtml ? c.collectHtml() : String(c))].join('\n');
  }
}

function installFakeDom() {
  const prevDoc = globalThis.document;
  const prevWin = globalThis.window;
  const prevLS = globalThis.localStorage;
  const store = new Map();
  globalThis.localStorage = {
    getItem(k) { return store.has(k) ? store.get(k) : null; },
    setItem(k, v) { store.set(k, String(v)); },
    removeItem(k) { store.delete(k); },
    clear() { store.clear(); }
  };
  globalThis.document = {
    createElement: (tag) => new FakeElement(tag),
    createElementNS: (_ns, tag) => new FakeElement(tag),
    createTextNode: (text) => ({ textContent: String(text), collectHtml: () => String(text) }),
    body: new FakeElement('body'),
    getElementById: () => null,
    querySelector: () => null,
    querySelectorAll: () => []
  };
  globalThis.window = {
    AudioContext: null,
    webkitAudioContext: null,
    innerWidth: 1280,
    innerHeight: 800
  };
  return () => {
    globalThis.document = prevDoc;
    globalThis.window = prevWin;
    globalThis.localStorage = prevLS;
  };
}

function escapeHtml(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

test('all 24 game renderers render cleanly and escape untrusted player names (XSS guard)', () => {
  const restore = installFakeDom();
  try {
    const engine = new OfflineSessionManager();
    const xss = '<img src=x onerror=alert(1)>';
    const ids = Object.keys(GAME_PLUGINS).sort();
    assert.equal(ids.length, 24, `Expected 24 plugins, found ${ids.length}`);

    for (const id of ids) {
      const plugin = GAME_PLUGINS[id];
      const mode = plugin.meta.soloOnly ? 'solo' : 'pass-and-play';
      const { session } = engine.createSession({
        gameType: id,
        mode,
        player1Name: xss,
        player2Name: xss
      });

      const container = new FakeElement('div');
      const dispatched = [];
      const ctx = {
        container,
        boardContainer: container,
        boardWrapper: container,
        isSpectator: false,
        replayIndex: null,
        playerToken: 'p1',
        myPlayerIndex: 0,
        escapeHtml,
        submitMove: (...args) => dispatched.push({ type: 'move', args }),
        submitPieceMove: (...args) => dispatched.push({ type: 'pieceMove', args }),
        submitWordMove: (...args) => dispatched.push({ type: 'wordMove', args }),
        showToast: () => {},
        renderBoard: () => {},
        playSound: () => {},
        selectedSquare: null,
        cardSelection: null,
        bgSelectedFrom: null,
        ccSelection: null,
        mahjongSelection: null,
        mmDraft: [],
        mmDraftRow: -1,
        scrabbleDraft: [],
        pendingScrabblePlacements: [],
        selectedRackIndex: null,
        wordleDraft: '',
        wordleCurrentGuess: '',
        activeHint: null,
        getHighlightCoord: () => null
      };

      assert.doesNotThrow(() => plugin.render(session, ctx), `Renderer threw for ${id}`);
      const html = container.collectHtml();
      assert.ok(
        !html.includes('<img src=x onerror=alert(1)>'),
        `Unescaped XSS payload detected in ${id} renderer output`
      );
      assert.ok(container.children.length > 0 || container.innerHTML.length > 0, `Empty render for ${id}`);
    }
  } finally {
    restore();
  }
});

test('card-ui, qr, audio-fx, and stats.js deep-clone isolation work cleanly', () => {
  const restore = installFakeDom();
  try {
    // card-ui.js
    const deck = createShuffledDeck(() => 0.42, true);
    assert.equal(deck.length, 52);
    const parsed = parseCard('H12U');
    assert.equal(parsed.suit, 'H');
    assert.equal(parsed.rank, 12);
    assert.equal(parsed.isRed, true);
    assert.equal(parsed.label, 'Q♥');
    assert.equal(parseCard('BACK').faceUp, false);
    const cardEl = renderCardEl('S01U', { stacked: true, selected: true });
    assert.ok(cardEl.className.includes('playing-card'));
    assert.ok(cardEl.className.includes('stacked'));
    assert.ok(cardEl.className.includes('selected'));

    // qr.js
    const qrBox = new FakeElement('div');
    renderSimpleQR('http://192.0.2.10:5000', qrBox);
    assert.equal(qrBox.children.length, 1);
    assert.ok(qrBox.children[0].src.includes(encodeURIComponent('http://192.0.2.10:5000')));

    // audio-fx.js no-op safely without AudioContext or when muted
    assert.doesNotThrow(() => playSoundEffect('win', false));
    assert.doesNotThrow(() => playSoundEffect('tap', true));

    // stats.js deep-clone isolation
    localStorage.clear();
    const s1 = getStats();
    s1.gameWins.connect4 = 99;
    s1.unlockedTrophies.push('first_win');
    const s2 = getStats();
    assert.equal(s2.gameWins.connect4, 0, 'Mutating returned getStats().gameWins must not mutate DEFAULT_STATS');
    assert.deepEqual(s2.unlockedTrophies, [], 'Mutating returned getStats().unlockedTrophies must not mutate DEFAULT_STATS');
    saveStats({ ...s2, wins: 3 });
    assert.equal(getStats().wins, 3);
  } finally {
    restore();
  }
});
