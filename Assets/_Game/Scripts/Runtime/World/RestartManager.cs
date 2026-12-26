using Game.Combat;
using Game.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.World
{
    /// <summary>
    /// Death → restart flow: watches player health, respawns in place (no scene reload —
    /// keeps the session simple) when R is pressed after death.
    /// A full scene reload path exists for fresh state if tuning requires it.
    /// </summary>
    public sealed class RestartManager : MonoBehaviour
    {
        [SerializeField] private GameObject player;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Text hint;

        private Health _health;
        private PlayerController _controller;
        private PlayerCombat _combat;

        private void Awake()
        {
            if (player == null) { enabled = false; return; }
            _health = player.GetComponent<Health>();
            _controller = player.GetComponent<PlayerController>();
            _combat = player.GetComponent<PlayerCombat>();
        }

        private void Update()
        {
            if (_health == null || Time.timeScale <= 0f) return;
            if (hint != null) hint.enabled = _health.IsDead;

            if (_health.IsDead && Keyboard.RPressedThisFrame())
            {
                Respawn();
            }
        }

        private void Respawn()
        {
            _health.ResetToFull();
            if (_controller != null) _controller.ResetState();
            if (_combat != null) _combat.ResetAfterRespawn();

            Transform t = spawnPoint != null ? spawnPoint : transform;
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.SetPositionAndRotation(t.position, Quaternion.Euler(0f, t.eulerAngles.y, 0f));
            if (cc != null) cc.enabled = true;
        }

        private static class Keyboard
        {
            public static bool RPressedThisFrame()
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb == null) return false;
                return kb.rKey.wasPressedThisFrame;
            }
        }
    }
}
