using Game.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// Flashes a red edge vignette (the Hud document's #damage-flash element) whenever GameState.PlayerHealth drops,
    /// then fades it out over GameConfig.DamageFlashDuration. Rises (heals, run reset) don't flash.
    /// All visual styling lives in Hud.uss.
    /// </summary>
    public sealed class DamageFlashPresentationSystem : IPresentationSystem
    {
        readonly GameState _state;
        readonly GameConfig _config;
        readonly DamageFlashState _flash;
        readonly VisualElement _element;

        public DamageFlashPresentationSystem(GameState state, GameConfig config, DamageFlashState flash, VisualElement hudRoot)
        {
            _state = state;
            _config = config;
            _flash = flash;
            _element = hudRoot.Q<VisualElement>("damage-flash");
            Debug.Assert(_element != null, "DamageFlashPresentationSystem: Hud.uxml has no #damage-flash element");

            _flash.LastHealth = _state.PlayerHealth.Value;
            _state.PlayerHealth.Subscribe(OnHealthChanged);
        }

        public void Present(float deltaTime)
        {
            if (_flash.Intensity <= 0f || _element == null) return;

            _flash.Intensity = Mathf.Max(0f, _flash.Intensity - deltaTime / _config.DamageFlashDuration);
            _element.style.opacity = _flash.Intensity * _config.DamageFlashMaxOpacity;
        }

        // (!) Nothing calls this yet; Session does not dispose its systems (see Session.RequestRestart)
        public void Dispose() => _state.PlayerHealth.Unsubscribe(OnHealthChanged);

        void OnHealthChanged(float health)
        {
            if (health < _flash.LastHealth)
                _flash.Intensity = 1f;
            _flash.LastHealth = health;
        }
    }
}
