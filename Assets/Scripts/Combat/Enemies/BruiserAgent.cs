// Heavy melee enemy that follows the navmesh to the player and swings when close
using UnityEngine;

namespace Hedgewitch.Combat
{
    [DisallowMultipleComponent]
    public class BruiserAgent : GroundEnemyAgent
    {
        public enum State
        {
            Wander,
            Chase,
            WindUp,
            Strike,
            Recover
        }

        [Header("Attack")]
        [Tooltip("Starts the wind up when the player is this close.")]
        [Min(0.1f)] [SerializeField] private float attackRange = 1.8f;

        [Tooltip("Telegraph time before the swing lands.")]
        [Min(0f)] [SerializeField] private float windUpTime = 0.45f;

        [Min(0.02f)] [SerializeField] private float strikeTime = 0.18f;
        [Min(0f)] [SerializeField] private float lungeSpeed = 7f;

        [Tooltip("How far in front the hit sphere sits.")]
        [Min(0f)] [SerializeField] private float hitReach = 1.1f;

        [Min(0.1f)] [SerializeField] private float hitRadius = 1f;
        [Min(0f)] [SerializeField] private float damage = 12f;
        [Min(0f)] [SerializeField] private float knockback = 7f;
        [Min(0f)] [SerializeField] private float stagger = 0.2f;

        [Tooltip("Cooldown after a swing before chasing again.")]
        [Min(0f)] [SerializeField] private float recoverTime = 1.2f;

        private State state = State.Wander;
        private float stateTimer;
        private Vector3 strikeDirection;
        private bool struck;

        public State CurrentState => state;

        public float Damage => damage;

        protected override void OnProvoked()
        {
            if (state == State.Wander)
            {
                Enter(State.Chase);
            }
        }

        private void OnEnable()
        {
            // Back from a stagger mid swing
            if (state == State.WindUp || state == State.Strike)
            {
                Enter(State.Recover);
            }
        }

        protected override void Tick(float deltaTime)
        {
            stateTimer += deltaTime;
            switch (state)
            {
                case State.Wander:
                    if (TickWander(deltaTime))
                    {
                        Enter(State.Chase);
                    }

                    break;
                case State.Chase:
                    TickChase(deltaTime);
                    break;
                case State.WindUp:
                    TickWindUp(deltaTime);
                    break;
                case State.Strike:
                    if (!struck)
                    {
                        struck = TryHitTarget(transform.position + strikeDirection * hitReach, hitRadius, strikeDirection, damage, knockback, stagger);
                    }

                    if (stateTimer >= strikeTime)
                    {
                        Enter(State.Recover);
                    }

                    break;
                case State.Recover:
                    Brake();
                    if (stateTimer >= recoverTime)
                    {
                        Enter(State.Chase);
                    }

                    break;
            }
        }

        private void TickChase(float deltaTime)
        {
            if (ShouldGiveUp())
            {
                Enter(State.Wander);
                return;
            }

            if (TargetDistance() <= attackRange && CanSeeTarget(attackRange + 1f))
            {
                Enter(State.WindUp);
                return;
            }

            PathTowards(target.position, runSpeed, deltaTime);
        }

        private void TickWindUp(float deltaTime)
        {
            Brake();

            Vector3 toTarget = FlatToTarget();
            if (toTarget.sqrMagnitude > 1e-4f)
            {
                strikeDirection = toTarget.normalized;
                Face(strikeDirection, deltaTime);
            }

            SetSquash(windUpTime > 0f ? stateTimer / windUpTime : 1f);
            if (stateTimer >= windUpTime)
            {
                Enter(State.Strike);
            }
        }

        private void Enter(State next)
        {
            state = next;
            stateTimer = 0f;
            repathTimer = 0f;

            switch (next)
            {
                case State.WindUp:
                    strikeDirection = transform.forward;
                    RaiseAttackStarted();
                    break;

                case State.Strike:
                    struck = false;
                    ResetModel();
                    Lunge(strikeDirection, lungeSpeed);
                    RaiseAttackReleased();
                    break;

                case State.Recover:
                    ResetModel();
                    break;

                case State.Wander:
                    home = transform.position;
                    break;
            }
        }

        protected override void OnDrawGizmosSelected()
        {
            base.OnDrawGizmosSelected();
            Gizmos.color = Color.red;
            Vector3 forward = Application.isPlaying ? strikeDirection : transform.forward;
            Gizmos.DrawWireSphere(transform.position + forward * hitReach, hitRadius);
        }
    }
}
