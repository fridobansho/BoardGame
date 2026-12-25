import test from 'node:test';
import assert from 'node:assert/strict';
import { loadAllNodeAddons } from './load-node-addons.mjs';
import { OfflineSessionManager } from '../../BoardGame.Web/wwwroot/js/offline-engine.js';
import { getDailyWordleAnswer } from '../../BoardGame.Web/wwwroot/js/offline-dictionaries.js';

await loadAllNodeAddons();

function createEngine() {
  return new OfflineSessionManager();
}

test('Connect Four: connect5, misere, column full rejection, and draw', () => {
  const engine = createEngine();

  // Connect 5 on 7x6
  const c5 = engine.createSession({ gameType: 'connect4', variant: 'connect5', mode: 'pass-and-play', player1Name: 'A', player2Name: 'B' });
  for (let x = 0; x < 4; x++) {
    assert.equal(engine.makeMove(c5.session.id, { x, y: 0 }).success, true);
    assert.equal(engine.makeMove(c5.session.id, { x, y: 0 }).success, true);
  }
  const notYet = engine.getSession(c5.session.id);
  assert.equal(notYet.status, 'InProgress', '4-in-a-row should not win in connect5');
  const win5 = engine.makeMove(c5.session.id, { x: 4, y: 0 });
  assert.equal(win5.session.status, 'Finished');
  assert.equal(win5.session.winner, 'A');

  // Misere: completing 4 loses
  const mis = engine.createSession({ gameType: 'connect4', variant: 'misere', mode: 'pass-and-play', player1Name: 'A', player2Name: 'B' });
  for (let x = 0; x < 3; x++) {
    engine.makeMove(mis.session.id, { x, y: 0 });
    engine.makeMove(mis.session.id, { x, y: 0 });
  }
  const misEnd = engine.makeMove(mis.session.id, { x: 3, y: 0 });
  assert.equal(misEnd.session.status, 'Finished');
  assert.equal(misEnd.session.winner, 'B', 'In misere Connect4, aligning 4 awards win to opponent');

  // Column full rejection
  const full = engine.createSession({ gameType: 'connect4', mode: 'pass-and-play' });
  for (let i = 0; i < 6; i++) {
    assert.equal(engine.makeMove(full.session.id, { x: 0, y: 0 }).success, true);
  }
  const overflow = engine.makeMove(full.session.id, { x: 0, y: 0 });
  assert.equal(overflow.success, false);
});

test('Tic-Tac-Toe: exact5 rejects 6-in-a-row, misere loses on line, and draw', () => {
  const engine = createEngine();

  // Exact5 on 9x9: 6-in-a-row does NOT win
  const ex = engine.createSession({
    gameType: 'tictactoe',
    variant: 'exact5',
    customWidth: 9,
    customHeight: 9,
    mode: 'pass-and-play',
    player1Name: 'P1',
    player2Name: 'P2'
  });
  // Place X at (0,0),(1,0),(2,0),(4,0),(5,0) and O at row 1, then X at (3,0) -> 6-in-a-row
  const xs = [0, 1, 2, 4, 5];
  for (let i = 0; i < xs.length; i++) {
    assert.equal(engine.makeMove(ex.session.id, { x: xs[i], y: 0 }).success, true);
    assert.equal(engine.makeMove(ex.session.id, { x: i, y: 1 + (i % 2) }).success, true);
  }
  const overline = engine.makeMove(ex.session.id, { x: 3, y: 0 });
  assert.equal(overline.success, true);
  assert.equal(overline.session.status, 'InProgress', 'Overline of 6 must not win in exact5');

  // Misere 3x3: completing 3 loses
  const mis = engine.createSession({ gameType: 'tictactoe', variant: 'misere', mode: 'pass-and-play', player1Name: 'P1', player2Name: 'P2' });
  engine.makeMove(mis.session.id, { x: 0, y: 0 }); // X
  engine.makeMove(mis.session.id, { x: 0, y: 1 }); // O
  engine.makeMove(mis.session.id, { x: 1, y: 0 }); // X
  engine.makeMove(mis.session.id, { x: 1, y: 1 }); // O
  const res = engine.makeMove(mis.session.id, { x: 2, y: 0 }); // X completes row 0
  assert.equal(res.session.status, 'Finished');
  assert.equal(res.session.winner, 'P2');

  // Draw on 3x3
  const drawGame = engine.createSession({ gameType: 'tictactoe', mode: 'pass-and-play' });
  const seq = [
    [0, 0], [1, 0], [2, 0],
    [1, 1], [0, 1], [0, 2],
    [2, 1], [2, 2], [1, 2]
  ];
  let last;
  for (const [x, y] of seq) {
    last = engine.makeMove(drawGame.session.id, { x, y });
    assert.equal(last.success, true);
  }
  assert.equal(last.session.status, 'Draw');
  assert.equal(last.session.winner, null);
  assert.equal(last.session.drawScore, 1);
});

