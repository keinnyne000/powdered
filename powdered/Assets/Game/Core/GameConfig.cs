using System;
using System.Collections.Generic;
using Game.Core.Audio;
using Game.Core.Enemies;
using Game.Core.Guns;
using Game.Core.Systems;
using Game.Core.Vfx;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Core
{
    /// <summary>
    /// Game config asset, stores all unity-exposed game settings
    /// </summary>
    [Serializable]
    [CreateAssetMenu(menuName = "Game Config", fileName = "newGameConfig")]
    public class GameConfig : ScriptableObject
    {
        // Private fields, protects settings from being accidentally changed at runtime
        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private GunDefinition startingGun;
        [SerializeField] private LevelData levelData;

        [Header("Enemies")]
        [SerializeField] private DroneConfig droneConfig;
        [SerializeField] private EnemySpawnSystemConfig enemySpawnSystemConfig;

        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private List<EnemyVisualLookup> enemyVisualLookups;

        [Header("Enemy Health Bars")]
        [Tooltip("Bars are hidden for enemies farther than this from the camera")]
        [SerializeField, Min(0f)] private float enemyHealthBarMaxDistance = 80f;
        [Tooltip("World-space height above the enemy's pivot the bar is drawn at")]
        [SerializeField] private float enemyHealthBarHeightOffset = 1.5f;

        [Header("Upgrades")]
        [SerializeField] private UpgradeConfig upgradeConfig;
        [SerializeField] private EnemyUpgradeConfig enemyUpgradeConfig;

        [Header("Footsteps")]
        [SerializeField] private AudioClip[] footstepClips;
        [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.6f;
        [Tooltip("Distance walked between steps")]
        [SerializeField, Min(0.1f)] private float footstepDistance = 2f;

        [Header("Music")]
        [Tooltip("Looped for the whole session. Loops the entire clip: start/end offsets are ignored")]
        [SerializeField] private AudioDefinition musicTrack;
        [Tooltip("Low-pass cutoff while paused/in a menu (Hz)")]
        [SerializeField, Range(10f, 22000f)] private float muffledCutoff = 800f;
        [Tooltip("Volume multiplier while paused/in a menu")]
        [SerializeField, Range(0f, 1f)] private float muffledVolume = 0.5f;
        [Tooltip("Distortion level while paused/in a menu")]
        [SerializeField, Range(0f, 1f)] private float muffledDistortion = 0.15f;
        [Tooltip("How fast the music blends between clear and muffled (blend per second; 4 = 0.25s)")]
        [SerializeField, Min(0.01f)] private float muffleBlendSpeed = 4f;

        [Header("Ambient")]
        [Tooltip("Adaptive looping layers + wave stingers. Shares MusicVolume and the music muffle. Optional")]
        [SerializeField] private AmbientDefinition ambient;

        [Header("Crowd")]
        [Tooltip("Camera flashes and confetti in the stands, driven by ambient intensity. Optional")]
        [SerializeField] private CrowdDefinition crowd;

        [Header("Damage Flash")]
        [Tooltip("Seconds for the red edge flash to fade out after the player takes damage")]
        [SerializeField, Min(0.01f)] private float damageFlashDuration = 0.4f;
        [Tooltip("Opacity of the red edge flash at the moment of the hit")]
        [SerializeField, Range(0f, 1f)] private float damageFlashMaxOpacity = 0.6f;

        [Header("Movement")]
        [Tooltip("Ground speed reached when holding a direction (m/s)")]
        [SerializeField, Min(0f)] private float maxWalkSpeed = 5.5f;
        [Tooltip("How fast the player reaches walk speed on the ground (m/s²)")]
        [SerializeField, Min(0f)] private float groundAcceleration = 70f;
        [Tooltip("How fast the player stops on the ground with no input (m/s²)")]
        [SerializeField, Min(0f)] private float groundDeceleration = 60f;
        [Tooltip("How fast speed above walk speed (knockback, dash) bleeds off on the ground (m/s²)")]
        [SerializeField, Min(0f)] private float groundOverspeedDeceleration = 20f;
        [Tooltip("How fast input adds speed while airborne (m/s²)")]
        [SerializeField, Min(0f)] private float airAcceleration = 40f;
        [Tooltip("Input can't push airborne speed past this in the held direction. Faster momentum is kept (m/s)")]
        [SerializeField, Min(0f)] private float airMaxSpeed = 5.5f;
        [SerializeField, Min(0f)] private float jumpForce = 8f;
        [SerializeField, Min(0f)] private float gravity = 20f;
        [Tooltip("Degrees turned per pixel of mouse movement")]
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.15f;

        [Header("Viewmodel")]
        [Tooltip("Field of view of the overlay camera that draws the first-person gun")]
        [SerializeField, Range(30f, 110f)] private float viewmodelFov = 60f;
        [Tooltip("Local-space bob offset (x sideways, y vertical) at the reference speed")]
        [SerializeField] private Vector2 bobAmplitude = new Vector2(0.015f, 0.01f);
        [Tooltip("Sideways bob cycles per meter walked. Vertical bobs twice per cycle")]
        [SerializeField, Min(0f)] private float bobCyclesPerMeter = 0.25f;
        [Tooltip("Horizontal speed at which the bob reaches full amplitude")]
        [SerializeField, Min(0.01f)] private float bobReferenceSpeed = 5.5f;
        [Tooltip("How fast the bob eases in/out (weight per second)")]
        [SerializeField, Min(0f)] private float bobBlendSpeed = 8f;

        [Header("Sky")]
        [Tooltip("Low-poly sun mesh (emissive Toon material, no shadows), placed opposite the Lighting Sun Source")]
        [SerializeField] private GameObject sunPrefab;
        [Tooltip("Distance from the camera the sun is drawn at. Must stay below the camera far plane")]
        [SerializeField, Min(1f)] private float sunDistance = 900f;
        [Tooltip("Apparent size of the sun (degrees)")]
        [SerializeField, Range(0.5f, 45f)] private float sunAngularDiameter = 8f;
        [Tooltip("Seconds between rotation snaps")]
        [SerializeField, Min(0.01f)] private float sunStepInterval = 0.5f;
        [Tooltip("Degrees turned per snap. Avoid divisors of 72/120 so the silhouette doesn't repeat")]
        [SerializeField] private float sunStepDegrees = 23f;
        [Tooltip("World axis the sun tumbles around; tilted so each snap shows a new silhouette")]
        [SerializeField] private Vector3 sunTumbleAxis = new Vector3(0.3f, 1f, 0.5f);
        [Tooltip("Toon palette material for the procedural clouds. Its palette must have no detail textures (world-space decals would slide on moving clouds)")]
        [SerializeField] private Material cloudMaterial;
        [Tooltip("Palette entries (0 = top-left) puffs cycle through. Two near-identical whites make ID-edge lines between puffs")]
        [SerializeField] private int[] cloudPaletteIndices = { 0 };
        [SerializeField, Min(0)] private int cloudCount = 12;
        [Tooltip("Min/max puffs per cloud (inclusive)")]
        [SerializeField] private Vector2Int cloudPuffCountRange = new Vector2Int(4, 8);
        [Tooltip("Min/max puff radius in unit space; the core puff gets the max, outer puffs shrink toward the min")]
        [SerializeField] private Vector2 cloudPuffRadiusRange = new Vector2(0.25f, 0.6f);
        [Tooltip("Half-extents (unit space) of the ellipsoid puff centres are placed in")]
        [SerializeField] private Vector3 cloudPuffSpread = new Vector3(1.2f, 0.25f, 0.6f);
        [Tooltip("Vertices below this height (unit space) are clamped up to it, giving a flat base")]
        [SerializeField] private float cloudBottomY = -0.15f;
        [Tooltip("Icosphere subdivisions per puff: 0 = 20 triangles, 1 = 80, 2 = 320")]
        [SerializeField, Range(0, 2)] private int cloudPuffSubdivisions = 1;
        [Tooltip("Seconds between each cloud's billow rebuilds (stop-motion rate)")]
        [SerializeField, Min(0.01f)] private float cloudStepInterval = 0.25f;
        [Tooltip("Puff radius change, as a fraction of its base radius. 0 = static shapes")]
        [SerializeField, Min(0f)] private float cloudBillowAmount = 0.15f;
        [Tooltip("Puff centre wander (unit space)")]
        [SerializeField, Min(0f)] private float cloudBillowDrift = 0.05f;
        [Tooltip("Noise frequency over billow time")]
        [SerializeField, Min(0f)] private float cloudBillowSpeed = 0.3f;
        [Tooltip("Min/max cloud altitude: distance from the camera. Higher = farther and faster. Keep max below sun distance (clouds pass in front of the sun) and the camera far plane")]
        [SerializeField] private Vector2 cloudAltitudeRange = new Vector2(600f, 850f);
        [Tooltip("Min/max degrees each cloud's horizon-to-horizon arc (around world Z) is tilted toward +Z/-Z")]
        [SerializeField] private Vector2 cloudLaneRange = new Vector2(-60f, 60f);
        [Tooltip("Min/max uniform scale from the unit-space generated cloud to world size")]
        [SerializeField] private Vector2 cloudScaleRange = new Vector2(30f, 60f);
        [Tooltip("Drift speed (degrees of arc per second) at the lowest -> highest altitude")]
        [SerializeField] private Vector2 cloudDriftRange = new Vector2(0.3f, 0.8f);
        [Tooltip("Random +/- fraction applied to the altitude-mapped speed so clouds at the same height don't move in lockstep")]
        [SerializeField, Range(0f, 1f)] private float cloudDriftJitter = 0.1f;


        // This pattern exposes a read only method to get each field
        public GameObject PlayerPrefab => playerPrefab;
        public GunDefinition StartingGun => startingGun;
        public LevelData LevelData => levelData;
        public float DamageFlashDuration => damageFlashDuration;
        public float DamageFlashMaxOpacity => damageFlashMaxOpacity;
        public float MaxWalkSpeed => maxWalkSpeed;
        public float GroundAcceleration => groundAcceleration;
        public float GroundDeceleration => groundDeceleration;
        public float GroundOverspeedDeceleration => groundOverspeedDeceleration;
        public float AirAcceleration => airAcceleration;
        public float AirMaxSpeed => airMaxSpeed;
        public float JumpForce => jumpForce;
        public float Gravity => gravity;
        public float MouseSensitivity => mouseSensitivity;
        public float ViewmodelFov => viewmodelFov;
        public Vector2 BobAmplitude => bobAmplitude;
        public float BobCyclesPerMeter => bobCyclesPerMeter;
        public float BobReferenceSpeed => bobReferenceSpeed;
        public float BobBlendSpeed => bobBlendSpeed;

        // Sky
        public GameObject SunPrefab => sunPrefab;
        public float SunDistance => sunDistance;
        public float SunAngularDiameter => sunAngularDiameter;
        public float SunStepInterval => sunStepInterval;
        public float SunStepDegrees => sunStepDegrees;
        public Vector3 SunTumbleAxis => sunTumbleAxis;
        public Material CloudMaterial => cloudMaterial;
        public int[] CloudPaletteIndices => cloudPaletteIndices;
        public int CloudCount => cloudCount;
        public Vector2Int CloudPuffCountRange => cloudPuffCountRange;
        public Vector2 CloudPuffRadiusRange => cloudPuffRadiusRange;
        public Vector3 CloudPuffSpread => cloudPuffSpread;
        public float CloudBottomY => cloudBottomY;
        public int CloudPuffSubdivisions => cloudPuffSubdivisions;
        public float CloudStepInterval => cloudStepInterval;
        public float CloudBillowAmount => cloudBillowAmount;
        public float CloudBillowDrift => cloudBillowDrift;
        public float CloudBillowSpeed => cloudBillowSpeed;
        public Vector2 CloudAltitudeRange => cloudAltitudeRange;
        public Vector2 CloudLaneRange => cloudLaneRange;
        public Vector2 CloudScaleRange => cloudScaleRange;
        public Vector2 CloudDriftRange => cloudDriftRange;
        public float CloudDriftJitter => cloudDriftJitter;



        // Enemies
        public EnemySpawnSystemConfig EnemySpawnSystemConfig => enemySpawnSystemConfig;
        public GameObject EnemyPrefab => enemyPrefab;
        public List<EnemyVisualLookup> EnemyVisualLookups => enemyVisualLookups;
        public float EnemyHealthBarMaxDistance => enemyHealthBarMaxDistance;
        public float EnemyHealthBarHeightOffset => enemyHealthBarHeightOffset;

        public DroneConfig DroneConfig => droneConfig;

        // Upgrades
        public UpgradeConfig UpgradeConfig => upgradeConfig;
        public EnemyUpgradeConfig EnemyUpgradeConfig => enemyUpgradeConfig;

        public AudioClip[] FootstepClips => footstepClips;
        public float FootstepVolume => footstepVolume;
        public float StepDistance => footstepDistance;

        // Music
        public AudioDefinition MusicTrack => musicTrack;
        public float MuffledCutoff => muffledCutoff;
        public float MuffledVolume => muffledVolume;
        public float MuffledDistortion => muffledDistortion;
        public float MuffleBlendSpeed => muffleBlendSpeed;
        public AmbientDefinition Ambient => ambient;

        // Crowd
        public CrowdDefinition Crowd => crowd;

    }

    [System.Serializable]
    public class LevelData
    {
        public GameObject prefab;
    }

    [System.Serializable]
    public class EnemyVisualLookup
    {
        public EnemyType type;
        public GameObject prefab;
        [Tooltip("Continuous effects that follow the spawned visual until it is destroyed")]
        public VfxDefinition[] attachedVfx;
    }
}