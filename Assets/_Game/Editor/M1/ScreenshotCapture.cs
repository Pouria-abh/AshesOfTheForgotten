using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Captures real rendered screenshots of the built scenes by rendering the scene camera
    /// into a RenderTexture (works in batchmode, no Game view needed).
    /// Requires a Unity launch WITH graphics (omit -nographics).
    /// </summary>
    public static class ScreenshotCapture
    {
        private const string OutDir = "D:/DarkFantasy_Starter/docs_screenshots";

        public static void CaptureGameplay()
        {
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/GameplayLab.unity");

            var cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError("[Shots] No main camera in GameplayLab.");
                EditorApplication.Exit(1);
                return;
            }

            Shot(cam, new Vector3(0f, 2.9f, 1.8f), Quaternion.Euler(-8f, 180f, 0f), "gameplay_lab_overview.png");
            Shot(cam, new Vector3(4.6f, 1.7f, 4.4f), Quaternion.Euler(-2f, 208f, 0f), "gameplay_lab_ruins.png");
            Shot(cam, new Vector3(2.0f, 1.6f, -2.8f), Quaternion.Euler(-4f, 130f, 0f), "gameplay_lab_enemy.png");

            Debug.Log("[Shots] Captured 3 screenshots to " + OutDir);
            EditorApplication.Exit(0);
        }

        private static void Shot(Camera cam, Vector3 position, Quaternion rotation, string fileName)
        {
            var rt = new RenderTexture(1600, 900, 24);
            var previousTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.transform.SetPositionAndRotation(position, rotation);
            cam.Render();
            RenderTexture.active = rt;

            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();

            RenderTexture.active = null;
            cam.targetTexture = previousTarget;

            File.WriteAllBytes(Path.Combine(OutDir, fileName), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Debug.Log("[Shots] Saved " + fileName);
        }
    }
}
