import { checkBounds, cloneGrid, randInt } from './shared.js';

function checkersIsPlayerPiece(val, side) {
  if (!val || !side) return false;
  if (side === 'R') return val === 'R' || val === 'RK';
  if (side === 'B') return val === 'B' || val === 'BK';
  return false;
}

function checkersIsKing(val) {
  return val === 'RK' || val === 'BK';
}

function checkersMoveDirs(val) {
  if (val === 'R') return [[-1, -1], [1, -1]];
  if (val === 'B') return [[-1, 1], [1, 1]];
  if (checkersIsKing(val)) return [[-1, -1], [1, -1], [-1, 1], [1, 1]];
  return [];
}

function checkersResolvePieceAfterMove(pieceVal, side, toY, height) {
  if (side === 'R') {
    return (pieceVal === 'RK' || toY === 0) ? 'RK' : 'R';
  }
  return (pieceVal === 'BK' || toY === height - 1) ? 'BK' : 'B';
}

function checkersExploreCaptures(grid, x, y, pieceVal, side, currentPath, results) {
  const oppSide = side === 'R' ? 'B' : 'R';
  const height = grid.length;
  let found = false;

  for (const [dx, dy] of checkersMoveDirs(pieceVal)) {
    const midX = x + dx;
    const midY = y + dy;
    const landX = x + 2 * dx;
    const landY = y + 2 * dy;
    if (!checkBounds(grid, landX, landY) || !checkBounds(grid, midX, midY)) continue;

    const midVal = grid[midY][midX];
    const landVal = grid[landY][landX];
    if (!checkersIsPlayerPiece(midVal, oppSide) || landVal !== ' ') continue;

    found = true;
    const origStart = grid[y][x];
    const origMid = grid[midY][midX];
    const origLand = grid[landY][landX];

    grid[y][x] = ' ';
    grid[midY][midX] = ' ';
    const reachesKingRow = (side === 'R' && landY === 0) || (side === 'B' && landY === height - 1);
    const promotedNow = !checkersIsKing(pieceVal) && reachesKingRow;
    const movedPiece = checkersResolvePieceAfterMove(pieceVal, side, landY, height);
    grid[landY][landX] = movedPiece;

    const nextPath = [...currentPath, { x: landX, y: landY }];
    if (promotedNow) {
      results.push(nextPath);
    } else {
      checkersExploreCaptures(grid, landX, landY, movedPiece, side, nextPath, results);
    }

    grid[y][x] = origStart;
    grid[midY][midX] = origMid;
    grid[landY][landX] = origLand;
  }

  if (!found && currentPath.length > 1) {
    results.push(currentPath);
  }
}

function checkersGetCaptureMoves(grid, side) {
  const work = cloneGrid(grid);
  const moves = [];
  const height = work.length;
  const width = work[0].length;
  for (let x = 0; x < width; x++) {
    for (let y = 0; y < height; y++) {
      const val = work[y][x];
      if (!checkersIsPlayerPiece(val, side)) continue;
      const sequences = [];
      checkersExploreCaptures(work, x, y, val, side, [{ x, y }], sequences);
      for (const seq of sequences) {
        const start = seq[0];
        const end = seq[seq.length - 1];
        moves.push({ fromX: start.x, fromY: start.y, toX: end.x, toY: end.y, path: seq });
      }
    }
  }
  return moves;
}

function checkersHasStepMoves(grid, side) {
  const height = grid.length;
  const width = grid[0].length;
  for (let x = 0; x < width; x++) {
    for (let y = 0; y < height; y++) {
      const val = grid[y][x];
      if (!checkersIsPlayerPiece(val, side)) continue;
      for (const [dx, dy] of checkersMoveDirs(val)) {
        const nx = x + dx;
        const ny = y + dy;
        if (checkBounds(grid, nx, ny) && grid[ny][nx] === ' ') return true;
      }
    }
  }
  return false;
}

