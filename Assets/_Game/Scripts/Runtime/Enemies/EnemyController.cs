using Game.Combat;
using Game.Player;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Enemies
{
    /// <summary>
    /// Minimal readable enemy AI for M1: idle → chase (when player near) → telegraph windup →
    /// strike (damage via overlap) → recovery → repeat. Death plays defeat state and disables
    /// the body. NavMeshAgent drives approach; no pathfinding complexity beyond M1 scope.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class EnemyController : MonoBehaviour
    {
        public enum EnemyState { Idle, Chasing, Telegraphing, Striking, Recovering, Defeated }

        [Header("Senses")]
        [SerializeField] private float aggroRadius = 14f;
        [SerializeField] private float attackRange = 2.3f;

        [Header("Telegraph / strike timing")]
        [SerializeField] private float telegraphSeconds = 0.8f;
        [SerializeField] private float strikeSeconds = 0.5f;
        [SerializeField] private float recoverySeconds = 1.1f;
        [SerializeField] private float strikeStaminaPauseSeconds = 0.4f;

        [Header("Damage")]
        [SerializeField] private float damage = 22f;
        [SerializeField] private float strikeRadius = 1.9f;
        [SerializeField] private Transform strikeCenter;

        [Header("Animator (optional)")]
        [SerializeField] private Animator animator;

        public EnemyState State { get; private set; } = EnemyState.Idle;

        private NavMeshAgent _agent;
        private Health _health;
        private Transform _player;
        private float _stateTimer;
        private bool _strikeAttempted;
        private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
        private static readonly int TelegraphHash = Animator.StringToHash("Telegraph");
        private static readonly int StrikeHash = Animator.StringToHash("Strike");
        private static readonly int DieHash = Animator.StringToHash("Die");

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _health = GetComponent<Health>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.Died += OnDied;
                _health.Damaged += OnDamaged;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Died -= OnDied;
                _health.Damaged -= OnDamaged;
            }
        }

        private void OnDamaged(float amount, float remaining)
        {
            // Interrupt a windup when hit — readable hit reaction.
            if (State == EnemyState.Telegraphing)
                SetState(EnemyState.Recovering, recoverySeconds * 0.5f);
        }

        private void OnDied()
        {
            SetState(EnemyState.Defeated, 0f);
            if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
            _agent.enabled = false;
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
            if (animator != null) animator.SetTrigger(DieHash);
        }

        private void SetState(EnemyState next, float duration)
        {
            State = next;
            _stateTimer = duration;

            switch (next)
            {
                case EnemyState.Telegraphing:
                    if (animator != null) animator.SetTrigger(TelegraphHash);
                    break;
                case EnemyState.Striking:
                    _strikeAttempted = false;
                    if (animator != null) animator.SetTrigger(StrikeHash);
                    break;
            }
        }

        private void Update()
        {
            if (State == EnemyState.Defeated || Time.timeScale <= 0f || !_agent.enabled || !_agent.isOnNavMesh) return;

            if (_player == null)
            {
                var pc = FindPlayer();
                if (pc == null) return;
                _player = pc.transform;
            }

            var playerHealth = _player.GetComponent<Health>();
            if (playerHealth == null || playerHealth.IsDead)
            {
                _agent.isStopped = true;
                if (animator != null) animator.SetFloat(MoveSpeedHash, 0f);
                SetState(EnemyState.Idle, 0f);
                return;
            }

            float playerDist = Vector3.Distance(transform.position, _player.position);

            switch (State)
            {
                case EnemyState.Idle:
                    if (playerDist <= aggroRadius)
                        SetState(EnemyState.Chasing, 0f);
                    break;

                case EnemyState.Chasing:
                    _agent.isStopped = false;
                    _agent.SetDestination(_player.position);
                    float speed01 = _agent.velocity.magnitude / Mathf.Max(0.1f, _agent.speed);
                    if (animator != null) animator.SetFloat(MoveSpeedHash, speed01, 0.15f, Time.deltaTime);

                    if (playerDist <= attackRange)
                    {
                        _agent.isStopped = true;
                        if (animator != null) animator.SetFloat(MoveSpeedHash, 0f);
                        FacePlayer();
                        SetState(EnemyState.Telegraphing, telegraphSeconds);
                    }
                    break;

                case EnemyState.Telegraphing:
                    _stateTimer -= Time.deltaTime;
                    FacePlayer();
                    if (_stateTimer <= 0f)
                        SetState(EnemyState.Striking, strikeSeconds);
                    break;

                case EnemyState.Striking:
                    _stateTimer -= Time.deltaTime;
                    if (!_strikeAttempted && _stateTimer <= strikeSeconds - Mathf.Clamp(strikeStaminaPauseSeconds, 0f, strikeSeconds))
                    {
                        _strikeAttempted = true;
                        DoStrike();
                    }
                    if (_stateTimer <= 0f)
                        SetState(EnemyState.Recovering, recoverySeconds);
                    break;

                case EnemyState.Recovering:
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                        SetState(EnemyState.Chasing, 0f);
                    break;
            }
        }

        private void FacePlayer()
        {
            if (_player == null) return;
            Vector3 dir = _player.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 6f * Time.deltaTime);
            }
        }

        private void DoStrike()
        {
            Vector3 center = strikeCenter != null ? strikeCenter.position : transform.position + transform.forward;
            Collider[] hits = Physics.OverlapSphere(center, strikeRadius, ~0, QueryTriggerInteraction.Ignore);
            foreach (var col in hits)
            {
                var health = col.GetComponentInParent<Health>();
                if (health == null || health.IsDead || _player == null || health.transform != _player) continue;
                if (!CombatRules.Faces(transform.forward, _player.position - transform.position, 65f)) continue;
                if (!CombatRules.ClearPath(transform, _player, transform.position + Vector3.up * 0.8f, _player.position + Vector3.up * 0.8f)) continue;
                var combat = _player.GetComponent<PlayerCombat>();
                if (combat != null) combat.ReceiveEnemyStrike(damage, transform);
                else health.TakeDamage(damage);
                break;
            }
        }

        private static PlayerController FindPlayer()
        {
            return FindAnyObjectByType<PlayerController>();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, aggroRadius);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}
