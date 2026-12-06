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
        readonly Label _soulCount;

        public HudPresentationSystem(GameState state, VisualElement root)
        {
            _state = state;

            _healthFill = root.Q<VisualElement>("health-fill");
            _healthLabel = root.Q<Label>("health-label");
            _killCount = root.Q<Label>("kill-count");
            _soulCount = root.Q<Label>("soul-count");

            _state.PlayerHealth.Subscribe(RefreshHealth);
            _state.Stats.MaxHealth.Subscribe(RefreshMaxHealth);
            _state.KillCount.Subscribe(RefreshKills);
            _state.Souls.Subscribe(RefreshSouls);

            RefreshHealth(_state.PlayerHealth.Value);
            RefreshKills(_state.KillCount.Value);
            RefreshSouls(_state.Souls.Value);
        }

        public void Present(float deltaTime) { }

        // (!) Nothing calls this yet; Session does not dispose its systems (see Session.RequestRestart)
        public void Dispose()
        {
            _state.PlayerHealth.Unsubscribe(RefreshHealth);
            _state.Stats.MaxHealth.Unsubscribe(RefreshMaxHealth);
            _state.KillCount.Unsubscribe(RefreshKills);
            _state.Souls.Unsubscribe(RefreshSouls);
        }

        void RefreshHealth(float health)
        {
            float fraction = Mathf.Clamp01(health / _state.Stats.MaxHealth.Value);
            _healthFill.style.width = Length.Percent(fraction * 100f);
            _healthLabel.text = Mathf.CeilToInt(health).ToString();
        }

        void RefreshMaxHealth(float _) => RefreshHealth(_state.PlayerHealth.Value);

        void RefreshKills(int kills) => _killCount.text = kills.ToString();

        void RefreshSouls(int souls) => _soulCount.text = souls.ToString();
    }
}
