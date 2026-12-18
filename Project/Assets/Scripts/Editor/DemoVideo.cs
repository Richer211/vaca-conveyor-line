using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vaca.Conveyors.EditorTools
{
    public static class DemoVideo
    {
        const int Width = 1280;
        const int Height = 720;
        const int Fps = 24;

        public static void Run()
        {
            string frameDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/video-frames"));
            if (Directory.Exists(frameDir))
                Directory.Delete(frameDir, true);
            Directory.CreateDirectory(frameDir);

            var host = new GameObject("Demo Video");
            var library = host.AddComponent<ConveyorLibrary>();
            library.Build();
            if (!string.IsNullOrEmpty(library.LoadErrors))
            {
                Fail(library.LoadErrors);
                return;
            }

            CreateGround(library.ReferenceLength);
            ConfigureLight();
            var camera = ConfigureCamera();
            var simulation = host.AddComponent<ConveyorSimulation>();
            simulation.Library = library;
            simulation.BaseSpeed = Mathf.Max(0.05f, library.ReferenceLength / 4f);

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            var shot = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            int frame = 0;

            void Shoot(float seconds, float yaw, float pitch)
            {
                int count = Mathf.Max(1, Mathf.RoundToInt(seconds * Fps));
                for (int i = 0; i < count; i++)
                {
                    simulation.Step(1f / Fps);
                    Aim(camera, yaw, pitch, library.ReferenceLength);
                    Capture(camera, rt, shot, Path.Combine(frameDir, "frame_" + frame.ToString("D4") + ".png"));
                    frame++;
                }
            }

            Shoot(1.2f, 48f, 32f);
            var first = simulation.CreateOnGround(ConveyorKind.Generic, Vector3.zero, 0f);
            Shoot(1.3f, 48f, 32f);
            ConveyorSegment previous = first;
            previous = PlaceSnapped(simulation, previous, ConveyorKind.Short, camera, rt, shot, frameDir, ref frame, 52f);
            previous = PlaceSnapped(simulation, previous, ConveyorKind.Incline, camera, rt, shot, frameDir, ref frame, 62f);
            PlaceSnapped(simulation, previous, ConveyorKind.Generic, camera, rt, shot, frameDir, ref frame, 70f);

            int travel = 14 * Fps;
            for (int i = 0; i < travel; i++)
            {
                float u = i / (float)travel;
                simulation.Step(1f / Fps);
                Aim(camera, Mathf.Lerp(58f, 78f, u), Mathf.Lerp(28f, 24f, u), library.ReferenceLength);
                Capture(camera, rt, shot, Path.Combine(frameDir, "frame_" + frame.ToString("D4") + ".png"));
                frame++;
            }

            Object.DestroyImmediate(shot);
            rt.Release();
            string note = "frames=" + frame + "\n" + frameDir;
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/video.txt")), "PASS\n" + note);
            Debug.Log("[VACA] video frames " + frame);
            EditorApplication.Exit(frame > 30 ? 0 : 1);
        }

        static ConveyorSegment PlaceSnapped(
            ConveyorSimulation simulation,
            ConveyorSegment previous,
            ConveyorKind kind,
            Camera camera,
            RenderTexture rt,
            Texture2D shot,
            string frameDir,
            ref int frame,
            float yaw)
        {
            var segment = simulation.Library.SpawnSegment(kind, false);
            PoseUtil.Align(segment.transform, segment.Entry, previous.Exit.position, previous.Exit.rotation);
            Vector3 targetPos = segment.transform.position;
            Quaternion targetRot = segment.transform.rotation;
            Vector3 back = Vector3.ProjectOnPlane(-previous.Exit.forward, Vector3.up).normalized;
            if (back.sqrMagnitude < 0.01f)
                back = Vector3.back;
            Vector3 side = Vector3.Cross(Vector3.up, back);
            Vector3 startPos = targetPos + back * 2.6f + side * 1.2f + Vector3.up * 0.45f;
            Quaternion startRot = Quaternion.Euler(0f, yaw, 0f) * targetRot;

            int approach = Mathf.RoundToInt(1.15f * Fps);
            for (int i = 0; i < approach; i++)
            {
                float u = Mathf.SmoothStep(0f, 1f, (i + 1f) / approach);
                segment.transform.SetPositionAndRotation(Vector3.Lerp(startPos, targetPos, u), Quaternion.Slerp(startRot, targetRot, u));
                simulation.Step(1f / Fps);
                Aim(camera, yaw, 30f, simulation.Library.ReferenceLength);
                Capture(camera, rt, shot, Path.Combine(frameDir, "frame_" + frame.ToString("D4") + ".png"));
                frame++;
            }

            segment.transform.SetPositionAndRotation(targetPos, targetRot);
            simulation.Register(segment);
            simulation.Link(previous, segment);
            segment.UpdateSupport();

            int hold = Mathf.RoundToInt(0.7f * Fps);
            for (int i = 0; i < hold; i++)
            {
                simulation.Step(1f / Fps);
                Aim(camera, yaw, 30f, simulation.Library.ReferenceLength);
                Capture(camera, rt, shot, Path.Combine(frameDir, "frame_" + frame.ToString("D4") + ".png"));
                frame++;
            }

            return segment;
        }

        static void Aim(Camera camera, float yaw, float pitch, float referenceLength)
        {
            bool any = false;
            Bounds bounds = new Bounds(Vector3.zero, Vector3.one * referenceLength);
            foreach (var segment in Object.FindObjectsByType<ConveyorSegment>(FindObjectsSortMode.None))
            {
                if (!segment.gameObject.activeInHierarchy || segment.IsPreview)
                    continue;
                if (!any)
                {
                    bounds = segment.WorldBounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(segment.WorldBounds);
                }
            }

            float distance = any
                ? Mathf.Clamp(bounds.extents.magnitude * 2.35f, referenceLength * 2.2f, referenceLength * 12f)
                : referenceLength * 6f;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            camera.transform.SetPositionAndRotation(bounds.center + rotation * new Vector3(0f, 0f, -distance), rotation);
        }

        static void Capture(Camera camera, RenderTexture rt, Texture2D shot, string path)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = rt;
            shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            shot.Apply(false);
            File.WriteAllBytes(path, shot.EncodeToPNG());
            RenderTexture.active = null;
        }

        static void CreateGround(float referenceLength)
        {
            float size = Mathf.Max(40f, referenceLength * 28f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(size / 10f, 1f, size / 10f);
            var renderer = ground.GetComponent<Renderer>();
            renderer.sharedMaterial = UrpMaterialUtility.Grid(referenceLength, size);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void ConfigureLight()
        {
            var sun = Object.FindAnyObjectByType<Light>();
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

        static Camera ConfigureCamera()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                camera = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
            }

            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.73f, 0.76f, 0.78f);
            camera.fieldOfView = 42f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 500f;
            camera.allowHDR = false;
            return camera;
        }

        static void Fail(string message)
        {
            Debug.LogError("[VACA] video failed: " + message);
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/video.txt")), "FAIL\n" + message);
            EditorApplication.Exit(1);
        }
    }
}
