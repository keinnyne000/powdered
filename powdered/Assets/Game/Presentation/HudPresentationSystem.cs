using Game.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// In-game HUD. Reads GameState observables and writes them to the Hud.uxml elements.
    /// All visual styling lives in Hud.uss.
    /// </summary>
    public sealed class HudPresentationSystem : IPresentationSystem
    {
        readonly GameState _state;

        readonly VisualElement _healthFill;
        readonly Label _healthLabel;
        readonly Label _killCount;
        readonly Label _gunPartCount;

        public HudPresentationSystem(GameState state, VisualElement root)
        {
            _state = state;

            _healthFill = root.Q<VisualElement>("health-fill");
            _healthLabel = root.Q<Label>("health-label");
            _killCount = root.Q<Label>("kill-count");
            _gunPartCount = root.Q<Label>("gun-part-count");

            _state.PlayerHealth.Subscribe(RefreshHealth);
            _state.KillCount.Subscribe(RefreshKills);
            _state.GunPartCount.Subscribe(RefreshGunParts);

            RefreshHealth(_state.PlayerHealth.Value);
            RefreshKills(_state.KillCount.Value);
            RefreshGunParts(_state.GunPartCount.Value);
        }

        public void Present(float deltaTime) { }

        // (!) Nothing calls this yet; Session does not dispose its systems (see Session.RequestRestart)
        public void Dispose()
        {
            _state.PlayerHealth.Unsubscribe(RefreshHealth);
            _state.KillCount.Unsubscribe(RefreshKills);
            _state.GunPartCount.Unsubscribe(RefreshGunParts);
        }

        void RefreshHealth(float health)
        {
            float fraction = Mathf.Clamp01(health / GameState.PlayerMaxHealth);
            _healthFill.style.width = Length.Percent(fraction * 100f);
            _healthLabel.text = Mathf.CeilToInt(health).ToString();
        }

        void RefreshKills(int kills) => _killCount.text = kills.ToString();

        void RefreshGunParts(int parts) => _gunPartCount.text = parts.ToString();
    }
}