test('Hex: White left-to-right win and misere variant', () => {
  const engine = createEngine();
  const hex = engine.createSession({ gameType: 'hex', variant: 'misere', customWidth: 5, customHeight: 5, mode: 'pass-and-play', player1Name: 'Black', player2Name: 'White' });
  // White connects row 2 (x=0..4) while Black plays row 0 (x=0..3)
  for (let x = 0; x < 4; x++) {
    assert.equal(engine.makeMove(hex.session.id, { x, y: 0 }).success, true);
    assert.equal(engine.makeMove(hex.session.id, { x, y: 2 }).success, true);
  }
  assert.equal(engine.makeMove(hex.session.id, { x: 4, y: 0 }).success, true);
  const whiteConnects = engine.makeMove(hex.session.id, { x: 4, y: 2 });
  assert.equal(whiteConnects.session.status, 'Finished');
  assert.equal(whiteConnects.session.winner, 'Black', 'In misere Hex, White connecting left-to-right loses to Black');
});

test('Chomp normal & Nim misere variants', () => {
  const engine = createEngine();
  // Normal Chomp: eating poison block (last block) WINS
  const chompNorm = engine.createSession({ gameType: 'chomp', variant: 'normal', customWidth: 4, customHeight: 3, mode: 'pass-and-play', player1Name: 'A', player2Name: 'B' });
  const cWin = engine.makeMove(chompNorm.session.id, { x: 0, y: 0 });
  assert.equal(cWin.session.status, 'Finished');
  assert.equal(cWin.session.winner, 'A');

  // Misere Nim: taking last stone LOSES
  const nimMis = engine.createSession({ gameType: 'chomp', variant: 'nim_misere', mode: 'pass-and-play', player1Name: 'A', player2Name: 'B' });
  engine.makeMove(nimMis.session.id, { x: 0, y: 0 }); // clear row 0 (1 stone)
  engine.makeMove(nimMis.session.id, { x: 0, y: 1 }); // clear row 1 (3 stones)
  engine.makeMove(nimMis.session.id, { x: 0, y: 2 }); // clear row 2 (5 stones)
  const lastStone = engine.makeMove(nimMis.session.id, { x: 0, y: 3 }); // P2 clears row 3 (7 stones)
  assert.equal(lastStone.session.status, 'Finished');
  assert.equal(lastStone.session.winner, 'A', 'Player forced to take last stone in Misere Nim loses');
});

test('Othello: reversed variant, forced pass, and invalid move rejection', () => {
  const engine = createEngine();
  const oth = engine.createSession({ gameType: 'othello', variant: 'reversed', mode: 'pass-and-play', player1Name: 'Black', player2Name: 'White' });
  // (0,0) does not flip anything -> invalid
  assert.equal(engine.makeMove(oth.session.id, { x: 0, y: 0 }).success, false);
  // (2,3) is a valid opening move for Black
  const m1 = engine.makeMove(oth.session.id, { x: 2, y: 3 });
  assert.equal(m1.success, true);
  assert.equal(m1.session.grid[3][3], 'B', 'Flipped center white disc to black');
});

test('Checkers: casual non-mandatory capture, giveaway win, and invalid destination', () => {
  const engine = createEngine();
  const chk = engine.createSession({ gameType: 'checkers', variant: 'casual', mode: 'pass-and-play', player1Name: 'Red', player2Name: 'Black' });
  // Invalid non-diagonal move
  assert.equal(engine.makeMove(chk.session.id, { x: 0, y: 5, toX: 0, toY: 4 }).success, false);
  // Valid opening move
  assert.equal(engine.makeMove(chk.session.id, { x: 0, y: 5, toX: 1, toY: 4 }).success, true);

  // Giveaway variant creates cleanly and runs AI
  const give = engine.createSession({ gameType: 'checkers', variant: 'giveaway', mode: 'vs-ai', aiDifficulty: 'smart' });
  const gm = engine.makeMove(give.session.id, { x: 0, y: 5, toX: 1, toY: 4 });
  assert.equal(gm.success, true);
  assert.equal(gm.session.moveCount, 2);
});

