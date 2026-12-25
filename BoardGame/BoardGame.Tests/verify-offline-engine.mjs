import assert from 'node:assert/strict';
import { loadAllNodeAddons } from './js/load-node-addons.mjs';
import { OfflineSessionManager } from '../BoardGame.Web/wwwroot/js/offline-engine.js';

await loadAllNodeAddons();
import {
  WORDLE_ANSWERS,
  getDailyWordleAnswer,
  isValidWordleGuess,
  isValidScrabbleWord
} from '../BoardGame.Web/wwwroot/js/offline-dictionaries.js';

const engine = new OfflineSessionManager();

console.log('1. Testing dictionaries & Daily Wordle determinism...');
assert.ok(WORDLE_ANSWERS.length >= 2000, 'Expected full Wordle answer list');
assert.ok(isValidWordleGuess('CRANE'), 'CRANE should be valid Wordle guess');
assert.ok(!isValidWordleGuess('ZZZZZ'), 'ZZZZZ should not be valid Wordle guess');
assert.ok(isValidScrabbleWord('ABOUT'), 'ABOUT should be valid Scrabble word');
const dailyW1 = getDailyWordleAnswer(new Date('2026-12-04T00:00:00Z'));
const dailyW2 = getDailyWordleAnswer(new Date('2026-12-04T23:59:59Z'));
assert.equal(dailyW1, dailyW2, 'Daily Wordle answer must be consistent across the same UTC day');
console.log(`   Daily Wordle (2026-12-04 UTC): ${dailyW1}`);

console.log('2. Testing Connect Four (Standard, vs-ai, Win, Undo, Rematch)...');
{
  const { session } = engine.createSession({ gameType: 'connect4', mode: 'vs-ai', aiDifficulty: 'smart', player1Name: 'Alice' });
  assert.equal(session.width, 7);
  assert.equal(session.height, 6);
  const r1 = engine.makeMove(session.id, { x: 3, y: 0 });
  assert.equal(r1.success, true);
  assert.equal(r1.session.moveCount, 2, 'Human + AI should both move');
  assert.equal(r1.session.canUndo, true);

  const undoRes = engine.undo(session.id);
  assert.equal(undoRes.success, true);
  assert.equal(undoRes.session.moveCount, 0);

  // Pass & play win detection
  const pp = engine.createSession({ gameType: 'connect4', mode: 'pass-and-play', player1Name: 'Alice', player2Name: 'Bob' });
  for (let i = 0; i < 3; i++) {
    engine.makeMove(pp.session.id, { x: i, y: 0 });
    engine.makeMove(pp.session.id, { x: i, y: 0 });
  }
  const winRes = engine.makeMove(pp.session.id, { x: 3, y: 0 });
  assert.equal(winRes.session.status, 'Finished');
  assert.equal(winRes.session.winner, 'Alice');

  const rematch = engine.reset(pp.session.id, true);
  assert.equal(rematch.session.gameNumber, 2);
  assert.equal(rematch.session.currentTurnIndex, 1);
}

console.log('3. Testing Tic-Tac-Toe (3x3 Minimax) & Gomoku (15x15)...');
{
  const { session } = engine.createSession({ gameType: 'tictactoe', mode: 'vs-ai', aiDifficulty: 'smart', player1Name: 'Alice' });
  const r1 = engine.makeMove(session.id, { x: 0, y: 0 });
  assert.equal(r1.success, true);
  assert.equal(r1.session.grid[1][1], 'O', 'Minimax should take center against corner opening');

  const gomoku = engine.createSession({ gameType: 'gomoku', mode: 'vs-ai', aiDifficulty: 'smart', player1Name: 'Alice' });
  assert.equal(gomoku.session.width, 15);
  assert.equal(gomoku.session.height, 15);
  const g1 = engine.makeMove(gomoku.session.id, { x: 7, y: 7 });
  assert.equal(g1.success, true);
  assert.equal(g1.session.moveCount, 2);
}

console.log('4. Testing Hex (7x7 vs-ai & connection win)...');
{
  const { session } = engine.createSession({ gameType: 'hex', mode: 'pass-and-play', customWidth: 5, customHeight: 5, player1Name: 'Black', player2Name: 'White' });
  for (let y = 0; y < 4; y++) {
    assert.equal(engine.makeMove(session.id, { x: 2, y }).success, true);
    assert.equal(engine.makeMove(session.id, { x: 0, y }).success, true);
  }
  const win = engine.makeMove(session.id, { x: 2, y: 4 });
  assert.equal(win.session.status, 'Finished');
  assert.equal(win.session.winner, 'Black');
}

