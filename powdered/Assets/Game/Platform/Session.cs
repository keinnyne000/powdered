using Game.Core;
using Game.Core.Audio;
using Game.Core.Guns;
using Game.Core.Sky;
using Game.Core.Systems;
using Game.Core.Vfx;
using Game.Presentation;
using Game.Presentation.Audio;
using Game.Presentation.Sky;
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
            var commands = new CommandQueue();
            ViewContext = new ViewContext(commands, State, this);
            
            GameConfig = config;
            
            var input = new InputService();
            // RegisterPausable: frozen while GameState.SimulationPaused (e.g. the upgrade shop is open)
            app.Register(new PlayerResetSystem(State)); // must stay FIRST: owns GameState.ResetRequested for the tick
            app.Register(new SettingsSystem(State, config)); // early: loads settings before anything reads them
            app.Register(new QuitSystem(State));
            app.Register(new KillCountSystem(State));
            app.Register(new LevelSpawnSystem(State, config));
            app.Register(new PlayerInputSystem(input, commands));
            app.Register(new CommandSystem(State, commands));
            app.RegisterPausable(new PlayerSystem(State, config));
            app.RegisterPausable(new FootstepSystem(State, config));
            app.RegisterPausable(new ViewmodelSystem(State, config)); // before GunSystem: provides the muzzle
            app.RegisterPausable(new ViewmodelBobSystem(State, config)); // after ViewmodelSystem, before GunSystem: muzzle fires from bobbed pose
            app.RegisterPausable(new GunSystem(State, input, config.StartingGun));
            // Enemies
            app.RegisterPausable(new EnemySpawnSystem(State, config));
            app.RegisterPausable(new DroneMovementSystem(State, config));
            app.RegisterPausable(new DroneShootSystem(State, config));
            app.RegisterPausable(new ProcShotSystem(State)); // before ProjectileSystem: its shards spawn this tick
            app.RegisterPausable(new ProjectileSystem(State));
            app.RegisterPausable(new EnemyRegenSystem(State)); // before EnemyReapSystem: enemies killed this tick aren't healed
            app.RegisterPausable(new EnemyReapSystem(State, config));
            app.RegisterPausable(new EnemyVisualsSystem(State, config));
            // Upgrades
            app.Register(new UpgradeSystem(State, config));
            app.Register(new EnemyUpgradeSystem(State, config)); // after UpgradeSystem: counts tokens from this tick's purchases

            // Presentation
            var hudRoot = UiDocumentFactory.Create("UI/Hud", app.transform);
            app.Register(new HudPresentationSystem(State, hudRoot));
            app.Register(new DamageFlashPresentationSystem(State, config, new DamageFlashState(), hudRoot));
            app.Register(new EnemyHealthBarPresentationSystem(State, config, new EnemyHealthBarState(), hudRoot));
            var shopRoot = UiDocumentFactory.Create("UI/UpgradeShop", app.transform);
            var shopTooltip = new ShopTooltipState();
            app.Register(new UpgradeShopPresentationSystem(State, commands, shopTooltip, shopRoot));
            app.Register(new EnemyUpgradePathsPresentationSystem(State, shopTooltip, shopRoot));
            app.Register(new ShopTooltipPresentationSystem(State, shopTooltip, shopRoot));
            var pauseRoot = UiDocumentFactory.Create("UI/PauseMenu", app.transform);
            app.Register(new PauseMenuPresentationSystem(State, commands, pauseRoot));
            app.Register(new VfxSystem(State, new VfxState()));
            app.Register(new AudioSystem(State, new AudioState()));
            var musicState = new MusicState();
            app.Register(new MusicSystem(State, config, musicState));
            var ambientState = new AmbientState();
            app.Register(new AmbientSystem(State, config, musicState, ambientState)); // after MusicSystem: reads its Muffle
            app.Register(new CrowdVfxSystem(State, config, ambientState, new CrowdState())); // after AmbientSystem: reads its Smoothed
            app.Register(new SkySystem(config, new SkyState()));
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