namespace BoardGame.Library.Implementations.Mancala
{
    using System;
    using System.Collections.Generic;
    using Enumerations;
    using Interfaces;
    using Search;

    public class SmartMancalaPlayer : IStanceAwarePlayer
    {
        public string Name { get; }
        public int PlayerIndex { get; set; } = 1;
        public AiStance Stance { get; set; } = AiStance.Neutral;
        internal bool IsMisere { get; set; } = false;
        internal MancalaLogic Logic { get; set; }
        internal int P1StoreOverride { get; set; } = -1;
        internal int P2StoreOverride { get; set; } = -1;

        public SmartMancalaPlayer(string name = "Mancala Bot (Smart)")
        {
            Name = name;
        }

        public ILocation GetMove(IBoard board)
        {
            int y = PlayerIndex == 0 ? 1 : 0;
            // Fast 14-slot representation: 0..5 = P1 pits (x=0..5, y=1), 6 = P1 store,
            // 7..12 = P2 pits (x=5..0, y=0), 13 = P2 store
            var state = new int[14];
            for (int x = 0; x < 6; x++)
            {
                state[x] = MancalaLogic.GetPitCount(board, x, 1);
                state[7 + (5 - x)] = MancalaLogic.GetPitCount(board, x, 0);
            }
            if (P1StoreOverride >= 0 && P2StoreOverride >= 0)
            {
                state[6] = P1StoreOverride;
                state[13] = P2StoreOverride;
            }
            else if (Logic != null)
            {
                var (p1Store, p2Store) = Logic.GetStoreCounts();
                state[6] = p1Store;
                state[13] = p2Store;
            }
            else
            {
                state[6] = MancalaLogic.GetPitCount(board, 6, 1);
                state[13] = MancalaLogic.GetPitCount(board, 6, 0);
            }

            int mySide = PlayerIndex == 0 ? 1 : -1;
            int bestPitX = -1;
            int bestScore = int.MinValue;
            for (int x = 0; x < 6; x++)
            {
                int idx = PlayerIndex == 0 ? x : (7 + (5 - x));
                if (state[idx] <= 0) continue;
                var next = (int[])state.Clone();
                bool extraTurn = SimulateMancala(next, x, PlayerIndex);
                // SearchMancala returns score from `side`'s perspective (Negamax), so negate when turn passes
                int score = extraTurn
                    ? SearchMancala(next, 4, 1, int.MinValue + 1, int.MaxValue - 1, mySide, IsMisere, Stance)
                    : -SearchMancala(next, 4, -1, int.MinValue + 1, int.MaxValue - 1, mySide, IsMisere, Stance);
                if (extraTurn && !IsMisere) score += 80;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestPitX = x;
                }
            }

            return bestPitX >= 0 ? new Location(bestPitX, y) : new Location(-1, -1);
        }

        private static int SearchMancala(int[] s, int depth, int side, int alpha, int beta, int mySide, bool isMisere, AiStance stance)
        {
            int p1Sum = 0, p2Sum = 0;
            for (int i = 0; i < 6; i++) { p1Sum += s[i]; p2Sum += s[7 + i]; }
            if (p1Sum == 0 || p2Sum == 0)
            {
                int p1Tot = s[6] + p1Sum, p2Tot = s[13] + p2Sum;
                int diff = mySide == 1 ? (p1Tot - p2Tot) : (p2Tot - p1Tot);
                if (isMisere) diff = -diff;
                if (diff > 0) return side * (AlphaBetaSearcher.WinScore + diff);
                if (diff < 0) return side * (-AlphaBetaSearcher.WinScore + diff);
                return side * AlphaBetaSearcher.GetDrawScore(stance);
            }
            if (depth <= 0)
            {
                int myStore = mySide == 1 ? s[6] : s[13];
                int oppStore = mySide == 1 ? s[13] : s[6];
                if (isMisere) (myStore, oppStore) = (oppStore, myStore);
                int eval = stance == AiStance.CounterDraw
                    ? -Math.Abs(myStore - oppStore) * 20
                    : AlphaBetaSearcher.CombineStanceHeuristic(myStore * 15, oppStore * 15, stance);
                return side * eval;
            }

            int actualPIdx = (side == 1 ? mySide : -mySide) == 1 ? 0 : 1;
            int best = int.MinValue + 1;
            for (int x = 0; x < 6; x++)
            {
                int idx = actualPIdx == 0 ? x : (7 + (5 - x));
                if (s[idx] <= 0) continue;
                var next = (int[])s.Clone();
                bool extraTurn = SimulateMancala(next, x, actualPIdx);
                int val = extraTurn
                    ? SearchMancala(next, depth - 1, side, alpha, beta, mySide, isMisere, stance)
                    : -SearchMancala(next, depth - 1, -side, -beta, -alpha, mySide, isMisere, stance);
                if (val > best) best = val;
                if (val > alpha) alpha = val;
                if (alpha >= beta) break;
            }
            return best;
        }

        private static bool SimulateMancala(int[] s, int pitX, int playerIdx)
        {
            int idx = playerIdx == 0 ? pitX : (7 + (5 - pitX));
            int stones = s[idx];
            s[idx] = 0;
            int ownStore = playerIdx == 0 ? 6 : 13;
            int oppStore = playerIdx == 0 ? 13 : 6;
            int cur = idx;
            while (stones > 0)
            {
                cur = (cur + 1) % 14;
                if (cur == oppStore) continue;
                s[cur]++;
                stones--;
            }
            if (cur == ownStore) return true;
            if (s[cur] == 1)
            {
                bool isOwnPit = (playerIdx == 0 && cur >= 0 && cur < 6) || (playerIdx == 1 && cur >= 7 && cur < 13);
                if (isOwnPit)
                {
                    int oppIdx = 12 - cur;
                    if (s[oppIdx] > 0)
                    {
                        s[ownStore] += s[oppIdx] + 1;
                        s[oppIdx] = 0;
                        s[cur] = 0;
                    }
                }
            }
            return false;
        }
    }
}
