using System.Collections.Generic;
using Game.Core.Audio;
using Game.Core.Enemies;
using Game.Core.Guns;
using Game.Core.Projectiles;
using Game.Core.Systems;
using Game.Core.Vfx;
using UnityEngine;

namespace Game.Core
{
    public class GameState
    {
        // ! If a type needs to be accessible by the UI, 
        //   make sure to wrap it with Observable.cs

        // PLAYER VARIABLES
        public Transform playerTransform;
        public const float BasePlayerMaxHealth = 100f;
        public readonly Observable<float> PlayerHealth = new(BasePlayerMaxHealth);
        /// <summary>
        /// Values upgrades can change. Recomputed by PlayerStatsAction on purchase and on run reset
        /// </summary>
        public readonly PlayerStats Stats = new();
        /// <summary>
        /// Max health gained during the run outside of PlayerStatsAction (e.g. per kill). Added in by PlayerStatsAction.
        /// Cleared by PlayerResetSystem
        /// </summary>
        public float PermanentMaxHealthBonus;
        public readonly Observable<int> KillCount = new(0);
        
        /// <summary>
        /// seconds since the player last took damage. reset by ProjectileSystem, read by PlayerHealthSystem
        /// </summary>
        public float TimeSinceLastHit;

        /// <summary>
        /// True for the single tick in which the run resets (player died). Set and cleared by PlayerResetSystem;
        /// systems with private run state reset it when they see this
        /// </summary>
        public bool ResetRequested;

        //Camera
        public float xRotation;
        public float yRotation;

        //Movement (tuning lives in GameConfig)
        public Vector2 playerSpeed;
        public Vector3 moveDirection;
        public bool jumped;
        /// <summary>
        /// Jumps left before landing. Refilled from Stats.AirJumps while grounded by PlayerSystem
        /// </summary>
        public int AirJumpsRemaining;
        /// <summary>
        /// Dash was pressed since the last tick. Set by PlayerSystem's input callback, consumed in its Tick
        /// </summary>
        public bool dashPressed;
        public bool isGrounded;

        //Knockback (recoil, explosions, etc)
        public Vector3 knockbackVelocity;
        public float knockbackDrag;
        /// <summary>
        /// Impulse queued by PlayerKnockbackAction THIS TICK. Applied and zeroed by PlayerSystem
        /// </summary>
        public Vector3 PendingKnockback;

        //GUN VARIABLES
        public float GunCooldown = 0f;
        /// <summary>
        /// Time.time until which the Bloodrush upgrade's fire rate bonus is active. Set on kill, cleared by PlayerResetSystem
        /// </summary>
        public float KillHasteUntil;
        public GunDefinition CurrentGun;
        public readonly List<Modifier> PlayerModifiers = new();
        // Upgrades shared by every enemy
        public readonly List<Modifier> EnemyModifiers = new();
        /// <summary>
        /// Values enemy upgrades can change. Recomputed by EnemyStatsAction on acquisition and on run reset
        /// </summary>
        public readonly EnemyStats EnemyStats = new();

        //UPGRADES
        /// <summary>
        /// Currency for buying upgrades. Earned per kill via SoulsGainedAction, spent by UpgradeSystem
        /// </summary>
        public readonly Observable<int> Souls = new(0);
        /// <summary>
        /// The run's upgrade tree, generated once by UpgradeSystem. Index 0 is the root; a node's index is its id
        /// </summary>
        public readonly List<UpgradeNode> UpgradeTree = new();
        /// <summary>
        /// Number of tree nodes bought. Changes on every purchase, so the UI can use it as a refresh signal
        /// </summary>
        public readonly Observable<int> OwnedUpgradeCount = new(0);
        /// <summary>
        /// Tokens the enemies have, per color. Increased by UpgradePurchasedAction
        /// </summary>
        public readonly Observable<TokenCounts> EnemyTokens = new();
        /// <summary>
        /// Node indices the player asked to buy. Filled by CommandSystem, drained by UpgradeSystem
        /// </summary>
        public readonly List<int> UpgradePurchaseRequests = new();
        /// <summary>
        /// True while the end-of-wave upgrade shop is shown. Opened by EnemySpawnSystem on wave clear,
        /// closed by CommandSystem (CloseUpgradeShopCommand)
        /// </summary>
        public readonly Observable<bool> UpgradeShopOpen = new(false);
        /// <summary>
        /// Every enemy upgrade path's steps in one list, in generation order (= acquisition order). Path c is the
        /// steps whose Upgrade.InPath(c). Grown and acquired by EnemyUpgradeSystem
        /// </summary>
        public readonly List<EnemyUpgradeStep> EnemyUpgradeSteps = new();
        /// <summary>
        /// Number of EnemyUpgradeSteps. Changes when paths grow, so the UI can use it as a refresh signal
        /// </summary>
        public readonly Observable<int> EnemyUpgradeStepCount = new(0);
        /// <summary>
        /// Enemies should acquire every affordable upgrade. Set by CommandSystem when the shop closes,
        /// consumed by EnemyUpgradeSystem
        /// </summary>
        public bool EnemyUpgradesRequested;

