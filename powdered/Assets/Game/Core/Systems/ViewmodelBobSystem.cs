using UnityEngine;

namespace Game.Core.Systems
{
    /// <summary>
    /// Bobs the viewmodel along a figure-8 (x = sin φ, y = sin 2φ) around its rest pose.
    /// Phase advances with horizontal speed; amplitude scales with speed and fades out while airborne.
    /// Must be registered after ViewmodelSystem and before GunSystem
    /// </summary>
    public class ViewmodelBobSystem : ISimulationSystem
    {
        const float PhaseWrap = Mathf.PI * 4f;

        readonly GameState _state;
        readonly GameConfig _config;

        public ViewmodelBobSystem(GameState state, GameConfig config)
        {
            _state = state;
            _config = config;
        }

        public void Tick(float deltaTime)
        {
            if (_state.Viewmodel == null)
                return;

            float speed = new Vector2(_state.moveDirection.x, _state.moveDirection.z).magnitude;

            float targetWeight = _state.isGrounded ? Mathf.Clamp01(speed / _config.BobReferenceSpeed) : 0f;
            _state.ViewmodelBobWeight = Mathf.MoveTowards(_state.ViewmodelBobWeight, targetWeight, _config.BobBlendSpeed * deltaTime);

            _state.ViewmodelBobPhase = (_state.ViewmodelBobPhase + speed * _config.BobCyclesPerMeter * 2f * Mathf.PI * deltaTime) % PhaseWrap;

            float phase = _state.ViewmodelBobPhase;
            Vector2 amplitude = _config.BobAmplitude * _state.ViewmodelBobWeight;
            var offset = new Vector3(Mathf.Sin(phase) * amplitude.x, Mathf.Sin(2f * phase) * amplitude.y, 0f);

            _state.Viewmodel.transform.localPosition = _state.ViewmodelRestPosition + offset;
        }
    }
}
