// ============================================================================
// BoardGame Client-Side Offline Engine (Plugin-Driven Architecture)
// Mirrors BoardGame.Library + GameSession.cs + SessionManager.cs DTO contract
// ============================================================================

import { getGamePlugin, resolveGameId } from './game-registry.js';
import {
  checkBounds,
  cloneGrid,
  createBlankGrid,
  deepCloneCustomState,
  getUtcDateString,
  randInt
} from './games/shared.js';

// Safe storage abstraction (works in browser localStorage and Node.js tests)
const memoryStorage = new Map();
function readStorage(key) {
  try {
    if (typeof globalThis.localStorage !== 'undefined' && globalThis.localStorage) {
      return globalThis.localStorage.getItem(key);
    }
  } catch (_) { }
  return memoryStorage.has(key) ? memoryStorage.get(key) : null;
}
function writeStorage(key, value) {
  try {
    if (typeof globalThis.localStorage !== 'undefined' && globalThis.localStorage) {
      globalThis.localStorage.setItem(key, value);
      return;
    }
  } catch (_) { }
  memoryStorage.set(key, value);
}

function generateId(prefix = 'offline') {
  try {
    if (typeof globalThis.crypto !== 'undefined' && typeof globalThis.crypto.randomUUID === 'function') {
      return `${prefix}-${globalThis.crypto.randomUUID().replace(/-/g, '')}`;
    }
  } catch (_) { }
  const rnd = Math.random().toString(36).slice(2) + Date.now().toString(36);
  return `${prefix}-${rnd}`;
}

function generateRoomCode() {
  const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  let out = '';
  for (let i = 0; i < 4; i++) {
    out += chars[Math.floor(Math.random() * chars.length)];
  }
  return out;
}

function formatTimeAgo(isoDate) {
  if (!isoDate) return 'just now';
  const t = Date.parse(isoDate);
  if (Number.isNaN(t)) return 'recently';
  const sec = Math.max(0, Math.floor((Date.now() - t) / 1000));
  if (sec < 60) return 'just now';
  const min = Math.floor(sec / 60);
  if (min < 60) return `${min}m ago`;
  const hrs = Math.floor(min / 60);
  if (hrs < 24) return `${hrs}h ago`;
  return `${Math.floor(hrs / 24)}d ago`;
}

export function normalizeGameConfig(req = {}) {
  const rawKey = (req.gameType ? String(req.gameType) : 'connect4').trim().toLowerCase();
  let normVariant = (req.variant ? String(req.variant) : 'standard').trim().toLowerCase();
  let customWidth = req.customWidth != null ? Number(req.customWidth) : null;
  let customHeight = req.customHeight != null ? Number(req.customHeight) : null;

  const gameType = resolveGameId(rawKey) || 'tictactoe';
  const plugin = getGamePlugin(gameType);

  if (typeof plugin.engine.resolveAlias === 'function') {
    const resolved = plugin.engine.resolveAlias({ rawKey, variant: normVariant, customWidth, customHeight });
    normVariant = resolved.variant;
    customWidth = resolved.customWidth;
    customHeight = resolved.customHeight;
  }

  let mode = (req.mode ? String(req.mode) : 'pass-and-play').trim().toLowerCase();
  if (plugin.meta.supportsSolo && !plugin.meta.supportsHeadToHead) {
    if (mode !== 'daily' && mode !== 'solo') mode = 'solo';
  } else if (mode === 'room') {
    mode = 'pass-and-play';
  }

  const aiDifficulty = (req.aiDifficulty ? String(req.aiDifficulty) : 'smart').trim().toLowerCase();
  const rawStance = (req.aiStance ? String(req.aiStance) : 'neutral').trim().toLowerCase();
  const aiStance = ['neutral', 'aggressive', 'passive', 'counter'].includes(rawStance) ? rawStance : 'neutral';
  const hintsEnabled = req.hintsEnabled !== false;
  const cfg = plugin.engine.normalizeConfig({
    variant: normVariant,
    customWidth,
    customHeight,
    mode,
    aiDifficulty
  });

  return {
    gameType: plugin.meta.id,
    mode,
    aiDifficulty,
    aiStance,
    hintsEnabled,
    variant: cfg.variant,
    width: cfg.width,
    height: cfg.height
  };
}

function initializeGameBoard(s) {
  s.grid = createBlankGrid(s.width, s.height, ' ');
  s.p1GamePoints = 0;
  s.p2GamePoints = 0;
  s.custom = {};
  s.customState = null;
  const plugin = getGamePlugin(s.gameType);
  if (typeof plugin.engine.initializeBoard === 'function') {
    plugin.engine.initializeBoard(s);
  }
}

