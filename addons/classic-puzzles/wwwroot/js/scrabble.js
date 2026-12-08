import { SCRABBLE_WORDS_LIST, getScrabbleWordsContaining, isValidScrabbleWord } from '../offline-dictionaries.js';
import { checkBounds, createBlankGrid, randInt, shuffleArray } from './shared.js';

const SCRABBLE_TILE_DISTRIBUTION = [
  ['A', 9, 1], ['B', 2, 3], ['C', 2, 3], ['D', 4, 2], ['E', 12, 1],
  ['F', 2, 4], ['G', 3, 2], ['H', 2, 4], ['I', 9, 1], ['J', 1, 8],
  ['K', 1, 5], ['L', 4, 1], ['M', 2, 3], ['N', 6, 1], ['O', 8, 1],
  ['P', 2, 3], ['Q', 1, 10], ['R', 6, 1], ['S', 4, 1], ['T', 6, 1],
  ['U', 4, 1], ['V', 2, 4], ['W', 2, 4], ['X', 1, 8], ['Y', 2, 4],
  ['Z', 1, 10]
];
const SCRABBLE_POINTS = Object.fromEntries(SCRABBLE_TILE_DISTRIBUTION.map(([l, _, pts]) => [l, pts]));
const SCRABBLE_BONUS_GRID = (() => {
  const N = 15;
  const g = createBlankGrid(N, N, '');
  const setSym = (x, y, b) => {
    const mx = N - 1 - x;
    const my = N - 1 - y;
    g[y][x] = b; g[y][mx] = b; g[my][x] = b; g[my][mx] = b;
    g[x][y] = b; g[x][my] = b; g[mx][y] = b; g[mx][my] = b;
  };
  setSym(0, 0, 'TW'); setSym(7, 0, 'TW');
  for (let i = 1; i <= 4; i++) setSym(i, i, 'DW');
  g[7][7] = 'DW';
  setSym(5, 1, 'TL'); setSym(5, 5, 'TL');
  setSym(3, 0, 'DL'); setSym(6, 2, 'DL'); setSym(7, 3, 'DL'); setSym(6, 6, 'DL');
  return g;
})();

function scrabbleGetBonusAt(x, y, width = 15, height = 15) {
  if (x < 0 || x >= width || y < 0 || y >= height) return '';
  if (width === 15 && height === 15) return SCRABBLE_BONUS_GRID[y][x];
  if (x === Math.floor(width / 2) && y === Math.floor(height / 2)) return 'DW';
  return '';
}

function scrabbleIsBoardEmpty(grid) {
  for (let y = 0; y < grid.length; y++) {
    for (let x = 0; x < grid[0].length; x++) {
      if (grid[y][x] !== ' ') return false;
    }
  }
  return true;
}

function scrabbleTryGetLetterAt(grid, placementMap, x, y) {
  const key = `${x},${y}`;
  if (placementMap.has(key)) {
    return { letter: placementMap.get(key), isNew: true };
  }
  if (checkBounds(grid, x, y)) {
    const val = grid[y][x];
    if (val && val !== ' ') {
      return { letter: val[0].toUpperCase(), isNew: false };
    }
  }
  return null;
}

function scrabbleExtractLineWord(grid, placementMap, startX, startY, dx, dy) {
  let x = startX;
  let y = startY;
  while (scrabbleTryGetLetterAt(grid, placementMap, x - dx, y - dy)) {
    x -= dx;
    y -= dy;
  }
  const cells = [];
  let info;
  while ((info = scrabbleTryGetLetterAt(grid, placementMap, x, y))) {
    cells.push({ x, y, letter: info.letter, isNew: info.isNew });
    x += dx;
    y += dy;
  }
  return cells;
}

