using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Game.Editor
{
    /// <summary>
    /// One-shot offline project bootstrap for M0:
    /// - Switches the project to HDRP using a locally created HDRP asset (no templates needed).
    /// - Forces Linear color space (HDRP requirement).
    /// - Creates the documented _Game folder structure.
    /// Run once: Unity.exe -batchmode -nographics -executeMethod Game.Editor.ProjectBootstrap.Run
    /// </summary>
    public static class ProjectBootstrap
    {
        private static readonly string[] Folders =
        {
            "Assets/_Game/Scenes",
            "Assets/_Game/Scripts/Runtime",
            "Assets/_Game/Scripts/Runtime/Player",
            "Assets/_Game/Scripts/Runtime/Combat",
            "Assets/_Game/Scripts/Runtime/Enemies",
            "Assets/_Game/Scripts/Runtime/World",
            "Assets/_Game/Scripts/Runtime/UI",
            "Assets/_Game/Scripts/Runtime/Audio",
            "Assets/_Game/Prefabs/Player",
            "Assets/_Game/Prefabs/Enemies",
            "Assets/_Game/Prefabs/Environment",
            "Assets/_Game/Prefabs/VFX",
            "Assets/_Game/Characters/Knight",
            "Assets/_Game/Characters/Enemies",
            "Assets/_Game/Environment/Materials",
            "Assets/_Game/Environment/Meshes",
            "Assets/_Game/Environment/Textures",
            "Assets/_Game/Animations/Player",
            "Assets/_Game/Animations/Enemies",
            "Assets/_Game/Materials",
            "Assets/_Game/Audio/SFX",
            "Assets/_Game/Audio/Ambience",
            "Assets/_Game/Audio/Music",
            "Assets/_Game/VFX",
            "Assets/_Game/UI",
            "Assets/_Game/Tests/EditMode",
            "Assets/_Game/Tests/PlayMode",
            "Assets/_Game/Editor",
            "Assets/_Vendors"
        };

        public static void Run()
        {
            Debug.Log("[Bootstrap] Starting M0 project bootstrap...");

            // 1) Linear color space (HDRP requirement).
            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
                Debug.Log("[Bootstrap] Color space set to Linear.");
            }

            // 2) Create and assign an HDRP asset.
            const string hdrpAssetPath = "Assets/Settings/HDRPAsset.asset";
            Directory.CreateDirectory("Assets/Settings");
            var hdrpAsset = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(hdrpAssetPath);
            if (hdrpAsset == null)
            {
                hdrpAsset = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
                AssetDatabase.CreateAsset(hdrpAsset, hdrpAssetPath);
                Debug.Log("[Bootstrap] Created new HDRP asset at " + hdrpAssetPath);
            }

            GraphicsSettings.defaultRenderPipeline = hdrpAsset;

            // Assign the HDRP asset to every quality level so builds and editor agree.
            int originalLevel = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = hdrpAsset;
            }
            QualitySettings.SetQualityLevel(originalLevel, false);
            Debug.Log($"[Bootstrap] HDRP asset assigned to GraphicsSettings and {QualitySettings.names.Length} quality level(s).");

            // 3) Naming.
            PlayerSettings.productName = "Ashes of the Forgotten";
            PlayerSettings.companyName = "DarkFantasy Team";

            // 4) Folder structure.
            foreach (string folder in Folders)
            {
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                    Debug.Log("[Bootstrap] Created folder " + folder);
                }
            }

            AssetDatabase.Refresh();
            AssetDatabase.SaveAssets();

            // 5) Verification snapshot for the log.
            var active = GraphicsSettings.currentRenderPipeline;
            Debug.Log($"[Bootstrap] Active pipeline: {(active != null ? active.GetType().Name : "Built-in (NULL!)")}");
            Debug.Log($"[Bootstrap] Color space: {PlayerSettings.colorSpace}");
            Debug.Log("[Bootstrap] Done.");
        }
    }
}
