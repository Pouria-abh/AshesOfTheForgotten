using System.Collections;
using System.Collections.Generic;
using Game.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.World
{
    /// <summary>Pause and display settings; no external UI or render-pipeline dependencies.</summary>
    public sealed class PauseController : MonoBehaviour
    {
        private bool _paused, _moving, _showFps;
        private GameInput _input;
        private readonly List<DisplayInfo> _displays = new List<DisplayInfo>();
        private int _monitor, _resolution, _mode, _cap;
        private float _volume, _frameTime;
        private bool _vsync;
        private Vector2 _scroll;
        private static readonly Vector2Int[] Sizes = { new Vector2Int(1280,720), new Vector2Int(1600,900), new Vector2Int(1920,1080), new Vector2Int(2560,1440), new Vector2Int(3840,2160) };
        private static readonly string[] SizeLabels = { "1280 x 720", "1600 x 900", "1920 x 1080", "2560 x 1440", "3840 x 2160" };
        private static readonly int[] Caps = { 30, 60, 120, 144, -1 };
        private static readonly string[] CapLabels = { "30", "60", "120", "144", "Unlimited" };
        private static readonly string[] Modes = { "Windowed", "Borderless", "Fullscreen" };
        private static FullScreenMode Mode(int index) => index == 0 ? FullScreenMode.Windowed : index == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.ExclusiveFullScreen;
        private void OnEnable()
        {
            _input = GameInput.Current;
            if (_input != null) _input.PausePressed += TogglePause;
            _volume = Mathf.Clamp01(PlayerPrefs.GetFloat("df.volume", 0.8f));
            _cap = Mathf.Clamp(PlayerPrefs.GetInt("df.cap", 1), 0, Caps.Length - 1);
            _vsync = PlayerPrefs.GetInt("df.vsync", 1) != 0;
            _showFps = PlayerPrefs.GetInt("df.fps", 0) != 0;
            ApplyAudioFrame();
        }
        private void Start()
        {
            if (!Application.isEditor && PlayerPrefs.HasKey("df.monitor"))
            {
                ReadDisplays();
                // Match the saved display name rather than assuming display order is unchanged.
                string wanted = PlayerPrefs.GetString("df.monitor", "");
                int index = _displays.FindIndex(d => d.name == wanted);
                if (index >= 0)
                {
                    _monitor = index;
                    _mode = Mathf.Clamp(PlayerPrefs.GetInt("df.mode", 0), 0, 2);
                    _resolution = Mathf.Clamp(PlayerPrefs.GetInt("df.res", 1), 0, Sizes.Length - 1);
                    StartCoroutine(ApplyDisplay());
                }
            }
        }
        private void OnDisable()
        {
            if (_input != null) _input.PausePressed -= TogglePause;
            if (_paused) { Time.timeScale = 1f; AudioListener.pause = false; if (_input != null) _input.SetMouseLocked(true); }
            _paused = false;
        }
        private void Update() { _frameTime = Mathf.Lerp(_frameTime, Time.unscaledDeltaTime, 0.08f); }
        private void TogglePause()
        {
            if (_moving) return;
            _paused = !_paused;
            Time.timeScale = _paused ? 0f : 1f;
            AudioListener.pause = _paused;
            if (_input != null) _input.SetMouseLocked(!_paused);
            if (_paused)
            {
                ReadDisplays();
                _mode = Screen.fullScreenMode == FullScreenMode.Windowed ? 0 : Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen ? 2 : 1;
                int nearest = 0;
                for (int i = 1; i < Sizes.Length; i++) if (Mathf.Abs(Sizes[i].x - Screen.width) < Mathf.Abs(Sizes[nearest].x - Screen.width)) nearest = i;
                _resolution = nearest;
            }
        }
        private void ReadDisplays()
        {
            _displays.Clear();
            if (Application.isEditor) return;
            Screen.GetDisplayLayout(_displays);
            var current = Screen.mainWindowDisplayInfo;
            _monitor = Mathf.Max(0, _displays.FindIndex(d => d.name == current.name && d.width == current.width && d.height == current.height));
        }
        private void ApplyAudioFrame()
        {
            AudioListener.volume = _volume;
            QualitySettings.vSyncCount = _vsync ? 1 : 0;
            Application.targetFrameRate = Caps[_cap];
        }
        private void SaveGeneral()
        {
            PlayerPrefs.SetFloat("df.volume", _volume);
            PlayerPrefs.SetInt("df.cap", _cap);
            PlayerPrefs.SetInt("df.vsync", _vsync ? 1 : 0);
            PlayerPrefs.SetInt("df.fps", _showFps ? 1 : 0);
            PlayerPrefs.Save();
        }
        private IEnumerator ApplyDisplay()
        {
            if (Application.isEditor || _moving || _monitor >= _displays.Count) yield break;
            _moving = true;
            var display = _displays[_monitor];
            int selectedMode = _mode, selectedSize = _resolution;
            var size = Sizes[selectedSize];
            // Avoid an off-screen window on portrait or smaller monitors.
            int width = Mathf.Min(size.x, Mathf.Max(320, display.workArea.width - 80));
            int height = Mathf.Min(size.y, Mathf.Max(240, display.workArea.height - 80));
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
            yield return null;
            yield return null;
            var move = Screen.MoveMainWindowTo(in display, new Vector2Int(32, 32));
            if (move != null) yield return move;
            Screen.SetResolution(selectedMode == 1 ? display.width : width, selectedMode == 1 ? display.height : height, Mode(selectedMode));
            yield return null;
            PlayerPrefs.SetString("df.monitor", display.name);
            PlayerPrefs.SetInt("df.mode", selectedMode);
            PlayerPrefs.SetInt("df.res", selectedSize);
            PlayerPrefs.Save();
            _moving = false;
        }
        private void OnGUI()
        {
            if (_showFps && _frameTime > 0.0001f) GUI.Label(new Rect(12, 12, 160, 30), $"FPS {1f / _frameTime:0}");
            if (!_paused) return;
            var old = GUI.color;
            GUI.color = new Color(0.06f, 0.07f, 0.09f, 0.91f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
            float w = Mathf.Min(580, Screen.width - 24), h = Mathf.Min(680, Screen.height - 24);
            GUILayout.BeginArea(new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h), GUI.skin.box);
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label("PAUSED  /  SETTINGS", new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter });
            GUILayout.Space(12);
            GUILayout.Label("DISPLAY");
            if (Application.isEditor) GUILayout.Label("Monitor and window settings are available in the Windows build.");
            else if (_displays.Count == 0) GUILayout.Label("No display information available.");
            else
            {
                GUI.enabled = !_moving;
                string[] labels = _displays.ConvertAll(d => $"{d.name}  ({d.width} x {d.height})").ToArray();
                _monitor = GUILayout.SelectionGrid(_monitor, labels, 1);
                _mode = GUILayout.SelectionGrid(_mode, Modes, 3);
                _resolution = GUILayout.SelectionGrid(_resolution, SizeLabels, 2);
                if (GUILayout.Button("Apply display", GUILayout.Height(32))) StartCoroutine(ApplyDisplay());
                GUI.enabled = true;
                if (_moving) GUILayout.Label("Moving window...");
            }
            GUILayout.Space(12);
            GUILayout.Label("PERFORMANCE");
            _cap = GUILayout.SelectionGrid(_cap, CapLabels, 3);
            _vsync = GUILayout.Toggle(_vsync, "VSync (overrides FPS cap)");
            _showFps = GUILayout.Toggle(_showFps, "Show FPS");
            GUILayout.Label($"Master volume: {_volume * 100f:0}%");
            _volume = GUILayout.HorizontalSlider(_volume, 0f, 1f);
            if (GUILayout.Button("Save audio / performance", GUILayout.Height(30))) { ApplyAudioFrame(); SaveGeneral(); }
            GUILayout.Space(12);
            GUI.enabled = !_moving;
            if (GUILayout.Button("Resume  [Esc]", GUILayout.Height(38))) TogglePause();
            if (GUILayout.Button("Restart encounter", GUILayout.Height(32))) { Time.timeScale = 1f; AudioListener.pause = false; SceneManager.LoadScene(SceneManager.GetActiveScene().name); }
            if (!Application.isEditor && GUILayout.Button("Quit game", GUILayout.Height(30))) Application.Quit();
            GUI.enabled = true;
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