function checkersIsValidBreakthroughMove(grid, side, fromX, fromY, toX, toY) {
  if (!checkBounds(grid, fromX, fromY) || !checkBounds(grid, toX, toY)) return false;
  const src = grid[fromY][fromX];
  if (!checkersIsPlayerPiece(src, side)) return false;
  const expectedDy = side === 'R' ? -1 : 1;
  const dy = toY - fromY;
  const dx = toX - fromX;
  if (dy !== expectedDy || Math.abs(dx) > 1) return false;
  const target = grid[toY][toX];
  if (dx === 0) return target === ' ';
  return !checkersIsPlayerPiece(target, side);
}

function checkersGetValidMoves(grid, side, mandatoryCapture, isBreakthrough) {
  const height = grid.length;
  const width = grid[0].length;
  if (isBreakthrough) {
    const moves = [];
    const dy = side === 'R' ? -1 : 1;
    for (let x = 0; x < width; x++) {
      for (let y = 0; y < height; y++) {
        if (!checkersIsPlayerPiece(grid[y][x], side)) continue;
        const ny = y + dy;
        if (ny < 0 || ny >= height) continue;
        for (let dx = -1; dx <= 1; dx++) {
          if (checkersIsValidBreakthroughMove(grid, side, x, y, x + dx, ny)) {
            moves.push({ fromX: x, fromY: y, toX: x + dx, toY: ny, path: [{ x, y }, { x: x + dx, y: ny }] });
          }
        }
      }
    }
    return moves;
  }

  const captures = checkersGetCaptureMoves(grid, side);
  if (mandatoryCapture && captures.length > 0) return captures;

  const allMoves = [...captures];
  for (let x = 0; x < width; x++) {
    for (let y = 0; y < height; y++) {
      const val = grid[y][x];
      if (!checkersIsPlayerPiece(val, side)) continue;
      for (const [dx, dy] of checkersMoveDirs(val)) {
        const nx = x + dx;
        const ny = y + dy;
        if (checkBounds(grid, nx, ny) && grid[ny][nx] === ' ') {
          allMoves.push({ fromX: x, fromY: y, toX: nx, toY: ny, path: [{ x, y }, { x: nx, y: ny }] });
        }
      }
    }
  }
  return allMoves;
}

function checkersHasValidMoves(grid, side, mandatoryCapture, isBreakthrough) {
  if (isBreakthrough) return checkersGetValidMoves(grid, side, mandatoryCapture, true).length > 0;
  if (!mandatoryCapture && checkersHasStepMoves(grid, side)) return true;
  if (checkersGetCaptureMoves(grid, side).length > 0) return true;
  return checkersHasStepMoves(grid, side);
}

function checkersResolveMove(grid, side, fromX, fromY, toX, toY, mandatoryCapture, isBreakthrough) {
  if (!checkBounds(grid, fromX, fromY) || !checkBounds(grid, toX, toY)) return null;
  if (!checkersIsPlayerPiece(grid[fromY][fromX], side)) return null;
  if (isBreakthrough) {
    return checkersIsValidBreakthroughMove(grid, side, fromX, fromY, toX, toY)
      ? { fromX, fromY, toX, toY, path: [{ x: fromX, y: fromY }, { x: toX, y: toY }] }
      : null;
  }
  const validMoves = checkersGetValidMoves(grid, side, mandatoryCapture, false);
  for (const cand of validMoves) {
    if (cand.fromX === fromX && cand.fromY === fromY && cand.toX === toX && cand.toY === toY) {
      return cand;
    }
  }
  if (Math.abs(toX - fromX) === 2 && Math.abs(toY - fromY) === 2) {
    for (const cand of validMoves) {
      if (cand.fromX === fromX && cand.fromY === fromY && cand.path.length >= 2 &&
          cand.path[1].x === toX && cand.path[1].y === toY) {
        return cand;
      }
    }
  }
  return null;
}

