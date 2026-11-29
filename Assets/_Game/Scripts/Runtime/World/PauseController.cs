using Game.Player;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Minimal pause: toggles timescale and mouse lock. M2 adds a proper menu.
    /// </summary>
    public sealed class PauseController : MonoBehaviour
    {
        private bool _paused;
        private GameInput _input;

        private void OnEnable()
        {
            _input = GameInput.Current;
            if (_input != null) _input.PausePressed += TogglePause;
        }

        private void OnDisable()
        {
            if (_input != null) _input.PausePressed -= TogglePause;
        }

        private void TogglePause()
        {
            _paused = !_paused;
            Time.timeScale = _paused ? 0f : 1f;
            if (_input != null) _input.SetMouseLocked(!_paused);
        }

        private void OnApplicationQuit()
        {
            Time.timeScale = 1f;
        }
    }
}
