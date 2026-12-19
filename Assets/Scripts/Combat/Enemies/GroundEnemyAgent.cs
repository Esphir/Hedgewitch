// Shared base for enemies that plan on the navmesh and move with physics so knockback still works
using System;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace Hedgewitch.Combat
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(NavMeshAgent))]
    public abstract class GroundEnemyAgent : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("Found by the Player tag if left empty.")]
        [SerializeField] protected Transform target;

        [Tooltip("Starts chasing when the player is this close and in sight.")]
        [Min(0f)] [SerializeField] protected float aggroRange = 14f;

        [Tooltip("Gives up and wanders again past this distance.")]
        [Min(0f)] [SerializeField] protected float loseInterestRange = 24f;

        [SerializeField] protected LayerMask sightBlockers = 1;

        [Tooltip("Seconds it keeps chasing after the player hits it, however far away or out of sight they are. Each hit restarts the timer.")]
        [Min(0f)] [SerializeField] protected float provokedMemory = 8f;

        [Header("Movement")]
        [Min(0f)] [SerializeField] protected float runSpeed = 5.6f;
        [Min(0f)] [SerializeField] protected float wanderSpeed = 1.6f;
        [Min(0.1f)] [SerializeField] protected float acceleration = 25f;
        [Min(0f)] [SerializeField] protected float turnSpeed = 540f;
        [Min(0.5f)] [SerializeField] protected float wanderRadius = 6f;

        [Tooltip("Seconds between path updates while chasing.")]
        [Min(0.05f)] [SerializeField] protected float repathInterval = 0.2f;

        [Header("Telegraph")]
        [Tooltip("Model squashed during the wind up. First child if left empty.")]
        [SerializeField] protected Transform model;

        [SerializeField] protected Vector3 windUpSquash = new Vector3(1.15f, 0.8f, 1.15f);

        [Tooltip("Colour the body turns as an attack winds up, strongest just before it lands. Stands in until there are wind up animations.")]
        [SerializeField] protected Color windUpFlash = new Color(1f, 0.12f, 0.08f);

        [Range(0f, 1f)] [SerializeField] protected float windUpFlashStrength = 0.85f;

        [Tooltip("Colour of the ground shape showing where a melee hit will land.")]
        [SerializeField] protected Color attackShapeColor = new Color(0.95f, 0.15f, 0.1f, 0.45f);

        [Header("Interruptions")]
        [Tooltip("Staggers in a row before it shrugs them off until its next attack is thrown. 0 can always be interrupted.")]
        [Min(0)] [SerializeField] protected int interruptLimit = 3;

        [Tooltip("Seconds without a stagger before the count starts again.")]
        [Min(0.1f)] [SerializeField] protected float interruptMemory = 3f;

        [Tooltip("Longest it stays unstoppable waiting to attack, so it cannot keep it forever.")]
        [Min(0.1f)] [SerializeField] protected float armourTimeout = 4f;

        [Tooltip("Seconds after the attack is thrown that it stays unstoppable so the hit itself lands.")]
        [Min(0f)] [SerializeField] protected float armourAfterAttack = 0.35f;

        [Tooltip("Wind up colour for an attack that cannot be interrupted, so the player knows to dodge rather than hit.")]
        [SerializeField] protected Color armouredFlash = new Color(1f, 0.65f, 0.05f);

        protected Rigidbody body;
        protected NavMeshAgent agent;
        protected Health health;
        protected float repathTimer;
        protected Vector3 home;
        protected Vector3 wanderPoint;

        private float provokedUntil = float.NegativeInfinity;
        private Vector3 modelRestScale = Vector3.one;
        private readonly ContactPoint[] contactBuffer = new ContactPoint[8];
        private Vector3 obstacleNormal;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private Renderer[] tintRenderers;
        private Color[] tintBase;
        private MaterialPropertyBlock tintBlock;
        private bool tinted;
        private HitReaction hitReaction;
        private Collider ownCollider;
        private AttackShape attackShape;
        private int interruptions;
        private float lastInterruptTime = float.NegativeInfinity;
        private bool armoured;
        private float armourGivesUpAt;
        private float armourEndsAt;
        private bool ownUnstoppable;

        // Raised when the telegraph starts so sounds and effects can warn the player
        public event Action<GroundEnemyAgent> AttackStarted;

        // Raised when the swing lands or the shot leaves
        public event Action<GroundEnemyAgent> AttackReleased;

        public event Action<GroundEnemyAgent, IDamageable> AttackLanded;

        private float groundScale = 1f;
        private float groundScaleUntil = -1f;

        public Transform Target => target;

        // Share of its speed the ground lets it keep right now, such as wading through bog
        public float GroundScale => Time.time < groundScaleUntil ? groundScale : 1f;

        // Slows the enemy for a moment, renewed every step it stays on the rough ground
        public void HoldGroundScale(float scale, float seconds)
        {
            groundScale = Mathf.Clamp01(scale);
            groundScaleUntil = Time.time + seconds;
        }

        public bool IsProvoked => Time.time < provokedUntil;

        protected virtual void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.freezeRotation = true;

            // The agent only plans the route and physics moves the body so knockback still works
            agent = GetComponent<NavMeshAgent>();
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.avoidancePriority = Random.Range(40, 60);

            if (model == null && transform.childCount > 0)
            {
                model = transform.GetChild(0);
            }

            if (model != null)
            {
                modelRestScale = model.localScale;
            }

            CollectTintRenderers();
            hitReaction = GetComponent<HitReaction>();
            ownCollider = GetComponent<Collider>();

            home = transform.position;
            wanderPoint = home;

            // Subscribed for the whole lifetime so hits still register while a stagger has this switched off
            health = GetComponent<Health>();
            if (health != null)
            {
                health.Damaged += HandleDamaged;
            }
        }

        protected virtual void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= HandleDamaged;
            }

            attackShape?.Dispose();
        }

        // Ground strip shown while a melee attack winds up, null until the first one
        public AttackShape Shape => attackShape;

        // Shrugging off staggers until its next attack is thrown
        public bool IsArmoured => armoured;

        public int Interruptions => interruptions;

        protected virtual void OnDisable()
        {
            CountInterruption();
            ResetModel();
            if (agent != null && agent.isOnNavMesh)
            {
                agent.ResetPath();
            }
        }

        private void FixedUpdate()
        {
            if (armoured && (Time.time >= armourEndsAt || Time.time >= armourGivesUpAt))
            {
                EndArmour();
            }

            FindTarget();
            SyncAgent();
            Tick(Time.fixedDeltaTime);

            // Contacts arrive after this step's physics so each one only steers the next step
            obstacleNormal = Vector3.zero;
        }

        protected abstract void Tick(float deltaTime);

        // Called when the player hits this enemy or a packmate calls it in
        protected virtual void OnProvoked()
        {
        }

        // Locks on to an attacker for a while from any range or angle
        public void Provoke(Transform attacker)
        {
            if (attacker == null)
            {
                return;
            }

            target = attacker;
            provokedUntil = Time.time + provokedMemory;
            OnProvoked();
        }

        private void HandleDamaged(DamageInfo info, DamageResult result)
        {
            Transform attacker = info.Source != null ? info.Source.transform : null;
            if (result.Defeated || attacker == null || !(attacker.CompareTag("Player") || attacker == target))
            {
                return;
            }

            Provoke(attacker);
        }

        protected void RaiseAttackStarted() => AttackStarted?.Invoke(this);

        protected void RaiseAttackReleased()
        {
            if (armoured)
            {
                armourEndsAt = Mathf.Min(armourEndsAt, Time.time + armourAfterAttack);
            }

            AttackReleased?.Invoke(this);
        }

        // For attacks of its own that cannot be interrupted, kept alongside the interruption armour
        protected void SetUnstoppable(bool on)
        {
            ownUnstoppable = on;
            ApplyUnstoppable();
        }

        // A stagger switches the brain off so each one that does is an interruption
        private void CountInterruption()
        {
            if (hitReaction == null || !hitReaction.IsStaggered || interruptLimit <= 0 || (health != null && !health.IsAlive))
            {
                return;
            }

            if (Time.time - lastInterruptTime > interruptMemory)
            {
                interruptions = 0;
            }

            interruptions++;
            lastInterruptTime = Time.time;
            if (interruptions >= interruptLimit && !armoured)
            {
                armoured = true;
                armourGivesUpAt = Time.time + armourTimeout;
                armourEndsAt = float.PositiveInfinity;
                ApplyUnstoppable();
            }
        }

        private void EndArmour()
        {
            armoured = false;
            interruptions = 0;
            ApplyUnstoppable();
        }

        private void ApplyUnstoppable()
        {
            if (hitReaction != null)
            {
                hitReaction.Unstoppable = ownUnstoppable || armoured;
            }
        }

        protected void RaiseAttackLanded(IDamageable victim) => AttackLanded?.Invoke(this, victim);

        // Remembers which way static walls push back so steering can slide along them
        private void OnCollisionStay(Collision collision)
        {
            Rigidbody other = collision.rigidbody;
            if (other != null && !other.isKinematic)
            {
                return;
            }

            int count = collision.GetContacts(contactBuffer);
            for (int i = 0; i < count; i++)
            {
                Vector3 normal = contactBuffer[i].normal;
                if (normal.y > 0.5f)
                {
                    continue;
                }

                normal.y = 0f;
                obstacleNormal += normal;
            }
        }

        // Ambles round its home point and returns true once it spots the target
        protected bool TickWander(float deltaTime)
        {
            repathTimer -= deltaTime;
            if (repathTimer <= 0f || FlatDistance(transform.position, wanderPoint) < 0.8f)
            {
                Vector2 offset = Random.insideUnitCircle * wanderRadius;
                Vector3 candidate = home + new Vector3(offset.x, 0f, offset.y);
                wanderPoint = NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : candidate;
                repathTimer = 3f;
                SetDestination(wanderPoint, wanderSpeed);
            }

            Steer(PathDirection(wanderPoint), wanderSpeed, deltaTime);
            return CanSeeTarget(aggroRange);
        }

        // Follows the navmesh towards a point refreshing the path now and then
        protected void PathTowards(Vector3 destination, float speed, float deltaTime)
        {
            repathTimer -= deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                SetDestination(destination, speed);
            }

            Steer(PathDirection(destination), speed, deltaTime);
        }

        // True when the target is gone or too far to bother with
        protected bool ShouldGiveUp()
        {
            return target == null || (FlatDistance(transform.position, target.position) > loseInterestRange && !IsProvoked);
        }

        protected Vector3 FlatToTarget()
        {
            if (target == null)
            {
                return Vector3.zero;
            }

            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            return toTarget;
        }

        protected float TargetDistance()
        {
            return target != null ? FlatDistance(transform.position, target.position) : float.PositiveInfinity;
        }

        protected void SetDestination(Vector3 destination, float speed)
        {
            if (agent.isOnNavMesh)
            {
                agent.speed = speed;
                agent.SetDestination(destination);
            }
        }

        // Next step along the navmesh path or straight at the goal when off the mesh
        protected Vector3 PathDirection(Vector3 destination)
        {
            if (agent.isOnNavMesh && (agent.hasPath || agent.pathPending))
            {
                Vector3 desired = agent.desiredVelocity;
                desired.y = 0f;
                if (desired.sqrMagnitude > 0.01f)
                {
                    return desired;
                }

                if (agent.hasPath && agent.remainingDistance <= agent.stoppingDistance)
                {
                    return Vector3.zero;
                }
            }

            return destination - transform.position;
        }

        protected void ClearPath()
        {
            if (agent.isOnNavMesh && agent.hasPath)
            {
                agent.ResetPath();
            }
        }

        // Keeps the agent's idea of where it is on top of the physics body
        private void SyncAgent()
        {
            if (!agent.enabled)
            {
                return;
            }

            if (agent.isOnNavMesh)
            {
                if (FlatDistance(agent.nextPosition, body.position) > 1.5f)
                {
                    agent.Warp(body.position);
                }
                else
                {
                    agent.nextPosition = body.position;
                }
            }
            else if (NavMesh.SamplePosition(body.position, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
        }

        protected void Steer(Vector3 direction, float speed, float deltaTime, bool face = true)
        {
            direction.y = 0f;
            direction = SlideAlongObstacle(direction);
            Vector3 velocity = body.linearVelocity;
            Vector3 planar = new Vector3(velocity.x, 0f, velocity.z);
            Vector3 desired = direction.sqrMagnitude > 1e-4f ? direction.normalized * (speed * GroundScale) : Vector3.zero;
            body.AddForce((desired - planar) * acceleration, ForceMode.Acceleration);

            if (face && desired.sqrMagnitude > 0.01f)
            {
                Face(desired, deltaTime);
            }
        }

        // Drops the part of the push that goes into a wall so the body slides round corners instead of wedging on them
        private Vector3 SlideAlongObstacle(Vector3 direction)
        {
            if (obstacleNormal.sqrMagnitude < 1e-4f || direction.sqrMagnitude < 1e-4f)
            {
                return direction;
            }

            Vector3 normal = obstacleNormal.normalized;
            float into = Vector3.Dot(direction.normalized, normal);
            if (into >= 0f)
            {
                return direction;
            }

            // Head on there is no side to slide to so keep pushing and let the path move on
            Vector3 slide = direction.normalized - normal * into;
            return slide.sqrMagnitude > 0.01f ? slide.normalized * direction.magnitude : direction;
        }

        protected void Brake()
        {
            Vector3 velocity = body.linearVelocity;
            body.AddForce(new Vector3(-velocity.x, 0f, -velocity.z) * acceleration, ForceMode.Acceleration);
        }

        protected void Lunge(Vector3 direction, float speed)
        {
            Vector3 velocity = body.linearVelocity;
            velocity.x = direction.x * speed;
            velocity.z = direction.z * speed;
            body.linearVelocity = velocity;
        }

        protected void Face(Vector3 direction, float deltaTime)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f)
            {
                return;
            }

            Quaternion desired = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, turnSpeed * deltaTime);
        }

        protected bool CanSeeTarget(float range)
        {
            if (target == null)
            {
                return false;
            }

            Vector3 eye = transform.position + Vector3.up * 0.8f;
            Vector3 toTarget = target.position + Vector3.up * 0.8f - eye;
            float distance = toTarget.magnitude;
            if (distance > range)
            {
                return false;
            }

            // Hitting the player's own collider still counts as seeing them
            return !Physics.Raycast(eye, toTarget / Mathf.Max(distance, 1e-4f), out RaycastHit hit, distance, sightBlockers, QueryTriggerInteraction.Ignore)
                || hit.transform.IsChildOf(target);
        }

        // Hurts the target if any of its colliders sit in the sphere and returns whether it landed
        protected bool TryHitTarget(Vector3 centre, float radius, Vector3 direction, float damage, float knockback, float stagger, DamageTags tags = DamageTags.Melee)
        {
            if (target == null)
            {
                return false;
            }

            Collider[] hits = Physics.OverlapSphere(centre, radius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (!hits[i].transform.IsChildOf(target))
                {
                    continue;
                }

                IDamageable victim = hits[i].GetComponentInParent<IDamageable>();
                if (victim == null || !victim.IsAlive)
                {
                    continue;
                }

                victim.ApplyDamage(new DamageInfo
                {
                    Amount = damage,
                    Point = hits[i].ClosestPoint(centre),
                    Direction = direction,
                    Knockback = knockback,
                    Stagger = stagger,
                    Tags = tags,
                    Source = gameObject
                });

                RaiseAttackLanded(victim);
                return true;
            }

            return false;
        }

        protected void FindTarget()
        {
            if (target != null)
            {
                return;
            }

            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                target = player.transform;
            }
        }

        // Blends the model from rest towards the wind up squash
        // Squashes and reddens the body as the wind up fills
        protected void SetSquash(float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (model != null)
            {
                model.localScale = Vector3.Scale(modelRestScale, Vector3.Lerp(Vector3.one, windUpSquash, amount));
            }

            Tint(amount * amount * windUpFlashStrength);
        }

        protected void ResetModel()
        {
            if (model != null)
            {
                model.localScale = modelRestScale;
            }

            ClearTint();
            attackShape?.Hide();
        }

        // Strip on the ground from the feet out to where the hit will reach
        protected void ShowAttackShape(Vector3 direction, float length, float width, float progress)
        {
            attackShape ??= new AttackShape(attackShapeColor);
            Vector3 feet = transform.position;
            if (ownCollider != null)
            {
                feet.y = ownCollider.bounds.min.y;
            }

            attackShape.Show(feet, direction, length, width, progress);
        }

        private void CollectTintRenderers()
        {
            Renderer[] all = GetComponentsInChildren<Renderer>(true);
            System.Collections.Generic.List<Renderer> kept = new System.Collections.Generic.List<Renderer>();
            System.Collections.Generic.List<Color> colors = new System.Collections.Generic.List<Color>();
            foreach (Renderer renderer in all)
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer))
                {
                    continue;
                }

                Material material = renderer.sharedMaterial;
                Color color = Color.white;
                if (material != null && material.HasProperty(BaseColorId))
                {
                    color = material.GetColor(BaseColorId);
                }
                else if (material != null && material.HasProperty(ColorId))
                {
                    color = material.GetColor(ColorId);
                }

                kept.Add(renderer);
                colors.Add(color);
            }

            tintRenderers = kept.ToArray();
            tintBase = colors.ToArray();
            tintBlock = new MaterialPropertyBlock();
        }

        // Leaves the body alone while the white hit flash is showing
        private void Tint(float amount)
        {
            if (tintRenderers == null || (hitReaction != null && hitReaction.IsFlashing))
            {
                return;
            }

            for (int i = 0; i < tintRenderers.Length; i++)
            {
                if (tintRenderers[i] == null)
                {
                    continue;
                }

                Color color = Color.Lerp(tintBase[i], armoured ? armouredFlash : windUpFlash, amount);
                color.a = tintBase[i].a;
                tintBlock.SetColor(BaseColorId, color);
                tintBlock.SetColor(ColorId, color);
                tintRenderers[i].SetPropertyBlock(tintBlock);
            }

            tinted = true;
        }

        private void ClearTint()
        {
            if (!tinted || tintRenderers == null)
            {
                return;
            }

            tinted = false;

            // The hit flash clears the body itself when it ends
            if (hitReaction != null && hitReaction.IsFlashing)
            {
                return;
            }

            tintBlock.Clear();
            for (int i = 0; i < tintRenderers.Length; i++)
            {
                if (tintRenderers[i] != null)
                {
                    tintRenderers[i].SetPropertyBlock(tintBlock);
                }
            }
        }

        protected static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        protected virtual void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, aggroRange);
        }
    }
}
