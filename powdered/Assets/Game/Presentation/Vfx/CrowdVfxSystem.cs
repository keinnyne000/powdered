using Game.Core;
using Game.Core.Audio;
using Game.Core.Vfx;
using UnityEngine;

namespace Game.Presentation.Vfx
{
    /// <summary>
    /// Requests GameConfig.Crowd's effects at rates lerped by AmbientState.Smoothed (register after AmbientSystem):
    /// flashes always, confetti puffs while WaveActive, plus a burst of confetti puffs on the WaveActive true -> false edge.
    /// VfxSystem is registered earlier, so requests play next frame.
    /// </summary>
    public sealed class CrowdVfxSystem : IPresentationSystem
    {
        readonly GameState _state;
        readonly AmbientState _ambient;
        readonly CrowdState _crowd;
        readonly CrowdDefinition _def;

        public CrowdVfxSystem(GameState state, GameConfig config, AmbientState ambient, CrowdState crowd)
        {
            _state = state;
            _ambient = ambient;
            _crowd = crowd;
            _def = config.Crowd;

            if (_def == null)
                Debug.LogWarning("CrowdVfxSystem: GameConfig has no crowd definition; no crowd effects will play");

            _crowd.LastWaveActive = _state.WaveActive;
        }

        public void Present(float dt)
        {
            if (_def == null)
                return;

            if (_state.ResetRequested)
            {
                // A run reset isn't a wave clear: re-baseline without bursting
                _crowd.FlashAccumulator = 0f;
                _crowd.ConfettiAccumulator = 0f;
                _crowd.LastWaveActive = _state.WaveActive;
                return;
            }

            float intensity = _ambient.Smoothed;
            float flashRate = Mathf.Lerp(_def.flashesPerSecondCalm, _def.flashesPerSecondExcited, intensity);
            Request(_def.flash, Accumulate(ref _crowd.FlashAccumulator, flashRate * dt));

            bool waveActive = _state.WaveActive;
            if (waveActive)
            {
                float confettiRate = Mathf.Lerp(_def.confettiPerSecondCalm, _def.confettiPerSecondExcited, intensity);
                Request(_def.confetti, Accumulate(ref _crowd.ConfettiAccumulator, confettiRate * dt));
            }
            else if (_crowd.LastWaveActive && _state.CurrentWave.Value > 0)
            {
                Request(_def.confetti, _def.confettiClearPuffs);
            }
            _crowd.LastWaveActive = waveActive;
        }

        // Adds to the accumulator and takes out the whole part, carrying the fraction to the next frame
        static int Accumulate(ref float accumulator, float add)
        {
            accumulator += add;
            int count = (int)accumulator;
            accumulator -= count;
            return count;
        }

        void Request(VfxDefinition def, int count)
        {
            if (def == null)
                return;
            for (int i = 0; i < count; i++)
                _state.VfxRequests.Add(new VfxRequest(def, _def.centre, CrowdDefinition.RequestRotation));
        }
    }
}
