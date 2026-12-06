using Game.Core;
using Game.Core.Audio;
using UnityEngine;

namespace Game.Presentation.Audio
{
    /// <summary>
    /// Loops GameConfig.MusicTrack. While GameState.SimulationPaused (pause menu or upgrade shop) it blends to a
    /// quieter, low-passed, slightly distorted sound, as if heard from around a corner.
    /// Final volume = track volume * GameState.MusicVolume * muffle volume; master volume applies via AudioListener.
    /// </summary>
    public sealed class MusicSystem : IPresentationSystem
    {
        const float ClearCutoff = 22000f;

        readonly GameState _state;
        readonly GameConfig _config;
        readonly MusicState _music;

        public MusicSystem(GameState state, GameConfig config, MusicState music)
        {
            _state = state;
            _config = config;
            _music = music;

            var track = config.MusicTrack;
            if (track == null || track.clip == null)
            {
                Debug.LogWarning("MusicSystem: GameConfig has no music track; no music will play");
                return;
            }

            var go = new GameObject("Music");
            _music.Source = go.AddComponent<AudioSource>();
            _music.Source.playOnAwake = false;
            _music.Source.loop = true;
            _music.Source.clip = track.clip;
            _music.Source.pitch = Mathf.Max(0.01f, track.pitch);
            _music.LowPass = go.AddComponent<AudioLowPassFilter>();
            _music.Distortion = go.AddComponent<AudioDistortionFilter>();

            Apply();
            _music.Source.Play();
        }

        public void Present(float dt)
        {
            if (_music.Source == null)
                return;

            float target = _state.SimulationPaused ? 1f : 0f;
            _music.Muffle = Mathf.MoveTowards(_music.Muffle, target, _config.MuffleBlendSpeed * dt);
            Apply();
        }

        void Apply()
        {
            float muffle = _music.Muffle;
            // Lerp the cutoff in log space so the sweep sounds even across octaves
            float logCutoff = Mathf.Lerp(Mathf.Log(ClearCutoff), Mathf.Log(Mathf.Max(10f, _config.MuffledCutoff)), muffle);
            _music.LowPass.cutoffFrequency = Mathf.Exp(logCutoff);
            _music.Distortion.distortionLevel = Mathf.Lerp(0f, _config.MuffledDistortion, muffle);
            _music.Source.volume = _config.MusicTrack.volume * _state.MusicVolume.Value
                                   * Mathf.Lerp(1f, _config.MuffledVolume, muffle);
        }
    }
}
