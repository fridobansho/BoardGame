namespace BoardGame.Library.Implementations.Search
{
    using System;
    using System.Collections.Generic;
    using Enumerations;

    /// <summary>
    /// Reusable depth-limited Alpha-Beta / Negamax search helper for deterministic two-player games.
    /// </summary>
    public static class AlphaBetaSearcher
    {
        public const int WinScore = 100_000;

        /// <summary>
        /// Parses a string stance name into <see cref="AiStance"/>.
        /// </summary>
        public static AiStance ParseStance(string stance)
        {
            if (string.IsNullOrWhiteSpace(stance)) return AiStance.Neutral;
            return stance.Trim().ToLowerInvariant() switch
            {
                "aggressive" or "offense" or "attack" => AiStance.Aggressive,
                "passive" or "defensive" or "defense" => AiStance.Passive,
                "counter" or "counterdraw" or "counter-draw" or "draw" or "stalemate" => AiStance.CounterDraw,
                _ => AiStance.Neutral
            };
        }

        /// <summary>
        /// Converts <see cref="AiStance"/> to its canonical lowercase wire string.
        /// </summary>
        public static string FormatStance(AiStance stance) => stance switch
        {
            AiStance.Aggressive => "aggressive",
            AiStance.Passive => "passive",
            AiStance.CounterDraw => "counter",
            _ => "neutral"
        };

        /// <summary>
        /// Computes a stance-aware draw terminal score.
        /// In <see cref="AiStance.CounterDraw"/>, a draw is slightly preferred over uncertain positions.
        /// In <see cref="AiStance.Aggressive"/>, a draw is mildly penalized to favor winning lines.
        /// </summary>
        public static int GetDrawScore(AiStance stance) => stance switch
        {
            AiStance.CounterDraw => 250,
            AiStance.Passive => 50,
            AiStance.Aggressive => -150,
            _ => 0
        };

        /// <summary>
        /// Scales offensive and defensive heuristic components according to <paramref name="stance"/>.
        /// </summary>
        public static int CombineStanceHeuristic(int myAdvantage, int oppThreat, AiStance stance)
        {
            return stance switch
            {
                AiStance.Aggressive => (myAdvantage * 3) / 2 - oppThreat,
                AiStance.Passive => myAdvantage - (oppThreat * 3) / 2,
                AiStance.CounterDraw => (myAdvantage / 2) - (oppThreat * 2),
                _ => myAdvantage - oppThreat
            };
        }

        /// <summary>
        /// Runs depth-limited alpha-beta negamax over an arbitrary mutable state <typeparamref name="TState"/>.
        /// </summary>
        public static (TMove BestMove, int Score) FindBestMove<TState, TMove>(
            TState state,
            int maxDepth,
            AiStance stance,
            Func<TState, int, IReadOnlyList<TMove>> getMoves,
            Func<TState, TMove, int, object> applyMove,
            Action<TState, TMove, object> undoMove,
            Func<TState, int, int?> evaluateTerminal,
            Func<TState, int, int> evaluateHeuristic)
            => FindBestMove(state, maxDepth, stance, getMoves, applyMove, undoMove, evaluateTerminal, evaluateHeuristic, allowPass: false);

        /// <summary>
        /// Runs depth-limited alpha-beta negamax with optional forced-pass handling when a side has no moves but the position is not terminal.
        /// </summary>
        public static (TMove BestMove, int Score) FindBestMove<TState, TMove>(
            TState state,
            int maxDepth,
            AiStance stance,
            Func<TState, int, IReadOnlyList<TMove>> getMoves,
            Func<TState, TMove, int, object> applyMove,
            Action<TState, TMove, object> undoMove,
            Func<TState, int, int?> evaluateTerminal,
            Func<TState, int, int> evaluateHeuristic,
            bool allowPass)
        {
            var moves = getMoves(state, 1);
            if (moves == null || moves.Count == 0)
            {
                return (default, 0);
            }

            TMove bestMove = moves[0];
            int bestScore = int.MinValue + 1;
            int alpha = int.MinValue + 1;
            int beta = int.MaxValue - 1;

            foreach (var move in moves)
            {
                var undo = applyMove(state, move, 1);
                int score = -Negamax(state, maxDepth - 1, 1, -beta, -alpha, -1, stance, getMoves, applyMove, undoMove, evaluateTerminal, evaluateHeuristic, allowPass, consecutivePasses: 0);
                undoMove(state, move, undo);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMove = move;
                }
                if (score > alpha)
                {
                    alpha = score;
                }
            }

            return (bestMove, bestScore);
        }

        private static int Negamax<TState, TMove>(
            TState state,
            int depth,
            int ply,
            int alpha,
            int beta,
            int sideToMove,
            AiStance stance,
            Func<TState, int, IReadOnlyList<TMove>> getMoves,
            Func<TState, TMove, int, object> applyMove,
            Action<TState, TMove, object> undoMove,
            Func<TState, int, int?> evaluateTerminal,
            Func<TState, int, int> evaluateHeuristic,
            bool allowPass,
            int consecutivePasses)
        {
            var terminal = evaluateTerminal(state, ply);
            if (terminal.HasValue)
            {
                return sideToMove * terminal.Value;
            }

            if (depth <= 0)
            {
                return sideToMove * evaluateHeuristic(state, ply);
            }

            var moves = getMoves(state, sideToMove);
            if (moves == null || moves.Count == 0)
            {
                if (allowPass && consecutivePasses < 1)
                {
                    return -Negamax(state, depth, ply + 1, -beta, -alpha, -sideToMove, stance, getMoves, applyMove, undoMove, evaluateTerminal, evaluateHeuristic, allowPass, consecutivePasses + 1);
                }
                return sideToMove * evaluateHeuristic(state, ply);
            }

            int best = int.MinValue + 1;
            foreach (var move in moves)
            {
                var undo = applyMove(state, move, sideToMove);
                int val = -Negamax(state, depth - 1, ply + 1, -beta, -alpha, -sideToMove, stance, getMoves, applyMove, undoMove, evaluateTerminal, evaluateHeuristic, allowPass, consecutivePasses: 0);
                undoMove(state, move, undo);

                if (val > best) best = val;
                if (val > alpha) alpha = val;
                if (alpha >= beta) break;
            }

            return best;
        }
    }
}