function getInvalidMoveMessage(gameType, variant) {
  const plugin = getGamePlugin(gameType);
  if (typeof plugin.engine.getInvalidMoveMessage === 'function') {
    return plugin.engine.getInvalidMoveMessage(variant);
  }
  return 'Invalid move.';
}

// ============================================================================
// OfflineSessionManager
// ============================================================================

const STORAGE_SESSIONS_KEY = 'bg_offline_sessions';
const STORAGE_LEADERBOARD_KEY = 'bg_offline_leaderboard';

export class OfflineSessionManager {
  constructor() {
    this.sessions = new Map();
    this.leaderboard = [];
    this._loadFromStorage();
  }

  _loadFromStorage() {
    try {
      const rawSess = readStorage(STORAGE_SESSIONS_KEY);
      if (rawSess) {
        const parsed = JSON.parse(rawSess);
        if (parsed && typeof parsed === 'object') {
          for (const [id, sess] of Object.entries(parsed)) {
            if (sess && sess.id) this.sessions.set(id, sess);
          }
        }
      }
    } catch (_) { }

    try {
      const rawLb = readStorage(STORAGE_LEADERBOARD_KEY);
      if (rawLb) {
        const parsed = JSON.parse(rawLb);
        if (Array.isArray(parsed)) this.leaderboard = parsed;
      }
    } catch (_) { }
  }

  _saveSessions() {
    try {
      const entries = Array.from(this.sessions.entries()).slice(-10);
      const obj = Object.fromEntries(entries);
      writeStorage(STORAGE_SESSIONS_KEY, JSON.stringify(obj));
    } catch (_) { }
  }

  _saveLeaderboard() {
    try {
      writeStorage(STORAGE_LEADERBOARD_KEY, JSON.stringify(this.leaderboard.slice(-200)));
    } catch (_) { }
  }

  createSession(req = {}) {
    const cfg = normalizeGameConfig(req);
    const p1Name = (req.player1Name && String(req.player1Name).trim()) || 'Player 1';
    const rawP2 = (req.player2Name && String(req.player2Name).trim()) || '';
    const p2Name = rawP2 || (
      cfg.mode === 'vs-ai' ? (cfg.aiDifficulty === 'smart' ? 'AI (Smart)' : 'AI (Easy)') :
      cfg.mode === 'ai-vs-ai' ? 'AI Bot 2' :
      cfg.mode === 'daily' ? 'Daily Challenge' :
      cfg.mode === 'solo' ? 'Solo' : 'Player 2'
    );
    const timerSeconds = (Number(req.timerSeconds) > 0) ? Number(req.timerSeconds) : 0;

    const s = {
      id: generateId('offline'),
      roomCode: generateRoomCode(),
      gameType: cfg.gameType,
      mode: cfg.mode,
      aiDifficulty: cfg.aiDifficulty,
      aiStance: cfg.aiStance,
      hintsEnabled: cfg.hintsEnabled,
      hintsUsed: false,
      hintCount: 0,
      variant: cfg.variant,
      width: cfg.width,
      height: cfg.height,
      player1Name: cfg.mode === 'ai-vs-ai' ? `${p1Name} (Bot 1)` : p1Name,
      player2Name: cfg.mode === 'ai-vs-ai' ? 'AI Bot 2' : p2Name,
      player1Token: generateId('tok1'),
      player2Token: generateId('tok2'),
      currentTurnIndex: 0,
      status: 'InProgress',
      winner: null,
      lastMoveText: null,
      lastMoveX: null,
      lastMoveY: null,
      moveCount: 0,
      player1Score: 0,
      player2Score: 0,
      drawScore: 0,
      gameNumber: 1,
      startingPlayerIndex: 0,
      timerSeconds,
      turnExpiresAt: null,
      createdAt: new Date().toISOString(),
      updatedAt: new Date().toISOString(),
      grid: [],
      p1GamePoints: 0,
      p2GamePoints: 0,
      custom: {},
      moveHistory: [],
      undoStack: [],
      isOffline: true
    };

    initializeGameBoard(s);
    s.moveHistory.push({
      moveNumber: 0,
      playerName: 'Game Start',
      x: null,
      y: null,
      grid: cloneGrid(s.grid),
      lastMoveText: 'Game started'
    });
    this._resetTurnTimer(s);
    this.sessions.set(s.id, s);
    this._saveSessions();

    return {
      session: this.toDto(s),
      playerToken: s.player1Token
    };
  }

  getSession(id) {
    const s = this.sessions.get(id);
    if (!s) return null;
    if (this._checkTimerExpiredInternal(s)) {
      this._onSessionFinished(s);
      this._saveSessions();
    }
    return this.toDto(s);
  }