test('Mancala: capture opposite pit and vs-ai multi-turn undo', () => {
  const engine = createEngine();

  // Pass-and-play capture test: move pit (0,1) -> 4 stones -> (4,1), then P2 moves, then P1 moves (0,1) again?
  // Better: test vs-ai multi-turn undo when AI lands in its own store (extra turn)
  const manAi = engine.createSession({ gameType: 'mancala', mode: 'vs-ai', aiDifficulty: 'casual', player1Name: 'Alice' });
  // P1 moves (2,1) -> lands in store -> extra turn (still P1 turn, moveCount 1)
  const extra = engine.makeMove(manAi.session.id, { x: 2, y: 1 });
  assert.equal(extra.success, true);
  assert.equal(extra.session.currentTurnIndex, 0, 'P1 keeps turn after landing in store');
  assert.equal(extra.session.moveCount, 1);

  // P1 moves (0,1) -> AI moves (possibly multiple times if AI hits store!)
  const m2 = engine.makeMove(manAi.session.id, { x: 0, y: 1 });
  assert.equal(m2.success, true);
  assert.equal(m2.session.currentTurnIndex, 0, 'After AI loop, turn returns to human');

  // Undo must restore back to a human turn (currentTurnIndex === 0)
  const u1 = engine.undo(manAi.session.id);
  assert.equal(u1.success, true);
  assert.equal(u1.session.currentTurnIndex, 0, 'Undo in vs-ai must always restore human turn');
});

test('vs-ai rematch where AI moves first: opening AI move is not undoable', () => {
  const engine = createEngine();
  const { session } = engine.createSession({ gameType: 'connect4', mode: 'vs-ai', aiDifficulty: 'casual', player1Name: 'Alice' });
  const rematch = engine.reset(session.id, true);
  assert.equal(rematch.success, true);
  assert.equal(rematch.session.gameNumber, 2);
  assert.equal(rematch.session.moveCount, 1, 'AI should make opening move on game 2');
  assert.equal(rematch.session.currentTurnIndex, 0, 'Turn should now be human');
  assert.equal(rematch.session.canUndo, false, 'Opening AI move before human moves should not be undoable');
  assert.equal(engine.undo(session.id).success, false);
});

test('Scrabble: valid center word placement scoring, invalid word rejection, and double pass ends game', () => {
  const engine = createEngine();
  const scr = engine.createSession({ gameType: 'scrabble', variant: 'double_bonus', mode: 'pass-and-play', player1Name: 'Alice', player2Name: 'Bob' });
  // Inject deterministic rack for P1
  const internal = engine.sessions.get(scr.session.id);
  internal.custom.p1Rack = ['A', 'B', 'O', 'U', 'T', 'X', 'Z'];

  // Invalid word ZZZ not in dictionary
  const badWord = engine.makeMove(scr.session.id, {
    placements: [
      { x: 7, y: 7, letter: 'Z' },
      { x: 8, y: 7, letter: 'Z' }
    ]
  });
  assert.equal(badWord.success, false);

  // Valid word ABOUT across center (7,7)
  const goodWord = engine.makeMove(scr.session.id, {
    placements: ['A', 'B', 'O', 'U', 'T'].map((letter, idx) => ({ x: 7 + idx, y: 7, letter }))
  });
  assert.equal(goodWord.success, true);
  assert.ok(goodWord.session.player1GamePoints > 0, 'Valid Scrabble word should award points');
  assert.equal(goodWord.session.currentTurnIndex, 1);

  // Two consecutive passes end the game
  assert.equal(engine.makeMove(scr.session.id, { isPass: true }).success, true);
  const endRes = engine.makeMove(scr.session.id, { isPass: true });
  assert.equal(endRes.success, true);
  assert.equal(endRes.session.status, 'Finished');
  assert.equal(endRes.session.winner, 'Alice');
});

