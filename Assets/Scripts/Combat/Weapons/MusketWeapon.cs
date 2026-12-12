// Flintlock musket with an ignition delay and a reload that fires a long shot a lobbed blast a spray or a charged line
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Combat
{
    // Lob spray and charged are meant to be unlocked by upgrades and for now are picked by hand
    public enum MusketMode
    {
        LongShot,
        Lob,
        Spray,
        Charged
    }

    [Serializable]
    public class MusketChargeSettings
    {
        [Tooltip("Seconds of holding to reach full charge.")]
        [Min(0.05f)] public float chargeTime = 0.8f;

        [Tooltip("Length of the line from a quick tap, in metres.")]
        [Min(0.5f)] public float minRange = 4f;

        [Tooltip("Length of the line at full charge, in metres.")]
        [Min(0.5f)] public float maxRange = 18f;

        [Tooltip("Damage to each enemy on the line from a quick tap.")]
        [Min(0f)] public float minDamage = 6f;

        [Tooltip("Damage to each enemy on the line at full charge.")]
        [Min(0f)] public float maxDamage = 20f;

        [Tooltip("Width of the line that hits enemies, in metres.")]
        [Min(0.05f)] public float width = 0.9f;

        [Tooltip("Horizontal speed given to each enemy hit, in m/s.")]
        [Min(0f)] public float knockback = 3f;

        [Tooltip("Seconds each enemy hit loses control.")]
        [Min(0f)] public float stagger = 0.35f;

        [Tooltip("Walking speed while charging, as a fraction of normal.")]
        [Range(0f, 1f)] public float moveScaleWhileCharging = 0.5f;

        [Min(0.05f)] public float reloadTime = 1.6f;

        [Tooltip("Colour of the arrow on the floor while charging. It brightens as the charge fills.")]
        public Color indicatorColor = new Color(1f, 0.97f, 0.9f, 0.55f);

        [Tooltip("Colour of the streak left by the shot.")]
        public Color streakColor = new Color(1f, 0.95f, 0.8f, 0.9f);

        [Tooltip("Optional material for the arrow and streak. A see through unlit one is made if left empty.")]
        public Material lineMaterial;
    }

    [Serializable]
    public class MusketLobSettings
    {
        [Tooltip("Damage at the centre of the blast.")]
        [Min(0f)] public float damage = 14f;

        [Tooltip("Radius of the blast in metres.")]
        [Min(0.1f)] public float blastRadius = 3f;

        [Tooltip("Fraction of the damage dealt at the very edge of the blast.")]
        [Range(0f, 1f)] public float edgeDamage = 0.4f;

        [Tooltip("Horizontal speed given to whatever is caught, in m/s.")]
        [Min(0f)] public float knockback = 5f;

        [Tooltip("Upward speed given to whatever is caught, in m/s.")]
        [Min(0f)] public float launch = 3f;

        [Tooltip("Seconds the target loses control.")]
        [Min(0f)] public float stagger = 0.6f;

        [Tooltip("Farthest the shell can be thrown, in metres.")]
        [Min(1f)] public float maxRange = 14f;

        [Tooltip("Closest the shell lands, in metres, so it never bursts at the witch's feet.")]
        [Min(0f)] public float minRange = 2.5f;

        [Tooltip("Height of the arc at its peak, in metres.")]
        [Min(0f)] public float arcHeight = 4f;

        [Tooltip("How fast the shell covers ground, in m/s.")]
        [Min(1f)] public float flightSpeed = 16f;

        [Min(0.05f)] public float reloadTime = 2.2f;

        [Tooltip("Speed a 1 kg loose prop is thrown at by the blast, in m/s.")]
        [Min(0f)] public float propImpact = 10f;
    }

    [Serializable]
    public class MusketSpraySettings
    {
        [Tooltip("Pellets in each shot.")]
        [Min(1)] public int pellets = 7;

        [Tooltip("Total width of the cone in degrees.")]
        [Range(0f, 120f)] public float coneAngle = 40f;

        [Tooltip("Random wobble added to each pellet in degrees.")]
        [Range(0f, 15f)] public float wobble = 3f;

        [Tooltip("Damage per pellet.")]
        [Min(0f)] public float damage = 3f;

        [Min(1f)] public float range = 9f;

        [Min(1f)] public float pelletSpeed = 55f;

        [Min(0.001f)] public float pelletRadius = 0.08f;

        [Tooltip("Horizontal speed each pellet gives whatever it hits, in m/s.")]
        [Min(0f)] public float knockback = 1.5f;

        [Tooltip("Seconds the target loses control.")]
        [Min(0f)] public float stagger = 0.25f;

        [Min(0.05f)] public float reloadTime = 1.3f;
    }

    public class MusketWeapon : Weapon
    {
        [Header("Mode")]
        [Tooltip("Which shot the trigger fires. Use the buttons at the top of the Inspector to switch while testing.")]
        [SerializeField] private MusketMode mode = MusketMode.LongShot;

        [Header("Long Shot")]
        [Min(0f)] [SerializeField] private float damage = 18f;

        [Tooltip("Horizontal speed given to whatever is hit, in m/s.")]
        [Min(0f)] [SerializeField] private float knockback = 3f;

        [Tooltip("Seconds the target loses control.")]
        [Min(0f)] [SerializeField] private float stagger = 0.35f;

        [Min(1f)] [SerializeField] private float projectileSpeed = 70f;

        [Min(1f)] [SerializeField] private float maxRange = 35f;

        [Min(0.001f)] [SerializeField] private float projectileRadius = 0.12f;

        [Tooltip("Upward facing surfaces this close to the witch's feet count as floor, so aiming at them fires a level shot.")]
        [Min(0f)] [SerializeField] private float floorTolerance = 0.25f;

        [Tooltip("Steepest the shot tilts up or down to reach what is under the cursor, in degrees.")]
        [Range(0f, 80f)] [SerializeField] private float maxShotPitch = 45f;

        [Tooltip("Enemies this far above or below the ball's path still count as hit, so level shots catch short and tall enemies. Scenery only stops the ball at its real size.")]
        [Min(0f)] [SerializeField] private float enemyHitReach = 0.9f;

        [Tooltip("How wide the ball counts as for enemies, in metres. Scenery only stops the ball at Projectile Radius.")]
        [Min(0.001f)] [SerializeField] private float enemyHitRadius = 0.4f;

        [Tooltip("Degrees between balls when more than one is fired per shot.")]
        [Range(0f, 30f)] [SerializeField] private float extraShotSpread = 5f;

        [Tooltip("Speed a 1 kg loose prop is knocked at when struck, in m/s.")]
        [Min(0f)] [SerializeField] private float propImpact = 9f;

        [SerializeField] private LayerMask hitLayers = ~0;

        [Header("Lob")]
        [SerializeField] private MusketLobSettings lob = new MusketLobSettings();

        [Header("Spray")]
        [SerializeField] private MusketSpraySettings spray = new MusketSpraySettings();

        [Header("Charged")]
        [Tooltip("Hold the trigger to stretch a line on the floor, then let go to hit every enemy along it. Walls cut the line short.")]
        [SerializeField] private MusketChargeSettings charge = new MusketChargeSettings();

        [Header("Timing")]
        [Tooltip("Delay between pulling the trigger and the shot: the flash in the pan.")]
        [Min(0f)] [SerializeField] private float ignitionDelay = 0.08f;

        [Tooltip("Reload for the long shot. Lob and spray have their own.")]
        [Min(0.05f)] [SerializeField] private float reloadTime = 1.6f;

        [Tooltip("Keep reloading while another weapon is in hand.")]
        [SerializeField] private bool reloadWhileHolstered = true;

        [Header("Body")]
        [Tooltip("Speed the shot pushes the witch backward, in m/s.")]
        [Min(0f)] [SerializeField] private float recoilSpeed = 3f;

        [Min(0f)] [SerializeField] private float recoilDuration = 0.1f;

        [Tooltip("Walking speed just after firing, as a fraction of normal.")]
        [Range(0f, 1f)] [SerializeField] private float moveScaleAfterShot = 0.35f;

        [Min(0f)] [SerializeField] private float slowAfterShotDuration = 0.3f;

        [Header("Look")]
        [Tooltip("Where the ball leaves the barrel. Its forward is ignored; the shot follows the aim.")]
        [SerializeField] private Transform muzzle;

        [Tooltip("Model transform kicked on firing and tilted while reloading.")]
        [SerializeField] private Transform model;

        [SerializeField] private Light muzzleFlash;

        [Min(0f)] [SerializeField] private float muzzleFlashIntensity = 8f;

        [Min(0.01f)] [SerializeField] private float muzzleFlashDuration = 0.07f;

        [Tooltip("Optional prefab for the ball. A plain ball is built if left empty.")]
        [SerializeField] private MusketBall projectilePrefab;

        [SerializeField] private Material projectileMaterial;

        [SerializeField] private Material trailMaterial;

        [SerializeField] private Color trailColor = new Color(1f, 0.95f, 0.85f, 0.8f);

        private bool loaded = true;
        private float reloadProgress = 1f;
        private float ignitionTimer = -1f;
        private float flashTimer;
        private float kick;
        private Quaternion modelRestRotation = Quaternion.identity;
        private Vector3 modelRestPosition;
        private bool charging;
        private float chargeProgress;
        private float firedCharge;
        private LineRenderer chargeArrow;
        private readonly HashSet<IDamageable> chargeVictims = new HashSet<IDamageable>();

        public override WeaponSlot Slot => WeaponSlot.Ranged;

        public override bool IsBusy => ignitionTimer >= 0f;

        public bool IsLoaded => loaded;

        public bool IsReloading => !loaded;

        // 0 just after firing and 1 when loaded
        public float ReloadProgress => loaded ? 1f : reloadProgress;

        public float Damage
        {
            get => damage;
            set => damage = Mathf.Max(0f, value);
        }

        public float ReloadTime
        {
            get => reloadTime;
            set => reloadTime = Mathf.Max(0.05f, value);
        }

        public MusketMode Mode
        {
            get => mode;
            set
            {
                if (mode == value)
                {
                    return;
                }

                CancelCharge();
                mode = value;
                ModeChanged?.Invoke(this);
            }
        }

        public MusketLobSettings Lob => lob;

        public MusketSpraySettings Spray => spray;

        public MusketChargeSettings Charge => charge;

        public bool IsCharging => charging;

        // 0 just pressed and 1 fully charged
        public float ChargeProgress => charging ? chargeProgress : 0f;

        // Reload time of the mode in hand
        public float CurrentReloadTime
        {
            get
            {
                switch (mode)
                {
                    case MusketMode.Lob:
                        return lob.reloadTime;
                    case MusketMode.Spray:
                        return spray.reloadTime;
                    case MusketMode.Charged:
                        return charge.reloadTime;
                    default:
                        return reloadTime;
                }
            }
        }

        public float ProjectileSpeed
        {
            get => projectileSpeed;
            set => projectileSpeed = Mathf.Max(1f, value);
        }

        // Where the cursor crossed muzzle height on the last shot
        public Vector3 LastAimTarget { get; private set; }

        // The surface point under the cursor on the last shot
        public Vector3 LastCursorPoint { get; private set; }

        public event Action<MusketWeapon> Fired;
        public event Action<MusketWeapon, MusketBall> BallLaunched;
        public event Action<MusketWeapon> DryFired;
        public event Action<MusketWeapon> Reloaded;
        public event Action<MusketWeapon> ModeChanged;
        public event Action<MusketWeapon, MusketShell> ShellLaunched;
        public event Action<MusketWeapon> ChargeStarted;

        // Start and end of the line at barrel height and every enemy it hit
        public event Action<MusketWeapon, Vector3, Vector3, IReadOnlyCollection<IDamageable>> ChargedShotFired;

        protected override void Awake()
        {
            base.Awake();

            if (model != null)
            {
                modelRestRotation = model.localRotation;
                modelRestPosition = model.localPosition;
            }

            SetFlash(0f);
        }

        public override void TickInput(in CombatInputFrame input)
        {
            if (mode == MusketMode.Charged)
            {
                TickCharge(input);
                return;
            }

            if (input.PrimaryPressed)
            {
                PullTrigger();
            }
        }

        // Holding stretches the line and letting go fires it
        private void TickCharge(in CombatInputFrame input)
        {
            if (!charging)
            {
                if (input.PrimaryPressed)
                {
                    BeginCharge();
                }

                return;
            }

            if (!input.PrimaryHeld)
            {
                firedCharge = chargeProgress;
                CancelCharge();
                PullTrigger();
                return;
            }

            float speed = Stats.AttackSpeedMultiplier / Mathf.Max(0.05f, charge.chargeTime);
            chargeProgress = Mathf.MoveTowards(chargeProgress, 1f, Time.deltaTime * speed);

            Vector3 start = SweepStart(MuzzlePosition());
            Vector3 direction = FlatAimDirection(start);
            ICombatMotor motor = Motor;
            if (motor != null)
            {
                motor.HoldFacing(direction, 0.1f);
                motor.HoldMoveScale(charge.moveScaleWhileCharging, 0.1f);
            }

            ShowArrow(start, direction);
        }

        private void BeginCharge()
        {
            if (!IsEquipped || ignitionTimer >= 0f)
            {
                return;
            }

            if (!loaded)
            {
                DryFired?.Invoke(this);
                return;
            }

            charging = true;
            chargeProgress = 0f;
            ChargeStarted?.Invoke(this);
        }

        private void CancelCharge()
        {
            charging = false;
            chargeProgress = 0f;
            if (chargeArrow != null)
            {
                chargeArrow.enabled = false;
            }
        }

        public override void CancelAction()
        {
            CancelCharge();
        }

        public void PullTrigger()
        {
            if (!IsEquipped || ignitionTimer >= 0f)
            {
                return;
            }

            if (!loaded)
            {
                DryFired?.Invoke(this);
                return;
            }

            float speed = Stats.AttackSpeedMultiplier;
            ignitionTimer = ignitionDelay / speed;

            Vector3 facing = mode == MusketMode.Lob ? LobFacing(LobTarget()) : ShotFacing(MuzzlePosition(), out _, out _);
            ICombatMotor motor = Motor;
            if (motor != null)
            {
                motor.HoldFacing(facing, ignitionTimer + 0.25f);
                motor.HoldMoveScale(0.5f, ignitionTimer);
            }

            if (ignitionTimer <= 0f)
            {
                Fire();
            }
        }

        // Finishes the reload instantly
        public void Reload()
        {
            if (loaded)
            {
                return;
            }

            loaded = true;
            reloadProgress = 1f;
            Reloaded?.Invoke(this);
        }

        protected override void OnUnequipped()
        {
            // Lowering the gun mid ignition or mid charge fizzles the shot but stays loaded
            CancelCharge();
            ignitionTimer = -1f;
            kick = 0f;
            SetFlash(0f);
            if (model != null)
            {
                model.localRotation = modelRestRotation;
                model.localPosition = modelRestPosition;
            }
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;

            if (!loaded && ignitionTimer < 0f && (IsEquipped || reloadWhileHolstered))
            {
                reloadProgress += deltaTime * Stats.ReloadSpeedMultiplier / Mathf.Max(0.05f, CurrentReloadTime);
                if (reloadProgress >= 1f)
                {
                    Reload();
                }
            }

            if (ignitionTimer >= 0f && IsEquipped)
            {
                ignitionTimer -= deltaTime;
                if (ignitionTimer <= 0f)
                {
                    Fire();
                }
            }

            if (flashTimer > 0f)
            {
                flashTimer -= deltaTime;
                SetFlash(Mathf.Clamp01(flashTimer / muzzleFlashDuration) * muzzleFlashIntensity);
            }

            UpdateModelPose(deltaTime);
        }

        private void Fire()
        {
            ignitionTimer = -1f;
            loaded = false;
            reloadProgress = 0f;

            Vector3 origin = MuzzlePosition();
            Vector3 sweepStart = SweepStart(origin);
            Vector3 facing = ShotFacing(origin, out Vector3 target, out bool hasTarget);
            Vector3 direction = facing;

            // Fire from where the muzzle really is so the shot crosses the target even mid turn
            if (hasTarget)
            {
                Vector3 fromMuzzle = target - origin;
                Vector3 flat = new Vector3(fromMuzzle.x, 0f, fromMuzzle.z);
                if (flat.sqrMagnitude > 0.01f && Vector3.Dot(flat, facing) > 0f)
                {
                    direction = ClampPitch(fromMuzzle, maxShotPitch);
                }
            }

            WeaponStats stats = Stats;
            float range = maxRange * stats.RangeMultiplier;

            LastAimTarget = hasTarget ? target : sweepStart + direction * range;
            LastCursorPoint = hasTarget ? Aim.AimPoint : LastAimTarget;

            switch (mode)
            {
                case MusketMode.Lob:
                    facing = FireLob(origin, stats);
                    break;
                case MusketMode.Spray:
                    FireSpray(origin, sweepStart, direction, stats);
                    break;
                case MusketMode.Charged:
                    facing = FireCharged(origin, sweepStart, stats);
                    break;
                default:
                    FireLongShot(origin, sweepStart, direction, range, stats);
                    break;
            }

            ICombatMotor motor = Motor;
            if (motor != null)
            {
                motor.HoldFacing(facing, 0.25f);
                motor.HoldMoveScale(moveScaleAfterShot, slowAfterShotDuration);
                if (recoilSpeed > 0f)
                {
                    motor.Lunge(-facing * recoilSpeed, recoilDuration);
                }
            }

            flashTimer = muzzleFlashDuration;
            SetFlash(muzzleFlashIntensity);
            kick = 1f;

            RaiseAttacked();
            Fired?.Invoke(this);
        }

        private Vector3 MuzzlePosition()
        {
            Transform owner = OwnerRoot;
            return muzzle != null
                ? muzzle.position
                : owner.position + Vector3.up * 0.3f + owner.forward * 0.8f;
        }

        // Facing that puts the side mounted barrel line through the shot target
        private Vector3 ShotFacing(Vector3 muzzlePosition, out Vector3 target, out bool hasTarget)
        {
            hasTarget = TryGetShotTarget(muzzlePosition, out target);

            Transform owner = OwnerRoot;
            if (!hasTarget)
            {
                return FlatAimDirection(SweepStart(muzzlePosition));
            }

            Vector3 toTarget = target - owner.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance < 0.01f)
            {
                return FlatAimDirection(SweepStart(muzzlePosition));
            }

            toTarget /= distance;

            // Sideways offset of the muzzle from the witch centre and positive is her right
            float side = (Quaternion.Inverse(owner.rotation) * (muzzlePosition - owner.position)).x;

            // Too close to line up so face the target and let the point blank sweep do the work
            if (distance <= Mathf.Abs(side) + 0.05f)
            {
                return toTarget;
            }

            float turn = Mathf.Asin(side / distance) * Mathf.Rad2Deg;
            return Quaternion.AngleAxis(-turn, Vector3.up) * toTarget;
        }

        // The isometric camera looks down so the cursor ray meets things at many heights
        // Anything standing under the cursor is aimed at directly and open floor gives a level shot
        private bool TryGetShotTarget(Vector3 muzzlePosition, out Vector3 target)
        {
            target = Vector3.zero;
            ICombatAim aim = Aim;
            if (aim == null || !aim.HasAim)
            {
                return false;
            }

            if (aim.TryGetAimSurface(out Vector3 point, out Vector3 normal) && !IsFloor(point, normal))
            {
                target = point;
                return true;
            }

            target = aim.AimPointAtHeight(muzzlePosition.y);
            return true;
        }

        private bool IsFloor(Vector3 point, Vector3 normal)
        {
            return normal.y > 0.7f && point.y <= FeetHeight() + floorTolerance;
        }

        private float FeetHeight()
        {
            Transform owner = OwnerRoot;
            Collider body = owner.GetComponent<Collider>();
            return body != null ? body.bounds.min.y : owner.position.y;
        }

        private static Vector3 ClampPitch(Vector3 direction, float maxPitch)
        {
            Vector3 flat = new Vector3(direction.x, 0f, direction.z);
            float flatLength = flat.magnitude;
            float pitch = Mathf.Atan2(direction.y, flatLength) * Mathf.Rad2Deg;
            if (Mathf.Abs(pitch) <= maxPitch)
            {
                return direction.normalized;
            }

            float clamped = Mathf.Sign(pitch) * maxPitch * Mathf.Deg2Rad;
            return (flat / flatLength * Mathf.Cos(clamped) + Vector3.up * Mathf.Sin(clamped)).normalized;
        }

        // First sweep starts on the witch centre line so close targets are not skipped
        private Vector3 SweepStart(Vector3 muzzlePosition)
        {
            Vector3 owner = OwnerRoot.position;
            return new Vector3(owner.x, muzzlePosition.y, owner.z);
        }

        private void FireLongShot(Vector3 origin, Vector3 sweepStart, Vector3 direction, float range, WeaponStats stats)
        {
            int shots = 1 + stats.ExtraShots;
            for (int i = 0; i < shots; i++)
            {
                float angle = (i - (shots - 1) * 0.5f) * extraShotSpread;
                Vector3 shotDirection = Quaternion.AngleAxis(angle, Vector3.up) * direction;
                SpawnBall(origin, sweepStart, shotDirection, range, projectileSpeed, projectileRadius, damage, knockback, stagger);
            }
        }

        // Pellets fan evenly across the cone with a little wobble each
        private void FireSpray(Vector3 origin, Vector3 sweepStart, Vector3 direction, WeaponStats stats)
        {
            int pellets = Mathf.Max(1, spray.pellets + stats.ExtraShots);
            float range = spray.range * stats.RangeMultiplier;
            for (int i = 0; i < pellets; i++)
            {
                float spread = pellets > 1 ? Mathf.Lerp(-0.5f, 0.5f, i / (float)(pellets - 1)) * spray.coneAngle : 0f;
                float angle = spread + UnityEngine.Random.Range(-spray.wobble, spray.wobble);
                Vector3 shotDirection = Quaternion.AngleAxis(angle, Vector3.up) * direction;
                SpawnBall(origin, sweepStart, shotDirection, range, spray.pelletSpeed, spray.pelletRadius, spray.damage, spray.knockback, spray.stagger);
            }
        }

        // Hits every enemy along a flat line whose length and damage grow with the charge
        private Vector3 FireCharged(Vector3 origin, Vector3 sweepStart, WeaponStats stats)
        {
            Vector3 direction = FlatAimDirection(sweepStart);
            float range = Mathf.Lerp(charge.minRange, charge.maxRange, firedCharge) * stats.RangeMultiplier;
            float hitDamage = Mathf.Lerp(charge.minDamage, charge.maxDamage, firedCharge);
            int lines = 1 + stats.ExtraShots;
            chargeVictims.Clear();

            for (int i = 0; i < lines; i++)
            {
                float angle = (i - (lines - 1) * 0.5f) * extraShotSpread;
                Vector3 lineDirection = Quaternion.AngleAxis(angle, Vector3.up) * direction;
                float reach = ChargedReach(sweepStart, lineDirection, range);
                Vector3 end = sweepStart + lineDirection * reach;
                HitAlongLine(sweepStart, lineDirection, reach, hitDamage, stats);

                MusketStreak.Create(origin, new Vector3(end.x, origin.y, end.z), charge.width * 0.25f, charge.streakColor, 0.2f, charge.lineMaterial);
                LastAimTarget = end;
                LastCursorPoint = end;
                ChargedShotFired?.Invoke(this, sweepStart, end, chargeVictims);
            }

            return direction;
        }

        // How far the line gets before a wall at barrel height stops it
        private float ChargedReach(Vector3 start, Vector3 direction, float range)
        {
            RaycastHit[] hits = Physics.SphereCastAll(start, projectileRadius, direction, range, hitLayers, QueryTriggerInteraction.Ignore);
            float reach = range;
            Transform owner = OwnerRoot;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null || IsPartOf(hit.transform, owner) || hit.collider.GetComponentInParent<IDamageable>() != null)
                {
                    continue;
                }

                // Loose clutter is knocked aside rather than stopping the shot
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                {
                    continue;
                }

                if (hit.distance > 0f && hit.distance < reach)
                {
                    reach = hit.distance;
                }
            }

            return reach;
        }

        // Enemies from below the feet to head height anywhere on the line each take one hit
        private void HitAlongLine(Vector3 start, Vector3 direction, float reach, float hitDamage, WeaponStats stats)
        {
            Vector3 bottom = start + Vector3.down * enemyHitReach;
            Vector3 top = start + Vector3.up * enemyHitReach;
            RaycastHit[] hits = Physics.CapsuleCastAll(bottom, top, charge.width * 0.5f, direction, reach, hitLayers, QueryTriggerInteraction.Ignore);
            Transform owner = OwnerRoot;

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null || IsPartOf(hit.transform, owner))
                {
                    continue;
                }

                Vector3 point = hit.distance > 0f ? hit.point : hit.collider.ClosestPoint(start);
                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null)
                {
                    if (!target.IsAlive || !chargeVictims.Add(target))
                    {
                        continue;
                    }

                    DealDamage(target, new DamageInfo
                    {
                        Amount = hitDamage * stats.DamageMultiplier,
                        Point = point,
                        Direction = direction,
                        Knockback = charge.knockback * stats.KnockbackMultiplier,
                        Launch = 0f,
                        Stagger = charge.stagger,
                        Tags = DamageTags.Ranged
                    });
                    continue;
                }

                Rigidbody prop = hit.rigidbody;
                if (prop != null && !prop.isKinematic)
                {
                    float scale = 1f / Mathf.Max(1f, Mathf.Sqrt(prop.mass));
                    prop.WakeUp();
                    prop.AddForceAtPosition(direction * (propImpact * scale * prop.mass), point, ForceMode.Impulse);
                }
            }
        }

        // Arrow on the floor showing how far the shot will reach if let go now
        private void ShowArrow(Vector3 start, Vector3 direction)
        {
            if (chargeArrow == null)
            {
                chargeArrow = MusketStreak.CreateLine("Musket Charge Arrow", charge.lineMaterial, true);
                chargeArrow.numCapVertices = 0;
                chargeArrow.widthCurve = MusketStreak.ArrowCurve();
            }

            float range = Mathf.Lerp(charge.minRange, charge.maxRange, chargeProgress) * Stats.RangeMultiplier;
            float reach = ChargedReach(start, direction, range);
            float floor = FeetHeight() + 0.05f;
            Vector3 from = new Vector3(start.x, floor, start.z) + direction * 0.4f;
            Vector3 to = new Vector3(start.x, floor, start.z) + direction * Mathf.Max(0.5f, reach);

            chargeArrow.enabled = true;
            chargeArrow.widthMultiplier = charge.width;
            MusketStreak.SetArrow(chargeArrow, from, to);

            // Brighter as it fills and white once full
            Color color = charge.indicatorColor;
            float alpha = color.a * Mathf.Lerp(0.45f, 1f, chargeProgress);
            Color tint = chargeProgress >= 1f ? new Color(1f, 1f, 1f, Mathf.Min(1f, alpha * 1.3f)) : new Color(color.r, color.g, color.b, alpha);
            chargeArrow.startColor = new Color(tint.r, tint.g, tint.b, tint.a * 0.5f);
            chargeArrow.endColor = tint;
        }

        private void OnDestroy()
        {
            if (chargeArrow != null)
            {
                Destroy(chargeArrow.gameObject);
            }
        }

        // Extra shots land beside the first along a line across the throw
        private Vector3 FireLob(Vector3 origin, WeaponStats stats)
        {
            Vector3 target = LobTarget();
            Vector3 facing = LobFacing(target);
            Vector3 across = Vector3.Cross(Vector3.up, facing);
            int shells = 1 + stats.ExtraShots;

            for (int i = 0; i < shells; i++)
            {
                Vector3 landing = target + across * ((i - (shells - 1) * 0.5f) * lob.blastRadius);
                Vector3 flat = landing - origin;
                flat.y = 0f;
                float seconds = flat.magnitude / Mathf.Max(1f, lob.flightSpeed);

                MusketShell shell = MusketShell.CreateDefault(projectileMaterial);
                shell.Launch(origin, landing, seconds, lob.arcHeight, projectileRadius * 1.5f, hitLayers, OwnerRoot, point => HandleBlast(point, stats));
                ShellLaunched?.Invoke(this, shell);
            }

            LastAimTarget = target;
            LastCursorPoint = target;
            return facing;
        }

        // The ground under the cursor kept between the lob's shortest and longest throw
        private Vector3 LobTarget()
        {
            Transform owner = OwnerRoot;
            Vector3 feet = new Vector3(owner.position.x, FeetHeight(), owner.position.z);
            Vector3 point = feet + owner.forward * lob.maxRange;

            ICombatAim aim = Aim;
            if (aim != null && aim.HasAim)
            {
                point = aim.TryGetAimSurface(out Vector3 surface, out _) ? surface : aim.AimPointAtHeight(feet.y);
            }

            Vector3 flat = point - feet;
            flat.y = 0f;
            float distance = flat.magnitude;
            float longest = lob.maxRange * Stats.RangeMultiplier;
            float shortest = Mathf.Min(lob.minRange, longest);
            Vector3 heading = distance > 0.01f ? flat / distance : FlatAimDirection(feet);
            float clamped = Mathf.Clamp(distance, shortest, longest);
            Vector3 landing = feet + heading * clamped;
            landing.y = distance > 0.01f && Mathf.Approximately(clamped, distance) ? point.y : feet.y;
            return landing;
        }

        private Vector3 LobFacing(Vector3 target)
        {
            Vector3 flat = target - OwnerRoot.position;
            flat.y = 0f;
            return flat.sqrMagnitude > 0.01f ? flat.normalized : FlatAimDirection(OwnerRoot.position);
        }

        // Damage falls off from the centre and everything caught is thrown outward
        private void HandleBlast(Vector3 point, WeaponStats stats)
        {
            MusketShell.ShowBlast(point, lob.blastRadius, projectileMaterial);

            Collider[] caught = Physics.OverlapSphere(point, lob.blastRadius, hitLayers, QueryTriggerInteraction.Ignore);
            System.Collections.Generic.HashSet<IDamageable> struck = new System.Collections.Generic.HashSet<IDamageable>();
            System.Collections.Generic.HashSet<Rigidbody> pushed = new System.Collections.Generic.HashSet<Rigidbody>();
            Transform owner = OwnerRoot;

            foreach (Collider collider in caught)
            {
                if (collider == null || IsPartOf(collider.transform, owner))
                {
                    continue;
                }

                Vector3 nearest = collider.ClosestPoint(point);
                Vector3 away = collider.bounds.center - point;
                away.y = 0f;
                Vector3 direction = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                float closeness = 1f - Mathf.Clamp01(Vector3.Distance(nearest, point) / lob.blastRadius);

                IDamageable target = collider.GetComponentInParent<IDamageable>();
                if (target != null)
                {
                    if (target.IsAlive && struck.Add(target))
                    {
                        DealDamage(target, new DamageInfo
                        {
                            Amount = lob.damage * Mathf.Lerp(lob.edgeDamage, 1f, closeness) * stats.DamageMultiplier,
                            Point = nearest,
                            Direction = direction,
                            Knockback = lob.knockback * stats.KnockbackMultiplier,
                            Launch = lob.launch * stats.KnockbackMultiplier,
                            Stagger = lob.stagger,
                            Tags = DamageTags.Ranged
                        });
                    }

                    continue;
                }

                Rigidbody prop = collider.attachedRigidbody;
                if (prop != null && !prop.isKinematic && pushed.Add(prop))
                {
                    float scale = 1f / Mathf.Max(1f, Mathf.Sqrt(prop.mass));
                    prop.WakeUp();
                    prop.AddForce((direction + Vector3.up * 0.5f) * (lob.propImpact * scale * Mathf.Lerp(0.4f, 1f, closeness)), ForceMode.VelocityChange);
                }
            }
        }

        private void SpawnBall(Vector3 origin, Vector3 sweepStart, Vector3 direction, float range, float speed, float radius, float hitDamage, float hitKnockback, float hitStagger)
        {
            MusketBall ball = projectilePrefab != null
                ? Instantiate(projectilePrefab)
                : MusketBall.CreateDefault(projectileMaterial, trailMaterial, trailColor);

            ball.Launch(
                origin,
                sweepStart,
                direction,
                speed,
                range,
                radius,
                hitLayers,
                OwnerRoot,
                (hit, travel) => HandleBallHit(hit, travel, hitDamage, hitKnockback, hitStagger));

            // Near misses on enemies above below or beside the ball still land
            ball.SetHitColumn(enemyHitReach, enemyHitReach, Mathf.Max(radius, enemyHitRadius));

            BallLaunched?.Invoke(this, ball);
        }

        private void HandleBallHit(RaycastHit hit, Vector3 direction, float hitDamage, float hitKnockback, float hitStagger)
        {
            IDamageable target = hit.collider != null ? hit.collider.GetComponentInParent<IDamageable>() : null;
            WeaponStats stats = Stats;

            if (target != null)
            {
                DealDamage(target, new DamageInfo
                {
                    Amount = hitDamage * stats.DamageMultiplier,
                    Point = hit.point,
                    Direction = direction,
                    Knockback = hitKnockback * stats.KnockbackMultiplier,
                    Launch = 0f,
                    Stagger = hitStagger,
                    Tags = DamageTags.Ranged
                });
                return;
            }

            Rigidbody prop = hit.rigidbody;
            if (prop != null && !prop.isKinematic)
            {
                float scale = 1f / Mathf.Max(1f, Mathf.Sqrt(prop.mass));
                prop.WakeUp();
                prop.AddForceAtPosition(direction * (propImpact * scale * prop.mass), hit.point, ForceMode.Impulse);
            }
        }

        private void UpdateModelPose(float deltaTime)
        {
            if (model == null || !IsEquipped)
            {
                return;
            }

            kick = Mathf.MoveTowards(kick, 0f, deltaTime * 6f);

            // Kick back on firing and tip the barrel up while reloading
            float reloadTilt = loaded ? 0f : Mathf.Sin(Mathf.Clamp01(reloadProgress) * Mathf.PI) * 55f;
            Quaternion pose = Quaternion.Euler(-reloadTilt - kick * 25f, 0f, 0f);

            model.localRotation = modelRestRotation * pose;
            model.localPosition = modelRestPosition + Vector3.back * (kick * 0.12f);
        }

        private void SetFlash(float intensity)
        {
            if (muzzleFlash == null)
            {
                return;
            }

            muzzleFlash.intensity = intensity;
            muzzleFlash.enabled = intensity > 0.01f;
        }
    }
}