  checkTimerExpired(id) {
    const s = this.sessions.get(id);
    if (!s) return null;
    if (this._checkTimerExpiredInternal(s)) {
      this._onSessionFinished(s);
      this._saveSessions();
    }
    return this.toDto(s);
  }

  _resetTurnTimer(s) {
    if (s.timerSeconds > 0 && s.status === 'InProgress') {
      s.turnExpiresAt = Date.now() + s.timerSeconds * 1000;
    } else {
      s.turnExpiresAt = null;
    }
  }

  _checkTimerExpiredInternal(s) {
    if (s.timerSeconds > 0 && s.status === 'InProgress' && s.turnExpiresAt && Date.now() > s.turnExpiresAt) {
      const timedOutName = s.currentTurnIndex === 0 ? s.player1Name : s.player2Name;
      const otherIdx = 1 - s.currentTurnIndex;
      const otherName = otherIdx === 0 ? s.player1Name : s.player2Name;
      s.status = 'Finished';
      s.winner = otherName;
      s.lastMoveText = `${timedOutName} ran out of time! ${otherName} wins.`;
      if (otherIdx === 0) s.player1Score++;
      else s.player2Score++;
      s.turnExpiresAt = null;
      s.updatedAt = new Date().toISOString();
      return true;
    }
    return false;
  }

  _saveSnapshot(s) {
    s.undoStack.push({
      grid: cloneGrid(s.grid),
      currentTurnIndex: s.currentTurnIndex,
      moveCount: s.moveCount,
      status: s.status,
      winner: s.winner,
      lastMoveText: s.lastMoveText,
      lastMoveX: s.lastMoveX,
      lastMoveY: s.lastMoveY,
      p1GamePoints: s.p1GamePoints,
      p2GamePoints: s.p2GamePoints,
      custom: deepCloneCustomState(s.custom),
      customState: s.customState ? deepCloneCustomState(s.customState) : null,
      player1Score: s.player1Score,
      player2Score: s.player2Score,
      drawScore: s.drawScore
    });
  }

  _restoreSnapshot(s, snap) {
    s.grid = cloneGrid(snap.grid);
    s.currentTurnIndex = snap.currentTurnIndex;
    s.moveCount = snap.moveCount;
    s.status = snap.status;
    s.winner = snap.winner;
    s.lastMoveText = snap.lastMoveText;
    s.lastMoveX = snap.lastMoveX;
    s.lastMoveY = snap.lastMoveY;
    s.p1GamePoints = snap.p1GamePoints;
    s.p2GamePoints = snap.p2GamePoints;
    s.custom = deepCloneCustomState(snap.custom);
    s.customState = snap.customState ? deepCloneCustomState(snap.customState) : null;
    s.player1Score = snap.player1Score;
    s.player2Score = snap.player2Score;
    s.drawScore = snap.drawScore;
  }

