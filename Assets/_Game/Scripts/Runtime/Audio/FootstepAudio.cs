using Game.Player;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// Plays a footstep clip at a cadence based on movement speed.
    /// Falls back silently when clips or AudioSource are missing.
    /// </summary>
    public sealed class FootstepAudio : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip[] walkClips;
        [SerializeField] private AudioClip[] sprintClips;
        [SerializeField] private float stepIntervalWalk = 0.55f;
        [SerializeField] private float stepIntervalSprint = 0.36f;
        [SerializeField] private float minSpeed = 0.6f;

        private PlayerController _controller;
        private float _timer;
        private bool _alternate;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            if (source == null) source = GetComponent<AudioSource>();
        }

        private void Update()
        {
            if (_controller == null || source == null) return;
            if (_controller.ControlLocked && !_controller.IsDodging) return;

            float speed = _controller.HorizontalVelocity.magnitude;
            if (speed < minSpeed) return;

            bool sprinting = speed > 4f;
            _timer += Time.deltaTime;
            float interval = sprinting ? stepIntervalSprint : stepIntervalWalk;

            if (_timer >= interval)
            {
                _timer = 0f;
                var clips = sprinting && sprintClips is { Length: > 0 } ? sprintClips : walkClips;
                if (clips == null || clips.Length == 0) return;

                // Alternate feet for a natural rhythm.
                _alternate = !_alternate;
                AudioClip clip = clips[_alternate ? 0 : Mathf.Min(1, clips.Length - 1)];
                source.PlayOneShot(clip);
            }
        }
    }
}
