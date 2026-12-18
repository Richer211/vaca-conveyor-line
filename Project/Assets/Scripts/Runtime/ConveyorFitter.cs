using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Vaca.Conveyors
{
    public static class ConveyorFitter
    {
        public static void PrepareVisual(GameObject visual, float uniformScale)
        {
            Quaternion best = Quaternion.identity;
            float bestScore = float.NegativeInfinity;
            for (int x = 0; x < 360; x += 90)
            {
                for (int y = 0; y < 360; y += 90)
                {
                    for (int z = 0; z < 360; z += 90)
                    {
                        visual.transform.localRotation = Quaternion.Euler(x, y, z);
                        Bounds bounds = BeltBounds(visual);
                        bool lengthIsForward = bounds.size.z >= bounds.size.y - 0.0000001f
                            && bounds.size.z >= bounds.size.x - 0.0000001f;
                        bool beltLiesFlat = bounds.size.y <= bounds.size.x + 0.0000001f;
                        float score = bounds.size.z * 100f - bounds.size.y * 10f + bounds.size.x;
                        if (!lengthIsForward)
                            score -= 10000f;
                        if (!beltLiesFlat)
                            score -= 1000f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = visual.transform.localRotation;
                        }
                    }
                }
            }

            visual.transform.localRotation = best;
            visual.transform.localScale = Vector3.one * Mathf.Max(0.0001f, uniformScale);
        }

        public static float LongestSize(GameObject visual)
        {
            Bounds bounds = CombinedBounds(visual);
            return Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        }

        public static string Fit(GameObject root, GameObject visual, ConveyorSegment segment, ConveyorKind kind)
        {
            var report = new StringBuilder();
            report.AppendLine(kind.ToString());
            var renderers = visual.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                report.AppendLine("  no renderers");
                segment.Setup(Vector3.back, Vector3.forward, 1f, new Bounds(Vector3.zero, Vector3.one));
                return report.ToString();
            }

            bool anyStructural = false;
            Bounds structural = default;
            foreach (var renderer in renderers)
            {
                report.AppendLine("  renderer " + renderer.name + " center=" + renderer.bounds.center.ToString("F3") + " size=" + renderer.bounds.size.ToString("F3"));
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                    report.AppendLine("    verts=" + filter.sharedMesh.vertexCount);
                if (IsLeg(renderer.name))
                    continue;
                if (!anyStructural)
                {
                    structural = renderer.bounds;
                    anyStructural = true;
                }
                else
                {
                    structural.Encapsulate(renderer.bounds);
                }
            }

            if (!anyStructural)
            {
                structural = renderers[0].bounds;
                foreach (var renderer in renderers)
                    structural.Encapsulate(renderer.bounds);
            }

            bool alongX = structural.size.x >= structural.size.z;
            float axisMin = alongX ? structural.min.x : structural.min.z;
            float axisMax = alongX ? structural.max.x : structural.max.z;
            float lateral = alongX ? structural.center.z : structural.center.x;
            float width = alongX ? structural.size.z : structural.size.x;

            float startY = SampleEndHeight(renderers, structural, alongX, true, out _);
            float endY = SampleEndHeight(renderers, structural, alongX, false, out _);
            if (TryVertexEnds(visual, alongX, axisMin, axisMax, lateral, width, out float vertexStart, out float vertexEnd, out string vertexNote))
            {
                startY = vertexStart;
                endY = vertexEnd;
                report.AppendLine("  vertex surface " + vertexNote);
            }

            bool flat = Mathf.Abs(startY - endY) < Mathf.Max(0.02f, structural.size.y * 0.05f);
            if (kind == ConveyorKind.Incline && flat)
            {
                if (TryMeshHeights(visual, alongX, axisMin, axisMax, lateral, structural.max.y, out float sampledMin, out float sampledMax, out string note))
                {
                    startY = sampledMin;
                    endY = sampledMax;
                    report.AppendLine("  mesh surface sample " + note);
                }
                else
                {
                    report.AppendLine("  incline looked flat and mesh sample failed: " + note);
                }
            }

            Vector3 minPoint = Point(alongX, axisMin, startY, lateral);
            Vector3 maxPoint = Point(alongX, axisMax, endY, lateral);
            Vector3 entry = minPoint;
            Vector3 exit = maxPoint;
            if (kind == ConveyorKind.Incline && maxPoint.y + 0.02f < minPoint.y)
            {
                entry = maxPoint;
                exit = minPoint;
            }

            if (kind == ConveyorKind.Incline)
                report.AppendLine("  heightProfile " + HeightProfile(visual, alongX, axisMin, axisMax));

            segment.Kind = kind;
            segment.Setup(entry, exit, width, structural);
            report.AppendLine("  alongX=" + alongX + " width=" + width.ToString("F3")
                + " entry=" + entry.ToString("F3") + " exit=" + exit.ToString("F3")
                + " length=" + Vector3.Distance(entry, exit).ToString("F3"));
            return report.ToString();
        }

        public static void FitProduct(GameObject visual, float targetWidth, out float lengthAlongBelt)
        {
            var identity = CombinedBounds(visual);
            float[] sorted = { identity.size.x, identity.size.y, identity.size.z };
            System.Array.Sort(sorted);
            bool cylinder = sorted[2] > sorted[1] * 2.1f && (sorted[1] - sorted[0]) <= sorted[1] * 0.25f;
            bool flat = !cylinder && sorted[0] < sorted[1] * 0.45f;

            Quaternion best = Quaternion.identity;
            float bestScore = float.NegativeInfinity;
            for (int x = 0; x < 360; x += 90)
            {
                for (int y = 0; y < 360; y += 90)
                {
                    for (int z = 0; z < 360; z += 90)
                    {
                        visual.transform.localRotation = Quaternion.Euler(x, y, z);
                        var bounds = CombinedBounds(visual);
                        float score = cylinder
                            ? bounds.size.y * 3f - Mathf.Abs(bounds.size.x - bounds.size.z) * 2f
                            : flat
                                ? -bounds.size.y * 3f + bounds.size.z
                                : bounds.size.y * 2.5f + bounds.size.z;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = visual.transform.localRotation;
                        }
                    }
                }
            }

            visual.transform.localRotation = best;
            var fitted = CombinedBounds(visual);
            float across = Mathf.Max(0.0001f, fitted.size.x);
            float scale = targetWidth / across;
            visual.transform.localScale = Vector3.one * scale;
            fitted = CombinedBounds(visual);
            visual.transform.localPosition += new Vector3(-fitted.center.x, -fitted.min.y, -fitted.center.z);
            fitted = CombinedBounds(visual);
            lengthAlongBelt = Mathf.Max(0.02f, fitted.size.z);
        }

        static bool TryVertexEnds(GameObject visual, bool alongX, float axisMin, float axisMax, float lateral, float width, out float yMin, out float yMax, out string note)
        {
            yMin = 0f;
            yMax = 0f;
            var start = new List<float>();
            var end = new List<float>();
            float span = Mathf.Max(0.0001f, axisMax - axisMin);
            float band = Mathf.Max(span * 0.12f, width * 0.2f);
            int readable = 0;
            foreach (var filter in visual.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || !mesh.isReadable)
                    continue;
                readable++;
                var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 world = filter.transform.TransformPoint(vertices[i]);
                    float axis = alongX ? world.x : world.z;
                    float side = alongX ? world.z : world.x;
                    if (Mathf.Abs(side - lateral) > band)
                        continue;
                    if (axis <= axisMin + span * 0.18f)
                        start.Add(world.y);
                    else if (axis >= axisMax - span * 0.18f)
                        end.Add(world.y);
                }
            }

            note = "readableMeshes=" + readable + " samples=" + start.Count + "," + end.Count;
            if (start.Count == 0 || end.Count == 0)
                return false;
            yMin = Percentile(start, 0.82f);
            yMax = Percentile(end, 0.82f);
            return true;
        }

        static float Percentile(List<float> values, float t)
        {
            values.Sort();
            int index = Mathf.Clamp(Mathf.RoundToInt((values.Count - 1) * t), 0, values.Count - 1);
            return values[index];
        }

        static float SampleEndHeight(Renderer[] renderers, Bounds structural, bool alongX, bool minSide, out Renderer chosen)
        {
            float axisMin = alongX ? structural.min.x : structural.min.z;
            float axisMax = alongX ? structural.max.x : structural.max.z;
            float span = Mathf.Max(0.0001f, axisMax - axisMin);
            float slab = span * 0.3f;
            float slabA = minSide ? axisMin : axisMax - slab;
            float slabB = minSide ? axisMin + slab : axisMax;
            chosen = null;
            float bestScore = float.NegativeInfinity;
            float top = structural.max.y;
            foreach (var renderer in renderers)
            {
                if (IsLeg(renderer.name))
                    continue;
                var bounds = renderer.bounds;
                float min = alongX ? bounds.min.x : bounds.min.z;
                float max = alongX ? bounds.max.x : bounds.max.z;
                if (max < slabA || min > slabB)
                    continue;
                float score = bounds.size.x * bounds.size.z;
                string name = renderer.name.ToLowerInvariant();
                if (name.Contains("belt") || name.Contains("section") || name.Contains("band") || name.Contains("deck"))
                    score *= 4f;
                if (score > bestScore)
                {
                    bestScore = score;
                    chosen = renderer;
                    top = bounds.max.y;
                }
            }

            return top;
        }

        static bool TryMeshHeights(GameObject visual, bool alongX, float axisMin, float axisMax, float lateral, float top, out float yMin, out float yMax, out string note)
        {
            yMin = top;
            yMax = top;
            note = "no mesh";
            MeshFilter best = null;
            int bestVerts = 0;
            foreach (var filter in visual.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || IsLeg(filter.name))
                    continue;
                if (filter.sharedMesh.vertexCount > bestVerts)
                {
                    bestVerts = filter.sharedMesh.vertexCount;
                    best = filter;
                }
            }

            if (best == null)
                return false;
            if (bestVerts > 750000)
            {
                note = "mesh too dense (" + bestVerts + " verts), skipped";
                return false;
            }

            MeshCollider collider = null;
            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                collider = best.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = best.sharedMesh;
                Vector3 start = Point(alongX, Mathf.Lerp(axisMin, axisMax, 0.08f), top, lateral);
                Vector3 end = Point(alongX, Mathf.Lerp(axisMin, axisMax, 0.92f), top, lateral);
                bool hitStart = TryHit(collider, start, top, out yMin);
                bool hitEnd = TryHit(collider, end, top, out yMax);
                note = "verts=" + bestVerts + " ms=" + watch.ElapsedMilliseconds + " hit=" + hitStart + "," + hitEnd;
                return hitStart && hitEnd;
            }
            catch (System.Exception exception)
            {
                note = exception.Message;
                return false;
            }
            finally
            {
                if (collider != null)
                    Object.DestroyImmediate(collider);
            }
        }

        static bool TryHit(MeshCollider collider, Vector3 point, float top, out float y)
        {
            var ray = new Ray(new Vector3(point.x, top + 5f, point.z), Vector3.down);
            if (collider.Raycast(ray, out RaycastHit hit, top + 30f))
            {
                y = hit.point.y;
                return true;
            }

            y = top;
            return false;
        }

        static Vector3 Point(bool alongX, float axis, float y, float lateral)
        {
            return alongX ? new Vector3(axis, y, lateral) : new Vector3(lateral, y, axis);
        }

        static bool IsLeg(string name)
        {
            string lower = name.ToLowerInvariant();
            return lower.Contains("leg") || lower.Contains("foot") || lower.Contains("wheel");
        }

        static Bounds BeltBounds(GameObject root)
        {
            bool any = false;
            Bounds bounds = default;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (IsLeg(renderer.name))
                    continue;
                if (!any)
                {
                    bounds = renderer.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return any ? bounds : CombinedBounds(root);
        }

        static string HeightProfile(GameObject visual, bool alongX, float axisMin, float axisMax)
        {
            var tops = new float[8];
            var bottoms = new float[8];
            var counts = new int[8];
            for (int i = 0; i < tops.Length; i++)
            {
                tops[i] = float.NegativeInfinity;
                bottoms[i] = float.PositiveInfinity;
            }

            float span = Mathf.Max(0.0001f, axisMax - axisMin);
            foreach (var filter in visual.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || !mesh.isReadable || !IsLeg(filter.name))
                    continue;
                var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 world = filter.transform.TransformPoint(vertices[i]);
                    float axis = alongX ? world.x : world.z;
                    int bin = Mathf.Clamp(Mathf.FloorToInt((axis - axisMin) / span * 8f), 0, 7);
                    tops[bin] = Mathf.Max(tops[bin], world.y);
                    bottoms[bin] = Mathf.Min(bottoms[bin], world.y);
                    counts[bin]++;
                }
            }

            var text = new StringBuilder();
            for (int i = 0; i < tops.Length; i++)
            {
                text.Append(counts[i] == 0
                    ? "na "
                    : bottoms[i].ToString("F2") + "/" + tops[i].ToString("F2") + " ");
            }

            return text.ToString();
        }

        public static Bounds CombinedBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(root.transform.position, Vector3.one * 0.1f);
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }
    }
}
