using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Third-person orbit camera with mouse look, distance zoom and sphere-cast collision.
    /// Exposes the camera-relative movement basis through ActiveCamera.
    /// Tuning values are serialized; scene integration sets the follow target.
    /// </summary>
    public sealed class ThirdPersonOrbitCamera : MonoBehaviour
    {
        public static Camera ActiveCamera { get; private set; }

        [Header("Target")]
        [SerializeField] private Transform followTarget;
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.6f, 0f);

        [Header("Orbit")]
        [SerializeField] private float yawSpeedDegPerPx = 2.6f;
        [SerializeField] private float pitchSpeedDegPerPx = 1.8f;
        [SerializeField] private float minPitch = -30f;
        [SerializeField] private float maxPitch = 65f;
        [SerializeField] private float distance = 4.2f;
        [SerializeField] private float minDistance = 1.2f;
        [SerializeField] private float maxDistance = 7f;
        [SerializeField] private float collisionRadius = 0.25f;
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField] private float rotationSmoothing = 18f;
        [SerializeField] private float distanceSmoothing = 10f;

        private float _yaw;
        private float _pitch = 12f;
        private float _currentDistance;
        private GameInput _input;
        private Camera _camera;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            ActiveCamera = _camera;
            _currentDistance = distance;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnEnable()
        {
            _input = GameInput.Current;
        }

        private void OnDestroy()
        {
            if (ActiveCamera == _camera) ActiveCamera = null;
        }

        public void SetFollowTarget(Transform target)
        {
            followTarget = target;
            if (followTarget != null)
            {
                Vector3 pivot = followTarget.position + targetOffset;
                _yaw = followTarget.eulerAngles.y + 180f;
                _pitch = 12f;
                ApplyImmediate(pivot);
            }
        }

        private void LateUpdate()
        {
            if (followTarget == null) return;

            // Mouse look
            if (_input != null)
            {
                Vector2 look = _input.ReadLookDelta();
                _yaw += look.x * yawSpeedDegPerPx;
                _pitch -= look.y * pitchSpeedDegPerPx;
                _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            }

            Vector3 pivot = followTarget.position + targetOffset;

            Quaternion targetRot = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSmoothing * Time.deltaTime);

            // Collision-aware distance
            Vector3 back = transform.rotation * Vector3.back;
            float desired = distance;
            if (Physics.SphereCast(pivot, collisionRadius, back, out RaycastHit hit, distance + collisionRadius, collisionMask, QueryTriggerInteraction.Ignore))
            {
                desired = Mathf.Clamp(hit.distance - collisionRadius * 0.5f, minDistance, distance);
            }
            _currentDistance = Mathf.MoveTowards(_currentDistance, desired, distanceSmoothing * Time.deltaTime * 4f);
            _currentDistance = Mathf.Clamp(_currentDistance, minDistance, Mathf.Min(distance, maxDistance));

            transform.position = pivot + back * _currentDistance;
        }

        private void ApplyImmediate(Vector3 pivot)
        {
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.position = pivot + transform.rotation * Vector3.back * distance;
        }
    }
}
