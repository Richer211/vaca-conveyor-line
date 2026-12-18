using UnityEngine;
using UnityEngine.Rendering;

namespace Vaca.Conveyors
{
    public class ConveyorSegment : MonoBehaviour
    {
        public ConveyorKind Kind;
        public int Id;
        public Transform Entry;
        public Transform Exit;
        public ConveyorSegment Next;
        public ConveyorSegment Previous;
        public float BeltWidth = 1f;
        public Bounds LocalBounds;
        public bool IsPreview;

        Material flowMaterial;
        MeshRenderer flowRenderer;
        GameObject pillar;
        static Mesh sphereMesh;
        static Mesh cubeMesh;

        public float Length
        {
            get
            {
                if (Entry == null || Exit == null)
                    return 0f;
                return Vector3.Distance(Entry.position, Exit.position);
            }
        }

        public Bounds WorldBounds
        {
            get
            {
                Vector3 center = LocalBounds.center;
                Vector3 extents = LocalBounds.extents;
                var bounds = new Bounds(transform.TransformPoint(center + new Vector3(extents.x, extents.y, extents.z)), Vector3.zero);
                bounds.Encapsulate(transform.TransformPoint(center + new Vector3(extents.x, extents.y, -extents.z)));
                bounds.Encapsulate(transform.TransformPoint(center + new Vector3(extents.x, -extents.y, extents.z)));
                bounds.Encapsulate(transform.TransformPoint(center + new Vector3(extents.x, -extents.y, -extents.z)));
                bounds.Encapsulate(transform.TransformPoint(center + new Vector3(-extents.x, extents.y, extents.z)));
                bounds.Encapsulate(transform.TransformPoint(center + new Vector3(-extents.x, extents.y, -extents.z)));
                bounds.Encapsulate(transform.TransformPoint(center + new Vector3(-extents.x, -extents.y, extents.z)));
                bounds.Encapsulate(transform.TransformPoint(center + new Vector3(-extents.x, -extents.y, -extents.z)));
                return bounds;
            }
        }

        public void Setup(Vector3 entryLocal, Vector3 exitLocal, float beltWidth, Bounds localBounds)
        {
            BeltWidth = Mathf.Max(0.05f, beltWidth);
            LocalBounds = localBounds;
            Vector3 travel = exitLocal - entryLocal;
            Entry = CreateSocket("Entry", entryLocal, travel);
            Exit = CreateSocket("Exit", exitLocal, travel);

            var collider = gameObject.AddComponent<BoxCollider>();
            collider.center = localBounds.center;
            collider.size = localBounds.size;

            BuildMarkers();
            BuildFlow(travel.magnitude);
        }

        public void SetPreview(bool preview)
        {
            IsPreview = preview;
            var collider = GetComponent<BoxCollider>();
            if (collider != null)
                collider.enabled = !preview;
            if (preview && pillar != null)
                pillar.SetActive(false);
        }

        public void CloneFlowMaterial()
        {
            if (flowRenderer == null || flowRenderer.sharedMaterial == null)
                return;
            flowMaterial = new Material(flowRenderer.sharedMaterial);
            flowRenderer.sharedMaterial = flowMaterial;
        }

        public void SetPreviewState(bool snapped, bool blocked)
        {
            if (flowMaterial == null)
                return;
            Color color = blocked
                ? new Color(1f, 0.28f, 0.22f, 0.9f)
                : snapped
                    ? new Color(0.25f, 1f, 0.45f, 0.95f)
                    : new Color(0.15f, 0.85f, 1f, 0.8f);
            SetFlowColor(color);
        }

        public void SetHighlight(bool on)
        {
            if (IsPreview || flowMaterial == null)
                return;
            SetFlowColor(on
                ? new Color(1f, 0.78f, 0.25f, 0.95f)
                : new Color(0.15f, 0.85f, 1f, 0.9f));
        }

        public Vector3 GetPoint(float t)
        {
            float lift = BeltWidth * 0.012f;
            return Vector3.Lerp(Entry.position, Exit.position, Mathf.Clamp01(t)) + Vector3.up * lift;
        }

        public Quaternion GetRotation()
        {
            Vector3 direction = Exit.position - Entry.position;
            if (direction.sqrMagnitude < 0.000001f)
                return transform.rotation;
            direction.Normalize();
            Vector3 up = Vector3.up;
            if (Mathf.Abs(Vector3.Dot(direction, up)) > 0.98f)
                up = transform.right;
            return Quaternion.LookRotation(direction, up);
        }

        public float MinVisualWorldY()
        {
            var visual = transform.Find("Visual");
            if (visual == null)
                return transform.position.y;
            float min = float.PositiveInfinity;
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
                min = Mathf.Min(min, renderer.bounds.min.y);
            return min;
        }