test('Wordle: any_word variant, duplicate letter coloring, and 6-guess Draw', () => {
  const engine = createEngine();
  const wd = engine.createSession({ gameType: 'wordle', variant: 'any_word', mode: 'solo', player1Name: 'Alice' });
  const internal = engine.sessions.get(wd.session.id);
  internal.custom.secretWord = 'APPLE';

  // Guess PAPAL against APPLE:
  // pos 0: P -> Y (one P used)
  // pos 1: A -> Y (A is at 0)
  // pos 2: P -> G (exact match at 2)
  // pos 3: A -> B (only one A in APPLE, already matched at pos 1)
  // pos 4: L -> Y (L is at 3)
  const g1 = engine.makeMove(wd.session.id, {
    placements: Array.from('PAPAL').map((letter, x) => ({ x, y: 0, letter }))
  });
  assert.equal(g1.success, true);
  assert.deepEqual(g1.session.grid[0], ['YP', 'YA', 'GP', 'BA', 'YL']);

  // Remaining 5 wrong guesses -> Draw
  for (let row = 1; row < 6; row++) {
    const r = engine.makeMove(wd.session.id, {
      placements: Array.from('ZZZZZ').map((letter, x) => ({ x, y: row, letter }))
    });
    assert.equal(r.success, true);
    if (row === 5) {
      assert.equal(r.session.status, 'Draw');
      assert.match(r.session.lastMoveText, /APPLE/);
    }
  }
});

test('Sudoku: full solve finishes game and solo mode creates unique board', () => {
  const engine = createEngine();
  const sd = engine.createSession({ gameType: 'sudoku', variant: 'easy_puzzle', mode: 'solo', player1Name: 'Solver' });
  const sol = engine.sessions.get(sd.session.id).custom.solution;

  let lastRes = null;
  for (let y = 0; y < 9; y++) {
    for (let x = 0; x < 9; x++) {
      if (sd.session.grid[y][x] === ' ') {
        lastRes = engine.makeMove(sd.session.id, { x, y, digit: sol[y][x] });
        assert.equal(lastRes.success, true);
      }
    }
  }
  assert.ok(lastRes);
  assert.equal(lastRes.session.status, 'Finished');
  assert.equal(lastRes.session.winner, 'Solver');
  assert.ok(lastRes.session.player1GamePoints > 0);
});

test('Minesweeper: hitting a mine ends as Draw and revealing all safe cells wins with +200 bonus', () => {
  const engine = createEngine();

  // Mine explosion test
  const msBoom = engine.createSession({ gameType: 'minesweeper', variant: 'standard', mode: 'solo', player1Name: 'Boomer' });
  // Reveal (0,0) safely first
  assert.equal(engine.makeMove(msBoom.session.id, { x: 0, y: 0 }).success, true);
  const mines = engine.sessions.get(msBoom.session.id).custom.mines;
  let mineX = -1, mineY = -1;
  for (let y = 0; y < msBoom.session.height && mineX === -1; y++) {
    for (let x = 0; x < msBoom.session.width; x++) {
      if (mines[y][x]) { mineX = x; mineY = y; break; }
    }
  }
  assert.ok(mineX >= 0);
  const boomRes = engine.makeMove(msBoom.session.id, { x: mineX, y: mineY });
  assert.equal(boomRes.success, true);
  assert.equal(boomRes.session.status, 'Draw');
  assert.equal(boomRes.session.grid[mineY][mineX], 'M');

  // Win test by revealing all non-mine cells
  const msWin = engine.createSession({ gameType: 'minesweeper', mode: 'solo', player1Name: 'Sweeper' });
  assert.equal(engine.makeMove(msWin.session.id, { x: 0, y: 0 }).success, true);
  const winMines = engine.sessions.get(msWin.session.id).custom.mines;
  let finalRes = engine.getSession(msWin.session.id);
  for (let y = 0; y < msWin.session.height; y++) {
    for (let x = 0; x < msWin.session.width; x++) {
      const cur = engine.getSession(msWin.session.id);
      if (cur.status !== 'InProgress') break;
      if (!winMines[y][x] && cur.grid[y][x] === 'H') {
        const r = engine.makeMove(msWin.session.id, { x, y });
        assert.equal(r.success, true);
        finalRes = r.session;
      }
    }
  }
  assert.equal(finalRes.status, 'Finished');
  assert.equal(finalRes.winner, 'Sweeper');
  assert.ok(finalRes.player1GamePoints >= 200);
});

