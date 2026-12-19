// Small fast pack enemy that calls in nearby wolves rings the player and darts in to bite a few at a time
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Hedgewitch.Combat
{
    [DisallowMultipleComponent]
    public class WolfmanAgent : GroundEnemyAgent
    {
        public enum State
        {
            Wander,
            Chase,
            Circle,
            WindUp,
            Bite,
            Retreat
        }

        // Every wolf alive so packmates can find each other and share out the bites
        private static readonly List<WolfmanAgent> Pack = new List<WolfmanAgent>();

        [Header("Pack")]
        [Tooltip("Wolves this close join in when one spots or is hit by the player.")]
        [Min(0f)] [SerializeField] private float packAlertRadius = 12f;

        [Tooltip("How far from the player the pack circles while waiting to bite.")]
        [Min(0.5f)] [SerializeField] private float ringRadius = 2.8f;

        [Tooltip("Speed while circling the player.")]
        [Min(0f)] [SerializeField] private float circleSpeed = 4.5f;

        [Tooltip("Degrees ahead on the ring each wolf aims for so the pack keeps drifting round. 0 holds still.")]
        [Range(0f, 90f)] [SerializeField] private float orbitLead = 18f;

        [Tooltip("Wolves keep at least this far from each other.")]
        [Min(0f)] [SerializeField] private float spacing = 2f;

        [Tooltip("Most wolves winding up or biting the same player at once.")]
        [Min(1)] [SerializeField] private int maxBiters = 2;

        [Header("Bite")]
        [Tooltip("Telegraph time before the lunge. Long while there are no wind up animations.")]
        [Min(0f)] [SerializeField] private float windUpTime = 0.5f;
        [Min(0.02f)] [SerializeField] private float biteTime = 0.22f;
        [Min(0f)] [SerializeField] private float lungeSpeed = 10f;

        [Tooltip("How far in front the bite sphere sits.")]
        [Min(0f)] [SerializeField] private float hitReach = 0.6f;

        [Min(0.1f)] [SerializeField] private float hitRadius = 0.6f;
        [Min(0f)] [SerializeField] private float damage = 4f;
        [Min(0f)] [SerializeField] private float knockback = 2.5f;
        [Min(0f)] [SerializeField] private float stagger = 0.06f;

        [Tooltip("Seconds spent backing off after a bite.")]
        [Min(0f)] [SerializeField] private float retreatTime = 0.5f;

        [Min(0f)] [SerializeField] private float retreatSpeed = 5f;

        [Tooltip("Random wait in seconds between one wolf's bites.")]
        [SerializeField] private Vector2 biteCooldown = new Vector2(1f, 2.2f);

        private State state = State.Wander;
        private float stateTimer;
        private float nextBiteTime;
        private float orbitSide;
        private Vector3 biteDirection;
        private bool bitten;

        public State CurrentState => state;

        public float Damage => damage;

        public int MaxBiters => maxBiters;

        public bool IsBiting => state == State.WindUp || state == State.Bite;

        public static IReadOnlyList<WolfmanAgent> All => Pack;

        protected override void Awake()
        {
            base.Awake();
            orbitSide = Random.value < 0.5f ? -1f : 1f;
        }

        private void OnEnable()
        {
            if (!Pack.Contains(this))
            {
                Pack.Add(this);
            }

            // Back from a stagger mid bite
            if (IsBiting)
            {
                Enter(State.Retreat);
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Pack.Remove(this);
        }

        protected override void OnProvoked()
        {
            if (state == State.Wander)
            {
                Enter(State.Chase);
            }

            CallPack();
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
                        CallPack();
                    }

                    break;
                case State.Chase:
                    TickChase(deltaTime);
                    break;
                case State.Circle:
                    TickCircle(deltaTime);
                    break;
                case State.WindUp:
                    TickWindUp(deltaTime);
                    break;
                case State.Bite:
                    if (!bitten)
                    {
                        bitten = TryHitTarget(transform.position + biteDirection * hitReach, hitRadius, biteDirection, damage, knockback, stagger);
                    }

                    if (stateTimer >= biteTime)
                    {
                        Enter(State.Retreat);
                    }

                    break;
                case State.Retreat:
                    TickRetreat(deltaTime);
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

            if (TargetDistance() <= ringRadius + 2f)
            {
                Enter(State.Circle);
                return;
            }

            PathTowards(target.position, runSpeed, deltaTime);
        }

        private void TickCircle(float deltaTime)
        {
            if (ShouldGiveUp())
            {
                Enter(State.Wander);
                return;
            }

            float distance = TargetDistance();
            if (distance > ringRadius + 4f)
            {
                Enter(State.Chase);
                return;
            }

            if (Time.time >= nextBiteTime && distance <= ringRadius + 1f && BitersOn(target) < maxBiters)
            {
                Enter(State.WindUp);
                return;
            }

            Steer(CircleDirection(distance), circleSpeed, deltaTime, false);
            Face(FlatToTarget(), deltaTime);
        }

        // Heads for a spot on the ring that slides round over time and keeps clear of packmates
        private Vector3 CircleDirection(float distance)
        {
            Vector3 fromTarget = -FlatToTarget();
            if (fromTarget.sqrMagnitude < 1e-4f)
            {
                fromTarget = -transform.forward;
            }

            Vector3 bearing = Quaternion.Euler(0f, orbitSide * orbitLead, 0f) * fromTarget.normalized;
            Vector3 slot = target.position + bearing * ringRadius;
            Vector3 toSlot = slot - transform.position;
            toSlot.y = 0f;

            Vector3 push = Vector3.zero;
            foreach (WolfmanAgent other in Pack)
            {
                if (other == this || other.target != target)
                {
                    continue;
                }

                Vector3 away = transform.position - other.transform.position;
                away.y = 0f;
                float gap = away.magnitude;
                if (gap < spacing)
                {
                    // Pushed round the ring rather than straight out so the pack spreads to surround
                    Vector3 sideways = Vector3.Cross(Vector3.up, fromTarget.normalized);
                    float side = Vector3.Dot(away, sideways) >= 0f ? 1f : -1f;
                    Vector3 spread = gap > 1e-3f ? away / gap : sideways * side;
                    push += (spread + sideways * side) * ((spacing - gap) / spacing);
                }
            }

            return Vector3.ClampMagnitude(toSlot, 1f) + push * 1.5f;
        }

        private void TickWindUp(float deltaTime)
        {
            Brake();
            Vector3 toTarget = FlatToTarget();
            if (toTarget.sqrMagnitude > 1e-4f)
            {
                biteDirection = toTarget.normalized;
                Face(biteDirection, deltaTime);
            }

            float progress = windUpTime > 0f ? stateTimer / windUpTime : 1f;
            SetSquash(progress);
            ShowAttackShape(biteDirection, BiteLength, hitRadius * 2f, progress);
            if (stateTimer >= windUpTime)
            {
                Enter(State.Bite);
            }
        }

        // Lunge distance plus the bite sphere's reach
        private float BiteLength => lungeSpeed * biteTime + hitReach + hitRadius;

        private void TickRetreat(float deltaTime)
        {
            Vector3 away = -FlatToTarget();
            Steer(away, retreatSpeed, deltaTime, false);
            Face(-away, deltaTime);
            if (stateTimer >= retreatTime)
            {
                Enter(target != null ? State.Circle : State.Wander);
            }
        }

        private void Enter(State next)
        {
            state = next;
            stateTimer = 0f;
            repathTimer = 0f;

            switch (next)
            {
                case State.Circle:
                    ClearPath();
                    break;

                case State.WindUp:
                    biteDirection = transform.forward;
                    RaiseAttackStarted();
                    break;

                case State.Bite:
                    bitten = false;
                    ResetModel();
                    Lunge(biteDirection, lungeSpeed);
                    RaiseAttackReleased();
                    break;

                case State.Retreat:
                    ResetModel();
                    nextBiteTime = Time.time + Random.Range(biteCooldown.x, Mathf.Max(biteCooldown.x, biteCooldown.y));
                    break;

                case State.Wander:
                    ResetModel();
                    home = transform.position;
                    break;
            }
        }

        // Wakes up idle packmates nearby and points them at the same player
        private void CallPack()
        {
            if (target == null)
            {
                return;
            }

            foreach (WolfmanAgent other in Pack.ToArray())
            {
                if (other == this || other.state != State.Wander)
                {
                    continue;
                }

                if (FlatDistance(transform.position, other.transform.position) <= packAlertRadius)
                {
                    other.JoinHunt(target);
                }
            }
        }

        private void JoinHunt(Transform prey)
        {
            target = prey;
            Enter(State.Chase);
        }

        public static int BitersOn(Transform prey)
        {
            int count = 0;
            foreach (WolfmanAgent wolf in Pack)
            {
                if (wolf.target == prey && wolf.IsBiting)
                {
                    count++;
                }
            }

            return count;
        }

        protected override void OnDrawGizmosSelected()
        {
            base.OnDrawGizmosSelected();
            Gizmos.color = new Color(0.6f, 0.4f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, packAlertRadius);
            if (target != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(target.position, ringRadius);
            }
        }
    }
}
