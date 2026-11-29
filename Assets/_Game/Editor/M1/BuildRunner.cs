using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// One-shot M1 runner: builds everything in order, runs EditMode tests,
    /// then produces a Windows player build.
    /// </summary>
    public static class BuildRunner
    {
        /// <summary>Full pipeline: materials → animators → prefabs → scenes → tests → build.</summary>
        public static void RunAll()
        {
            MaterialLibraryBuilder.Build();
            AssetDatabase.Refresh();

            AnimatorControllerBuilder.Build();
            PrefabBuilder.Build();
            SceneBuilder.BuildAll();
            AssetDatabase.SaveAssets();

            Debug.Log("[Runner] M1 content built. Compile + tests + build happen in the next launch steps.");
        }

        /// <summary>Windows x64 player build into D:/DarkFantasy_Starter/builds.</summary>
        public static void BuildWindowsPlayer()
        {
            const string outDir = "D:/DarkFantasy_Starter/builds";
            Directory.CreateDirectory(outDir);
            const string exePath = outDir + "/AshesOfTheForgotten.exe";

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[Runner] Build result: {report.summary.result} size={report.summary.totalSize} errors={report.summary.totalErrors} output={exePath}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(3);
        }
    }
}
