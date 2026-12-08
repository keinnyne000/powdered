namespace Game.Core.Vfx
{
    /// <summary>
    /// Runtime crowd effect data, owned by Session and processed by CrowdVfxSystem
    /// </summary>
    public sealed class CrowdState
    {
        /// <summary>Fractional flashes carried over between frames</summary>
        public float FlashAccumulator;

        /// <summary>Fractional confetti puffs carried over between frames</summary>
        public float ConfettiAccumulator;

        /// <summary>Last frame's GameState.WaveActive, diffed to detect a wave being cleared</summary>
        public bool LastWaveActive;
    }
}
