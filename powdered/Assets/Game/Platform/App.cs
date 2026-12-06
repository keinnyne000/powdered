using System.Collections.Generic;
using Game.Core;
using Game.Presentation;
using UnityEngine;

namespace Game.Platform
{
    [DisallowMultipleComponent]
    public sealed class App : MonoBehaviour
    {
        private readonly HashSet<ViewRegistry> _registries = new();
        
        // One ordered list so pausable and non-pausable systems keep their registration order
        private readonly List<(ISimulationSystem system, bool pausable)> _simulation = new();
        private readonly List<IPresentationSystem> _presentation = new List<IPresentationSystem>();
        
        private Session _session;
        private GameConfig _gameConfigAsset;
        
        /// <summary>
        /// Registers an ISimulationSystem to be called each frame in order in which it was registered
        /// </summary>
        /// <param name="system"></param>
        public void Register(ISimulationSystem system) => _simulation.Add((system, false));

        /// <summary>
        /// Like Register(ISimulationSystem), but the system is skipped while GameState.SimulationPaused is true
        /// </summary>
        public void RegisterPausable(ISimulationSystem system) => _simulation.Add((system, true));

        /// <summary>
        /// Registers an IPresentationSystem to be called each LateUpdate in order in which it was registered
        /// </summary>
        public void Register(IPresentationSystem system) => _presentation.Add(system);

        private void Awake()
        {
            DontDestroyOnLoad(this.gameObject);
            
            // Load the first game config in an Assets/.../Resources/ folder that is named "GameConfig"
            _gameConfigAsset = Resources.Load<GameConfig>("GameConfig");
            Debug.Assert(_gameConfigAsset != null);
        }

        private void Start()
        {
            foreach (var registry in GetViewRegistriesInScene())
                _registries.Add(registry); // Since this is a hash set, it will not have duplicate adds

            _session = new Session(this, _gameConfigAsset);
            
            foreach (var reg in _registries)
                _session.Attach(reg);
        }

        void Update()
        {
            var dt = Time.deltaTime;
            bool paused = _session != null && _session.State.SimulationPaused;
            foreach (var (system, pausable) in _simulation)
            {
                if (pausable && paused) continue;
                system.Tick(dt);
            }
        }

        //! Warning, the current implementation of this method (GetViewRegistriesInScene)
        //  is VERY EXPENSIVE Do not invoke frequently or regularly.
        ViewRegistry[] GetViewRegistriesInScene() => (ViewRegistry[])FindObjectsByType(typeof(ViewRegistry), FindObjectsSortMode.None);

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            foreach (var system in _presentation)
                system.Present(dt);
        }
    }
}
