using UnityEngine;

namespace Game.Core.Systems
{
    /// <summary>
    /// Owns the player settings in GameState (//SETTINGS). Loads them from PlayerPrefs on construction
    /// (defaults from GameConfig) and writes them back whenever they change.
    /// Unity flushes PlayerPrefs to disk on quit.
    /// </summary>
    public class SettingsSystem : ISimulationSystem
    {
        public const float MinSensitivity = 0.01f;
        public const float MaxSensitivity = 1f;

        const string SensitivityKey = "settings.mouseSensitivity";
        const string VolumeKey = "settings.masterVolume";
        const string MusicVolumeKey = "settings.musicVolume";

        readonly GameState _state;

        public SettingsSystem(GameState state, GameConfig config)
        {
            _state = state;

            _state.MouseSensitivity.Value = Mathf.Clamp(
                PlayerPrefs.GetFloat(SensitivityKey, config.MouseSensitivity), MinSensitivity, MaxSensitivity);
            _state.MasterVolume.Value = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
            _state.MusicVolume.Value = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 1f));

            _state.MouseSensitivity.Subscribe(SaveSensitivity);
            _state.MasterVolume.Subscribe(SaveVolume);
            _state.MusicVolume.Subscribe(SaveMusicVolume);
        }

        public void Tick(float dt) { }

        static void SaveSensitivity(float value) => PlayerPrefs.SetFloat(SensitivityKey, value);
        static void SaveVolume(float value) => PlayerPrefs.SetFloat(VolumeKey, value);
        static void SaveMusicVolume(float value) => PlayerPrefs.SetFloat(MusicVolumeKey, value);
    }
}