        //PAUSE
        /// <summary>
        /// True while the pause menu is shown. Opened/closed by CommandSystem (SetPauseMenuOpenCommand).
        /// Can't open while UpgradeShopOpen
        /// </summary>
        public readonly Observable<bool> PauseMenuOpen = new(false);
        /// <summary>
        /// Set by CommandSystem (QuitGameCommand), read by QuitSystem
        /// </summary>
        public bool QuitRequested;
        /// <summary>
        /// While true, App skips systems registered with RegisterPausable
        /// </summary>
        public bool SimulationPaused => UpgradeShopOpen.Value || PauseMenuOpen.Value;

        //SETTINGS
        /// <summary>
        /// Degrees turned per pixel of mouse movement. Loaded/saved by SettingsSystem, set by CommandSystem,
        /// read by PlayerSystem. Not touched by PlayerResetSystem
        /// </summary>
        public readonly Observable<float> MouseSensitivity = new(0f);
        /// <summary>
        /// 0..1 global volume. Loaded/saved by SettingsSystem, set by CommandSystem, applied by AudioSystem
        /// </summary>
        public readonly Observable<float> MasterVolume = new(1f);
        /// <summary>
        /// 0..1 music volume. Loaded/saved by SettingsSystem, set by CommandSystem, applied by MusicSystem
        /// </summary>
        public readonly Observable<float> MusicVolume = new(1f);

        //VIEWMODEL
        /// <summary>
        /// Spawned first-person gun, parented to the main camera. Managed by ViewmodelSystem. Null if none
        /// </summary>
        public GameObject Viewmodel;
        /// <summary>
        /// The gun Viewmodel was spawned for. ViewmodelSystem respawns when this differs from CurrentGun
        /// </summary>
        public GunDefinition ViewmodelGun;
        /// <summary>
        /// Where player projectiles spawn. Read by GunSystem. Null = fire from the camera
        /// </summary>
        public Transform ViewmodelMuzzle;
        /// <summary>
        /// The viewmodel prefab's authored local pose. Set by ViewmodelSystem on spawn, bob offsets from it
        /// </summary>
        public Vector3 ViewmodelRestPosition;
        /// <summary>
        /// Bob sin phase in radians, advanced by horizontal speed. Managed by ViewmodelBobSystem
        /// </summary>
        public float ViewmodelBobPhase;
        /// <summary>
        /// 0..1 smoothed bob amplitude scale. Fades out while airborne/idle. Managed by ViewmodelBobSystem
        /// </summary>
        public float ViewmodelBobWeight;

        //KILLS
        public int EnemiesKilled;

        
        // LEVELS
        public GameObject levelParent;

        #region Enemies
        /// <summary>
        /// Key: enemy spawner object. Value: associated spawner data.
        /// Used by EnemySpawnSystem to spawn enemies + know when a spawner data goes out of scope
        /// </summary>
        public readonly Dictionary<EnemySpawner, EnemySpawnerData> EnemySpawners = new();