  makeMove(id, req = {}) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };

    if (this._checkTimerExpiredInternal(s)) {
      this._onSessionFinished(s);
      this._saveSessions();
    }

    if (s.status !== 'InProgress') {
      return { success: false, error: 'Game is already over.', session: this.toDto(s) };
    }
    if (s.mode === 'vs-ai' && s.currentTurnIndex === 1) {
      return { success: false, error: "It is the AI's turn.", session: this.toDto(s) };
    }
    if (s.mode === 'ai-vs-ai') {
      return { success: false, error: 'AI vs AI exhibition is running automatically.', session: this.toDto(s) };
    }

    const res = this._validateAndPrepareMove(s, s.currentTurnIndex, req);
    if (!res.valid) {
      return { success: false, error: res.error, session: this.toDto(s) };
    }

    if (res.immediateDone) {
      s.updatedAt = new Date().toISOString();
      this._saveSessions();
      return { success: true, session: this.toDto(s) };
    }

    this._saveSnapshot(s);
    this._applyPreparedMove(s, s.currentTurnIndex, res.move);
    s.moveCount++;
    const plugin = getGamePlugin(s.gameType);
    if (typeof plugin.engine.getPostMoveInfo === 'function') {
      const post = plugin.engine.getPostMoveInfo(s, s.currentTurnIndex);
      s.lastMoveText = post.moveText ?? res.moveText;
      s.lastMoveX = post.x !== undefined ? post.x : (res.isWordPass ? null : res.actualX);
      s.lastMoveY = post.y !== undefined ? post.y : (res.isWordPass ? null : res.actualY);
    } else {
      s.lastMoveText = res.moveText;
      s.lastMoveX = res.isWordPass ? null : res.actualX;
      s.lastMoveY = res.isWordPass ? null : res.actualY;
    }

    s.moveHistory.push({
      moveNumber: s.moveCount,
      playerName: s.currentTurnIndex === 0 ? s.player1Name : s.player2Name,
      x: s.lastMoveX,
      y: s.lastMoveY,
      grid: cloneGrid(s.grid),
      lastMoveText: s.lastMoveText
    });

    this._checkGameState(s);
    this._advanceTurn(s, true);

    if (s.status === 'InProgress' && s.mode === 'vs-ai' && s.currentTurnIndex === 1) {
      let guard = 0;
      while (s.status === 'InProgress' && s.currentTurnIndex === 1 && guard++ < 20) {
        this._executeAiMove(s, 1);
      }
    }

    s.updatedAt = new Date().toISOString();
    if (s.status === 'Finished' && s.winner) {
      this._onSessionFinished(s);
    }
    this._saveSessions();
    return { success: true, session: this.toDto(s) };
  }

  stepAiMove(id) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };
    if (s.mode !== 'ai-vs-ai') return { success: false, error: 'AI step is only available in AI vs AI mode.', session: this.toDto(s) };
    if (s.status !== 'InProgress') return { success: false, error: 'Game is already over.', session: this.toDto(s) };

    this._executeAiMove(s, s.currentTurnIndex);
    s.updatedAt = new Date().toISOString();
    if (s.status === 'Finished' && s.winner) {
      this._onSessionFinished(s);
    }
    this._saveSessions();
    return { success: true, session: this.toDto(s) };
  }

  undo(id) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };
    const plugin = getGamePlugin(s.gameType);
    if (plugin.meta.supportsUndo === false) {
      return { success: false, error: `Undo is not allowed in ${plugin.meta.shortName || plugin.meta.name}.`, session: this.toDto(s) };
    }
    if (!['pass-and-play', 'vs-ai', 'daily', 'solo'].includes(s.mode)) {
      return { success: false, error: 'Undo is only supported in Pass & Play, vs AI, and Solo/Daily modes.', session: this.toDto(s) };
    }
    if (s.undoStack.length === 0) {
      return { success: false, error: 'No moves to undo.', session: this.toDto(s) };
    }

    if (s.mode === 'vs-ai') {
      let target = null;
      let poppedCount = 0;
      while (s.undoStack.length > 0) {
        const candidate = s.undoStack.pop();
        poppedCount++;
        if (candidate.currentTurnIndex === 0) {
          target = candidate;
          break;
        }
      }
      if (!target) {
        return { success: false, error: 'No moves to undo.', session: this.toDto(s) };
      }
      while (poppedCount > 0 && s.moveHistory.length > 1) {
        s.moveHistory.pop();
        poppedCount--;
      }
      this._restoreSnapshot(s, target);
    } else {
      const snap = s.undoStack.pop();
      if (s.moveHistory.length > 1) s.moveHistory.pop();
      this._restoreSnapshot(s, snap);
    }

    s.updatedAt = new Date().toISOString();
    this._saveSessions();
    return { success: true, session: this.toDto(s) };
  }

  reset(id, isRematch = false) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };
    this._resetInternal(s, isRematch);
    this._saveSessions();
    return { success: true, session: this.toDto(s) };
  }

  resetSeries(id) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };
    s.player1Score = 0;
    s.player2Score = 0;
    s.drawScore = 0;
    s.gameNumber = 1;
    s.startingPlayerIndex = 0;
    this._resetInternal(s, false);
    this._saveSessions();
    return { success: true, session: this.toDto(s) };
  }

  getHint(id, _playerToken, stanceOverride = null) {
    const s = this.sessions.get(id);
    if (!s) return { success: false, error: 'Session not found' };
    if (s.hintsEnabled === false) return { success: false, error: 'Hints are disabled for this game.', session: this.toDto(s) };
    if (s.status !== 'InProgress') return { success: false, error: 'Game is already over.', session: this.toDto(s) };
    if (s.mode === 'ai-vs-ai' || (s.mode === 'vs-ai' && s.currentTurnIndex === 1)) {
      return { success: false, error: 'Wait for your turn before requesting a hint.', session: this.toDto(s) };
    }

    const stance = (stanceOverride && ['neutral', 'aggressive', 'passive', 'counter'].includes(String(stanceOverride).toLowerCase()))
      ? String(stanceOverride).toLowerCase()
      : (s.aiStance || 'neutral');
    const plugin = getGamePlugin(s.gameType);
    const pIdx = s.currentTurnIndex;
    let hint = null;

    if (typeof plugin.engine.getHint === 'function') {
      hint = plugin.engine.getHint(s, pIdx, stance);
    }
    if (!hint) {
      const mv = typeof plugin.engine.selectAiMove === 'function'
        ? plugin.engine.selectAiMove(s, pIdx, true, stance)
        : this._selectAiMove(s, pIdx, stance);
      if (mv) {
        const hintType = stance === 'counter' ? 'counter' : 'best';
        const label = stance === 'aggressive' ? 'Aggressive best move'
          : stance === 'passive' ? 'Defensive move'
          : stance === 'counter' ? 'Counter / draw-seeking move'
          : 'Best next move';
        if (mv.type === 'piece') {
          hint = {
            x: mv.fromX, y: mv.fromY, toX: mv.toX, toY: mv.toY,
            hintType,
            reason: `${label}: move (${mv.fromX}, ${mv.fromY}) → (${mv.toX}, ${mv.toY}).`,
            stance
          };
        } else if (mv.type === 'word') {
          hint = {
            x: mv.placements?.[0]?.x ?? null,
            y: mv.placements?.[0]?.y ?? null,
            placements: mv.placements ?? null,
            isPass: Boolean(mv.isPass),
            hintType,
            reason: mv.isPass ? 'Pass your turn.' : `${label}: play ${mv.placements?.length || 0} tile(s).`,
            stance
          };
        } else if (mv.x !== undefined && mv.y !== undefined) {
          const dispY = typeof plugin.engine.resolveDisplayY === 'function'
            ? plugin.engine.resolveDisplayY(s, mv.x, mv.y)
            : mv.y;
          hint = {
            x: mv.x, y: dispY,
            hintType,
            reason: `${label}: play at (${mv.x}, ${dispY}).`,
            stance
          };
        }
      }
    }

    if (!hint) return { success: false, error: 'No hint available for the current board state.', session: this.toDto(s) };

    s.hintsUsed = true;
    s.hintCount = (s.hintCount || 0) + 1;
    s.updatedAt = new Date().toISOString();
    this._saveSessions();
    return { success: true, hint, session: this.toDto(s) };
  }

  _resetInternal(s, isRematch) {
    const plugin = getGamePlugin(s.gameType);
    initializeGameBoard(s);
    if (isRematch) {
      s.gameNumber++;
      s.startingPlayerIndex = (s.mode === 'daily' || s.mode === 'solo') ? 0 : (s.gameNumber - 1) % 2;
    } else if (plugin.meta.incrementGameNumberOnDailyReset && s.mode === 'daily' && (s.moveCount > 0 || s.status !== 'InProgress')) {
      s.gameNumber++;
      s.startingPlayerIndex = 0;
    }
    s.currentTurnIndex = s.startingPlayerIndex;
    s.moveCount = 0;
    s.winner = null;
    s.lastMoveText = null;
    s.lastMoveX = null;
    s.lastMoveY = null;
    s.hintsUsed = false;
    s.hintCount = 0;
    s.gameStartedAt = new Date().toISOString();
    s.undoStack = [];
    s.moveHistory = [{
      moveNumber: 0,
      playerName: 'Game Start',
      x: null,
      y: null,
      grid: cloneGrid(s.grid),
      lastMoveText: 'Game started'
    }];
    s.status = 'InProgress';
    this._resetTurnTimer(s);

    if (s.mode === 'vs-ai' && s.currentTurnIndex === 1) {
      let guard = 0;
      while (s.status === 'InProgress' && s.currentTurnIndex === 1 && guard++ < 20) {
        this._executeAiMove(s, 1);
      }
      s.undoStack = [];
    }
    s.updatedAt = new Date().toISOString();
  }

  _validateAndPrepareMove(s, playerIndex, req) {
    const plugin = getGamePlugin(s.gameType);
    const playerName = playerIndex === 0 ? s.player1Name : s.player2Name;
    const x = Number(req.x ?? 0);
    const y = Number(req.y ?? 0);
    const toX = req.toX !== undefined && req.toX !== null ? Number(req.toX) : null;
    const toY = req.toY !== undefined && req.toY !== null ? Number(req.toY) : null;
    const placements = Array.isArray(req.placements) ? req.placements : null;
    const isPass = Boolean(req.isPass);
    const digit = req.digit !== undefined && req.digit !== null ? Number(req.digit) : null;

    if (typeof plugin.engine.validateSpecialMove === 'function') {
      const hasSpecialInput = toX !== null || toY !== null || isPass || (placements && placements.length > 0) || digit !== null;
      if (hasSpecialInput || typeof plugin.engine.isValidLoc !== 'function') {
        const specialRes = plugin.engine.validateSpecialMove(s, playerIndex, req, playerName);
        if (specialRes) return specialRes;
      }
    }

    if (toX !== null || toY !== null) {
      return { valid: false, error: 'Two-square piece moves are only valid in Checkers / Breakthrough.' };
    }
    if (isPass) {
      return { valid: false, error: 'Passing is only supported in Scrabble.' };
    }
    if (placements && placements.length > 0) {
      return { valid: false, error: 'Tile placements are only valid in Scrabble and Wordle.' };
    }
    if (digit !== null) {
      return { valid: false, error: 'Digit moves are only supported in Sudoku and Minesweeper.' };
    }

    if (!checkBounds(s.grid, x, y)) {
      return { valid: false, error: getInvalidMoveMessage(s.gameType, s.variant) };
    }

    const locCheck = typeof plugin.engine.isValidLoc === 'function'
      ? plugin.engine.isValidLoc(s, x, y, playerIndex)
      : { valid: false };

    if (!locCheck.valid) {
      return { valid: false, error: getInvalidMoveMessage(s.gameType, s.variant) };
    }

    const actualY = locCheck.actualY ?? y;
    return {
      valid: true,
      move: { type: 'loc', x, y },
      actualX: x,
      actualY,
      moveText: `${playerName} played at (${x}, ${actualY})`
    };
  }

  _applyPreparedMove(s, playerIndex, move) {
    const plugin = getGamePlugin(s.gameType);
    plugin.engine.applyPreparedMove(s, playerIndex, move);
  }

  _getWinners(s) {
    const plugin = getGamePlugin(s.gameType);
    return plugin.engine.getWinners(s);
  }

  _checkGameState(s) {
    const plugin = getGamePlugin(s.gameType);
    if (typeof plugin.engine.checkPreWinTerminal === 'function') {
      const pre = plugin.engine.checkPreWinTerminal(s);
      if (pre && pre.isDraw) {
        s.winner = null;
        s.status = 'Draw';
        if (pre.message) s.lastMoveText = pre.message;
        s.drawScore++;
        s.turnExpiresAt = null;
        return;
      }
    }

    const winners = this._getWinners(s);
    if (winners.length === 1 && (s.mode === 'daily' || s.mode === 'solo')) {
      s.winner = s.player1Name;
      s.status = 'Finished';
      s.player1Score++;
      s.turnExpiresAt = null;
      return;
    }

    if (winners.length === 1) {
      const winnerIdx = winners[0];
      s.winner = winnerIdx === 0 ? s.player1Name : s.player2Name;
      s.status = 'Finished';
      if (winnerIdx === 0) s.player1Score++;
      else s.player2Score++;
      s.turnExpiresAt = null;
      return;
    }

    if (winners.length > 1) {
      s.winner = null;
      s.status = 'Draw';
      s.drawScore++;
      s.turnExpiresAt = null;
    }
  }

  _advanceTurn(s, allowSinglePlayerKeepTurn) {
    if (s.status !== 'InProgress') {
      s.turnExpiresAt = null;
      return;
    }
    let keepTurn = allowSinglePlayerKeepTurn && (s.mode === 'daily' || s.mode === 'solo');
    const plugin = getGamePlugin(s.gameType);
    if (!keepTurn && typeof plugin.engine.shouldKeepTurn === 'function') {
      const res = plugin.engine.shouldKeepTurn(s);
      if (res && res.keepTurn) {
        keepTurn = true;
        if (res.message) {
          s.lastMoveText = `${s.lastMoveText} (${res.message})`;
        }
      }
    }

    if (!keepTurn) {
      s.currentTurnIndex = 1 - s.currentTurnIndex;
    }
    this._resetTurnTimer(s);
  }

  _selectAiMove(s, playerIndex, stanceOverride = null) {
    const isSmart = s.aiDifficulty === 'smart';
    const stance = stanceOverride || s.aiStance || 'neutral';
    const plugin = getGamePlugin(s.gameType);
    if (typeof plugin.engine.selectAiMove === 'function') {
      const customMove = plugin.engine.selectAiMove(s, playerIndex, isSmart, stance);
      if (customMove) return customMove;
    }

    const validLocs = [];
    const nonOrigin = [];
    for (let x = 0; x < s.width; x++) {
      for (let y = 0; y < s.height; y++) {
        const check = this._validateAndPrepareMove(s, playerIndex, { x, y });
        if (check.valid) {
          validLocs.push({ x, y });
          if (x !== 0 || y !== 0) nonOrigin.push({ x, y });
        }
      }
    }
    if (typeof plugin.engine.avoidOriginInRandom === 'function' && plugin.engine.avoidOriginInRandom(s) && nonOrigin.length > 0) {
      return { type: 'loc', ...nonOrigin[randInt(nonOrigin.length)] };
    }
    if (validLocs.length > 0) {
      return { type: 'loc', ...validLocs[randInt(validLocs.length)] };
    }
    return null;
  }

  _executeAiMove(s, playerIndex) {
    const aiMove = this._selectAiMove(s, playerIndex);
    if (!aiMove) return;

    const plugin = getGamePlugin(s.gameType);
    const aiName = playerIndex === 0 ? s.player1Name : s.player2Name;
    let aiX = null;
    let aiY = null;
    let moveText = `${aiName} moved`;

    if (aiMove.type === 'piece') {
      aiX = aiMove.toX;
      aiY = aiMove.toY;
      moveText = `${aiName} moved (${aiMove.fromX}, ${aiMove.fromY}) to (${aiMove.toX}, ${aiMove.toY})`;
    } else if (aiMove.type === 'word') {
      if (aiMove.isPass) {
        moveText = `${aiName} passed their turn`;
      } else {
        aiX = aiMove.placements.length > 0 ? aiMove.placements[0].x : null;
        aiY = aiMove.placements.length > 0 ? aiMove.placements[0].y : null;
        moveText = `${aiName} played ${aiMove.placements.length} tile(s)`;
      }
    } else {
      const resolvedY = typeof plugin.engine.resolveDisplayY === 'function'
        ? plugin.engine.resolveDisplayY(s, aiMove.x, aiMove.y)
        : aiMove.y;
      aiX = aiMove.x;
      aiY = resolvedY;
      moveText = `${aiName} played at (${aiMove.x}, ${resolvedY})`;
    }

    this._saveSnapshot(s);
    this._applyPreparedMove(s, playerIndex, aiMove);
    s.moveCount++;
    if (typeof plugin.engine.getPostMoveInfo === 'function') {
      const post = plugin.engine.getPostMoveInfo(s, playerIndex);
      s.lastMoveText = post.moveText ?? moveText;
      s.lastMoveX = post.x !== undefined ? post.x : aiX;
      s.lastMoveY = post.y !== undefined ? post.y : aiY;
    } else {
      s.lastMoveText = moveText;
      s.lastMoveX = aiX;
      s.lastMoveY = aiY;
    }
    s.moveHistory.push({
      moveNumber: s.moveCount,
      playerName: aiName,
      x: s.lastMoveX,
      y: s.lastMoveY,
      grid: cloneGrid(s.grid),
      lastMoveText: s.lastMoveText
    });

    this._checkGameState(s);
    this._advanceTurn(s, false);
  }

  _calculateWinnerScore(s) {
    const winnerIdx = s.winner === s.player1Name ? 0 : 1;
    const plugin = getGamePlugin(s.gameType);
    if (typeof plugin.engine.calculateWinnerScore === 'function') {
      return plugin.engine.calculateWinnerScore(s, winnerIdx);
    }
    if (plugin.meta.isScoredGame) {
      return winnerIdx === 0 ? s.p1GamePoints : s.p2GamePoints;
    }
    return Math.max(10, 200 - s.moveCount * 2);
  }

  _onSessionFinished(s) {
    if (s.status !== 'Finished' || !s.winner || s.hintsUsed) return;
    const playerName = s.winner;
    const puzzleDate = getUtcDateString();
    let entryKey = `${s.id}_g${s.gameNumber}`;

    const plugin = getGamePlugin(s.gameType);
    if (plugin.meta.dedupeDailyLeaderboard && s.mode === 'daily') {
      if (s.gameNumber > 1) return;
      entryKey = `daily_${s.gameType}_${puzzleDate}_${playerName.trim().toLowerCase()}`;
    }
    if (this.leaderboard.some(e => e.entryKey === entryKey)) return;

    const createdMs = Date.parse(s.gameStartedAt || s.createdAt) || Date.now();
    const durationSeconds = Math.max(1, Math.round((Date.now() - createdMs) / 1000));
    const score = this._calculateWinnerScore(s);

    this.leaderboard.push({
      entryKey,
      playerName,
      gameType: s.gameType,
      mode: s.mode,
      score,
      durationSeconds,
      moves: s.moveCount,
      puzzleDate,
      createdAt: new Date().toISOString()
    });
    this._saveLeaderboard();
  }

  getLeaderboard(gameType = 'all', mode = 'all', limit = 25) {
    const normGame = (gameType || 'all').trim().toLowerCase();
    const normMode = (mode || 'all').trim().toLowerCase();
    const filterGame = normGame !== 'all' && normGame !== '';
    const filterMode = normMode !== 'all' && normMode !== '';

    const filtered = this.leaderboard.filter(e =>
      (!filterGame || e.gameType === normGame) &&
      (!filterMode || e.mode === normMode)
    );

    const isPuzzleOrder = normMode === 'daily' || (filterGame && getGamePlugin(normGame).meta.supportsSolo && !getGamePlugin(normGame).meta.supportsHeadToHead);
    const sorted = [...filtered].sort((a, b) => {
      if (b.score !== a.score) return b.score - a.score;
      if (a.durationSeconds !== b.durationSeconds) return a.durationSeconds - b.durationSeconds;
      if (isPuzzleOrder) return a.moves - b.moves;
      return (b.createdAt || '').localeCompare(a.createdAt || '');
    });

    const entries = sorted.slice(0, Math.min(100, Math.max(1, limit))).map((e, idx) => ({
      rank: idx + 1,
      playerName: e.playerName,
      gameType: e.gameType,
      mode: e.mode,
      score: e.score,
      durationSeconds: e.durationSeconds,
      moves: e.moves,
      puzzleDate: e.puzzleDate,
      timeAgo: formatTimeAgo(e.createdAt)
    }));

    const byPlayer = new Map();
    for (const e of this.leaderboard) {
      if (filterGame && e.gameType !== normGame) continue;
      const cur = byPlayer.get(e.playerName) || {
        playerName: e.playerName,
        wins: 0,
        gamesPlayed: 0,
        bestScore: 0,
        totalScore: 0,
        fastestWinSeconds: e.durationSeconds
      };
      cur.wins += 1;
      cur.gamesPlayed += 1;
      if (e.score > cur.bestScore) cur.bestScore = e.score;
      cur.totalScore += e.score;
      if (e.durationSeconds < cur.fastestWinSeconds) cur.fastestWinSeconds = e.durationSeconds;
      byPlayer.set(e.playerName, cur);
    }

    const standings = Array.from(byPlayer.values())
      .sort((a, b) => {
        if (b.wins !== a.wins) return b.wins - a.wins;
        if (b.totalScore !== a.totalScore) return b.totalScore - a.totalScore;
        return a.fastestWinSeconds - b.fastestWinSeconds;
      })
      .slice(0, 15)
      .map((p, idx) => ({ rank: idx + 1, ...p }));

    return {
      entries,
      standings,
      dailyDate: getUtcDateString()
    };
  }

  toDto(s) {
    let timeRemaining = null;
    if (s.timerSeconds > 0 && s.status === 'InProgress' && s.turnExpiresAt) {
      timeRemaining = Math.max(0, Math.ceil((s.turnExpiresAt - Date.now()) / 1000));
    }

    const plugin = getGamePlugin(s.gameType);
    const viewState = typeof plugin.engine.getViewState === 'function'
      ? plugin.engine.getViewState(s)
      : {};

    const canUndo = plugin.meta.supportsUndo !== false &&
      ['pass-and-play', 'vs-ai', 'daily', 'solo'].includes(s.mode) &&
      s.undoStack.length > 0 &&
      s.status === 'InProgress';

    return {
      id: s.id,
      roomCode: s.roomCode,
      gameType: s.gameType,
      mode: s.mode,
      width: s.width,
      height: s.height,
      grid: cloneGrid(s.grid),
      status: s.status,
      currentTurnPlayer: s.currentTurnIndex === 0 ? s.player1Name : s.player2Name,
      currentTurnIndex: s.currentTurnIndex,
      winner: s.winner,
      lastMoveText: s.lastMoveText,
      moveCount: s.moveCount,
      player1Name: s.player1Name,
      player2Name: s.player2Name,
      isAiTurn: (s.mode === 'vs-ai' && s.currentTurnIndex === 1) || s.mode === 'ai-vs-ai',
      lastMoveX: s.lastMoveX,
      lastMoveY: s.lastMoveY,
      spectatorCount: 0,
      player1Score: s.player1Score,
      player2Score: s.player2Score,
      drawScore: s.drawScore,
      gameNumber: s.gameNumber,
      canUndo,
      timerSeconds: s.timerSeconds,
      turnTimeRemaining: timeRemaining,
      player1Predictions: 0,
      player2Predictions: 0,
      moveHistory: s.moveHistory.map(m => ({ ...m, grid: cloneGrid(m.grid) })),
      player1GamePoints: s.p1GamePoints,
      player2GamePoints: s.p2GamePoints,
      currentPlayerRack: viewState.currentPlayerRack ?? null,
      player1Rack: viewState.player1Rack ?? null,
      player2Rack: viewState.player2Rack ?? null,
      tileBagCount: viewState.tileBagCount ?? 0,
      bonusGrid: viewState.bonusGrid ?? null,
      extraState: viewState.extraState ?? null,
      customState: s.customState ? JSON.parse(JSON.stringify(s.customState)) : null,
      variant: s.variant,
      aiStance: s.aiStance || 'neutral',
      hintsEnabled: s.hintsEnabled !== false,
      hintsUsed: Boolean(s.hintsUsed),
      hintCount: s.hintCount || 0,
      isOffline: true
    };
  }
}

export const offlineEngine = new OfflineSessionManager();