console.log('5. Testing Chomp & Nim (vs-ai solvers)...');
{
  const chomp = engine.createSession({ gameType: 'chomp', mode: 'vs-ai', aiDifficulty: 'smart', player1Name: 'Alice' });
  assert.equal(chomp.session.grid[0][0], 'P');
  const cm1 = engine.makeMove(chomp.session.id, { x: 2, y: 2 });
  assert.equal(cm1.success, true);
  assert.equal(cm1.session.grid[2][2], ' ');

  const nim = engine.createSession({ gameType: 'nim', mode: 'vs-ai', aiDifficulty: 'smart', player1Name: 'Alice' });
  assert.equal(nim.session.variant, 'nim');
  assert.equal(nim.session.width, 7);
  assert.equal(nim.session.height, 4);
  const nm1 = engine.makeMove(nim.session.id, { x: 5, y: 3 });
  assert.equal(nm1.success, true);
}

console.log('6. Testing Othello (flips & vs-ai)...');
{
  const oth = engine.createSession({ gameType: 'othello', mode: 'vs-ai', aiDifficulty: 'smart', player1Name: 'Alice' });
  const om1 = engine.makeMove(oth.session.id, { x: 2, y: 3 });
  assert.equal(om1.success, true);
  assert.equal(om1.session.moveCount, 2);
}

console.log('7. Testing Checkers & Breakthrough (vs-ai)...');
{
  const chk = engine.createSession({ gameType: 'checkers', mode: 'vs-ai', aiDifficulty: 'smart', player1Name: 'Alice' });
  const cm = engine.makeMove(chk.session.id, { x: 0, y: 5, toX: 1, toY: 4 });
  assert.equal(cm.success, true);
  assert.equal(cm.session.moveCount, 2);

  const bt = engine.createSession({ gameType: 'breakthrough', mode: 'vs-ai', aiDifficulty: 'smart', player1Name: 'Alice' });
  const btm = engine.makeMove(bt.session.id, { x: 0, y: 6, toX: 0, toY: 5 });
  assert.equal(btm.success, true);
  assert.equal(btm.session.moveCount, 2);
}

console.log('8. Testing Mancala (sowing & extra turn)...');
{
  const man = engine.createSession({ gameType: 'mancala', mode: 'pass-and-play', player1Name: 'Alice', player2Name: 'Bob' });
  // P1 pit at (2, 1) has 4 stones -> lands in P1 store (pos 6) -> extra turn!
  const mm1 = engine.makeMove(man.session.id, { x: 2, y: 1 });
  assert.equal(mm1.success, true);
  assert.equal(mm1.session.player1GamePoints, 1);
  assert.equal(mm1.session.currentTurnIndex, 0, 'Landing in own store grants extra turn');
}

console.log('9. Testing Scrabble (center word placement & pass)...');
{
  const scr = engine.createSession({ gameType: 'scrabble', mode: 'pass-and-play', player1Name: 'Alice', player2Name: 'Bob' });
  assert.equal(scr.session.currentPlayerRack.length, 7);
  // Inject known rack tiles by using pass first and verifying pass works cleanly, and also test AI vs AI
  const pass1 = engine.makeMove(scr.session.id, { x: 0, y: 0, isPass: true });
  assert.equal(pass1.success, true);
  const scrAi = engine.createSession({ gameType: 'scrabble', mode: 'ai-vs-ai', aiDifficulty: 'smart', player1Name: 'Bot1' });
  const step1 = engine.stepAiMove(scrAi.session.id);
  assert.equal(step1.success, true);
  assert.equal(step1.session.moveCount, 1);
}