function scrabbleExtractFormedWords(grid, placements, placementMap) {
  const words = [];
  if (placements.length === 0) return words;
  if (placements.length === 1) {
    const p = placements[0];
    const h = scrabbleExtractLineWord(grid, placementMap, p.x, p.y, 1, 0);
    if (h.length >= 2) words.push(h);
    const v = scrabbleExtractLineWord(grid, placementMap, p.x, p.y, 0, 1);
    if (v.length >= 2) words.push(v);
    return words;
  }
  const isHoriz = placements.every(p => p.y === placements[0].y);
  const pdx = isHoriz ? 1 : 0;
  const pdy = isHoriz ? 0 : 1;
  const cdx = isHoriz ? 0 : 1;
  const cdy = isHoriz ? 1 : 0;

  const primary = scrabbleExtractLineWord(grid, placementMap, placements[0].x, placements[0].y, pdx, pdy);
  if (primary.length >= 2) words.push(primary);
  for (const p of placements) {
    const cross = scrabbleExtractLineWord(grid, placementMap, p.x, p.y, cdx, cdy);
    if (cross.length >= 2) words.push(cross);
  }
  return words;
}

function scrabbleIsValidWordMove(grid, rack, placements, isPass) {
  if (isPass) return true;
  if (!placements || placements.length === 0) return false;
  const placementMap = new Map();
  for (const p of placements) {
    if (!checkBounds(grid, p.x, p.y)) return false;
    const l = String(p.letter || '').trim().toUpperCase();
    if (l.length !== 1 || l < 'A' || l > 'Z') return false;
    const key = `${p.x},${p.y}`;
    if (placementMap.has(key)) return false;
    if (grid[p.y][p.x] !== ' ') return false;
    placementMap.set(key, l);
  }

  if (rack && rack.length > 0) {
    const avail = new Array(26).fill(0);
    for (const c of rack) {
      const idx = c.charCodeAt(0) - 65;
      if (idx >= 0 && idx < 26) avail[idx]++;
    }
    for (const p of placements) {
      const idx = p.letter.toUpperCase().charCodeAt(0) - 65;
      if (--avail[idx] < 0) return false;
    }
  }

  const allSameY = placements.every(p => p.y === placements[0].y);
  const allSameX = placements.every(p => p.x === placements[0].x);
  if (!allSameY && !allSameX) return false;

  if (placements.length > 1) {
    if (allSameY) {
      const y = placements[0].y;
      const minX = Math.min(...placements.map(p => p.x));
      const maxX = Math.max(...placements.map(p => p.x));
      for (let x = minX; x <= maxX; x++) {
        if (!placementMap.has(`${x},${y}`) && grid[y][x] === ' ') return false;
      }
    } else {
      const x = placements[0].x;
      const minY = Math.min(...placements.map(p => p.y));
      const maxY = Math.max(...placements.map(p => p.y));
      for (let y = minY; y <= maxY; y++) {
        if (!placementMap.has(`${x},${y}`) && grid[y][x] === ' ') return false;
      }
    }
  }

  const empty = scrabbleIsBoardEmpty(grid);
  if (empty) {
    if (placements.length < 2) return false;
    const cx = Math.floor(grid[0].length / 2);
    const cy = Math.floor(grid.length / 2);
    if (!placementMap.has(`${cx},${cy}`)) return false;
  } else {
    let touches = false;
    for (const p of placements) {
      const neighbors = [[p.x - 1, p.y], [p.x + 1, p.y], [p.x, p.y - 1], [p.x, p.y + 1]];
      if (neighbors.some(([nx, ny]) => checkBounds(grid, nx, ny) && grid[ny][nx] !== ' ')) {
        touches = true;
        break;
      }
    }
    if (!touches) return false;
  }

  const normPlacements = placements.map(p => ({ x: p.x, y: p.y, letter: p.letter.toUpperCase() }));
  const formed = scrabbleExtractFormedWords(grid, normPlacements, placementMap);
  if (formed.length === 0) return false;
  for (const wordCells of formed) {
    const wordStr = wordCells.map(c => c.letter).join('');
    if (!isValidScrabbleWord(wordStr)) return false;
  }
  return true;
}