function checkersSimulateMove(grid, move, side, isBreakthrough) {
  if (isBreakthrough) {
    grid[move.fromY][move.fromX] = ' ';
    grid[move.toY][move.toX] = side;
    return;
  }
  let currentVal = grid[move.fromY][move.fromX];
  const isCapture = Math.abs(move.path[1].x - move.path[0].x) === 2;
  if (isCapture) {
    for (let i = 0; i < move.path.length - 1; i++) {
      const cur = move.path[i];
      const next = move.path[i + 1];
      const midX = (cur.x + next.x) >> 1;
      const midY = (cur.y + next.y) >> 1;
      grid[cur.y][cur.x] = ' ';
      grid[midY][midX] = ' ';
      const landed = checkersResolvePieceAfterMove(currentVal, side, next.y, grid.length);
      grid[next.y][next.x] = landed;
      currentVal = landed;
    }
  } else {
    grid[move.fromY][move.fromX] = ' ';
    grid[move.toY][move.toX] = checkersResolvePieceAfterMove(currentVal, side, move.toY, grid.length);
  }
}

function checkersGetSmartAiMove(s, playerIndex) {
  const side = playerIndex === 0 ? 'R' : 'B';
  const oppSide = side === 'R' ? 'B' : 'R';
  const isBreakthrough = s.variant === 'breakthrough' || s.variant === 'breakthrough_misere';
  const isGiveaway = s.variant === 'giveaway' || s.variant === 'breakthrough_misere';
  const mandatoryCapture = s.variant !== 'casual';
  const validMoves = checkersGetValidMoves(s.grid, side, mandatoryCapture, isBreakthrough);
  if (validMoves.length === 0) return null;

  if (isBreakthrough) {
    const goalY = side === 'R' ? 0 : s.height - 1;
    const enemyGoalY = side === 'R' ? s.height - 1 : 0;
    let bestScore = -Infinity;
    let bestMove = validMoves[0];
    for (const m of validMoves) {
      let score = Math.floor(Math.random() * 4);
      const targetVal = s.grid[m.toY][m.toX];
      if (m.toY === goalY) score += 10000;
      if (targetVal === oppSide) {
        score += 80;
        const distFromOurHome = Math.abs(m.toY - enemyGoalY);
        score += Math.max(0, (s.height - distFromOurHome) * 6);
        if (distFromOurHome <= 1) score += 250;
      }
      const progress = side === 'R' ? (s.height - 1 - m.toY) : m.toY;
      score += progress * 10;
      const supportY = side === 'R' ? m.toY + 1 : m.toY - 1;
      if (supportY >= 0 && supportY < s.height) {
        if (m.toX - 1 >= 0 && s.grid[supportY][m.toX - 1] === side) score += 12;
        if (m.toX + 1 < s.width && s.grid[supportY][m.toX + 1] === side) score += 12;
      }
      if (isGiveaway) score = -score;
      if (score > bestScore) {
        bestScore = score;
        bestMove = m;
      }
    }
    return bestMove;
  }

  let bestScore = -Infinity;
  let bestMove = validMoves[0];
  for (const move of validMoves) {
    let score = 0;
    const isCapture = Math.abs(move.path[1].x - move.path[0].x) === 2;
    if (isCapture) score += (move.path.length - 1) * 150;

    const pieceVal = s.grid[move.fromY][move.fromX];
    const wasKing = checkersIsKing(pieceVal);
    const promotes = !wasKing && ((side === 'R' && move.toY === 0) || (side === 'B' && move.toY === s.height - 1));
    if (promotes) score += 120;

    const sim = cloneGrid(s.grid);
    checkersSimulateMove(sim, move, side, false);
    const oppCaptures = checkersGetCaptureMoves(sim, oppSide);
    if (oppCaptures.length > 0) {
      let maxOppLoss = 0;
      for (const cap of oppCaptures) {
        const loss = (cap.path.length - 1) * 110;
        if (loss > maxOppLoss) maxOppLoss = loss;
      }
      score -= maxOppLoss;
    }

    const oppHasMoves = oppCaptures.length > 0 || checkersHasStepMoves(sim, oppSide);
    if (!oppHasMoves) score += 10000;

    const centerDist = Math.abs(move.toX - Math.floor(s.width / 2));
    score += (4 - centerDist) * 5;
    if (!wasKing) {
      const adv = side === 'R' ? (s.height - 1 - move.toY) : move.toY;
      score += adv * 8;
    }
    if (move.toX === 0 || move.toX === s.width - 1) score += 12;
    if (isGiveaway) score = -score;

    if (score > bestScore || (score === bestScore && Math.random() < 0.5)) {
      bestScore = score;
      bestMove = move;
    }
  }
  return bestMove;
}