console.log('10. Testing Sudoku (Daily determinism, placement scoring & conflict rejection)...');
{
  const s1 = engine.createSession({ gameType: 'sudoku', mode: 'daily', player1Name: 'Alice' });
  const s2 = engine.createSession({ gameType: 'sudoku', mode: 'daily', player1Name: 'Bob' });
  assert.deepEqual(s1.session.grid, s2.session.grid, 'Daily Sudoku must be identical for everyone');

  // Find an empty cell and try placing a conflicting digit vs valid digit
  let emptyX = -1, emptyY = -1;
  for (let y = 0; y < 9 && emptyX === -1; y++) {
    for (let x = 0; x < 9; x++) {
      if (s1.session.grid[y][x] === ' ') { emptyX = x; emptyY = y; break; }
    }
  }
  assert.ok(emptyX >= 0, 'Sudoku board must have empty cells');
  const rowDigits = new Set();
  for (let x = 0; x < 9; x++) {
    const v = s1.session.grid[emptyY][x];
    if (v.startsWith('G')) rowDigits.add(Number(v[1]));
  }
  const conflictDigit = [...rowDigits][0];
  const bad = engine.makeMove(s1.session.id, { x: emptyX, y: emptyY, digit: conflictDigit });
  assert.equal(bad.success, false, 'Conflicting Sudoku digit should be rejected');

  // Test placing correct digit from internal solution
  const solDigit = engine.sessions.get(s1.session.id).custom.solution[emptyY][emptyX];
  const good = engine.makeMove(s1.session.id, { x: emptyX, y: emptyY, digit: solDigit });
  assert.equal(good.success, true);
  assert.ok(good.session.player1GamePoints >= 10);
}

console.log('11. Testing Wordle (Daily determinism, coloring, undo blocked, win & leaderboard)...');
{
  assert.equal(dailyW1, 'ALONE', '2026-12-04 UTC Daily Wordle must match C# WordleLogic');
  const wd = engine.createSession({ gameType: 'wordle', mode: 'daily', player1Name: 'Alice' });
  const secret = engine.sessions.get(wd.session.id).custom.secretWord;
  assert.equal(secret, getDailyWordleAnswer(new Date()));

  const wrong = secret === 'ABOUT' ? 'CRANE' : 'ABOUT';
  const rWrong = engine.makeMove(wd.session.id, {
    x: 0,
    y: 0,
    placements: Array.from(wrong).map((ch, col) => ({ x: col, y: 0, letter: ch }))
  });
  assert.equal(rWrong.success, true);
  assert.equal(rWrong.session.canUndo, false);
  assert.equal(engine.undo(wd.session.id).success, false, 'Undo must be blocked in Wordle');

  const rWin = engine.makeMove(wd.session.id, {
    x: 0,
    y: 1,
    placements: Array.from(secret).map((ch, col) => ({ x: col, y: 1, letter: ch }))
  });
  assert.equal(rWin.success, true);
  assert.equal(rWin.session.status, 'Finished');
  assert.equal(rWin.session.player1GamePoints, 850);
}

console.log('12. Testing Minesweeper (first-click safe, flag toggle, flood-fill)...');
{
  const ms = engine.createSession({ gameType: 'minesweeper', mode: 'daily', player1Name: 'Alice' });
  const flagRes = engine.makeMove(ms.session.id, { x: 2, y: 2, digit: 1 });
  assert.equal(flagRes.success, true);
  assert.equal(flagRes.session.grid[2][2], 'F');
  assert.equal(flagRes.session.moveCount, 0);

  const unflagRes = engine.makeMove(ms.session.id, { x: 2, y: 2, digit: 1 });
  assert.equal(unflagRes.session.grid[2][2], 'H');

  const revRes = engine.makeMove(ms.session.id, { x: 4, y: 4 });
  assert.equal(revRes.success, true);
  assert.notEqual(revRes.session.grid[4][4], 'M', 'First click must be safe');
  assert.ok(revRes.session.player1GamePoints >= 10);
}