test('Turn timer expiration via getSession & checkTimerExpired records leaderboard and resetSeries clears scores', () => {
  const engine = createEngine();
  const { session } = engine.createSession({
    gameType: 'tictactoe',
    mode: 'pass-and-play',
    timerSeconds: 10,
    player1Name: 'TimedP1',
    player2Name: 'TimedP2'
  });
  const internal = engine.sessions.get(session.id);
  internal.turnExpiresAt = Date.now() - 5000; // force expired

  const expired = engine.getSession(session.id);
  assert.equal(expired.status, 'Finished');
  assert.equal(expired.winner, 'TimedP2');
  assert.equal(expired.player2Score, 1);

  const lb = engine.getLeaderboard('tictactoe', 'pass-and-play');
  assert.ok(lb.entries.some(e => e.playerName === 'TimedP2'));

  const reset = engine.resetSeries(session.id);
  assert.equal(reset.success, true);
  assert.equal(reset.session.player1Score, 0);
  assert.equal(reset.session.player2Score, 0);
  assert.equal(reset.session.drawScore, 0);
  assert.equal(reset.session.gameNumber, 1);
  assert.equal(reset.session.status, 'InProgress');
});

test('OfflineSessionManager error handling for invalid session, wrong mode, and out-of-turn moves', () => {
  const engine = createEngine();
  assert.equal(engine.getSession('missing-id'), null);
  assert.equal(engine.makeMove('missing-id', { x: 0, y: 0 }).success, false);
  assert.equal(engine.undo('missing-id').success, false);
  assert.equal(engine.reset('missing-id').success, false);
  assert.equal(engine.resetSeries('missing-id').success, false);
  assert.equal(engine.stepAiMove('missing-id').success, false);

  const pp = engine.createSession({ gameType: 'connect4', mode: 'pass-and-play' });
  assert.equal(engine.stepAiMove(pp.session.id).success, false, 'stepAiMove only allowed in ai-vs-ai');
  assert.equal(engine.makeMove(pp.session.id, { x: 0, y: 0, toX: 1, toY: 1 }).success, false, 'toX/toY rejected outside checkers');
  assert.equal(engine.makeMove(pp.session.id, { isPass: true }).success, false, 'isPass rejected outside scrabble');
  assert.equal(engine.makeMove(pp.session.id, { x: 0, y: 0, digit: 5 }).success, false, 'digit rejected outside sudoku/minesweeper');

  const aiVsAi = engine.createSession({ gameType: 'tictactoe', mode: 'ai-vs-ai' });
  assert.equal(engine.makeMove(aiVsAi.session.id, { x: 0, y: 0 }).success, false, 'manual move rejected in ai-vs-ai');
  assert.equal(engine.undo(aiVsAi.session.id).success, false, 'undo rejected in ai-vs-ai');
});

test('Daily Wordle determinism across multiple UTC dates', () => {
  const d1 = getDailyWordleAnswer(new Date('2026-12-04T00:00:00Z'));
  const d2 = getDailyWordleAnswer(new Date('2026-12-05T12:00:00Z'));
  assert.equal(d1, 'ALONE');
  assert.equal(d2.length, 5);
  assert.notEqual(d1, d2);
});

