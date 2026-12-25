namespace BoardGame.Tests.Implementations
{
    using System;
    using System.Collections.Generic;
    using BoardGame.Library.Enumerations;
    using BoardGame.Library.Implementations.Search;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class AlphaBetaSearcherShould
    {
        [Test]
        public void ParseAndFormatAllStances()
        {
            AlphaBetaSearcher.ParseStance("aggressive").ShouldBe(AiStance.Aggressive);
            AlphaBetaSearcher.ParseStance("ATTACK").ShouldBe(AiStance.Aggressive);
            AlphaBetaSearcher.ParseStance("passive").ShouldBe(AiStance.Passive);
            AlphaBetaSearcher.ParseStance("defensive").ShouldBe(AiStance.Passive);
            AlphaBetaSearcher.ParseStance("counter").ShouldBe(AiStance.CounterDraw);
            AlphaBetaSearcher.ParseStance("draw").ShouldBe(AiStance.CounterDraw);
            AlphaBetaSearcher.ParseStance("neutral").ShouldBe(AiStance.Neutral);
            AlphaBetaSearcher.ParseStance("").ShouldBe(AiStance.Neutral);
            AlphaBetaSearcher.ParseStance(null).ShouldBe(AiStance.Neutral);

            AlphaBetaSearcher.FormatStance(AiStance.Aggressive).ShouldBe("aggressive");
            AlphaBetaSearcher.FormatStance(AiStance.Passive).ShouldBe("passive");
            AlphaBetaSearcher.FormatStance(AiStance.CounterDraw).ShouldBe("counter");
            AlphaBetaSearcher.FormatStance(AiStance.Neutral).ShouldBe("neutral");
        }

        [Test]
        public void OrderDrawScoresAndCombineStanceHeuristics()
        {
            AlphaBetaSearcher.GetDrawScore(AiStance.CounterDraw).ShouldBeGreaterThan(AlphaBetaSearcher.GetDrawScore(AiStance.Passive));
            AlphaBetaSearcher.GetDrawScore(AiStance.Passive).ShouldBeGreaterThan(AlphaBetaSearcher.GetDrawScore(AiStance.Neutral));
            AlphaBetaSearcher.GetDrawScore(AiStance.Neutral).ShouldBeGreaterThan(AlphaBetaSearcher.GetDrawScore(AiStance.Aggressive));

            // Aggressive prioritizes own advantage; Defensive/CounterDraw penalize opponent threat more heavily
            AlphaBetaSearcher.CombineStanceHeuristic(100, 100, AiStance.Aggressive).ShouldBe(50);
            AlphaBetaSearcher.CombineStanceHeuristic(100, 100, AiStance.Neutral).ShouldBe(0);
            AlphaBetaSearcher.CombineStanceHeuristic(100, 100, AiStance.Passive).ShouldBe(-50);
            AlphaBetaSearcher.CombineStanceHeuristic(100, 100, AiStance.CounterDraw).ShouldBe(-150);

            // Shifted non-negative heuristic remains well-behaved
            AlphaBetaSearcher.CombineStanceHeuristic(10, 0, AiStance.Neutral).ShouldBe(10);
        }

        [Test]
        public void MatchExactMinimaxOnTicTacToeAndRestoreBoardState()
        {
            // Board: X at (0,0), (1,0); O at (0,1), (1,1); X to move -> winning move is index 2
            int[] state = { 1, 1, 0, -1, -1, 0, 0, 0, 0 };
            int[] snapshot = (int[])state.Clone();
            int[][] wins =
            {
                new[] { 0, 1, 2 }, new[] { 3, 4, 5 }, new[] { 6, 7, 8 },
                new[] { 0, 3, 6 }, new[] { 1, 4, 7 }, new[] { 2, 5, 8 },
                new[] { 0, 4, 8 }, new[] { 2, 4, 6 }
            };

            IReadOnlyList<int> GetMoves(int[] s, int side)
            {
                var list = new List<int>();
                for (int i = 0; i < 9; i++) if (s[i] == 0) list.Add(i);
                return list;
            }

            int? EvalTerminal(int[] s, int ply)
            {
                foreach (var w in wins)
                {
                    int v = s[w[0]];
                    if (v != 0 && v == s[w[1]] && v == s[w[2]])
                        return v * (AlphaBetaSearcher.WinScore - ply);
                }
                for (int i = 0; i < 9; i++) if (s[i] == 0) return null;
                return 0;
            }

            var (bestMove, score) = AlphaBetaSearcher.FindBestMove(
                state,
                maxDepth: 5,
                AiStance.Neutral,
                GetMoves,
                (s, m, side) => { s[m] = side; return m; },
                (s, m, undo) => { s[(int)undo] = 0; },
                EvalTerminal,
                (s, ply) => 0);

            bestMove.ShouldBe(2);
            score.ShouldBe(AlphaBetaSearcher.WinScore - 1);
            state.ShouldBe(snapshot);
        }

        [Test]
        public void SupportForcedPassWhenAllowPassEnabledAndStopAfterTwoPasses()
        {
            int calls = 0;
            int[] state = { 0 }; // mutable step counter

            var (move, score) = AlphaBetaSearcher.FindBestMove(
                state,
                maxDepth: 4,
                AiStance.Neutral,
                (s, side) => side == 1 && s[0] == 0 ? new[] { 1 } : Array.Empty<int>(),
                (s, m, side) => { int prev = s[0]; s[0] += m; return prev; },
                (s, m, undo) => { s[0] = (int)undo; },
                (s, ply) => null,
                (s, ply) => { calls++; return 42; },
                allowPass: true);

            move.ShouldBe(1);
            score.ShouldBe(42);
            calls.ShouldBe(1);
            state[0].ShouldBe(0);
        }

        [Test]
        public void ReturnDefaultWhenNoRootMovesAvailable()
        {
            var (move, score) = AlphaBetaSearcher.FindBestMove(
                new[] { 0 },
                maxDepth: 3,
                AiStance.Neutral,
                (s, side) => Array.Empty<int>(),
                (s, m, side) => m,
                (s, m, undo) => { },
                (s, ply) => null,
                (s, ply) => 10);

            move.ShouldBe(0);
            score.ShouldBe(0);
        }
    }
}
