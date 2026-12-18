using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Vaca.Conveyors.EditorTools
{
    public static class WindowsBuild
    {
        public static void Build()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Deliverables/Zipped_Release/Conveyor_Line_Windows"));
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);

            string exe = Path.Combine(folder, "Conveyor Line.exe");
            EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.Standalone, BuildTarget.StandaloneWindows64);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });

            bool ok = report.summary.result == BuildResult.Succeeded;
            string message = ok
                ? "Windows build ok size=" + report.summary.totalSize + " path=" + exe
                : "Windows build failed: " + report.summary.result;
            Debug.Log("[VACA] " + message);
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/windows-build.txt")), ok ? "PASS\n" + message : "FAIL\n" + message);
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
