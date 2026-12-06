using System;
using System.Collections.Generic;
using Game.Core.Enemies;
using Game.Core.Guns;
using Game.Core.Systems;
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

        [Header("Upgrades")]
        [SerializeField] private UpgradeConfig upgradeConfig;

        [Header("Footsteps")]
        [SerializeField] private AudioClip[] footstepClips;
        [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.6f;
        [Tooltip("Distance walked between steps")]
        [SerializeField, Min(0.1f)] private float footstepDistance = 2f;

        [Header("Player Health")]
        [Tooltip("Seconds without being hit before health starts regenerating")]
        [SerializeField, Min(0f)] private float healthRegenDelay = 3f;
        [Tooltip("Health restored per second once regenerating")]
        [SerializeField, Min(0f)] private float healthRegenPerSecond = 25f;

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


        // This pattern exposes a read only method to get each field
        public GameObject PlayerPrefab => playerPrefab;
        public GunDefinition StartingGun => startingGun;
        public LevelData LevelData => levelData;
        public float HealthRegenDelay => healthRegenDelay;
        public float HealthRegenPerSecond => healthRegenPerSecond;
        public float ViewmodelFov => viewmodelFov;
        public Vector2 BobAmplitude => bobAmplitude;
        public float BobCyclesPerMeter => bobCyclesPerMeter;
        public float BobReferenceSpeed => bobReferenceSpeed;
        public float BobBlendSpeed => bobBlendSpeed;



        // Enemies
        public EnemySpawnSystemConfig EnemySpawnSystemConfig => enemySpawnSystemConfig;
        public GameObject EnemyPrefab => enemyPrefab;
        public List<EnemyVisualLookup> EnemyVisualLookups => enemyVisualLookups;

        public DroneConfig DroneConfig => droneConfig;

        // Upgrades
        public UpgradeConfig UpgradeConfig => upgradeConfig;

        public AudioClip[] FootstepClips => footstepClips;
        public float FootstepVolume => footstepVolume;
        public float StepDistance => footstepDistance;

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
    }
}