        public void UpdateSupport()
        {
            if (IsPreview)
            {
                if (pillar != null)
                    pillar.SetActive(false);
                return;
            }

            float minY = MinVisualWorldY();
            if (float.IsInfinity(minY))
                return;

            if (minY > 0.12f)
            {
                if (pillar == null)
                {
                    pillar = new GameObject("Support");
                    pillar.AddComponent<MeshFilter>().sharedMesh = SharedCube();
                    var renderer = pillar.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = UrpMaterialUtility.Solid(new Color(0.32f, 0.34f, 0.37f));
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }

                float height = minY;
                float thickness = Mathf.Max(0.08f, BeltWidth * 0.16f);
                pillar.SetActive(true);
                pillar.transform.SetParent(null, true);
                pillar.transform.SetPositionAndRotation(
                    new Vector3(transform.position.x, height * 0.5f, transform.position.z),
                    Quaternion.identity);
                pillar.transform.localScale = new Vector3(thickness, height, thickness);
                pillar.transform.SetParent(transform, true);
            }
            else if (pillar != null)
            {
                pillar.SetActive(false);
            }
        }

        void Update()
        {
            if (flowMaterial == null)
                return;
            float speed = 0.65f;
            if (ConveyorSimulation.Instance != null)
                speed *= ConveyorSimulation.Instance.SpeedMultiplier;
            flowMaterial.SetTextureOffset("_BaseMap", new Vector2(-Time.time * speed, 0f));
        }

        Transform CreateSocket(string socketName, Vector3 localPosition, Vector3 travel)
        {
            var socket = new GameObject(socketName).transform;
            socket.SetParent(transform, false);
            socket.localPosition = localPosition;
            Vector3 flatTravel = Vector3.ProjectOnPlane(travel, Vector3.up);
            if (flatTravel.sqrMagnitude < 0.0001f)
                flatTravel = travel;
            if (flatTravel.sqrMagnitude > 0.0001f)
                socket.localRotation = Quaternion.LookRotation(flatTravel.normalized, Vector3.up);
            return socket;
        }

        void BuildMarkers()
        {
            BuildMarker(Entry, new Color(0.2f, 0.95f, 0.45f));
            BuildMarker(Exit, new Color(1f, 0.55f, 0.15f));
        }

        void BuildMarker(Transform socket, Color color)
        {
            var marker = new GameObject(socket.name + " Marker");
            marker.transform.SetParent(socket, false);
            marker.transform.localPosition = Vector3.zero;
            marker.transform.localRotation = Quaternion.identity;
            float diameter = Mathf.Max(0.04f, BeltWidth * 0.14f);
            marker.transform.localScale = Vector3.one * diameter;
            marker.AddComponent<MeshFilter>().sharedMesh = SharedSphere();
            var renderer = marker.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = UrpMaterialUtility.Solid(color);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Mesh SharedSphere()
        {
            if (sphereMesh == null)
                sphereMesh = SharedPrimitive(PrimitiveType.Sphere);
            return sphereMesh;
        }

        static Mesh SharedCube()
        {
            if (cubeMesh == null)
                cubeMesh = SharedPrimitive(PrimitiveType.Cube);
            return cubeMesh;
        }

        static Mesh SharedPrimitive(PrimitiveType type)
        {
            var temporary = GameObject.CreatePrimitive(type);
            temporary.name = "Hidden " + type;
            temporary.SetActive(false);
            temporary.hideFlags = HideFlags.HideAndDontSave;
            return temporary.GetComponent<MeshFilter>().sharedMesh;
        }

        void BuildFlow(float length)
        {
            var flow = new GameObject("Flow");
            flow.transform.SetParent(transform, false);
            var filter = flow.AddComponent<MeshFilter>();
            flowRenderer = flow.AddComponent<MeshRenderer>();
            filter.sharedMesh = BuildStrip(length);
            flowMaterial = UrpMaterialUtility.FlowArrow();
            float tiles = Mathf.Max(1f, length / Mathf.Max(0.2f, BeltWidth * 0.85f));
            flowMaterial.SetTextureScale("_BaseMap", new Vector2(tiles, 1f));
            flowRenderer.sharedMaterial = flowMaterial;
            flowRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        Mesh BuildStrip(float length)
        {
            Vector3 a = Entry.localPosition;
            Vector3 b = Exit.localPosition;
            Vector3 direction = b - a;
            Vector3 side = Vector3.Cross(Vector3.up, direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward);
            if (side.sqrMagnitude < 0.0001f)
                side = Vector3.right;
            side = side.normalized * (BeltWidth * 0.12f);
            float lift = BeltWidth * 0.02f;
            var mesh = new Mesh();
            mesh.vertices = new[]
            {
                a - side + Vector3.up * lift,
                a + side + Vector3.up * lift,
                b + side + Vector3.up * lift,
                b - side + Vector3.up * lift
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void SetFlowColor(Color color)
        {
            if (flowMaterial.HasProperty("_BaseColor"))
                flowMaterial.SetColor("_BaseColor", color);
            flowMaterial.color = color;
        }
    }
}
