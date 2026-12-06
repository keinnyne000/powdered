using Game.Core;
using Game.Core.Sky;
using UnityEngine;

namespace Game.Presentation.Sky
{
    /// <summary>
    /// Keeps the low-poly sun mesh pinned in the sky opposite the main light, at a fixed
    /// distance from the camera (no parallax), and snaps its rotation at a fixed interval.
    /// The sun is a real mesh, not part of the skybox shader, so the outline pass sees it.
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

            if (config.SunPrefab == null)
            {
                Debug.LogWarning("SkySystem: GameConfig has no sun prefab; the sun will not be drawn");
                return;
            }
            _sky.Sun = Object.Instantiate(config.SunPrefab).transform;
            _sky.Sun.name = "Sun";
        }

        public void Present(float dt)
        {
            var sun = _sky.Sun;
            var cam = Camera.main;
            if (sun == null || _sky.SunLight == null || cam == null)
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