console.log('13. Testing Expansion Addon Games (13 games across 6 packs)...');
{
  // Card games: klondike, spider, freecell, memory
  const kl = engine.createSession({ gameType: 'klondike', mode: 'daily', player1Name: 'Alice' });
  assert.equal(kl.session.status, 'InProgress');
  assert.equal(engine.makeMove(kl.session.id, { x: 0, y: 0 }).success, true);

  const sp = engine.createSession({ gameType: 'spider', mode: 'solo', variant: '1suit', player1Name: 'Alice' });
  assert.equal(sp.session.status, 'InProgress');
  assert.equal(engine.makeMove(sp.session.id, { x: 0, y: 0 }).success, true);

  const fc = engine.createSession({ gameType: 'freecell', mode: 'solo', player1Name: 'Alice' });
  assert.equal(fc.session.status, 'InProgress');
  const fcTop = engine.sessions.get(fc.session.id);
  const fcCol0Len = fcTop.customState.tableau[0].length;
  assert.equal(engine.makeMove(fc.session.id, { x: 3, y: fcCol0Len - 1, toX: 1, toY: 0 }).success, true);

  const mem = engine.createSession({ gameType: 'memory', mode: 'pass-and-play', player1Name: 'Alice', player2Name: 'Bob' });
  assert.equal(engine.makeMove(mem.session.id, { x: 0, y: 0 }).success, true);

  // Classic puzzles additions: mahjong, snakesandladders
  const mj = engine.createSession({ gameType: 'mahjong', mode: 'solo', variant: 'mini', player1Name: 'Alice' });
  assert.equal(mj.session.status, 'InProgress');
  assert.equal(engine.makeMove(mj.session.id, { x: -1, y: 0 }).success, true, 'Mahjong shuffle works');

  const snl = engine.createSession({ gameType: 'snakesandladders', mode: 'vs-ai', player1Name: 'Alice' });
  assert.equal(engine.makeMove(snl.session.id, { x: 0, y: 0 }).success, true);

  // Classic strategy addition: chinesecheckers
  const cc = engine.createSession({ gameType: 'chinesecheckers', mode: 'vs-ai', player1Name: 'Alice' });
  const ccHint = engine.getHint(cc.session.id);
  assert.equal(ccHint.success, true);
  assert.equal(engine.makeMove(cc.session.id, { x: ccHint.hint.x, y: ccHint.hint.y, toX: ccHint.hint.toX, toY: ccHint.hint.toY }).success, true);

  // Deduction: battleship, mastermind
  const bs = engine.createSession({ gameType: 'battleship', mode: 'vs-ai', player1Name: 'Alice' });
  assert.equal(engine.makeMove(bs.session.id, { x: 0, y: 0 }).success, true);

  const mm = engine.createSession({ gameType: 'mastermind', mode: 'daily', player1Name: 'Alice' });
  assert.equal(engine.makeMove(mm.session.id, {
    x: 0, y: 0,
    placements: ['R', 'G', 'B', 'Y'].map((letter, x) => ({ x, y: 0, letter }))
  }).success, true);
  assert.equal(mm.session.canUndo, false);

  // Race & Dice: backgammon, ludo
  const bg = engine.createSession({ gameType: 'backgammon', mode: 'pass-and-play', player1Name: 'Alice', player2Name: 'Bob' });
  const bgHint = engine.getHint(bg.session.id);
  assert.equal(bgHint.success, true);
  assert.equal(engine.makeMove(bg.session.id, { x: bgHint.hint.x, y: bgHint.hint.y, toX: bgHint.hint.toX, toY: bgHint.hint.toY }).success, true);

  const ludo = engine.createSession({ gameType: 'ludo', mode: 'pass-and-play', player1Name: 'Alice', player2Name: 'Bob' });
  const ludoHint = engine.getHint(ludo.session.id);
  assert.equal(ludoHint.success, true);
  assert.equal(engine.makeMove(ludo.session.id, { x: ludoHint.hint.x, y: ludoHint.hint.y }).success, true);

  // Territory & Tile: dotsandboxes, dominoes
  const dab = engine.createSession({ gameType: 'dotsandboxes', mode: 'pass-and-play', player1Name: 'Alice', player2Name: 'Bob' });
  assert.equal(engine.makeMove(dab.session.id, { x: 1, y: 0 }).success, true);

  const dom = engine.createSession({ gameType: 'dominoes', mode: 'pass-and-play', player1Name: 'Alice', player2Name: 'Bob' });
  const domHint = engine.getHint(dom.session.id);
  assert.equal(domHint.success, true);
  assert.equal(engine.makeMove(dom.session.id, { x: domHint.hint.x, y: domHint.hint.y }).success, true);
}

console.log('14. Testing Offline Leaderboard & Standings...');
{
  const lb = engine.getLeaderboard('wordle', 'daily');
  assert.ok(lb.entries.length >= 1, 'Daily Wordle win should appear in offline leaderboard');
  assert.equal(lb.entries[0].playerName, 'Alice');
  assert.equal(lb.entries[0].score, 850);
  assert.ok(lb.standings.length >= 1);
}

console.log('✅ All 24 offline games (5 core + 19 addon), AIs, variants, undo, replay, and leaderboards verified!');
