using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Vaca.Conveyors
{
    public class ConveyorLibrary : MonoBehaviour
    {
        static readonly Dictionary<ConveyorKind, string> ConveyorPaths = new Dictionary<ConveyorKind, string>
        {
            { ConveyorKind.Generic, "VACAC/BOUTIQUE/Conveyors/VA_Conveyor_Belt_Generic" },
            { ConveyorKind.Short, "VACAC/BOUTIQUE/Conveyors/VA_Conveyor_Belt_Short" },
            { ConveyorKind.Incline, "VACAC/BOUTIQUE/Conveyors/VA_incline_Conveyor_Belt" }
        };

        static readonly Dictionary<ProductKind, string> ProductPaths = new Dictionary<ProductKind, string>
        {
            { ProductKind.Can, "VACAC/BOUTIQUE/Products/VA_Slim_Can" },
            { ProductKind.Box, "VACAC/BOUTIQUE/Products/VA_Cardboard_Box" }
        };

        readonly Dictionary<ConveyorKind, ConveyorSegment> templates = new Dictionary<ConveyorKind, ConveyorSegment>();
        readonly Dictionary<ProductKind, GameObject> productTemplates = new Dictionary<ProductKind, GameObject>();
        readonly Dictionary<ProductKind, float> productLengths = new Dictionary<ProductKind, float>();
        readonly List<PendingConveyor> pending = new List<PendingConveyor>();

        struct PendingConveyor
        {
            public GameObject root;
            public GameObject visual;
            public ConveyorKind kind;
        }

        public float ReferenceLength = 2f;
        public float NarrowestWidth = 1f;
        public string LoadErrors = "";

        public bool HasConveyor(ConveyorKind kind)
        {
            return templates.ContainsKey(kind);
        }

        public bool HasAnyProduct()
        {
            return productTemplates.Count > 0;
        }

        public void Build()
        {
            pending.Clear();
            var report = new StringBuilder();
            var errors = new StringBuilder();

            foreach (var pair in ConveyorPaths)
            {
                var model = Resources.Load<GameObject>(pair.Value);
                if (model == null)
                {
                    errors.AppendLine("Missing " + pair.Value);
                    continue;
                }

                var root = new GameObject(pair.Key.ToString());
                root.transform.SetParent(null);
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var visual = Instantiate(model, root.transform);
                visual.name = "Visual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
                UrpMaterialUtility.Upgrade(visual);
                pending.Add(new PendingConveyor { root = root, visual = visual, kind = pair.Key });
            }

            float rawLongest = 0.02f;
            foreach (var item in pending)
            {
                if (item.kind != ConveyorKind.Generic)
                    continue;
                rawLongest = Mathf.Max(0.0001f, ConveyorFitter.LongestSize(item.visual));
            }

            if (rawLongest <= 0.0001f && pending.Count > 0)
                rawLongest = ConveyorFitter.LongestSize(pending[0].visual);
            const float targetGenericLength = 2.4f;
            float uniformScale = targetGenericLength / Mathf.Max(0.0001f, rawLongest);
            report.AppendLine("uniformScale=" + uniformScale.ToString("F2") + " rawLongest=" + rawLongest.ToString("F4"));

            var holder = new GameObject("Templates");
            holder.transform.SetParent(transform, false);
            foreach (var item in pending)
            {
                ConveyorFitter.PrepareVisual(item.visual, uniformScale);
                if (item.kind == ConveyorKind.Incline)
                    item.visual.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f) * item.visual.transform.localRotation;

                var segment = item.root.AddComponent<ConveyorSegment>();
                report.AppendLine(ConveyorFitter.Fit(item.root, item.visual, segment, item.kind));
                templates[item.kind] = segment;
                item.root.SetActive(false);
                item.root.transform.SetParent(holder.transform, false);
            }

            NarrowestWidth = float.PositiveInfinity;
            if (templates.TryGetValue(ConveyorKind.Generic, out var generic))
                ReferenceLength = Mathf.Max(0.2f, generic.Length);
            else if (templates.Count > 0)
            {
                foreach (var segment in templates.Values)
                {
                    ReferenceLength = Mathf.Max(0.2f, segment.Length);
                    break;
                }
            }

            foreach (var segment in templates.Values)
                NarrowestWidth = Mathf.Min(NarrowestWidth, segment.BeltWidth);
            if (float.IsInfinity(NarrowestWidth))
                NarrowestWidth = 1f;

            float targetWidth = NarrowestWidth * 0.2f;
            foreach (var pair in ProductPaths)
            {
                var model = Resources.Load<GameObject>(pair.Value);
                if (model == null)
                {
                    errors.AppendLine("Missing " + pair.Value);
                    continue;
                }

                var visual = Instantiate(model);
                visual.name = pair.Key.ToString();
                visual.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                visual.transform.localScale = Vector3.one;
                UrpMaterialUtility.Upgrade(visual);
                ConveyorFitter.FitProduct(visual, targetWidth, out float length);
                var bounds = ConveyorFitter.CombinedBounds(visual);
                report.AppendLine(pair.Key + " size=" + bounds.size.ToString("F3") + " beltLength=" + length.ToString("F3"));
                productLengths[pair.Key] = length;
                visual.SetActive(false);
                visual.transform.SetParent(holder.transform, false);
                productTemplates[pair.Key] = visual;
            }

            LoadErrors = errors.ToString().Trim();
            WriteReport(report.ToString());
            if (!string.IsNullOrEmpty(LoadErrors))
                Debug.LogError(LoadErrors);
            Debug.Log("[VACA] reference length " + ReferenceLength.ToString("F3") + " narrowest width " + NarrowestWidth.ToString("F3"));
        }

        public ConveyorSegment SpawnSegment(ConveyorKind kind, bool preview)
        {
            if (!templates.TryGetValue(kind, out var template))
                return null;
            var copy = Instantiate(template.gameObject);
            copy.SetActive(true);
            copy.name = kind.ToString();
            var segment = copy.GetComponent<ConveyorSegment>();
            segment.Next = null;
            segment.Previous = null;
            segment.CloneFlowMaterial();
            segment.SetPreview(preview);
            return segment;
        }

        public ConveyorProduct SpawnProduct(ProductKind kind, ConveyorSegment segment)
        {
            if (!productTemplates.TryGetValue(kind, out var template))
                return null;
            var root = new GameObject(kind.ToString());
            var visual = Instantiate(template, root.transform);
            visual.SetActive(true);
            visual.transform.localPosition = template.transform.localPosition;
            visual.transform.localRotation = template.transform.localRotation;
            visual.transform.localScale = template.transform.localScale;
            var product = root.AddComponent<ConveyorProduct>();
            product.Segment = segment;
            product.Distance = 0f;
            product.LengthAlongBelt = productLengths.TryGetValue(kind, out float length) ? length : NarrowestWidth * 0.3f;
            product.ApplyPose();
            return product;
        }

        public ProductKind NextProductKind(int index)
        {
            bool wantBox = index % 2 == 1;
            if (wantBox && productTemplates.ContainsKey(ProductKind.Box))
                return ProductKind.Box;
            if (productTemplates.ContainsKey(ProductKind.Can))
                return ProductKind.Can;
            return ProductKind.Box;
        }

        public float ProductLength(ProductKind kind)
        {
            return productLengths.TryGetValue(kind, out float length) ? length : 0.2f;
        }

        static void WriteReport(string report)
        {
            string path = Path.Combine(Application.persistentDataPath, "model-report.txt");
#if UNITY_EDITOR
            path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/model-report.txt"));
#endif
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, report);
                Debug.Log("[VACA] model report " + path);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Could not write model report: " + exception.Message);
            }
        }
    }
}
