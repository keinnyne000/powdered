using Game.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// Pause menu overlay. Shown while GameState.PauseMenuOpen is true. ESC toggles it (not while the upgrade
    /// shop is open). Main panel: Resume / Settings / Quit. Settings panel: mouse sensitivity, master volume and music volume.
    /// Sends commands only; never mutates GameState. All visual styling lives in PauseMenu.uss.
    /// </summary>
    public sealed class PauseMenuPresentationSystem : IPresentationSystem
    {
        readonly GameState _state;
        readonly ICommandSink _commands;

        readonly VisualElement _pauseRoot;
        readonly VisualElement _mainPanel;
        readonly VisualElement _settingsPanel;
        readonly Slider _sensitivity;
        readonly Slider _volume;
        readonly Slider _musicVolume;
        readonly Label _sensitivityValue;
        readonly Label _volumeValue;
        readonly Label _musicVolumeValue;

        public PauseMenuPresentationSystem(GameState state, ICommandSink commands, VisualElement root)
        {
            _state = state;
            _commands = commands;

            _pauseRoot = root.Q<VisualElement>("pause-root");
            _mainPanel = root.Q<VisualElement>("pause-main");
            _settingsPanel = root.Q<VisualElement>("pause-settings-panel");
            _sensitivity = root.Q<Slider>("pause-sensitivity");
            _volume = root.Q<Slider>("pause-volume");
            _sensitivityValue = root.Q<Label>("pause-sensitivity-value");
            _volumeValue = root.Q<Label>("pause-volume-value");
            _musicVolume = root.Q<Slider>("pause-music-volume");
            _musicVolumeValue = root.Q<Label>("pause-music-volume-value");

            root.Q<Button>("pause-resume").clicked += Close;
            root.Q<Button>("pause-settings").clicked += () => ShowSettings(true);
            root.Q<Button>("pause-quit").clicked += () => _commands.Enqueue(new QuitGameCommand());
            root.Q<Button>("pause-back").clicked += () => ShowSettings(false);

            _sensitivity.RegisterValueChangedCallback(e => _commands.Enqueue(new SetMouseSensitivityCommand(e.newValue)));
            _volume.RegisterValueChangedCallback(e => _commands.Enqueue(new SetMasterVolumeCommand(e.newValue)));
            _musicVolume.RegisterValueChangedCallback(e => _commands.Enqueue(new SetMusicVolumeCommand(e.newValue)));

            _state.PauseMenuOpen.Subscribe(OnPauseMenuOpenChanged);
            _state.MouseSensitivity.Subscribe(RefreshSensitivity);
            _state.MasterVolume.Subscribe(RefreshVolume);
            _state.MusicVolume.Subscribe(RefreshMusicVolume);

            SetVisible(_state.PauseMenuOpen.Value);
            ShowSettings(false);
            RefreshSensitivity(_state.MouseSensitivity.Value);
            RefreshVolume(_state.MasterVolume.Value);
            RefreshMusicVolume(_state.MusicVolume.Value);
        }

        public void Present(float deltaTime)
        {
            if (_state.UpgradeShopOpen.Value) return;

            // (!) PROTOTYPE: reads the keyboard directly, like UpgradeShopPresentationSystem. Move to the input actions asset later
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                _commands.Enqueue(new SetPauseMenuOpenCommand(!_state.PauseMenuOpen.Value));
        }

        // (!) Nothing calls this yet; Session does not dispose its systems (see Session.RequestRestart)
        public void Dispose()
        {
            _state.PauseMenuOpen.Unsubscribe(OnPauseMenuOpenChanged);
            _state.MouseSensitivity.Unsubscribe(RefreshSensitivity);
            _state.MasterVolume.Unsubscribe(RefreshVolume);
            _state.MusicVolume.Unsubscribe(RefreshMusicVolume);
        }

        void Close() => _commands.Enqueue(new SetPauseMenuOpenCommand(false));

        void OnPauseMenuOpenChanged(bool open)
        {
            // Always reopen on the main panel
            if (open) ShowSettings(false);

            SetVisible(open);
            // UnityEngine.UIElements also defines a Cursor
            UnityEngine.Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            UnityEngine.Cursor.visible = open;
        }

        void SetVisible(bool visible) =>
            _pauseRoot.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        void ShowSettings(bool settings)
        {
            _mainPanel.style.display = settings ? DisplayStyle.None : DisplayStyle.Flex;
            _settingsPanel.style.display = settings ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void RefreshSensitivity(float value)
        {
            _sensitivity.SetValueWithoutNotify(value);
            _sensitivityValue.text = value.ToString("0.00");
        }

        void RefreshVolume(float value)
        {
            _volume.SetValueWithoutNotify(value);
            _volumeValue.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }

        void RefreshMusicVolume(float value)
        {
            _musicVolume.SetValueWithoutNotify(value);
            _musicVolumeValue.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }
    }
}
