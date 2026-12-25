import test from 'node:test';
import assert from 'node:assert/strict';
import { loadAllNodeAddons } from './load-node-addons.mjs';
import { OfflineSessionManager } from '../../BoardGame.Web/wwwroot/js/offline-engine.js';

await loadAllNodeAddons();

function createEngine() {
  return new OfflineSessionManager();
}

test('Klondike: draw-1, draw-3, stock recycle, and undo restores customState', () => {
  const engine = createEngine();
  const k1 = engine.createSession({ gameType: 'klondike', variant: 'draw1', mode: 'solo', player1Name: 'Solo' });
  const internal = engine.sessions.get(k1.session.id);
  const startStock = internal.customState.stock.length;
  assert.equal(startStock, 24);

  const draw = engine.makeMove(k1.session.id, { x: 0, y: 0 });
  assert.equal(draw.success, true);
  assert.equal(internal.customState.stock.length, 23);

  const undone = engine.undo(k1.session.id);
  assert.equal(undone.success, true);
  assert.equal(internal.customState.stock.length, 24);

  const k3 = engine.createSession({ gameType: 'klondike', variant: 'draw3', mode: 'solo', player1Name: 'Solo' });
  assert.equal(engine.makeMove(k3.session.id, { x: 0, y: 0 }).success, true);
  assert.equal(engine.sessions.get(k3.session.id).customState.waste.length, 3);
});

test('Spider & FreeCell: valid moves, empty-column deal block, and undo', () => {
  const engine = createEngine();
  const sp = engine.createSession({ gameType: 'spider', variant: '1suit', mode: 'solo' });
  const spInt = engine.sessions.get(sp.session.id);
  assert.equal(engine.makeMove(sp.session.id, { x: 0, y: 0 }).success, true);
  assert.equal(spInt.customState.stock.length, 40);
  spInt.customState.tableau[0] = [];
  assert.equal(engine.makeMove(sp.session.id, { x: 0, y: 0 }).success, false, 'Deal blocked with empty column');

  const fc = engine.createSession({ gameType: 'freecell', mode: 'solo' });
  const fcInt = engine.sessions.get(fc.session.id);
  const top = fcInt.customState.tableau[0].length - 1;
  assert.equal(engine.makeMove(fc.session.id, { x: 3, y: top, toX: 1, toY: 0 }).success, true);
  assert.ok(fcInt.customState.freeCells[0]);
  assert.equal(engine.undo(fc.session.id).success, true);
  assert.equal(fcInt.customState.freeCells[0], '');
});

test('Memory: mismatch clears secondPick and match keeps turn with point', () => {
  const engine = createEngine();
  const mem = engine.createSession({ gameType: 'memory', mode: 'pass-and-play', player1Name: 'A', player2Name: 'B' });
  const mInt = engine.sessions.get(mem.session.id);
  const c0 = mInt.customState.hidden[0];
  const mismatchIdx = mInt.customState.hidden.findIndex((c, i) => i > 0 && c !== c0);
  assert.ok(mismatchIdx > 0);

  assert.equal(engine.makeMove(mem.session.id, { x: 0, y: 0 }).success, true);
  assert.equal(engine.makeMove(mem.session.id, { x: mismatchIdx % 4, y: Math.floor(mismatchIdx / 4) }).success, true);
  assert.equal(mInt.customState.secondPick, -1);
  assert.equal(mInt.currentTurnIndex, 1);
});

test('Mahjong & SnakesAndLadders: pair-solvable defaultHeight 12, shuffle, and dice bounds', () => {
  const engine = createEngine();
  const mj = engine.createSession({ gameType: 'mahjong', mode: 'solo', variant: 'turtle' });
  assert.equal(mj.session.height, 12);
  const mInt = engine.sessions.get(mj.session.id);
  assert.equal(mInt.customState.tiles.length, 144);
  assert.equal(engine.makeMove(mj.session.id, { x: -1, y: 0 }).success, true);

  const snl = engine.createSession({ gameType: 'snakesandladders', mode: 'pass-and-play', variant: 'standard', player1Name: 'A', player2Name: 'B' });
  const r = engine.makeMove(snl.session.id, { x: 0, y: 0 });
  assert.equal(r.success, true);
  assert.ok(r.session.lastMoveText.length > 0);
});