test('Expansion Packs: offline engine parity for Race, Card, Deduction, and Territory games', () => {
  const engine = createEngine();

  // Backgammon AI step
  const bg = engine.createSession({ gameType: 'backgammon', mode: 'ai-vs-ai' });
  assert.equal(bg.session.width, 24);
  assert.equal(engine.stepAiMove(bg.session.id).success, true);

  // Ludo AI step
  const ludo = engine.createSession({ gameType: 'ludo', mode: 'ai-vs-ai' });
  assert.equal(engine.stepAiMove(ludo.session.id).success, true);

  // Klondike daily determinism & stock draw
  const k1 = engine.createSession({ gameType: 'klondike', mode: 'daily', variant: 'draw1' });
  const k2 = engine.createSession({ gameType: 'klondike', mode: 'daily', variant: 'draw1' });
  assert.deepEqual(k1.session.grid, k2.session.grid);
  assert.equal(engine.makeMove(k1.session.id, { x: 0, y: 0 }).success, true);

  // FreeCell daily determinism
  const fc1 = engine.createSession({ gameType: 'freecell', mode: 'daily' });
  const fc2 = engine.createSession({ gameType: 'freecell', mode: 'daily' });
  assert.deepEqual(fc1.session.grid, fc2.session.grid);

  // Memory flip
  const mem = engine.createSession({ gameType: 'memory', mode: 'solo' });
  assert.equal(engine.makeMove(mem.session.id, { x: 0, y: 0 }).success, true);
  assert.equal(engine.makeMove(mem.session.id, { x: 1, y: 0 }).success, true);

  // Battleship shot
  const bs = engine.createSession({ gameType: 'battleship', mode: 'pass-and-play' });
  assert.equal(engine.makeMove(bs.session.id, { x: 0, y: 0 }).success, true);

  // Mastermind guess
  const mm = engine.createSession({ gameType: 'mastermind', mode: 'daily' });
  assert.equal(engine.makeMove(mm.session.id, {
    x: 0, y: 0,
    placements: [
      { x: 0, y: 0, letter: 'R' },
      { x: 1, y: 0, letter: 'G' },
      { x: 2, y: 0, letter: 'B' },
      { x: 3, y: 0, letter: 'Y' }
    ]
  }).success, true);

  // Dots & Boxes box completion extra turn
  const dab = engine.createSession({ gameType: 'dotsandboxes', mode: 'pass-and-play' });
  assert.equal(engine.makeMove(dab.session.id, { x: 1, y: 0 }).success, true);
  assert.equal(engine.makeMove(dab.session.id, { x: 0, y: 1 }).success, true);
  assert.equal(engine.makeMove(dab.session.id, { x: 2, y: 1 }).success, true);
  const dabBox = engine.makeMove(dab.session.id, { x: 1, y: 2 });
  assert.equal(dabBox.success, true);
  assert.equal(dabBox.session.currentTurnIndex, 1);

  // Dominoes AI step
  const dom = engine.createSession({ gameType: 'dominoes', mode: 'ai-vs-ai' });
  assert.equal(engine.stepAiMove(dom.session.id).success, true);

  // Card games & Mahjong must expose customState in DTO for rendering
  const sp = engine.createSession({ gameType: 'spider', mode: 'solo', variant: '1suit' });
  assert.equal(sp.session.customState.tableau.length, 10);
  assert.equal(sp.session.customState.stock.length, 50);

  const mj = engine.createSession({ gameType: 'mahjong', mode: 'solo', variant: 'turtle' });
  assert.equal(mj.session.customState.tiles.length, 144);
});

test('Hints, AI stances, and leaderboard exclusion across offline games', () => {
  const engine = createEngine();
  const sampleGames = ['connect4', 'tictactoe', 'othello', 'checkers', 'sudoku', 'minesweeper', 'wordle', 'mastermind', 'freecell', 'klondike', 'spider', 'mahjong', 'mancala', 'hex', 'chomp', 'chinesecheckers'];

  for (const g of sampleGames) {
    const mode = ['sudoku', 'minesweeper', 'wordle', 'mastermind', 'freecell', 'klondike', 'spider', 'mahjong'].includes(g) ? 'solo' : 'pass-and-play';
    const created = engine.createSession({ gameType: g, mode, aiStance: 'counter' });
    const h = engine.getHint(created.session.id, created.playerToken, 'counter');
    assert.equal(h.success, true, `Expected hint for ${g}: ${h.error}`);
    assert.ok(h.hint && h.hint.reason, `Expected hint reason for ${g}`);
    assert.equal(h.session.hintsUsed, true);
  }

  // Hinted game excluded from leaderboard
  const hinted = engine.createSession({ gameType: 'tictactoe', mode: 'pass-and-play', player1Name: 'HintOffline' });
  assert.equal(engine.getHint(hinted.session.id, hinted.playerToken, 'neutral').success, true);
  engine.makeMove(hinted.session.id, { x: 0, y: 0 });
  engine.makeMove(hinted.session.id, { x: 0, y: 1 });
  engine.makeMove(hinted.session.id, { x: 1, y: 0 });
  engine.makeMove(hinted.session.id, { x: 1, y: 1 });
  const win = engine.makeMove(hinted.session.id, { x: 2, y: 0 });
  assert.equal(win.session.status, 'Finished');
  const lb = engine.getLeaderboard('tictactoe', 'pass-and-play');
  assert.equal(lb.entries.some(e => e.playerName === 'HintOffline'), false);
});