function scrabbleCalculateMoveScore(grid, placements, doubleBonuses) {
  if (!placements || placements.length === 0) return 0;
  const normPlacements = placements.map(p => ({ x: p.x, y: p.y, letter: p.letter.toUpperCase() }));
  const placementMap = new Map(normPlacements.map(p => [`${p.x},${p.y}`, p.letter]));
  const formed = scrabbleExtractFormedWords(grid, normPlacements, placementMap);
  const width = grid[0].length;
  const height = grid.length;

  let total = 0;
  for (const wordCells of formed) {
    let wordScore = 0;
    let wordMult = 1;
    for (const cell of wordCells) {
      let pts = SCRABBLE_POINTS[cell.letter] || 0;
      if (cell.isNew) {
        const bonus = scrabbleGetBonusAt(cell.x, cell.y, width, height);
        if (bonus === 'DL') pts *= doubleBonuses ? 3 : 2;
        else if (bonus === 'TL') pts *= doubleBonuses ? 5 : 3;
        else if (bonus === 'DW') wordMult *= doubleBonuses ? 3 : 2;
        else if (bonus === 'TW') wordMult *= doubleBonuses ? 4 : 3;
      }
      wordScore += pts;
    }
    total += wordScore * wordMult;
  }
  if (normPlacements.length === 7) total += 50;
  return total;
}

function scrabbleCanFormFromRack(word, rackCounts) {
  const needed = new Array(26).fill(0);
  for (let i = 0; i < word.length; i++) {
    const idx = word.charCodeAt(i) - 65;
    if (idx < 0 || idx >= 26) return false;
    if (++needed[idx] > rackCounts[idx]) return false;
  }
  return true;
}

function scrabbleTryBuildPlacement(grid, startX, startY, horizontal, word, rackCounts) {
  const endX = horizontal ? startX + word.length - 1 : startX;
  const endY = horizontal ? startY : startY + word.length - 1;
  if (!checkBounds(grid, startX, startY) || !checkBounds(grid, endX, endY)) return null;

  const beforeX = horizontal ? startX - 1 : startX;
  const beforeY = horizontal ? startY : startY - 1;
  if (checkBounds(grid, beforeX, beforeY) && grid[beforeY][beforeX] !== ' ') return null;

  const afterX = horizontal ? endX + 1 : endX;
  const afterY = horizontal ? endY : endY + 1;
  if (checkBounds(grid, afterX, afterY) && grid[afterY][afterX] !== ' ') return null;

  const used = new Array(26).fill(0);
  const placements = [];
  for (let i = 0; i < word.length; i++) {
    const x = horizontal ? startX + i : startX;
    const y = horizontal ? startY : startY + i;
    const ch = word[i];
    const existing = grid[y][x];
    if (existing !== ' ') {
      if (existing[0].toUpperCase() !== ch) return null;
    } else {
      const idx = ch.charCodeAt(0) - 65;
      if (idx < 0 || idx >= 26 || ++used[idx] > rackCounts[idx]) return null;
      placements.push({ x, y, letter: ch });
    }
  }
  return placements.length > 0 ? placements : null;
}