function isOwnCheckerPiece(val, turnIndex) {
  if (turnIndex === 0) return val === 'R' || val === 'RK' || val === 'W';
  return val === 'B' || val === 'BK';
}

export default {
  meta: {
    id: 'checkers',
    name: 'Checkers',
    shortName: 'Checkers',
    icon: '👑',
    category: 'strategy',
    supportsDaily: false,
    supportsSolo: false,
    supportsHeadToHead: true,
    defaultWidth: 8,
    defaultHeight: 8,
    aliases: ['draughts', 'checker', 'breakthrough', 'bt'],
    variants: [
      { id: 'standard', icon: '👑', label: 'Standard Draughts', desc: 'Mandatory jump captures with multi-jump chains and King promotion.' },
      { id: 'casual', icon: '⚡', label: 'Casual Draughts', desc: 'Optional captures—choose any legal diagonal move.' },
      { id: 'giveaway', icon: '🔄', label: 'Giveaway (Misère)', desc: 'Lose all your pieces or get blocked to win!' },
      { id: 'breakthrough', icon: '🛡️', label: 'Breakthrough', desc: 'Pawn race! Move 1 step forward or diagonally forward; first to the back rank wins.' },
      { id: 'breakthrough_misere', icon: '🔄', label: 'Misère Breakthrough', desc: 'Pawn race reverse rules: avoid reaching the opponent back rank!' }
    ],
    gridOptions: null,
    rules: '👑 CHECKERS & BREAKTHROUGH:\nIn Draughts, move diagonally on dark squares (captures mandatory in Standard) and reach the opposite row to promote to King 👑.\nIn Breakthrough, pawns move 1 square straight or diagonally forward—first to the opposite home row wins!'
  },
  engine: {
    resolveAlias({ rawKey, variant, customWidth, customHeight }) {
      if (rawKey === 'breakthrough' || rawKey === 'bt') {
        return {
          variant: (variant === 'misere' || variant === 'breakthrough_misere') ? 'breakthrough_misere' : 'breakthrough',
          customWidth,
          customHeight
        };
      }
      return { variant, customWidth, customHeight };
    },
    normalizeConfig({ variant, customWidth }) {
      const isBt = variant === 'breakthrough' || variant === 'breakthrough_misere';
      const sz = (isBt && customWidth >= 6 && customWidth <= 10) ? customWidth : 8;
      return { variant, width: sz, height: sz };
    },
    initializeBoard(s) {
      if (s.variant === 'breakthrough' || s.variant === 'breakthrough_misere') {
        for (let y = 0; y < 2 && y < s.height; y++) {
          for (let x = 0; x < s.width; x++) s.grid[y][x] = 'B';
        }
        for (let y = Math.max(0, s.height - 2); y < s.height; y++) {
          for (let x = 0; x < s.width; x++) s.grid[y][x] = 'R';
        }
      } else {
        for (let y = 0; y < 3 && y < s.height; y++) {
          for (let x = 0; x < s.width; x++) {
            if ((x + y) % 2 === 1) s.grid[y][x] = 'B';
          }
        }
        for (let y = Math.max(0, s.height - 3); y < s.height; y++) {
          for (let x = 0; x < s.width; x++) {
            if ((x + y) % 2 === 1) s.grid[y][x] = 'R';
          }
        }
      }
      s.custom = { noProgressMoves: 0, lastMovedSide: '' };
    },
    getInvalidMoveMessage(variant) {
      return (variant === 'breakthrough' || variant === 'breakthrough_misere')
        ? 'Invalid move. Pawns move 1 square forward or diagonally forward.'
        : 'Invalid move. Captures are mandatory when available!';
    },
    validateSpecialMove(s, playerIndex, req, playerName) {
      const toX = req.toX !== undefined && req.toX !== null ? Number(req.toX) : null;
      const toY = req.toY !== undefined && req.toY !== null ? Number(req.toY) : null;
      if (toX === null && toY === null) {
        return { valid: false, error: 'Select a piece and a destination square.' };
      }
      if (toX === null || toY === null) {
        return { valid: false, error: 'Select a piece and a destination square.' };
      }
      const x = Number(req.x ?? 0);
      const y = Number(req.y ?? 0);
      const side = playerIndex === 0 ? 'R' : 'B';
      const mandatory = s.variant !== 'casual';
      const isBt = s.variant === 'breakthrough' || s.variant === 'breakthrough_misere';
      const resolved = checkersResolveMove(s.grid, side, x, y, toX, toY, mandatory, isBt);
      if (!resolved) {
        return { valid: false, error: this.getInvalidMoveMessage(s.variant) };
      }
      return {
        valid: true,
        move: { type: 'piece', ...resolved },
        actualX: resolved.toX,
        actualY: resolved.toY,
        moveText: `${playerName} moved (${x}, ${y}) to (${resolved.toX}, ${resolved.toY})`
      };
    },
    applyPreparedMove(s, playerIndex, move) {
      const side = playerIndex === 0 ? 'R' : 'B';
      const isBt = s.variant === 'breakthrough' || s.variant === 'breakthrough_misere';
      if (isBt) {
        const isDiagCap = s.grid[move.toY][move.toX] !== ' ';
        checkersSimulateMove(s.grid, move, side, true);
        s.custom.noProgressMoves = isDiagCap ? 0 : (s.custom.noProgressMoves + 1);
      } else {
        const pieceBefore = s.grid[move.fromY][move.fromX];
        const isCapture = Math.abs(move.path[1].x - move.path[0].x) === 2;
        checkersSimulateMove(s.grid, move, side, false);
        const pieceAfter = s.grid[move.toY][move.toX];
        s.custom.noProgressMoves = (isCapture || pieceAfter !== pieceBefore) ? 0 : (s.custom.noProgressMoves + 1);
      }
      s.custom.lastMovedSide = side;
    },
    getWinners(s) {
      const isBt = s.variant === 'breakthrough' || s.variant === 'breakthrough_misere';
      const isGiveaway = s.variant === 'giveaway' || s.variant === 'breakthrough_misere';
      const mandatory = s.variant !== 'casual';
      let redPieces = 0, blackPieces = 0, redMat = 0, blackMat = 0;
      let redHome = false, blackHome = false;
      for (let x = 0; x < s.width; x++) {
        for (let y = 0; y < s.height; y++) {
          const v = s.grid[y][x];
          if (v === 'R') { redPieces++; redMat++; if (y === 0) redHome = true; }
          else if (v === 'RK') { redPieces++; redMat += 2; }
          else if (v === 'B') { blackPieces++; blackMat++; if (y === s.height - 1) blackHome = true; }
          else if (v === 'BK') { blackPieces++; blackMat += 2; }
        }
      }
      if (isBt) {
        if (redHome || blackPieces === 0) return isGiveaway ? [1] : [0];
        if (blackHome || redPieces === 0) return isGiveaway ? [0] : [1];
      } else {
        if (blackPieces === 0) return isGiveaway ? [1] : [0];
        if (redPieces === 0) return isGiveaway ? [0] : [1];
      }
      if (s.custom.lastMovedSide === 'R') {
        if (!checkersHasValidMoves(s.grid, 'B', mandatory, isBt)) return isGiveaway ? [1] : [0];
      } else if (s.custom.lastMovedSide === 'B') {
        if (!checkersHasValidMoves(s.grid, 'R', mandatory, isBt)) return isGiveaway ? [0] : [1];
      }
      if (s.custom.noProgressMoves >= 80) {
        if (redMat > blackMat) return isGiveaway ? [1] : [0];
        if (blackMat > redMat) return isGiveaway ? [0] : [1];
        return [0, 1];
      }
      return [];
    },
    selectAiMove(s, playerIndex, isSmart) {
      if (isSmart) {
        const mv = checkersGetSmartAiMove(s, playerIndex);
        return mv ? { type: 'piece', ...mv } : null;
      }
      const side = playerIndex === 0 ? 'R' : 'B';
      const isBt = s.variant === 'breakthrough' || s.variant === 'breakthrough_misere';
      const valid = checkersGetValidMoves(s.grid, side, s.variant !== 'casual', isBt);
      return valid.length > 0 ? { type: 'piece', ...valid[randInt(valid.length)] } : null;
    }
  },
  render(session, ctx) {
    const wrapper = document.createElement('div');
    wrapper.className = 'checkers-wrapper';

    const isBreakthrough = session.variant === 'breakthrough' || session.variant === 'breakthrough_misere';
    const hint = document.createElement('div');
    hint.className = 'checkers-hint';
    const canPlay = session.status === 'InProgress' && !session.isAiTurn && !ctx.isSpectator && ctx.replayIndex === null;
    if (!canPlay) {
      hint.textContent = session.lastMoveText || (isBreakthrough ? 'Breakthrough' : 'Checkers');
    } else if (ctx.selectedChecker) {
      hint.textContent = isBreakthrough
        ? `Pawn (${ctx.selectedChecker.x}, ${ctx.selectedChecker.y}) selected — tap forward square`
        : `Piece (${ctx.selectedChecker.x}, ${ctx.selectedChecker.y}) selected — tap destination square`;
    } else {
      hint.textContent = isBreakthrough
        ? 'Tap one of your pawns, then tap 1 square forward or diagonally forward'
        : (session.variant === 'casual'
          ? 'Tap one of your pieces, then tap destination (captures optional)'
          : 'Tap one of your pieces, then tap destination (captures mandatory)');
    }
    wrapper.appendChild(hint);

    const grid = document.createElement('div');
    grid.className = 'checkers-grid' + (isBreakthrough ? ' breakthrough-variant' : '');
    grid.style.gridTemplateColumns = `repeat(${session.width}, 1fr)`;

    for (let y = 0; y < session.height; y++) {
      for (let x = 0; x < session.width; x++) {
        const val = (session.grid[y] && session.grid[y][x]) ? session.grid[y][x] : ' ';
        const isDark = (x + y) % 2 === 1;
        const isSelected = ctx.selectedChecker && ctx.selectedChecker.x === x && ctx.selectedChecker.y === y;
        const isLastMove = session.lastMoveX === x && session.lastMoveY === y;

        const cell = document.createElement('button');
        cell.type = 'button';
        cell.className = 'checkers-cell ' + (isDark ? 'dark-square' : 'light-square') +
          (isSelected ? ' selected' : '') +
          (isLastMove ? ' last-move' : '');
        cell.setAttribute('aria-label', `Row ${y + 1}, Column ${x + 1}`);

        if (val === 'R' || val === 'RK' || val === 'B' || val === 'BK' || val === 'W') {
          const piece = document.createElement('span');
          const isRed = val === 'R' || val === 'RK' || val === 'W';
          const isKing = val === 'RK' || val === 'BK';
          piece.className = (isRed ? 'checkers-piece-r' : 'checkers-piece-b') + (isKing ? ' checkers-king' : '');
          if (isKing) {
            piece.textContent = '👑';
          }
          cell.appendChild(piece);
        }

        const squarePlayable = isBreakthrough ? canPlay : (canPlay && isDark);
        if (squarePlayable) {
          cell.addEventListener('click', () => {
            if (isOwnCheckerPiece(val, session.currentTurnIndex)) {
              if (ctx.selectedChecker && ctx.selectedChecker.x === x && ctx.selectedChecker.y === y) {
                ctx.selectedChecker = null;
              } else {
                ctx.selectedChecker = { x, y };
              }
              ctx.playSound('tap');
              ctx.renderBoard(session);
            } else if (ctx.selectedChecker && (isBreakthrough || val === '' || val === ' ')) {
              const fromX = ctx.selectedChecker.x;
              const fromY = ctx.selectedChecker.y;
              ctx.selectedChecker = null;
              ctx.submitPieceMove(fromX, fromY, x, y);
            }
          });
        } else {
          cell.disabled = true;
        }

        grid.appendChild(cell);
      }
    }

    wrapper.appendChild(grid);
    ctx.boardContainer.appendChild(wrapper);
  }
};
