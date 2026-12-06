using UnityEngine;

namespace Game.Core.Systems
{
    /// <summary>
    /// Quits when GameState.QuitRequested is set (QuitGameCommand, from the pause menu).
    /// Stops play mode in the editor, closes the app in a build.
    /// </summary>
    public class QuitSystem : ISimulationSystem
    {
        readonly GameState _state;

        public QuitSystem(GameState state)
        {
            _state = state;
        }

        public void Tick(float dt)
        {
            if (!_state.QuitRequested) return;
            _state.QuitRequested = false;

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
