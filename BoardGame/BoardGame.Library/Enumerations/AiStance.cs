namespace BoardGame.Library.Enumerations
{
    /// <summary>
    /// Strategic posture used by smart AI players and the hint engine.
    /// </summary>
    public enum AiStance
    {
        /// <summary>Balanced offense and defense.</summary>
        Neutral = 0,

        /// <summary>Prioritizes winning threats, captures, and offensive tempo.</summary>
        Aggressive = 1,

        /// <summary>Prioritizes blocking opponent threats and minimizing risk.</summary>
        Passive = 2,

        /// <summary>Counter-only posture that seeks to neutralize threats and force a draw or stalemate.</summary>
        CounterDraw = 3
    }
}
