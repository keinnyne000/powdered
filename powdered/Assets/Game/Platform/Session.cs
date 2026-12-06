using Game.Core;
using Game.Core.Audio;
using Game.Core.Guns;
using Game.Core.Systems;
using Game.Core.Vfx;
using Game.Presentation;
using Game.Presentation.Audio;
using Game.Presentation.Vfx;
using Presentation.Game.Presentation;

namespace Game.Platform
{
    public class Session : ISessionControl
    {
        private App _app;
        public GameState State { get; }
        public GameConfig GameConfig { get; }
        public ViewContext ViewContext { get; }
        
        /// <summary>
        /// Session constructor; creates a new game state and command queue, registers systems
        /// (!) Currently, calling this a second time does not dispose of the previous systems
        /// (?) May want to wrap App in a smaller class such as "GameLoop" since we don't need all of App
        /// </summary>
        /// <param name="app">The current app, used for registering systems</param>
        /// <param name="config">The game config asset we should use for the session</param>
        public Session(App app, GameConfig config)
        {
            State = new GameState();
            // TODO: move to an enemy upgrade/difficulty system once one exists
            State.EnemyModifiers.Add(EnemyUpgrades.CreateFrenzy());
            var commands = new CommandQueue();
            ViewContext = new ViewContext(commands, State, this);
            
            GameConfig = config;
            
            var input = new InputService();
            app.Register(new PlayerResetSystem(State)); // must stay FIRST: owns GameState.ResetRequested for the tick
            app.Register(new QuitSystem());
            app.Register(new KillCountSystem(State));
            app.Register(new LevelSpawnSystem(State, config));
            app.Register(new PlayerInputSystem(input, commands));
            app.Register(new CommandSystem(State, commands));
            app.Register(new PlayerSystem(State, config));
            app.Register(new FootstepSystem(State, config));
            app.Register(new ViewmodelSystem(State, config)); // before GunSystem: provides the muzzle
            app.Register(new ViewmodelBobSystem(State, config)); // after ViewmodelSystem, before GunSystem: muzzle fires from bobbed pose
            app.Register(new GunSystem(State, input, config.StartingGun));
            // Enemies
            app.Register(new EnemySpawnSystem(State, config));
            app.Register(new DroneMovementSystem(State, config));
            app.Register(new DroneShootSystem(State, config));
            app.Register(new ProjectileSystem(State));
            app.Register(new PlayerHealthSystem(State, config));
            app.Register(new EnemyReapSystem(State, config));
            app.Register(new EnemyVisualsSystem(State, config));
            // Upgrades
            app.Register(new UpgradeSystem(State, config));

            // Presentation
            var hudRoot = UiDocumentFactory.Create("UI/Hud", app.transform);
            app.Register(new HudPresentationSystem(State, hudRoot));
            app.Register(new VfxSystem(State, new VfxState()));
            app.Register(new AudioSystem(State, new AudioState()));
        }

        public void RequestRestart()
        {
            throw new System.NotImplementedException();
        }

        public void Attach(ViewRegistry registry)
        {
            foreach (var view in registry.views)
                view.Bind(ViewContext);
        }
    }
}