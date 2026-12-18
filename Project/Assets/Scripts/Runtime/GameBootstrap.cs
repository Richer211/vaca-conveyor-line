using UnityEngine;
using UnityEngine.Rendering;

namespace Vaca.Conveyors
{
    public class GameBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<GameBootstrap>() != null)
                return;
            var host = new GameObject("Conveyor Game");
            host.AddComponent<GameBootstrap>();
        }

        void Start()
        {
            if (!PoseUtil.SelfCheck())
                Debug.LogError("Snap alignment self-check failed.");

            var library = gameObject.AddComponent<ConveyorLibrary>();
            library.Build();

            CreateGround(library.ReferenceLength);
            var cameraRig = ConfigureCamera(library.ReferenceLength);
            ConfigureLight();

            var simulation = gameObject.AddComponent<ConveyorSimulation>();
            simulation.Library = library;
            simulation.CameraRig = cameraRig;
            simulation.BaseSpeed = Mathf.Max(0.05f, library.ReferenceLength / 4f);

            var placement = gameObject.AddComponent<PlacementController>();
            placement.Library = library;
            placement.Simulation = simulation;
            placement.CameraRig = cameraRig;
            placement.Init();

            var hud = gameObject.AddComponent<GameHud>();
            hud.Placement = placement;
            hud.Simulation = simulation;
            hud.Library = library;

            if (!string.IsNullOrEmpty(library.LoadErrors))
                simulation.Status = "Some models did not load. See the panel.";
        }

        static void CreateGround(float referenceLength)
        {
            float size = Mathf.Max(40f, referenceLength * 28f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            ground.transform.localScale = new Vector3(size / 10f, 1f, size / 10f);
            ground.AddComponent<GroundMarker>();
            var renderer = ground.GetComponent<Renderer>();
            renderer.sharedMaterial = UrpMaterialUtility.Grid(referenceLength, size);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static BuilderCamera ConfigureCamera(float referenceLength)
        {
            var camera = Camera.main;
            if (camera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                camera = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
                cameraObject.AddComponent<AudioListener>();
            }

            var rig = camera.GetComponent<BuilderCamera>();
            if (rig == null)
                rig = camera.gameObject.AddComponent<BuilderCamera>();
            rig.Configure(referenceLength);
            return rig;
        }

        static void ConfigureLight()
        {
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            Light sun = null;
            foreach (var light in lights)
            {
                if (light.type == LightType.Directional)
                {
                    sun = light;
                    break;
                }
            }

            if (sun == null)
            {
                var lightObject = new GameObject("Directional Light");
                sun = lightObject.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            sun.intensity = 1.25f;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.44f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.22f, 0.21f);
        }
    }
}
