// Runs one moor's fight as waves of enemies around the witch, then leaves a reward that opens the gates to the next moor
using System;
using System.Collections;
using System.Collections.Generic;
using Hedgewitch.Combat;
using Hedgewitch.Moors;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace Hedgewitch.Run
{
    [DisallowMultipleComponent]
    public class WaveDirector : MonoBehaviour
    {
        public enum Phase
        {
            // Waiting for the witch to walk out onto the moor
            Waiting,
            Fighting,

            // Every wave is down and the reward is waiting
            Reward,

            // Reward taken and the gates are open
            Choosing,
            Leaving
        }

        [Serializable]
        public class EnemyEntry
        {
            public string name = "Enemy";
            public GameObject prefab;

            [Tooltip("How much of a wave's budget one uses. Tougher enemies should cost more.")]
            [Min(1)] public int cost = 1;

            [Tooltip("First moor of a run this enemy can turn up on.")]
            [Min(1)] public int fromMoor = 1;

            [Tooltip("How many come together, such as a wolf pack. The whole group costs Cost.")]
            [Min(1)] public int groupSize = 1;

            [Tooltip("How often this one is picked compared to the others.")]
            [Min(0f)] public float weight = 1f;
        }

        [Serializable]
        public class RewardKind
        {
            public string name = "Reward";
            public Color color = Color.white;
        }

        private struct Tracked
        {
            public Health Health;
            public Vector3 LastSeen;
        }

        [Header("Moor")]
        [Tooltip("Finds the stone circle where the gates stand. Leave empty to use Gate Centre instead.")]
        [SerializeField] private MoorGenerator generator;

        [Tooltip("Where the gates stand when there is no generator.")]
        [SerializeField] private Transform gateCentre;

        [SerializeField] private string playerTag = "Player";

        [Tooltip("The fight starts once the witch walks this far from where she arrived.")]
        [Min(0f)] [SerializeField] private float startDistance = 14f;

        [Header("Enemies")]
        [SerializeField] private List<EnemyEntry> enemies = new List<EnemyEntry>();

        [Header("Waves")]
        [Tooltip("Waves on the first moor of a run.")]
        [Min(1)] [SerializeField] private int firstMoorWaves = 2;

        [Tooltip("Moors between each extra wave.")]
        [Min(1)] [SerializeField] private int moorsPerExtraWave = 2;

        [Min(1)] [SerializeField] private int maxWaves = 4;

        [Tooltip("Enemy budget of the first wave on the first moor.")]
        [Min(1)] [SerializeField] private int baseBudget = 4;

        [Tooltip("Budget added for each moor already cleared this run.")]
        [Min(0)] [SerializeField] private int budgetPerMoor = 2;

        [Tooltip("Budget added for each wave after the first on the same moor.")]
        [Min(0)] [SerializeField] private int budgetPerWave = 1;

        [Tooltip("The next wave comes once this share of the current one is left. The last wave must be wiped out.")]
        [Range(0f, 1f)] [SerializeField] private float nextWaveWhenLeft = 0.25f;

        [Tooltip("Seconds between a wave thinning out and the next one arriving.")]
        [Min(0f)] [SerializeField] private float waveGap = 1.5f;

        [Header("Spawning")]
        [Tooltip("Closest an enemy can appear to the witch, in metres.")]
        [Min(1f)] [SerializeField] private float spawnMinDistance = 9f;

        [Tooltip("Furthest an enemy can appear from the witch, in metres.")]
        [Min(1f)] [SerializeField] private float spawnMaxDistance = 15f;

        [Tooltip("Metres a group scatters around its spawn point.")]
        [Min(0f)] [SerializeField] private float groupSpread = 2.5f;

        [Tooltip("Seconds a warning mark shows on the ground before the enemy appears.")]
        [Min(0f)] [SerializeField] private float spawnWarning = 0.8f;

        [Header("Reward and gates")]
        [Tooltip("Placeholder rewards until the real ones exist. Each gate shows one and the next moor's reward is the one picked.")]
        [SerializeField] private List<RewardKind> rewards = new List<RewardKind>
        {
            new RewardKind { name = "Boon", color = new Color(1f, 0.8f, 0.25f) },
            new RewardKind { name = "Health", color = new Color(0.9f, 0.25f, 0.3f) },
            new RewardKind { name = "Gold", color = new Color(0.95f, 0.95f, 0.55f) }
        };

        [Min(1)] [SerializeField] private int minGates = 2;
        [Min(1)] [SerializeField] private int maxGates = 3;

        [Tooltip("Metres from the stone circle's centre to each gate.")]
        [Min(1f)] [SerializeField] private float gateRadius = 11f;

        [Tooltip("Shows the wave count and what to do next at the top of the screen.")]
        [SerializeField] private bool showStatus = true;

        private readonly List<Tracked> alive = new List<Tracked>();
        private readonly List<MoorGate> gates = new List<MoorGate>();
        private Transform player;
        private Vector3 arrival;
        private int wave;
        private int waveCount;
        private int waveSize;
        private int spawning;
        private float nextWaveTime = -1f;
        private Vector3 lastDeath;
        private RewardOrb orb;
        private GUIStyle statusStyle;

        public Phase CurrentPhase { get; private set; } = Phase.Waiting;

        public int Wave => wave;

        public int WaveCount => waveCount;

        public int AliveCount => alive.Count;

        public bool IsSpawning => spawning > 0;

        public RewardOrb Reward => orb;

        public IReadOnlyList<MoorGate> Gates => gates;

        public IReadOnlyList<RewardKind> Rewards => rewards;

        public event Action<WaveDirector, int> WaveStarted;
        public event Action<WaveDirector> Cleared;

        // Hook for the real rewards once they exist
        public event Action<WaveDirector, int> RewardCollected;

        public event Action<WaveDirector, int> GateChosen;

#if UNITY_EDITOR
        public void EditorConfigure(MoorGenerator moor, Transform centre, List<EnemyEntry> enemyList)
        {
            generator = moor;
            gateCentre = centre;
            enemies = enemyList;
        }

        public void EditorSetTiming(float start, float warning, float gap, int waves, int budget)
        {
            startDistance = start;
            spawnWarning = warning;
            waveGap = gap;
            firstMoorWaves = waves;
            baseBudget = budget;
        }
#endif

        // Waves on a moor of the run counted from 1
        public int WavesFor(int moor)
        {
            return Mathf.Min(maxWaves, firstMoorWaves + (Mathf.Max(1, moor) - 1) / moorsPerExtraWave);
        }

        // Enemy budget for one wave counted from 1
        public int BudgetFor(int moor, int waveNumber)
        {
            return baseBudget + budgetPerMoor * (Mathf.Max(1, moor) - 1) + budgetPerWave * (Mathf.Max(1, waveNumber) - 1);
        }

        private void Start()
        {
            GameObject found = GameObject.FindGameObjectWithTag(playerTag);
            player = found != null ? found.transform : null;
            arrival = player != null ? player.position : transform.position;
            waveCount = WavesFor(MoorRun.MoorNumber);
            PlaceGates();
        }

        private void Update()
        {
            switch (CurrentPhase)
            {
                case Phase.Waiting:
                    if (player != null && FlatDistance(player.position, arrival) >= startDistance)
                    {
                        CurrentPhase = Phase.Fighting;
                        StartWave();
                    }

                    break;
                case Phase.Fighting:
                    TickFight();
                    break;
            }
        }

        private void TickFight()
        {
            Prune();
            if (spawning > 0)
            {
                return;
            }

            if (nextWaveTime >= 0f)
            {
                if (Time.time >= nextWaveTime)
                {
                    nextWaveTime = -1f;
                    StartWave();
                }

                return;
            }

            if (wave < waveCount)
            {
                if (alive.Count <= Mathf.FloorToInt(waveSize * nextWaveWhenLeft))
                {
                    nextWaveTime = Time.time + waveGap;
                }
            }
            else if (alive.Count == 0)
            {
                FinishMoor();
            }
        }

        // Forgets the fallen and remembers where the last one went down for the reward
        private void Prune()
        {
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                Tracked tracked = alive[i];
                Health health = tracked.Health;
                if (health != null && health.IsAlive && health.gameObject.activeInHierarchy)
                {
                    tracked.LastSeen = health.transform.position;
                    alive[i] = tracked;
                    continue;
                }

                lastDeath = health != null ? health.transform.position : tracked.LastSeen;
                alive.RemoveAt(i);
            }
        }

        private void StartWave()
        {
            wave++;
            waveSize = 0;
            int budget = BudgetFor(MoorRun.MoorNumber, wave);
            while (budget > 0)
            {
                EnemyEntry pick = Pick(budget);
                if (pick == null)
                {
                    break;
                }

                budget -= pick.cost;
                waveSize += pick.groupSize;
                StartCoroutine(SpawnGroup(pick, SpawnPoint()));
            }

            WaveStarted?.Invoke(this, wave);
        }

        private EnemyEntry Pick(int budget)
        {
            float total = 0f;
            foreach (EnemyEntry entry in enemies)
            {
                total += Usable(entry, budget) ? entry.weight : 0f;
            }

            if (total <= 0f)
            {
                return null;
            }

            float roll = Random.value * total;
            foreach (EnemyEntry entry in enemies)
            {
                if (!Usable(entry, budget))
                {
                    continue;
                }

                roll -= entry.weight;
                if (roll <= 0f)
                {
                    return entry;
                }
            }

            return null;
        }

        private static bool Usable(EnemyEntry entry, int budget)
        {
            return entry != null && entry.prefab != null && entry.weight > 0f && entry.cost <= budget && entry.fromMoor <= MoorRun.MoorNumber;
        }

        // A spot on the navmesh in a ring round the witch
        private Vector3 SpawnPoint()
        {
            Vector3 centre = player != null ? player.position : transform.position;
            for (int i = 0; i < 16; i++)
            {
                Vector2 direction = Random.insideUnitCircle.normalized;
                float distance = Random.Range(spawnMinDistance, Mathf.Max(spawnMinDistance, spawnMaxDistance));
                Vector3 candidate = centre + new Vector3(direction.x, 0f, direction.y) * distance;
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }

            return NavMesh.SamplePosition(centre, out NavMeshHit near, spawnMaxDistance, NavMesh.AllAreas) ? near.position : centre;
        }

        private IEnumerator SpawnGroup(EnemyEntry entry, Vector3 point)
        {
            spawning++;
            List<Vector3> spots = new List<Vector3>();
            List<GameObject> marks = new List<GameObject>();
            for (int i = 0; i < entry.groupSize; i++)
            {
                Vector2 scatter = i == 0 ? Vector2.zero : Random.insideUnitCircle * groupSpread;
                Vector3 spot = point + new Vector3(scatter.x, 0f, scatter.y);
                if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    spot = hit.position;
                }

                spots.Add(spot);
                if (spawnWarning > 0f)
                {
                    marks.Add(SpawnMark(spot));
                }
            }

            if (spawnWarning > 0f)
            {
                yield return new WaitForSeconds(spawnWarning);
            }

            foreach (GameObject mark in marks)
            {
                Destroy(mark);
            }

            foreach (Vector3 spot in spots)
            {
                SpawnOne(entry, spot);
            }

            spawning--;
        }

        private static GameObject SpawnMark(Vector3 spot)
        {
            GameObject mark = new GameObject("Spawn Warning");
            mark.transform.position = spot + Vector3.up * 0.05f;
            RunVisuals.Block(PrimitiveType.Cylinder, "Ring", mark.transform, Vector3.zero, new Vector3(1.4f, 0.02f, 1.4f), RunVisuals.Solid(new Color(0.8f, 0.15f, 0.2f), 0.6f), false);
            return mark;
        }

        private void SpawnOne(EnemyEntry entry, Vector3 spot)
        {
            // Lift so the capsule's feet sit on the floor
            CapsuleCollider capsule = entry.prefab.GetComponent<CapsuleCollider>();
            spot.y += capsule != null ? capsule.height * 0.5f * entry.prefab.transform.localScale.y : 1f;

            Vector3 toPlayer = player != null ? player.position - spot : Vector3.forward;
            toPlayer.y = 0f;
            Quaternion facing = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity;
            GameObject enemy = Instantiate(entry.prefab, spot, facing);
            enemy.name = $"{entry.name} (Wave {wave})";

            Health health = enemy.GetComponent<Health>();
            if (health == null)
            {
                Debug.LogWarning($"[Waves] {entry.name} has no Health so it can't be counted.", enemy);
                return;
            }

            alive.Add(new Tracked { Health = health, LastSeen = spot });
        }

        private void FinishMoor()
        {
            CurrentPhase = Phase.Reward;
            int kind = MoorRun.PendingReward >= 0 && MoorRun.PendingReward < rewards.Count
                ? MoorRun.PendingReward
                : Random.Range(0, Mathf.Max(1, rewards.Count));
            RewardKind reward = rewards.Count > 0 ? rewards[kind] : new RewardKind();
            orb = RewardOrb.Create(Ground(lastDeath), kind, reward.name, reward.color);
            orb.Collected += HandleRewardCollected;
            Cleared?.Invoke(this);
        }

        private void HandleRewardCollected(RewardOrb taken)
        {
            CurrentPhase = Phase.Choosing;
            foreach (MoorGate gate in gates)
            {
                gate.Open();
            }

            RewardCollected?.Invoke(this, taken.Kind);
        }

        // Gates round the stone circle facing out, each offering a different reward where it can
        private void PlaceGates()
        {
            Vector3 centre;
            if (generator != null && generator.EndChunk != null)
            {
                MoorExit exit = generator.EndChunk.Exit;
                centre = exit != null ? exit.transform.position : generator.EndChunk.transform.position;
            }
            else if (gateCentre != null)
            {
                centre = gateCentre.position;
            }
            else
            {
                Debug.LogWarning("[Waves] No generator or Gate Centre so there are no gates to the next moor.", this);
                return;
            }

            int count = Random.Range(minGates, Mathf.Max(minGates, maxGates) + 1);
            // Shuffled rounds of every reward so gates only repeat one when there are more gates than rewards
            List<int> kinds = new List<int>();
            while (kinds.Count < count && rewards.Count > 0)
            {
                List<int> round = new List<int>();
                for (int k = 0; k < rewards.Count; k++)
                {
                    round.Add(k);
                }

                Shuffle(round);
                kinds.AddRange(round);
            }

            float turn = Random.Range(0f, 360f);
            for (int i = 0; i < count; i++)
            {
                Quaternion facing = Quaternion.Euler(0f, turn + i * 360f / count, 0f);
                Vector3 spot = Ground(centre + facing * Vector3.forward * gateRadius);
                int kind = kinds.Count > i ? kinds[i] : 0;
                RewardKind reward = rewards.Count > kind ? rewards[kind] : new RewardKind();
                MoorGate gate = MoorGate.Create(spot, facing, kind, reward.name, reward.color);
                gate.transform.SetParent(transform, true);
                gate.Chosen += HandleGateChosen;
                gates.Add(gate);
            }
        }

        private void HandleGateChosen(MoorGate chosen)
        {
            if (CurrentPhase != Phase.Choosing)
            {
                return;
            }

            CurrentPhase = Phase.Leaving;
            foreach (MoorGate gate in gates)
            {
                if (gate != chosen)
                {
                    gate.Close();
                }
            }

            GateChosen?.Invoke(this, chosen.Kind);
            MoorRun.Advance(chosen.Kind);
        }

        // Drops a point onto whatever solid ground is under it
        private static Vector3 Ground(Vector3 point)
        {
            Vector3 from = point + Vector3.up * 30f;
            RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 ground = point;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<Health>() != null || (hit.rigidbody != null && !hit.rigidbody.isKinematic))
                {
                    continue;
                }

                if (hit.distance < best)
                {
                    best = hit.distance;
                    ground = hit.point;
                }
            }

            return ground;
        }

        private static void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private void OnGUI()
        {
            if (!showStatus)
            {
                return;
            }

            if (statusStyle == null)
            {
                statusStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 20, fontStyle = FontStyle.Bold };
                statusStyle.normal.textColor = Color.white;
            }

            string text;
            switch (CurrentPhase)
            {
                case Phase.Waiting:
                    text = $"Moor {MoorRun.MoorNumber}";
                    break;
                case Phase.Fighting:
                    text = $"Moor {MoorRun.MoorNumber}   Wave {wave} of {waveCount}   {alive.Count} left";
                    break;
                case Phase.Reward:
                    text = "Moor cleared. Take the reward";
                    break;
                case Phase.Choosing:
                    text = "Choose a gate at the standing stones";
                    break;
                default:
                    text = "";
                    break;
            }

            GUI.Label(new Rect(0f, 12f, Screen.width, 30f), text, statusStyle);
        }
    }
}
