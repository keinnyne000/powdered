using Game.Core;
using Game.Core.Audio;
using UnityEngine;

namespace Game.Presentation.Audio
{
    /// <summary>
    /// Loops GameConfig.Ambient's layers and shapes them by a 0..1 intensity value.
    /// Events are found by diffing GameState against last frame's snapshot (GameActions only reach Modifiers):
    /// KillCount up = kills, PlayerHealth down = hurt, WaveActive edges = wave start/end (also queue stingers).
    /// Intensity decays toward a floor set by enemies alive and health lost.
    /// Shares MusicVolume and the music muffle (reads MusicState.Muffle, so register after MusicSystem).
    /// </summary>
    public sealed class AmbientSystem : IPresentationSystem
    {
        const float LayerMinCutoff = 100f;

        readonly GameState _state;
        readonly GameConfig _config;
        readonly MusicState _music;
        readonly AmbientState _ambient;
        readonly AmbientDefinition _def;

        public AmbientSystem(GameState state, GameConfig config, MusicState music, AmbientState ambient)
        {
            _state = state;
            _config = config;
            _music = music;
            _ambient = ambient;
            _def = config.Ambient;

            if (_def == null)
            {
                Debug.LogWarning("AmbientSystem: GameConfig has no ambient definition; no ambience will play");
                return;
            }

            var root = new GameObject("Ambient").transform;
            for (int i = 0; i < _def.layers.Length; i++)
            {
                var layer = _def.layers[i];
                if (layer?.audio == null || layer.audio.clip == null)
                {
                    _ambient.Layers.Add(default);
                    continue;
                }

                var voice = AudioPlayback.CreateSource($"Layer {i} ({layer.audio.name})", root);
                voice.Source.clip = layer.audio.clip;
                voice.Source.loop = true;
                AudioPlayback.ApplyReverb(voice, layer.audio.reverbPreset);
                _ambient.Layers.Add(voice);
            }

            Snapshot();
            Apply();
            foreach (var voice in _ambient.Layers)
                if (voice.Source != null)
                    voice.Source.Play();
        }

        public void Present(float dt)
        {
            if (_def == null)
                return;

            if (_state.ResetRequested)
            {
                // A run reset isn't an event: drop intensity and re-baseline so it doesn't read as kills/heals
                _ambient.Intensity = 0f;
                Snapshot();
            }
            else
            {
                DetectEvents();
            }

            float floor = SustainedFloor();
            _ambient.Intensity = Mathf.Clamp01(Mathf.Max(floor, _ambient.Intensity - _def.decayPerSecond * dt));
            _ambient.Smoothed = Mathf.Lerp(_ambient.Smoothed, _ambient.Intensity, 1f - Mathf.Exp(-_def.smoothing * dt));
            Apply();
        }

        void DetectEvents()
        {
            int kills = _state.KillCount.Value - _ambient.LastKillCount;
            if (kills > 0)
                _ambient.Intensity += kills * _def.killImpulse;

            if (_state.PlayerHealth.Value < _ambient.LastHealth)
                _ambient.Intensity += _def.hurtImpulse;

            bool waveActive = _state.WaveActive;
            if (waveActive && !_ambient.LastWaveActive)
            {
                _ambient.Intensity += _def.waveStartImpulse;
                Stinger(_def.waveStartStinger);
            }
            else if (!waveActive && _ambient.LastWaveActive && _state.CurrentWave.Value > 0)
            {
                _ambient.Intensity += _def.waveEndImpulse;
                Stinger(_def.waveEndStinger);
            }

            Snapshot();
        }

        void Snapshot()
        {
            _ambient.LastKillCount = _state.KillCount.Value;
            _ambient.LastHealth = _state.PlayerHealth.Value;
            _ambient.LastWaveActive = _state.WaveActive;
        }

        // Queued for AudioSystem, which already ran this frame: plays next frame
        void Stinger(AudioDefinition def)
        {
            if (def != null)
                _state.AudioRequests.Add(new AudioRequest(def));
        }

        float SustainedFloor()
        {
            int alive = 0;
            foreach (var set in _state.Enemies.Values)
                alive += set.Count;

            float maxHealth = Mathf.Max(1f, _state.Stats.MaxHealth.Value);
            float healthLost = 1f - Mathf.Clamp01(_state.PlayerHealth.Value / maxHealth);

            return _def.aliveEnemyWeight * Mathf.Clamp01(alive / (float)_def.aliveEnemiesForFull)
                   + _def.lowHealthWeight * healthLost;
        }

        void Apply()
        {
            float t = _ambient.Smoothed;
            float muffle = _music.Muffle;
            float muffleCutoff = AudioPlayback.LogLerpCutoff(AudioPlayback.MaxCutoff, _config.MuffledCutoff, muffle);
            float volumeScale = _state.MusicVolume.Value * Mathf.Lerp(1f, _config.MuffledVolume, muffle);

            for (int i = 0; i < _ambient.Layers.Count; i++)
            {
                var voice = _ambient.Layers[i];
                if (voice.Source == null)
                    continue;

                var layer = _def.layers[i];
                var audio = layer.audio;
                voice.Source.volume = audio.volume * Mathf.Clamp01(layer.volumeByIntensity.Evaluate(t)) * volumeScale;
                voice.Source.pitch = Mathf.Max(0.01f, audio.pitch * layer.pitchByIntensity.Evaluate(t));

                float curveCutoff = AudioPlayback.LogLerpCutoff(LayerMinCutoff, AudioPlayback.MaxCutoff,
                    Mathf.Clamp01(layer.lowPassByIntensity.Evaluate(t)));
                float lowPass = Mathf.Min(audio.lowPassCutoff, Mathf.Min(curveCutoff, muffleCutoff));
                AudioPlayback.ApplyFilters(voice, lowPass, audio.highPassCutoff);
            }
        }
    }
}
