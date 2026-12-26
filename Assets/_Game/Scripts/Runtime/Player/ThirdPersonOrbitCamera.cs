using UnityEngine;
using Game.Combat;
using Game.Enemies;

namespace Game.Player
{
    public sealed class ThirdPersonOrbitCamera : MonoBehaviour
    {
        public static Camera ActiveCamera { get; private set; }
        public static Health LockedTarget { get; private set; }
        private float _occludedSeconds;
        private const float LockDistance = 15f;
        [Header("Target")]
        [SerializeField] private Transform followTarget;
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.6f, 0f);
        [Header("Orbit")]
        [SerializeField] private float yawSpeedDegPerPx = 0.18f;
        [SerializeField] private float pitchSpeedDegPerPx = 0.14f;
        [SerializeField] private float minPitch = -30f;
        [SerializeField] private float maxPitch = 65f;
        [SerializeField] private float distance = 4.2f;
        [SerializeField] private float minDistance = 1.2f;
        [SerializeField] private float maxDistance = 7f;
        [SerializeField] private float collisionRadius = 0.25f;
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField] private float rotationSmoothing = 18f;
        [SerializeField] private float distanceSmoothing = 10f;
        [SerializeField] private float zoomStep = 0.45f;
        private float _yaw, _pitch = 12f, _currentDistance;
        private Camera _camera;
        private bool _initialized;
        private RaycastHit[] _hits = new RaycastHit[32];

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            ActiveCamera = _camera;
            if (_camera != null) _camera.nearClipPlane = 0.08f;
            // M1 scenes serialized old pixel sensitivities; migrate those defaults only.
            if (Mathf.Approximately(yawSpeedDegPerPx, 2.6f)) yawSpeedDegPerPx = 0.18f;
            if (Mathf.Approximately(pitchSpeedDegPerPx, 1.8f)) pitchSpeedDegPerPx = 0.14f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        private void Start() { if (followTarget != null) InitializeOrbit(); }
        private void OnDestroy() { if (ActiveCamera == _camera) { ActiveCamera = null; LockedTarget = null; } }
        public void SetFollowTarget(Transform target)
        {
            followTarget = target;
            LockedTarget = null;
            _initialized = false;
            if (target != null) InitializeOrbit();
        }
        private void InitializeOrbit()
        {
            _yaw = followTarget.eulerAngles.y;
            _pitch = 12f;
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 pivot = followTarget.position + targetOffset;
            _currentDistance = SafeDistance(pivot, transform.rotation * Vector3.back);
            transform.position = pivot + transform.rotation * Vector3.back * _currentDistance;
            _initialized = true;
        }
        private bool IsTarget(Collider c)
        {
            return c != null && (c.transform == followTarget || c.transform.IsChildOf(followTarget));
        }
        private float SafeDistance(Vector3 pivot, Vector3 back)
        {
            float limit = distance;
            int count = Physics.SphereCastNonAlloc(pivot, collisionRadius, back, _hits, distance, collisionMask, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = _hits;
            if (count == _hits.Length) { hits = Physics.SphereCastAll(pivot, collisionRadius, back, distance, collisionMask, QueryTriggerInteraction.Ignore); count = hits.Length; }
            for (int i = 0; i < count; i++)
                if (hits[i].collider != null && !IsTarget(hits[i].collider))
                    limit = Mathf.Min(limit, Mathf.Max(0f, hits[i].distance - 0.06f));
            return limit;
        }
        private void ToggleLock()
        {
            if (LockedTarget != null) { LockedTarget = null; return; }
            if (_camera == null) return;
            float best = float.MaxValue;
            foreach (var enemy in FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            {
                var health = enemy.GetComponent<Health>();
                if (health == null || health.IsDead) continue;
                Vector3 point = enemy.transform.position + Vector3.up;
                float range = Vector3.Distance(followTarget.position, enemy.transform.position);
                Vector3 view = _camera.WorldToViewportPoint(point);
                if (range > LockDistance || view.z <= 0 || view.x < 0 || view.x > 1 || view.y < 0 || view.y > 1) continue;
                if (!CombatRules.ClearPath(followTarget, enemy.transform, followTarget.position + targetOffset, point)) continue;
                float score = new Vector2(view.x - .5f, view.y - .5f).sqrMagnitude * 20f + range * .04f;
                if (score < best) { best = score; LockedTarget = health; }
            }
            _occludedSeconds = 0f;
        }
        private void ValidateLock()
        {
            if (LockedTarget == null) return;
            var own = followTarget.GetComponent<Health>();
            if (LockedTarget.IsDead || !LockedTarget.gameObject.activeInHierarchy || (own != null && own.IsDead) || Vector3.Distance(followTarget.position, LockedTarget.transform.position) > LockDistance + 3f) { LockedTarget = null; return; }
            if (CombatRules.ClearPath(followTarget, LockedTarget.transform, followTarget.position + targetOffset, LockedTarget.transform.position + Vector3.up)) _occludedSeconds = 0f;
            else if ((_occludedSeconds += Time.deltaTime) > 0.65f) LockedTarget = null;
        }
        private void LateUpdate()
        {
            if (followTarget == null) return;
            if (!_initialized) InitializeOrbit();
            if (Time.timeScale == 0f) return;
            var input = GameInput.Current;
            ValidateLock();
            var ownerHealth = followTarget.GetComponent<Health>();
            if (input != null && input.MouseLocked && input.LockPressed && (ownerHealth == null || !ownerHealth.IsDead)) ToggleLock();
            if (input != null && input.MouseLocked && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = input.ReadLookDelta();
                if (LockedTarget == null)
                {
                    _yaw += look.x * yawSpeedDegPerPx;
                    _pitch = Mathf.Clamp(_pitch - look.y * pitchSpeedDegPerPx, minPitch, maxPitch);
                }
                float scroll = input.ReadZoomDelta();
                if (Mathf.Abs(scroll) > 0.01f)
                    distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * zoomStep, minDistance, maxDistance);
            }
            Vector3 pivot = followTarget.position + targetOffset;
            if (LockedTarget != null)
            {
                Vector3 dir = LockedTarget.transform.position + Vector3.up - pivot;
                if (dir.sqrMagnitude > 0.01f)
                {
                    _yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    _pitch = Mathf.Clamp(-Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg + 8f, minPitch, maxPitch);
                }
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(_pitch, _yaw, 0f), 1f - Mathf.Exp(-rotationSmoothing * Time.deltaTime));
            Vector3 back = transform.rotation * Vector3.back;
            float safe = SafeDistance(pivot, back);
            // Retract immediately against obstacles; smooth only outward travel.
            _currentDistance = safe < _currentDistance ? safe : Mathf.Lerp(_currentDistance, safe, 1f - Mathf.Exp(-distanceSmoothing * Time.deltaTime));
            transform.position = pivot + back * _currentDistance;
        }
    }
}
