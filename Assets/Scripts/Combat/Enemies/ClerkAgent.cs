// Ranged enemy that keeps its distance and lobs globs of acid that leave burning puddles
using System;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace Hedgewitch.Combat
{
    [DisallowMultipleComponent]
    public class ClerkAgent : GroundEnemyAgent
    {
        public enum State
        {
            Wander,
            Reposition,
            WindUp,
            Spit,
            Recover
        }

        [Header("Keeping distance")]
        [Tooltip("Closest and furthest the Clerk likes to be from the player while spitting.")]
        [SerializeField] private Vector2 preferredRange = new Vector2(6f, 11f);

        [Tooltip("Backs away when the player gets this close.")]
        [Min(0f)] [SerializeField] private float fleeRange = 4f;

        [Min(0f)] [SerializeField] private float fleeSpeed = 3.6f;

        [Tooltip("Speed while side stepping between shots.")]
        [Min(0f)] [SerializeField] private float strafeSpeed = 1.8f;

        [Header("Acid glob")]
        [Tooltip("Telegraph time before the glob leaves.")]
        [Min(0f)] [SerializeField] private float windUpTime = 0.6f;

        [Tooltip("Seconds between globs.")]
        [Min(0f)] [SerializeField] private float spitCooldown = 2.4f;

        [Min(0f)] [SerializeField] private float recoverTime = 0.35f;

        [Tooltip("Damage when the glob hits the player directly.")]
        [Min(0f)] [SerializeField] private float globDamage = 8f;

        [Tooltip("How close to the player the glob must burst to count as a direct hit.")]
        [Min(0.1f)] [SerializeField] private float globHitRadius = 1f;

        [Min(0f)] [SerializeField] private float globKnockback = 1.5f;
        [Min(0f)] [SerializeField] private float globStagger = 0.1f;

        [Tooltip("Metres per second along the ground. Slower globs are easier to dodge.")]
        [Min(1f)] [SerializeField] private float globSpeed = 11f;

        [Min(0f)] [SerializeField] private float arcHeight = 2.5f;

        [Tooltip("0 aims where the player is and 1 aims where they will be if they keep moving.")]
        [Range(0f, 1f)] [SerializeField] private float leadTarget = 0.7f;

        [Tooltip("Random miss in metres around the aim point.")]
        [Min(0f)] [SerializeField] private float aimSpread = 0.5f;

        [Tooltip("Where the glob leaves from. The Clerk's head height if left empty.")]
        [SerializeField] private Transform mouth;

        [SerializeField] private Material globMaterial;

        [Header("Acid puddle")]
        [Min(0.1f)] [SerializeField] private float puddleRadius = 1.4f;
        [Min(0.1f)] [SerializeField] private float puddleLifetime = 4f;

        [Tooltip("Damage each time the puddle burns.")]
        [Min(0f)] [SerializeField] private float puddleDamage = 3f;

        [Min(0.05f)] [SerializeField] private float puddleTickInterval = 0.5f;

        [SerializeField] private Material puddleMaterial;

        private State state = State.Wander;
        private float stateTimer;
        private float nextSpitTime;
        private float strafeSide = 1f;
        private float strafeSwitchTime;
        private Vector3 fleePoint;

        public event Action<ClerkAgent, MusketShell> GlobLaunched;
        public event Action<ClerkAgent, Vector3, AcidPuddle> GlobBurst;

        public State CurrentState => state;

        public float GlobDamage => globDamage;

        public Vector2 PreferredRange => preferredRange;

        public float FleeRange => fleeRange;

        private void OnEnable()
        {
            // Back from a stagger mid spit
            if (state == State.WindUp || state == State.Spit)
            {
                Enter(State.Recover);
            }
        }

        protected override void OnProvoked()
        {
            if (state == State.Wander)
            {
                Enter(State.Reposition);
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
                        Enter(State.Reposition);
                    }

                    break;
                case State.Reposition:
                    TickReposition(deltaTime);
                    break;
                case State.WindUp:
                    TickWindUp(deltaTime);
                    break;
                case State.Spit:
                    Enter(State.Recover);
                    break;
                case State.Recover:
                    Brake();
                    if (stateTimer >= recoverTime)
                    {
                        Enter(State.Reposition);
                    }

                    break;
            }
        }

        private void TickReposition(float deltaTime)
        {
            if (ShouldGiveUp())
            {
                Enter(State.Wander);
                return;
            }

            float distance = TargetDistance();
            bool inSight = CanSeeTarget(preferredRange.y + 2f);

            if (distance < fleeRange)
            {
                Flee(deltaTime);
                return;
            }

            if (Time.time >= nextSpitTime && inSight && distance <= preferredRange.y + 1f)
            {
                Enter(State.WindUp);
                return;
            }

            if (distance > preferredRange.y || !inSight)
            {
                PathTowards(target.position, runSpeed, deltaTime);
                return;
            }

            Strafe(distance, deltaTime);
        }

        // Backs off along the navmesh so it does not reverse into a wall
        private void Flee(float deltaTime)
        {
            repathTimer -= deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                Vector3 away = -FlatToTarget().normalized;
                Vector3 candidate = transform.position + away * (preferredRange.x - fleeRange + 3f);
                fleePoint = NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : candidate;
                SetDestination(fleePoint, fleeSpeed);
            }

            Steer(PathDirection(fleePoint), fleeSpeed, deltaTime, false);
            Face(FlatToTarget(), deltaTime);
        }

        // Side steps round the player and drifts back into the comfortable band
        private void Strafe(float distance, float deltaTime)
        {
            ClearPath();
            if (Time.time >= strafeSwitchTime)
            {
                strafeSide = -strafeSide;
                strafeSwitchTime = Time.time + Random.Range(1.2f, 2.6f);
            }

            Vector3 toTarget = FlatToTarget().normalized;
            Vector3 sideways = Vector3.Cross(Vector3.up, toTarget) * strafeSide;
            float middle = (preferredRange.x + preferredRange.y) * 0.5f;
            float closer = Mathf.Clamp((distance - middle) / Mathf.Max(0.1f, preferredRange.y - middle), -1f, 1f);
            Steer(sideways + toTarget * closer, strafeSpeed, deltaTime, false);
            Face(toTarget, deltaTime);
        }

        private void TickWindUp(float deltaTime)
        {
            Brake();
            Face(FlatToTarget(), deltaTime);
            SetSquash(windUpTime > 0f ? stateTimer / windUpTime : 1f);
            if (stateTimer >= windUpTime)
            {
                Enter(State.Spit);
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
                    ClearPath();
                    RaiseAttackStarted();
                    break;

                case State.Spit:
                    ResetModel();
                    nextSpitTime = Time.time + spitCooldown;
                    SpitGlob();
                    RaiseAttackReleased();
                    break;

                case State.Recover:
                    ResetModel();
                    break;

                case State.Wander:
                    ResetModel();
                    home = transform.position;
                    break;
            }
        }

        // Launches the glob from the mouth to where the player is heading
        public MusketShell SpitGlob()
        {
            if (target == null)
            {
                return null;
            }

            Vector3 from = mouth != null ? mouth.position : transform.position + Vector3.up * 0.9f + transform.forward * 0.4f;
            Vector3 aim = target.position;
            float flight = Mathf.Clamp(FlatDistance(from, aim) / globSpeed, 0.35f, 1.6f);

            Rigidbody targetBody = target.GetComponentInParent<Rigidbody>();
            if (targetBody != null)
            {
                Vector3 velocity = targetBody.linearVelocity;
                velocity.y = 0f;
                aim += velocity * (flight * leadTarget);
            }

            Vector2 miss = Random.insideUnitCircle * aimSpread;
            aim += new Vector3(miss.x, 0f, miss.y);

            MusketShell glob = MusketShell.CreateDefault(globMaterial);
            glob.name = "Acid Glob";
            glob.transform.localScale = Vector3.one * 0.32f;
            Transform prey = target;
            GameObject owner = gameObject;
            glob.Launch(from, aim, flight, arcHeight, 0.16f, ~0, transform, point => HandleBurst(point, prey, owner));
            GlobLaunched?.Invoke(this, glob);
            return glob;
        }

        // Works even if the Clerk died while the glob was in the air
        private void HandleBurst(Vector3 point, Transform prey, GameObject owner)
        {
            if (prey != null)
            {
                HitWithGlob(point, prey, owner);
            }

            AcidPuddle puddle = null;
            if (FindGround(point, out Vector3 ground))
            {
                puddle = AcidPuddle.Create(ground, puddleMaterial);
                puddle.Configure(puddleRadius, puddleLifetime, puddleDamage, puddleTickInterval, owner);
            }

            GlobBurst?.Invoke(this, point, puddle);
        }

        private void HitWithGlob(Vector3 point, Transform prey, GameObject owner)
        {
            Collider[] hits = Physics.OverlapSphere(point, globHitRadius, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider hit in hits)
            {
                if (!hit.transform.IsChildOf(prey))
                {
                    continue;
                }

                IDamageable victim = hit.GetComponentInParent<IDamageable>();
                if (victim == null || !victim.IsAlive)
                {
                    continue;
                }

                Vector3 direction = prey.position - point;
                direction.y = 0f;
                victim.ApplyDamage(new DamageInfo
                {
                    Amount = globDamage,
                    Point = hit.ClosestPoint(point),
                    Direction = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.forward,
                    Knockback = globKnockback,
                    Stagger = globStagger,
                    Tags = DamageTags.Ranged | DamageTags.Acid,
                    Source = owner
                });

                RaiseAttackLanded(victim);
                return;
            }
        }

        // Floor under the burst skipping the player and any enemy in the way
        private bool FindGround(Vector3 point, out Vector3 ground)
        {
            ground = point;
            RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up * 0.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            foreach (RaycastHit hit in hits)
            {
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                {
                    continue;
                }

                if (hit.normal.y > 0.5f && hit.distance < nearest)
                {
                    nearest = hit.distance;
                    ground = hit.point;
                    found = true;
                }
            }

            return found;
        }

        protected override void OnDrawGizmosSelected()
        {
            base.OnDrawGizmosSelected();
            Gizmos.color = new Color(0.4f, 1f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, preferredRange.x);
            Gizmos.DrawWireSphere(transform.position, preferredRange.y);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, fleeRange);
        }
    }
}
