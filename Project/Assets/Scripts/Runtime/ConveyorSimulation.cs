using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Vaca.Conveyors
{
    public class ConveyorSimulation : MonoBehaviour
    {
        public static ConveyorSimulation Instance { get; private set; }

        public ConveyorLibrary Library;
        public BuilderCamera CameraRig;
        public float BaseSpeed = 1f;
        public float SpeedMultiplier = 1f;
        public string Status = "Select a conveyor and click the floor to place it.";

        readonly List<ConveyorSegment> placed = new List<ConveyorSegment>();
        readonly List<ConveyorProduct> products = new List<ConveyorProduct>();
        readonly List<ConveyorSegment> history = new List<ConveyorSegment>();
        int nextId = 1;
        int spawnCount;

        public IReadOnlyList<ConveyorSegment> Segments => placed;
        public int ProductCount => products.Count;

        [Serializable]
        class LayoutFile
        {
            public float speed = 1f;
            public List<LayoutItem> items = new List<LayoutItem>();
        }

        [Serializable]
        class LayoutItem
        {
            public int id;
            public int kind;
            public Vector3 position;
            public Quaternion rotation;
            public int nextId = -1;
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            Step(Time.deltaTime);
        }

        public void Step(float deltaTime)
        {
            TickProducts(deltaTime);
            SpawnProducts();
        }

        public ConveyorSegment CreateOnGround(ConveyorKind kind, Vector3 xz, float yaw)
        {
            var segment = Library.SpawnSegment(kind, false);
            if (segment == null)
                return null;
            segment.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            segment.transform.position = Vector3.zero;
            float minY = segment.MinVisualWorldY();
            Bounds bounds = segment.WorldBounds;
            segment.transform.position = new Vector3(xz.x - bounds.center.x, -minY, xz.z - bounds.center.z);
            Register(segment);
            segment.UpdateSupport();
            return segment;
        }

        public void Register(ConveyorSegment segment)
        {
            segment.Id = nextId++;
            placed.Add(segment);
            history.Add(segment);
        }

        public bool Link(ConveyorSegment upstream, ConveyorSegment downstream)
        {
            if (upstream == null || downstream == null || upstream == downstream)
                return false;
            if (upstream.Next != null || downstream.Previous != null)
                return false;
            if (Reaches(downstream, upstream))
                return false;
            upstream.Next = downstream;
            downstream.Previous = upstream;
            return true;
        }

        public void RemoveSegment(ConveyorSegment segment)
        {
            if (segment == null)
                return;
            if (segment.Previous != null)
                segment.Previous.Next = null;
            if (segment.Next != null)
                segment.Next.Previous = null;
            for (int i = products.Count - 1; i >= 0; i--)
            {
                if (products[i] != null && products[i].Segment == segment)
                {
                    Destroy(products[i].gameObject);
                    products.RemoveAt(i);
                }
            }

            placed.Remove(segment);
            history.Remove(segment);
            Destroy(segment.gameObject);
        }

        public bool Undo()
        {
            while (history.Count > 0)
            {
                var segment = history[history.Count - 1];
                history.RemoveAt(history.Count - 1);
                if (segment == null)
                    continue;
                RemoveSegment(segment);
                Status = "Removed the last conveyor.";
                return true;
            }

            Status = "Nothing to undo.";
            return false;
        }

        public void ClearAll()
        {
            for (int i = placed.Count - 1; i >= 0; i--)
                RemoveSegment(placed[i]);
            products.Clear();
            history.Clear();
            Status = "Line cleared.";
        }

        public void BuildDemo()
        {
            if (Library == null || !Library.HasConveyor(ConveyorKind.Generic))
            {
                Status = "The generic conveyor model is not available.";
                return;
            }

            float span = Library.ReferenceLength * 4f;
            float x = 0f;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                bool busy = false;
                foreach (var segment in placed)
                {
                    if (Mathf.Abs(segment.transform.position.x - x) < span)
                    {
                        busy = true;
                        break;
                    }
                }

                if (!busy)
                    break;
                x += span;
            }

            ConveyorKind[] sequence =
            {
                ConveyorKind.Generic,
                ConveyorKind.Short,
                ConveyorKind.Incline,
                ConveyorKind.Generic
            };
            ConveyorSegment previous = null;
            int built = 0;
            foreach (var kind in sequence)
            {
                if (!Library.HasConveyor(kind))
                    continue;
                ConveyorSegment segment;
                if (previous == null)
                {
                    segment = CreateOnGround(kind, new Vector3(x, 0f, 0f), 0f);
                }
                else
                {
                    segment = Library.SpawnSegment(kind, false);
                    if (segment == null)
                        continue;
                    PoseUtil.Align(segment.transform, segment.Entry, previous.Exit.position, previous.Exit.rotation);
                    Register(segment);
                    Link(previous, segment);
                    segment.UpdateSupport();
                }

                previous = segment;
                built++;
            }

            FrameAll();
            Status = "Demo line placed (" + built + " sections).";
        }

        public void FrameAll()
        {
            if (CameraRig == null)
                return;
            if (placed.Count == 0)
            {
                CameraRig.Configure(Library != null ? Library.ReferenceLength : 2f);
                return;
            }

            Bounds bounds = placed[0].WorldBounds;
            for (int i = 1; i < placed.Count; i++)
                bounds.Encapsulate(placed[i].WorldBounds);
            CameraRig.Frame(bounds);
        }

        public void SaveLayout()
        {
            var file = new LayoutFile { speed = SpeedMultiplier };
            var nextById = new Dictionary<int, int>();
            foreach (var segment in placed)
                nextById[segment.Id] = segment.Next != null ? segment.Next.Id : -1;
            foreach (var segment in placed)
            {
                file.items.Add(new LayoutItem
                {
                    id = segment.Id,
                    kind = (int)segment.Kind,
                    position = segment.transform.position,
                    rotation = segment.transform.rotation,
                    nextId = nextById[segment.Id]
                });
            }

            string path = SavePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(file, true));
            Status = "Saved layout.";
            Debug.Log("[VACA] saved " + path);
        }

        public void LoadLayout()
        {
            string path = SavePath();
            if (!File.Exists(path))
            {
                Status = "No saved layout yet.";
                return;
            }

            var file = JsonUtility.FromJson<LayoutFile>(File.ReadAllText(path));
            if (file == null || file.items == null)
            {
                Status = "Saved layout could not be read.";
                return;
            }

            ClearAll();
            SpeedMultiplier = Mathf.Max(0.2f, file.speed);
            var byId = new Dictionary<int, ConveyorSegment>();
            int maxId = 0;
            foreach (var item in file.items)
            {
                var kind = (ConveyorKind)item.kind;
                var segment = Library.SpawnSegment(kind, false);
                if (segment == null)
                    continue;
                segment.transform.SetPositionAndRotation(item.position, item.rotation);
                segment.Id = item.id;
                maxId = Mathf.Max(maxId, item.id);
                placed.Add(segment);
                history.Add(segment);
                byId[item.id] = segment;
            }

            nextId = maxId + 1;
            foreach (var item in file.items)
            {
                if (item.nextId < 0)
                    continue;
                if (!byId.TryGetValue(item.id, out var upstream))
                    continue;
                if (!byId.TryGetValue(item.nextId, out var downstream))
                    continue;
                Link(upstream, downstream);
            }

            foreach (var segment in placed)
                segment.UpdateSupport();
            FrameAll();
            Status = "Loaded " + placed.Count + " conveyors.";
        }

        void TickProducts(float dt)
        {
            var groups = new Dictionary<ConveyorSegment, List<ConveyorProduct>>();
            for (int i = products.Count - 1; i >= 0; i--)
            {
                if (products[i] == null || products[i].Segment == null)
                {
                    products.RemoveAt(i);
                    continue;
                }

                if (!groups.TryGetValue(products[i].Segment, out var list))
                {
                    list = new List<ConveyorProduct>();
                    groups[products[i].Segment] = list;
                }

                list.Add(products[i]);
            }

            float step = BaseSpeed * SpeedMultiplier * dt;
            var doomed = new List<ConveyorProduct>();
            foreach (var pair in groups)
            {
                var segment = pair.Key;
                var list = pair.Value;
                list.Sort((a, b) => b.Distance.CompareTo(a.Distance));
                float length = Mathf.Max(0.0001f, segment.Length);
                bool room = segment.Next != null;
                if (room && groups.TryGetValue(segment.Next, out var nextList) && nextList.Count > 0)
                {
                    float minDistance = float.MaxValue;
                    float aheadLength = 0f;
                    foreach (var next in nextList)
                    {
                        if (next.Distance >= minDistance)
                            continue;
                        minDistance = next.Distance;
                        aheadLength = next.LengthAlongBelt;
                    }

                    room = minDistance >= CenterGap(list[0].LengthAlongBelt, aheadLength, segment.BeltWidth);
                }

                var moved = new float[list.Count];
                for (int i = 0; i < list.Count; i++)
                {
                    float limit = length;
                    if (i > 0)
                    {
                        float gap = CenterGap(list[i - 1].LengthAlongBelt, list[i].LengthAlongBelt, segment.BeltWidth);
                        limit = Mathf.Min(limit, moved[i - 1] - gap);
                    }

                    moved[i] = Mathf.Clamp(list[i].Distance + step, 0f, Mathf.Max(0f, limit));
                }

                for (int i = 0; i < list.Count; i++)
                {
                    var product = list[i];
                    product.Distance = moved[i];
                    bool atEnd = product.Distance >= length - 0.001f;
                    if (i == 0 && room && atEnd && segment.Next != null)
                    {
                        product.Segment = segment.Next;
                        product.Distance = Mathf.Max(0f, product.Distance - length);
                        product.WaitAtEnd = 0f;
                    }
                    else if (segment.Next == null && atEnd)
                    {
                        product.WaitAtEnd += dt;
                        if (product.WaitAtEnd >= 1.2f)
                            doomed.Add(product);
                    }
                    else
                    {
                        product.WaitAtEnd = 0f;
                    }

                    product.ApplyPose();
                }
            }

            foreach (var product in doomed)
            {
                products.Remove(product);
                if (product != null)
                    Destroy(product.gameObject);
            }
        }

        void SpawnProducts()
        {
            if (Library == null || !Library.HasAnyProduct())
                return;

            foreach (var segment in placed)
            {
                if (segment.Previous != null)
                    continue;
                var kind = Library.NextProductKind(spawnCount);
                float minDistance = float.MaxValue;
                float aheadLength = 0f;
                foreach (var product in products)
                {
                    if (product == null || product.Segment != segment || product.Distance >= minDistance)
                        continue;
                    minDistance = product.Distance;
                    aheadLength = product.LengthAlongBelt;
                }

                float needed = CenterGap(Library.ProductLength(kind), aheadLength, segment.BeltWidth);

                if (minDistance < needed)
                    continue;
                var spawned = Library.SpawnProduct(kind, segment);
                if (spawned == null)
                    continue;
                products.Add(spawned);
                spawnCount++;
            }
        }

        static float CenterGap(float lengthA, float lengthB, float beltWidth)
        {
            float clear = Mathf.Max(0.35f, beltWidth * 0.5f);
            return (lengthA + lengthB) * 0.5f + clear;
        }

        static bool Reaches(ConveyorSegment from, ConveyorSegment target)
        {
            var cursor = from;
            int guard = 0;
            while (cursor != null && guard++ < 256)
            {
                if (cursor == target)
                    return true;
                cursor = cursor.Next;
            }

            return false;
        }

        static string SavePath()
        {
#if UNITY_EDITOR
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../Saves/layout.json"));
#else
            return Path.Combine(Application.persistentDataPath, "layout.json");
#endif
        }
    }
}
