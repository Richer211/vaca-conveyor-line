using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Vaca.Conveyors;

namespace Vaca.Conveyors.EditorTools
{
    public static class BatchPlayCheck
    {
        public static void Run()
        {
            EnsureReadable("Assets/Resources/VACAC/BOUTIQUE/Conveyors/VA_Conveyor_Belt_Generic.fbx");
            EnsureReadable("Assets/Resources/VACAC/BOUTIQUE/Conveyors/VA_Conveyor_Belt_Short.fbx");
            EnsureReadable("Assets/Resources/VACAC/BOUTIQUE/Conveyors/VA_incline_Conveyor_Belt.fbx");

            var host = new GameObject("Play Check");
            var library = host.AddComponent<ConveyorLibrary>();
            library.Build();
            var simulation = host.AddComponent<ConveyorSimulation>();
            simulation.Library = library;
            simulation.BaseSpeed = Mathf.Max(0.05f, library.ReferenceLength / 4f);

            var report = new StringBuilder();
            if (!string.IsNullOrEmpty(library.LoadErrors))
            {
                Finish(false, library.LoadErrors);
                return;
            }

            simulation.BuildDemo();
            Vector3 start = Vector3.zero;
            int productId = 0;
            bool sawProduct = false;
            for (int i = 0; i < 50; i++)
            {
                simulation.Step(0.05f);
                if (sawProduct)
                    continue;
                var first = Object.FindAnyObjectByType<ConveyorProduct>();
                if (first == null)
                    continue;
                sawProduct = true;
                start = first.transform.position;
                productId = first.GetInstanceID();
            }

            report.AppendLine("segments=" + simulation.Segments.Count);
            report.AppendLine("products=" + simulation.ProductCount);
            report.AppendLine("referenceLength=" + library.ReferenceLength.ToString("F3"));
            report.AppendLine("narrowestWidth=" + library.NarrowestWidth.ToString("F3"));
            report.AppendLine("status=" + simulation.Status);

            int linked = 0;
            int heads = 0;
            bool inclineRises = false;
            foreach (var segment in simulation.Segments)
            {
                report.AppendLine(segment.Kind + " len=" + segment.Length.ToString("F3")
                    + " width=" + segment.BeltWidth.ToString("F3")
                    + " entryY=" + segment.Entry.position.y.ToString("F3")
                    + " exitY=" + segment.Exit.position.y.ToString("F3")
                    + " next=" + (segment.Next != null));
                if (segment.Previous == null)
                    heads++;
                if (segment.Kind == ConveyorKind.Incline && segment.Exit.position.y > segment.Entry.position.y + 0.05f)
                    inclineRises = true;
                if (segment.Next == null)
                    continue;
                linked++;
                float gap = Vector3.Distance(segment.Exit.position, segment.Next.Entry.position);
                report.AppendLine("  gapToNext=" + gap.ToString("F4"));
            }

            bool moved = false;
            foreach (var product in Object.FindObjectsByType<ConveyorProduct>(FindObjectsSortMode.None))
            {
                float travel = product.GetInstanceID() == productId
                    ? Vector3.Distance(product.transform.position, start)
                    : 0f;
                if (travel > 0.05f)
                    moved = true;
                report.AppendLine("product " + product.name + " travel=" + travel.ToString("F3")
                    + " dist=" + product.Distance.ToString("F3"));
            }

            bool sized = library.ReferenceLength > 1f && library.ReferenceLength < 6f;
            bool ok = sized && simulation.Segments.Count >= 4 && linked >= 3 && heads == 1
                && simulation.ProductCount > 0 && moved && inclineRises;
            report.AppendLine("inclineRises=" + inclineRises);
            Finish(ok, report.ToString());
        }

        static void EnsureReadable(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer == null || importer.isReadable)
                return;
            importer.isReadable = true;
            importer.SaveAndReimport();
        }

        static void Finish(bool ok, string message)
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/playcheck.txt"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, (ok ? "PASS\n" : "FAIL\n") + message);
            Debug.Log("[VACA PLAYCHECK] " + (ok ? "PASS" : "FAIL") + "\n" + message);
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