function scrabbleGenerateCandidates(s, playerIndex, maxCandidates) {
  const rack = playerIndex === 0 ? s.custom.p1Rack : s.custom.p2Rack;
  if (!rack || rack.length === 0) return [];
  const doubleBonuses = s.variant === 'double_bonus';
  const rackCounts = new Array(26).fill(0);
  for (const c of rack) {
    const idx = c.charCodeAt(0) - 65;
    if (idx >= 0 && idx < 26) rackCounts[idx]++;
  }

  const results = [];
  if (scrabbleIsBoardEmpty(s.grid)) {
    const cx = Math.floor(s.width / 2);
    const cy = Math.floor(s.height / 2);
    for (const word of SCRABBLE_WORDS_LIST) {
      if (word.length < 2 || word.length > rack.length) continue;
      if (!scrabbleCanFormFromRack(word, rackCounts)) continue;
      for (let off = 0; off < word.length; off++) {
        const startX = cx - off;
        if (startX < 0 || startX + word.length > s.width) continue;
        const placements = [];
        for (let i = 0; i < word.length; i++) {
          placements.push({ x: startX + i, y: cy, letter: word[i] });
        }
        if (scrabbleIsValidWordMove(s.grid, rack, placements, false)) {
          results.push({ placements, score: scrabbleCalculateMoveScore(s.grid, placements, doubleBonuses) });
        }
      }
      if (results.length >= maxCandidates) break;
    }
    return results;
  }

  const anchors = [];
  for (let x = 0; x < s.width; x++) {
    for (let y = 0; y < s.height; y++) {
      const v = s.grid[y][x];
      if (v && v !== ' ') {
        const ch = v[0].toUpperCase();
        if (ch >= 'A' && ch <= 'Z') anchors.push([x, y, ch]);
      }
    }
  }
  if (anchors.length === 0) return results;

  const perAnchorCap = Math.max(8, Math.floor(maxCandidates / anchors.length));
  for (const [ax, ay, anchorChar] of anchors) {
    let anchorCount = 0;
    const matching = getScrabbleWordsContaining(anchorChar);
    for (let w = matching.length - 1; w >= 0 && anchorCount < perAnchorCap; w--) {
      const word = matching[w];
      if (word.length > s.width && word.length > s.height) continue;
      for (let idx = 0; idx < word.length && anchorCount < perAnchorCap; idx++) {
        if (word[idx] !== anchorChar) continue;
        const hPlacements = scrabbleTryBuildPlacement(s.grid, ax - idx, ay, true, word, rackCounts);
        if (hPlacements && scrabbleIsValidWordMove(s.grid, rack, hPlacements, false)) {
          results.push({ placements: hPlacements, score: scrabbleCalculateMoveScore(s.grid, hPlacements, doubleBonuses) });
          anchorCount++;
          if (results.length >= maxCandidates) return results;
        }
        if (anchorCount < perAnchorCap) {
          const vPlacements = scrabbleTryBuildPlacement(s.grid, ax, ay - idx, false, word, rackCounts);
          if (vPlacements && scrabbleIsValidWordMove(s.grid, rack, vPlacements, false)) {
            results.push({ placements: vPlacements, score: scrabbleCalculateMoveScore(s.grid, vPlacements, doubleBonuses) });
            anchorCount++;
            if (results.length >= maxCandidates) return results;
          }
        }
      }
    }
  }
  return results;
}

function scrabbleGetAiMove(s, playerIndex, isSmart) {
  const candidates = scrabbleGenerateCandidates(s, playerIndex, isSmart ? 250 : 80);
  if (candidates.length === 0) return { isPass: true, placements: [] };
  if (!isSmart) {
    const pick = candidates[randInt(candidates.length)];
    return { isPass: false, placements: pick.placements };
  }
  let best = candidates[0];
  for (const cand of candidates) {
    if (cand.score > best.score || (cand.score === best.score && Math.random() < 0.5)) {
      best = cand;
    }
  }
  return { isPass: false, placements: best.placements };
}