        /// <summary>
        /// Number of the current/most recent wave (1-based). 0 = no wave spawned yet.
        /// </summary>
        public readonly Observable<int> CurrentWave = new(0);
        /// <summary>
        /// True while a wave's enemies are alive. False during the intermission between waves.
        /// </summary>
        public bool WaveActive;
        /// <summary>
        /// Seconds spent in the current intermission. Reset when a wave is cleared.
        /// </summary>
        public float WaveIntermissionTimer;

        /// <summary>
        /// A list of every enemy in the scene, sorted by enemy type
        /// </summary>
        public readonly Dictionary<EnemyType, HashSet<EnemyObject>> Enemies = new();
        
        /// <summary>
        /// A list of enemies that were spawned in THIS TICK, cleared after each tick by EnemySpawnSystem
        /// </summary>
        public readonly HashSet<EnemyObject> NewEnemies = new();
        
        /// <summary>
        /// A list of enemies that died THIS TICK, cleared after each tick by EnemyReapSystem
        /// </summary>
        public readonly HashSet<EnemyObject> DeadEnemies = new();

        /// <summary>
        /// Get the visuals for a given enemy type.
        /// Initialized by EnemyVisualsSystem's constructor
        /// </summary>
        public Dictionary<EnemyType, GameObject> EnemyPrefabLookup;

        /// <summary>
        /// Effects attached to each enemy type's visuals. Initialized by EnemyVisualsSystem's constructor
        /// </summary>
        public Dictionary<EnemyType, VfxDefinition[]> EnemyVfxLookup;

        public readonly Dictionary<EnemyObject, GameObject> EnemyVisuals = new();

        /// <summary>
        /// enemies touching the player THIS TICK, cleared at the statr if each new tick by DroneMovementSystem
        /// a future damage system reads this
        /// </summary>
        public readonly HashSet<EnemyObject> PlayerContacts = new();
        
        #endregion

        // PROJECTILES
        /// <summary>
        /// Player and enemy projectiles currently in flight. Moved and removed by ProjectileSystem
        /// </summary>
        public readonly List<Projectile> Projectiles = new();
        /// <summary>
        /// Projectiles queued by ProjectileSpawnAction. Drained and spawned by ProjectileSystem
        /// </summary>
        public readonly List<ProjectileSpawnRequest> ProjectileSpawnRequests = new();
        /// <summary>
        /// Shards upgrades want fired at enemies. Drained by ProcShotSystem on its next tick
        /// </summary>
        public readonly List<ProcShotRequest> ProcShotRequests = new();

        // VFX
        /// <summary>
        /// Effects requested THIS TICK by any system. Drained and cleared by VfxSystem
        /// </summary>
        public readonly List<VfxRequest> VfxRequests = new();

        // AUDIO
        /// <summary>
        /// Sounds requested THIS TICK by any system. Drained and cleared by AudioSystem
        /// </summary>
        public readonly List<AudioRequest> AudioRequests = new();
    }

    /// <summary>
    /// Player values upgrades can change. Written only by PlayerStatsAction.Apply
    /// </summary>
    public class PlayerStats
    {
        public readonly Observable<float> MaxHealth = new(GameState.BasePlayerMaxHealth);
        // Extra jumps allowed while airborne
        public int AirJumps;
        // Scales GameConfig.AirAcceleration. 1 = normal
        public float AirAccelerationMultiplier = 1f;
        // Extra steps each enemy upgrade path shows ahead (added to EnemyUpgradeConfig.lookahead)
        public int EnemyLookaheadBonus;
        // Added to every color an enemy upgrade already costs
        public int EnemyCostSurcharge;
    }

    /// <summary>
    /// Enemy values upgrades can change. Written only by EnemyStatsAction.Apply
    /// </summary>
    public class EnemyStats
    {
        // Scales DroneConfig.maxSpeed. 1 = normal
        public float MoveSpeedMultiplier = 1f;
        // Scales the number of enemies in a wave. 1 = normal
        public float WaveSizeMultiplier = 1f;
        // Fraction of max health regenerated per second. Applied by EnemyRegenSystem
        public float HealthRegenPerSecond;
        // Fraction of max health regenerated as shield per second, up to maxShield. Applied by EnemyRegenSystem
        public float ShieldRegenPerSecond;
    }
}

