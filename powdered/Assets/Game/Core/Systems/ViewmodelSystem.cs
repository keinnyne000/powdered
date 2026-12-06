using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Core.Systems
{
    /// <summary>
    /// Creates the overlay camera that draws the first-person gun, and spawns CurrentGun's viewmodel
    /// under the main camera whenever the gun changes. Writes the muzzle to GameState for GunSystem.
    /// Must be registered after PlayerSystem and before GunSystem
    /// </summary>
    public class ViewmodelSystem : ISimulationSystem
    {
        const string LayerName = "Viewmodel";
        const string MuzzleName = "Muzzle";

        readonly GameState _state;
        readonly int _layer;

        public ViewmodelSystem(GameState state, GameConfig config)
        {
            _state = state;
            _layer = LayerMask.NameToLayer(LayerName);

            Camera main = Camera.main;
            if (main == null)
            {
                Debug.LogWarning("ViewmodelSystem: no main camera, viewmodel camera not created");
                return;
            }

            if (_layer < 0)
            {
                Debug.LogWarning($"ViewmodelSystem: no '{LayerName}' layer, the viewmodel will render with the main camera");
                return;
            }

            var cameraObject = new GameObject("ViewmodelCamera");
            cameraObject.transform.SetParent(main.transform, false);

            var viewmodelCamera = cameraObject.AddComponent<Camera>();
            viewmodelCamera.cullingMask = 1 << _layer;
            viewmodelCamera.nearClipPlane = 0.01f;
            viewmodelCamera.fieldOfView = config.ViewmodelFov;

            var overlayData = viewmodelCamera.GetUniversalAdditionalCameraData();
            overlayData.renderType = CameraRenderType.Overlay;
            overlayData.renderShadows = false;
            // clearDepth is read-only in URP and defaults to true, so the gun draws over the world

            main.GetUniversalAdditionalCameraData().cameraStack.Add(viewmodelCamera);
            main.cullingMask &= ~(1 << _layer);
        }

        public void Tick(float deltaTime)
        {
            if (_state.CurrentGun == _state.ViewmodelGun)
                return;

            if (_state.Viewmodel != null)
                Object.Destroy(_state.Viewmodel);
            _state.Viewmodel = null;
            _state.ViewmodelMuzzle = null;
            _state.ViewmodelGun = _state.CurrentGun;

            Camera main = Camera.main;
            GameObject prefab = _state.CurrentGun != null ? _state.CurrentGun.ViewmodelPrefab : null;
            if (prefab == null || main == null)
                return;

            // Instantiate with parent keeps the prefab's authored local pose (camera space)
            var viewmodel = Object.Instantiate(prefab, main.transform, false);
            viewmodel.name = prefab.name + "Viewmodel";
            if (_layer >= 0)
                foreach (var child in viewmodel.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = _layer;

            _state.Viewmodel = viewmodel;
            _state.ViewmodelRestPosition = viewmodel.transform.localPosition;
            _state.ViewmodelMuzzle = viewmodel.transform.Find(MuzzleName);
            if (_state.ViewmodelMuzzle == null)
                Debug.LogWarning($"ViewmodelSystem: '{prefab.name}' has no direct child named '{MuzzleName}', firing from the camera");
        }
    }
}
