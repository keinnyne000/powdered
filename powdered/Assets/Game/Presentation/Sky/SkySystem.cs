using Game.Core;
using Game.Core.Sky;
using UnityEngine;

namespace Game.Presentation.Sky
{
    /// <summary>
    /// Keeps the low-poly sun mesh pinned in the sky opposite the main light, at a fixed
    /// distance from the camera (no parallax), and snaps its rotation at a fixed interval.
    /// The sun is a real mesh, not part of the skybox shader, so the outline pass sees it.
    /// Also spawns procedural puff-cluster clouds (CloudMeshBuilder), drifts them around the
    /// camera at a fixed distance, and rebuilds each one's mesh at a stepped billow rate.
    /// </summary>
    public sealed class SkySystem : IPresentationSystem
    {
        readonly GameConfig _config;
        readonly SkyState _sky;

        public SkySystem(GameConfig config, SkyState sky)
        {
            _config = config;
            _sky = sky;

            _sky.SunLight = RenderSettings.sun;
            if (_sky.SunLight == null)
                Debug.LogWarning("SkySystem: no Sun Source set in Lighting settings; the sun will not be placed");

            SpawnClouds();

            if (config.SunPrefab == null)
            {
                Debug.LogWarning("SkySystem: GameConfig has no sun prefab; the sun will not be drawn");
                return;
            }
            _sky.Sun = Object.Instantiate(config.SunPrefab).transform;
            _sky.Sun.name = "Sun";
        }

        void SpawnClouds()
        {
            var material = _config.CloudMaterial;
            if (material == null)
            {
                Debug.LogWarning("SkySystem: GameConfig has no cloud material; no clouds will be drawn");
                return;
            }

            Vector2 lane = _config.CloudLaneRange;
            Vector2 scale = _config.CloudScaleRange;
            Vector2 drift = _config.CloudDriftRange;
            Vector2 altitude = _config.CloudAltitudeRange;
            float jitter = _config.CloudDriftJitter;
            _sky.Clouds = new Cloud[_config.CloudCount];
            for (int i = 0; i < _sky.Clouds.Length; i++)
            {
                var puffs = CloudMeshBuilder.Layout(_config, Random.Range(int.MinValue, int.MaxValue));
                var mesh = new Mesh { name = "Cloud" };
                mesh.MarkDynamic();
                CloudMeshBuilder.Write(mesh, puffs, 0f, _config);

                var go = new GameObject("Cloud");
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                float height = Random.value; // normalised altitude
                var t = go.transform;
                t.localScale = Vector3.one * Random.Range(scale.x, scale.y);
                // Upright, random heading; set once so clouds translate along their arc without spinning.
                t.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                _sky.Clouds[i] = new Cloud
                {
                    Transform = t,
                    Mesh = mesh,
                    Puffs = puffs,
                    // Random start so clouds rebuild on different frames.
                    StepTimer = Random.Range(0f, _config.CloudStepInterval),
                    Arc = Random.Range(0f, 180f),
                    Lane = Random.Range(lane.x, lane.y),
                    Altitude = Mathf.Lerp(altitude.x, altitude.y, height),
                    // Higher clouds move faster.
                    Speed = Mathf.Lerp(drift.x, drift.y, height) * (1f + Random.Range(-jitter, jitter)),
                };
            }
        }

        public void Present(float dt)
        {
            var cam = Camera.main;
            if (cam == null)
                return;

            // Clouds: travel around the world Z axis from the +X horizon, overhead, to the -X horizon,
            // at a fixed distance from the camera (no parallax). Lane tilts each arc toward +/-Z.
            // On reaching the far horizon a cloud wraps back to the near one.
            Vector3 camPos = cam.transform.position;
            float cloudInterval = _config.CloudStepInterval;
            var clouds = _sky.Clouds;
            for (int i = 0; i < clouds.Length; i++)
            {
                ref var cloud = ref clouds[i];
                if (cloud.Transform == null)
                    continue;

                cloud.Arc = Mathf.Repeat(cloud.Arc + cloud.Speed * dt, 180f);
                Vector3 dir = Quaternion.Euler(0f, 0f, cloud.Arc) * Quaternion.Euler(0f, -cloud.Lane, 0f) * Vector3.right;
                cloud.Transform.position = camPos + dir * cloud.Altitude;

                // Stop-motion billow: rebuild the mesh at a fixed step, with stepped time.
                cloud.StepTimer += dt;
                if (cloud.StepTimer < cloudInterval)
                    continue;
                int billowSteps = Mathf.FloorToInt(cloud.StepTimer / cloudInterval);
                cloud.StepTimer -= billowSteps * cloudInterval;
                cloud.BillowTime += billowSteps * cloudInterval;
                CloudMeshBuilder.Write(cloud.Mesh, cloud.Puffs, cloud.BillowTime, _config);
            }

            var sun = _sky.Sun;
            if (sun == null || _sky.SunLight == null)
                return;

            float distance = _config.SunDistance;
            sun.position = cam.transform.position - _sky.SunLight.transform.forward * distance;
            sun.localScale = Vector3.one * (2f * distance * Mathf.Tan(0.5f * _config.SunAngularDiameter * Mathf.Deg2Rad));

            _sky.StepTimer += dt;
            float interval = _config.SunStepInterval;
            if (_sky.StepTimer < interval)
                return;

            int steps = Mathf.FloorToInt(_sky.StepTimer / interval);
            _sky.StepTimer -= steps * interval;
            sun.rotation = Quaternion.AngleAxis(steps * _config.SunStepDegrees, _config.SunTumbleAxis) * sun.rotation;
        }
    }
}