export default {
  meta: {
    id: 'scrabble',
    name: 'Scrabble',
    shortName: 'Scrabble',
    icon: '🔤',
    category: 'puzzles',
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    isScoredGame: true,
    defaultWidth: 15,
    defaultHeight: 15,
    aliases: [],
    variants: [
      { id: 'standard', icon: '🔤', label: 'Standard', desc: 'Classic 100-tile bag with standard board bonuses.' },
      { id: 'blitz', icon: '⚡', label: 'Blitz', desc: 'Shorter tile bag for faster matches.' },
      { id: 'double_bonus', icon: '💎', label: 'Double Bonus', desc: 'Doubled letter and word bonus squares.' }
    ],
    gridOptions: null,
    rules: '🔤 SCRABBLE:\nPlace tiles from your 7-letter rack onto the 15×15 board to form valid English words.\nThe first word must cover the center ★. Subsequent words must connect to existing tiles!'
  },
  engine: {
    normalizeConfig({ variant }) {
      return { variant, width: 15, height: 15 };
    },
    initializeBoard(s) {
      const bag = [];
      for (const [letter, count] of SCRABBLE_TILE_DISTRIBUTION) {
        for (let i = 0; i < count; i++) bag.push(letter);
      }
      shuffleArray(bag, Math.random);
      const draw7 = () => {
        const rack = [];
        while (rack.length < 7 && bag.length > 0) rack.push(bag.pop());
        return rack;
      };
      const p1Rack = draw7();
      const p2Rack = draw7();
      if (s.variant === 'blitz' && bag.length > 22) {
        bag.length = 22;
      }
      s.custom = {
        tileBag: bag,
        p1Rack,
        p2Rack,
        consecutivePasses: 0
      };
    },
    getInvalidMoveMessage() {
      return 'Invalid word placement. Check dictionary, center/connection, and rack tiles.';
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      if (req.isPass) {
        return {
          valid: true,
          move: { type: 'word', isPass: true, placements: [] },
          actualX: null,
          actualY: null,
          isWordPass: true,
          moveText: `${playerName} passed their turn`
        };
      }
      const placements = Array.isArray(req.placements) ? req.placements : null;
      if (!placements || placements.length === 0) {
        return { valid: false, error: 'Place at least one tile to form a valid word.' };
      }
      const normPlacements = [];
      for (const p of placements) {
        const letter = String(p.letter || '').trim().toUpperCase();
        if (letter.length !== 1 || letter < 'A' || letter > 'Z') {
          return { valid: false, error: 'Invalid tile letter.' };
        }
        normPlacements.push({ x: Number(p.x), y: Number(p.y), letter });
      }
      const rack = playerIndex === 0 ? s.custom.p1Rack : s.custom.p2Rack;
      if (!scrabbleIsValidWordMove(s.grid, rack, normPlacements, false)) {
        return { valid: false, error: this.getInvalidMoveMessage() };
      }
      return {
        valid: true,
        move: { type: 'word', isPass: false, placements: normPlacements },
        actualX: normPlacements[0].x,
        actualY: normPlacements[0].y,
        moveText: `${playerName} played ${normPlacements.length} tile(s)`
      };
    },
    applyPreparedMove(s, playerIndex, move) {
      if (move.isPass) {
        s.custom.consecutivePasses++;
        return;
      }
      s.custom.consecutivePasses = 0;
      const pts = scrabbleCalculateMoveScore(s.grid, move.placements, s.variant === 'double_bonus');
      for (const p of move.placements) {
        s.grid[p.y][p.x] = p.letter;
      }
      if (playerIndex === 0) s.p1GamePoints += pts;
      else s.p2GamePoints += pts;

      const rack = playerIndex === 0 ? s.custom.p1Rack : s.custom.p2Rack;
      for (const p of move.placements) {
        const idx = rack.indexOf(p.letter);
        if (idx >= 0) rack.splice(idx, 1);
      }
      while (rack.length < 7 && s.custom.tileBag.length > 0) {
        rack.push(s.custom.tileBag.pop());
      }
    },
    getWinners(s) {
      const rackEmptied = s.custom.tileBag.length === 0 && (s.custom.p1Rack.length === 0 || s.custom.p2Rack.length === 0);
      if (s.custom.consecutivePasses < 2 && !rackEmptied) return [];
      if (s.p1GamePoints > s.p2GamePoints) return [0];
      if (s.p2GamePoints > s.p1GamePoints) return [1];
      return [0, 1];
    },
    selectAiMove(s, playerIndex, isSmart, stance = 'neutral') {
      const mv = scrabbleGetAiMove(s, playerIndex, isSmart, stance);
      return { type: 'word', ...mv };
    },
    getHint(s, playerIndex, stance = 'neutral') {
      const mv = scrabbleGetAiMove(s, playerIndex, true, stance);
      if (!mv || mv.isPass || !mv.placements || mv.placements.length === 0) {
        return { isPass: true, hintType: 'best', reason: 'No valid words available — pass your turn.', stance };
      }
      const word = mv.placements.map(p => p.letter).join('');
      return {
        x: mv.placements[0].x,
        y: mv.placements[0].y,
        placements: mv.placements,
        suggestedText: word,
        hintType: stance === 'counter' ? 'counter' : 'best',
        reason: `Play '${word}' starting at (${mv.placements[0].x}, ${mv.placements[0].y}).`,
        stance
      };
    },
    getViewState(s) {
      const p1Rack = [...(s.custom.p1Rack || [])];
      const p2Rack = [...(s.custom.p2Rack || [])];
      return {
        currentPlayerRack: s.currentTurnIndex === 0 ? p1Rack : p2Rack,
        player1Rack: p1Rack,
        player2Rack: p2Rack,
        tileBagCount: (s.custom.tileBag || []).length,
        bonusGrid: SCRABBLE_BONUS_GRID.map(r => [...r])
      };
    }
  },
  render(session, ctx) {
    const wrapper = document.createElement('div');
    wrapper.className = 'scrabble-wrapper';

    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;
    const rack = Array.isArray(session.currentPlayerRack) ? session.currentPlayerRack : [];
    const usedIndices = new Set(ctx.pendingScrabblePlacements.map(p => p.rackIndex));

    const hud = document.createElement('div');
    hud.className = 'scrabble-hud';
    hud.innerHTML = `
      <span class="scrabble-score-pill ${session.currentTurnIndex === 0 ? 'active' : ''}">${ctx.escapeHtml(session.player1Name)}: <strong>${session.player1GamePoints || 0}</strong></span>
      <span class="scrabble-bag-pill">Bag: <strong>${session.tileBagCount || 0}</strong></span>
      <span class="scrabble-score-pill ${session.currentTurnIndex === 1 ? 'active' : ''}">${ctx.escapeHtml(session.player2Name)}: <strong>${session.player2GamePoints || 0}</strong></span>
    `;
    wrapper.appendChild(hud);

    const grid = document.createElement('div');
    grid.className = 'scrabble-grid';
    grid.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;

    for (let y = 0; y < session.height; y++) {
      for (let x = 0; x < session.width; x++) {
        const boardVal = (session.grid[y] && session.grid[y][x]) ? session.grid[y][x] : ' ';
        const pending = ctx.pendingScrabblePlacements.find(p => p.x === x && p.y === y);
        const bonus = (session.bonusGrid && session.bonusGrid[y] && session.bonusGrid[y][x]) ? session.bonusGrid[y][x] : '';
        const isCenter = x === Math.floor(session.width / 2) && y === Math.floor(session.height / 2);

        const cell = document.createElement('button');
        cell.type = 'button';
        cell.className = 'scrabble-cell' +
          (bonus ? ` bonus-${bonus.toLowerCase()}` : '') +
          (isCenter ? ' center-star' : '');
        cell.setAttribute('aria-label', `Row ${y + 1}, Column ${x + 1}`);

        if (boardVal && boardVal !== ' ') {
          const tile = document.createElement('span');
          tile.className = 'scrabble-tile';
          const pts = SCRABBLE_POINTS[boardVal.toUpperCase()] || 0;
          tile.innerHTML = `${ctx.escapeHtml(boardVal)}<sub>${pts}</sub>`;
          cell.appendChild(tile);
          cell.disabled = true;
        } else if (pending) {
          const tile = document.createElement('span');
          tile.className = 'scrabble-tile pending-tile';
          const pts = SCRABBLE_POINTS[pending.letter.toUpperCase()] || 0;
          tile.innerHTML = `${ctx.escapeHtml(pending.letter)}<sub>${pts}</sub>`;
          cell.appendChild(tile);
          if (canPlay) {
            cell.addEventListener('click', () => {
              ctx.pendingScrabblePlacements = ctx.pendingScrabblePlacements.filter(p => !(p.x === x && p.y === y));
              ctx.playSound('tap');
              ctx.renderBoard(session);
            });
          } else {
            cell.disabled = true;
          }
        } else {
          if (isCenter) {
            cell.textContent = '★';
          } else if (bonus) {
            cell.textContent = bonus;
          }
          if (canPlay) {
            cell.addEventListener('click', () => {
              if (ctx.selectedScrabbleTileIndex === null || usedIndices.has(ctx.selectedScrabbleTileIndex)) {
                const nextIdx = rack.findIndex((_, idx) => !usedIndices.has(idx));
                if (nextIdx === -1) return;
                ctx.selectedScrabbleTileIndex = nextIdx;
              }
              const letter = rack[ctx.selectedScrabbleTileIndex];
              if (!letter) return;
              ctx.pendingScrabblePlacements.push({ x, y, letter, rackIndex: ctx.selectedScrabbleTileIndex });
              ctx.selectedScrabbleTileIndex = null;
              ctx.playSound('tap');
              ctx.renderBoard(session);
            });
          } else {
            cell.disabled = true;
          }
        }

        grid.appendChild(cell);
      }
    }
    wrapper.appendChild(grid);

    const rackBar = document.createElement('div');
    rackBar.className = 'scrabble-rack-bar';
    if (rack.length === 0) {
      rackBar.innerHTML = '<span class="scrabble-rack-empty">Rack empty</span>';
    } else {
      rack.forEach((letter, idx) => {
        const isUsed = usedIndices.has(idx);
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'scrabble-rack-tile' +
          (idx === ctx.selectedScrabbleTileIndex ? ' selected' : '') +
          (isUsed ? ' used' : '');
        btn.disabled = !canPlay || isUsed;
        const pts = SCRABBLE_POINTS[letter.toUpperCase()] || 0;
        btn.innerHTML = `${ctx.escapeHtml(letter)}<sub>${pts}</sub>`;
        btn.addEventListener('click', () => {
          ctx.selectedScrabbleTileIndex = (ctx.selectedScrabbleTileIndex === idx) ? null : idx;
          ctx.playSound('tap');
          ctx.renderBoard(session);
        });
        rackBar.appendChild(btn);
      });
    }
    wrapper.appendChild(rackBar);

    const actions = document.createElement('div');
    actions.className = 'scrabble-actions';

    const btnSubmit = document.createElement('button');
    btnSubmit.type = 'button';
    btnSubmit.className = 'btn btn-sm btn-primary';
    btnSubmit.textContent = 'Submit Word';
    btnSubmit.disabled = !canPlay || ctx.pendingScrabblePlacements.length === 0;
    btnSubmit.addEventListener('click', () => {
      const payload = ctx.pendingScrabblePlacements.map(p => ({ x: p.x, y: p.y, letter: p.letter }));
      ctx.submitWordMove(payload, false);
    });

    const btnClear = document.createElement('button');
    btnClear.type = 'button';
    btnClear.className = 'btn btn-sm btn-secondary';
    btnClear.textContent = 'Clear';
    btnClear.disabled = !canPlay || ctx.pendingScrabblePlacements.length === 0;
    btnClear.addEventListener('click', () => {
      ctx.pendingScrabblePlacements = [];
      ctx.selectedScrabbleTileIndex = null;
      ctx.playSound('tap');
      ctx.renderBoard(session);
    });

    const btnPass = document.createElement('button');
    btnPass.type = 'button';
    btnPass.className = 'btn btn-sm btn-secondary';
    btnPass.textContent = 'Pass Turn';
    btnPass.disabled = !canPlay;
    btnPass.addEventListener('click', () => {
      ctx.pendingScrabblePlacements = [];
      ctx.selectedScrabbleTileIndex = null;
      ctx.submitWordMove([], true);
    });

    actions.appendChild(btnSubmit);
    actions.appendChild(btnClear);
    actions.appendChild(btnPass);
    wrapper.appendChild(actions);

    ctx.boardContainer.appendChild(wrapper);
  }
};