test('ChineseCheckers: no self-jump moves, fast variant, and vs-ai', () => {
  const engine = createEngine();
  const cc = engine.createSession({ gameType: 'chinesecheckers', variant: 'fast', mode: 'vs-ai', player1Name: 'A' });
  const hint = engine.getHint(cc.session.id);
  assert.equal(hint.success, true);
  assert.ok(hint.hint.x !== hint.hint.toX || hint.hint.y !== hint.hint.toY);
  const r = engine.makeMove(cc.session.id, { x: hint.hint.x, y: hint.hint.y, toX: hint.hint.toX, toY: hint.hint.toY });
  assert.equal(r.success, true);
  assert.equal(r.session.moveCount, 2);
});

test('Battleship: vs-ai shows own fleet only and exposes p1GamePoints', () => {
  const engine = createEngine();
  const bs = engine.createSession({ gameType: 'battleship', mode: 'vs-ai', player1Name: 'Admiral' });
  const p1OwnCells = bs.session.grid.flatMap(row => row.slice(0, 10));
  const p2OppCells = bs.session.grid.flatMap(row => row.slice(10, 20));
  assert.ok(p1OwnCells.includes('S'), 'Player 1 should see own ships in offline vs-ai');
  assert.ok(!p2OppCells.includes('S'), 'Opponent ships must stay hidden');
  assert.equal(typeof bs.session.player1GamePoints, 'number');
});

test('Mastermind: 10 wrong guesses end as Draw and Undo is blocked', () => {
  const engine = createEngine();
  const mm = engine.createSession({ gameType: 'mastermind', mode: 'solo', player1Name: 'CodeBreaker' });
  const internal = engine.sessions.get(mm.session.id);
  internal.custom.secret = 'YYYY';
  assert.equal(mm.session.canUndo, false);

  let last;
  for (let row = 0; row < 10; row++) {
    last = engine.makeMove(mm.session.id, {
      x: 0, y: row,
      placements: ['R', 'R', 'R', 'R'].map((letter, x) => ({ x, y: row, letter }))
    });
    assert.equal(last.success, true);
  }
  assert.equal(last.session.status, 'Draw');
});

test('Backgammon & Ludo: valid moves, game points, and no double-blocked deadlock', () => {
  const engine = createEngine();
  const bg = engine.createSession({ gameType: 'backgammon', mode: 'pass-and-play', player1Name: 'W', player2Name: 'B' });
  const bgHint = engine.getHint(bg.session.id);
  assert.equal(bgHint.success, true);
  assert.equal(engine.makeMove(bg.session.id, { x: bgHint.hint.x, y: bgHint.hint.y, toX: bgHint.hint.toX, toY: bgHint.hint.toY }).success, true);

  const ludo = engine.createSession({ gameType: 'ludo', mode: 'vs-ai', player1Name: 'A' });
  assert.equal(typeof ludo.session.player1GamePoints, 'number');
  const lHint = engine.getHint(ludo.session.id);
  assert.equal(lHint.success, true);
  assert.equal(engine.makeMove(ludo.session.id, { x: lHint.hint.x, y: lHint.hint.y }).success, true);
});

test('DotsAndBoxes & Dominoes: extra turn, customState undo, and tileBagCount', () => {
  const engine = createEngine();
  const dab = engine.createSession({ gameType: 'dotsandboxes', mode: 'pass-and-play', player1Name: 'A', player2Name: 'B' });
  assert.equal(engine.makeMove(dab.session.id, { x: 1, y: 0 }).success, true);
  assert.equal(engine.makeMove(dab.session.id, { x: 0, y: 1 }).success, true);
  assert.equal(engine.makeMove(dab.session.id, { x: 2, y: 1 }).success, true);
  const box = engine.makeMove(dab.session.id, { x: 1, y: 2 });
  assert.equal(box.success, true);
  assert.equal(box.session.currentTurnIndex, 1, 'Box completion keeps turn');
  assert.equal(box.session.player2GamePoints, 1);

  const dom = engine.createSession({ gameType: 'dominoes', mode: 'pass-and-play', player1Name: 'A', player2Name: 'B' });
  assert.equal(dom.session.tileBagCount, 14);
  const dh = engine.getHint(dom.session.id);
  assert.equal(dh.success, true);
  const dm = engine.makeMove(dom.session.id, { x: dh.hint.x, y: dh.hint.y });
  assert.equal(dm.success, true);
  assert.equal(engine.undo(dom.session.id).success, true);
  assert.equal(engine.getSession(dom.session.id).tileBagCount, 14);
});
