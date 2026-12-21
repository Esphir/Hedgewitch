// Runs one moor's fight as waves of enemies around the witch, then leaves a reward that opens paths through the mist to the next moor
using System;
using System.Collections;
using System.Collections.Generic;
using Hedgewitch.Combat;
using Hedgewitch.Moors;
using Hedgewitch.Vacuum;
using Hedgewitch.Vacuum.Demo;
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

            // Reward taken and the paths are open
            Choosing,

            // Walking through the mist while the next moor is built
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

            [Tooltip("Which spawn markers it comes from in a handmade room.")]
            public MoorRoom.SpawnKind spawnAt = MoorRoom.SpawnKind.Any;

            [Tooltip("Most of this enemy in one wave and up at once, such as 3 Clerks. 0 for no limit.")]
            [Min(0)] public int limit;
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
            public EnemyEntry Entry;
        }

        [Header("Moor")]
        [Tooltip("Builds the next moor in place when a path is taken. Leave empty to only move the witch.")]
        [SerializeField] private MoorGenerator generator;

        [Tooltip("The mist round the edge that the paths open through.")]
        [SerializeField] private MoorMistBorder border;

        [SerializeField] private string playerTag = "Player";

        [Tooltip("The fight starts once the witch walks this far from where she arrived.")]
        [Min(0f)] [SerializeField] private float startDistance = 14f;

        [Tooltip("Seconds after she arrives when the fight starts even if she stands still. 0 waits for her to walk in.")]
        [Min(0f)] [SerializeField] private float startAfter = 2.5f;

        [Header("Rooms")]
        [Tooltip("Handmade rooms used instead of a generated moor from the level below on.")]
        [SerializeField] private List<MoorRoom> rooms = new List<MoorRoom>();

        [Tooltip("First level of a run that is a handmade room. The first is the moor with the house.")]
        [Min(1)] [SerializeField] private int roomsFrom = 2;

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

        [Tooltip("Most enemies up at once on the first moor. A wave's groups trickle in as others fall.")]
        [Min(1)] [SerializeField] private int maxAlive = 6;

        [Tooltip("Extra enemies allowed up at once for each moor already cleared.")]
        [Min(0f)] [SerializeField] private float maxAlivePerMoor = 0.5f;

        [Tooltip("Hard limit on enemies up at once however deep the run goes.")]
        [Min(1)] [SerializeField] private int maxAliveLimit = 9;

        [Tooltip("Seconds between groups of the same wave arriving.")]
        [Min(0f)] [SerializeField] private float trickleGap = 0.35f;

        [Header("Spawning")]
        [Tooltip("Closest an enemy can appear to the witch, in metres.")]
        [Min(1f)] [SerializeField] private float spawnMinDistance = 9f;

        [Tooltip("Furthest an enemy can appear from the witch, in metres.")]
        [Min(1f)] [SerializeField] private float spawnMaxDistance = 15f;

        [Tooltip("In a room, markers closer than this to the witch are only used when there is nowhere else.")]
        [Min(0f)] [SerializeField] private float roomSpawnClearance = 6f;

        [Tooltip("In a room, markers further than this from the witch are used only when nothing nearer is free, so fights stay on screen.")]
        [Min(1f)] [SerializeField] private float roomSpawnReach = 12f;

        [Tooltip("Metres a group scatters around its spawn point.")]
        [Min(0f)] [SerializeField] private float groupSpread = 2.5f;

        [Tooltip("Seconds a warning mark shows on the ground before the enemy appears.")]
        [Min(0f)] [SerializeField] private float spawnWarning = 0.8f;

        [Header("Reward and paths")]
        [Tooltip("Placeholder rewards until the real ones exist. Each path shows one and the next moor's reward is the one picked.")]
        [SerializeField] private List<RewardKind> rewards = new List<RewardKind>
        {
            new RewardKind { name = "Boon", color = new Color(1f, 0.8f, 0.25f) },
            new RewardKind { name = "Health", color = new Color(0.9f, 0.25f, 0.3f) },
            new RewardKind { name = "Gold", color = new Color(0.95f, 0.95f, 0.55f) }
        };

        [Min(1)] [SerializeField] private int minPaths = 2;
        [Min(1)] [SerializeField] private int maxPaths = 3;

        [Tooltip("Width of each path through the mist in metres.")]
        [Min(1f)] [SerializeField] private float pathWidth = 7f;

        [Header("Moving on")]
        [Tooltip("Seconds the screen takes to fill with mist after taking a path.")]
        [Min(0f)] [SerializeField] private float mistIn = 0.8f;

        [Tooltip("Seconds the mist takes to clear on the new moor.")]
        [Min(0f)] [SerializeField] private float mistOut = 1.2f;

        [Tooltip("Shows the wave count and what to do next at the top of the screen.")]
        [SerializeField] private bool showStatus = true;

        private readonly List<Tracked> alive = new List<Tracked>();
        private readonly List<MistPath> paths = new List<MistPath>();
        private Transform player;
        private Vector3 arrival;
        private int wave;
        private int waveCount;
        private int waveSize;
        private int spawning;
        private float nextWaveTime = -1f;
        private float arrivedAt;
        private int incoming;
        private readonly Dictionary<EnemyEntry, int> incomingOf = new Dictionary<EnemyEntry, int>();
        private float nextFeedTime;
        private readonly List<EnemyEntry> pending = new List<EnemyEntry>();
        private Vector3 lastDeath;
        private RewardOrb orb;
        private GUIStyle statusStyle;
        private float mistCover;
        private Texture2D mistTexture;
        private MoorRoom room;
        private MoorRoom lastRoom;
        private readonly List<Transform> markers = new List<Transform>();
        private readonly HashSet<Transform> usedMarkers = new HashSet<Transform>();

        public Phase CurrentPhase { get; private set; } = Phase.Waiting;

        public int Wave => wave;

        public int WaveCount => waveCount;

        public int AliveCount => alive.Count;

        // True while groups of the current wave are on their way or still waiting their turn
        public bool IsSpawning => spawning > 0 || pending.Count > 0;

        // Most enemies allowed up at once on this moor
        public int MaxAlive => Mathf.Min(maxAliveLimit, maxAlive + Mathf.FloorToInt(maxAlivePerMoor * (Mathf.Max(1, MoorRun.MoorNumber) - 1)));

        public RewardOrb Reward => orb;

        public IReadOnlyList<MistPath> Paths => paths;

        // 0 clear and 1 the screen full of mist
        public float MistCover => mistCover;

        public IReadOnlyList<RewardKind> Rewards => rewards;

        // The handmade room the witch is in, or null on a generated moor
        public MoorRoom CurrentRoom => room;

        public event Action<WaveDirector, int> WaveStarted;
        public event Action<WaveDirector> Cleared;

        // Hook for the real rewards once they exist
        public event Action<WaveDirector, int> RewardCollected;

        public event Action<WaveDirector, int> PathChosen;

        // Fires once the next moor is built and the witch is standing in it
        public event Action<WaveDirector> Arrived;

#if UNITY_EDITOR
        public void EditorConfigure(MoorGenerator moor, MoorMistBorder mist, List<EnemyEntry> enemyList)
        {
            generator = moor;
            border = mist;
            enemies = enemyList;
        }

        public void EditorSetRooms(List<MoorRoom> roomList, int fromLevel)
        {
            rooms = roomList;
            roomsFrom = fromLevel;
        }

        public void EditorSetTiming(float start, float warning, float gap, int waves, int budget)
        {
            startDistance = start;
            spawnWarning = warning;
            waveGap = gap;
            firstMoorWaves = waves;
            baseBudget = budget;
            mistIn = 0.1f;
            mistOut = 0.1f;
            startAfter = 0f;
        }

        public void EditorSetLimit(int index, int most)
        {
            enemies[index].limit = most;
        }

        public void EditorSetPressure(float walkIn, float startSeconds, int budget, int perMoor, int perWave, int alive, float spawnNear, float spawnFar, float roomReach)
        {
            startDistance = walkIn;
            startAfter = startSeconds;
            baseBudget = budget;
            budgetPerMoor = perMoor;
            budgetPerWave = perWave;
            maxAlive = alive;
            spawnMinDistance = spawnNear;
            spawnMaxDistance = spawnFar;
            roomSpawnClearance = spawnNear;
            roomSpawnReach = roomReach;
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
            arrivedAt = Time.time;
            waveCount = WavesFor(MoorRun.MoorNumber);
            MoorMistBorder.Side? start = null;
            if (border != null && UsesRoom(MoorRun.MoorNumber))
            {
                // The run begins inside a room, walking in from the south
                float standHeight = player != null ? player.position.y - Ground(player.position).y : 1f;
                start = MoorMistBorder.Side.South;
                arrival = EnterRoom(start.Value, standHeight);
            }
            else if (border != null)
            {
                border.EnsureBuilt();
                start = border.Slots.Count > 0 ? border.Nearest(arrival).Side : (MoorMistBorder.Side?)null;
            }

            PlacePaths(start);
        }

        // Builds a room facing the side she comes in from and puts her at its entry
        private Vector3 EnterRoom(MoorMistBorder.Side arriveSide, float standHeight)
        {
            BuildRoom(arriveSide);
            Vector3 spot = Ground(room.Entry.position) + Vector3.up * standHeight;
            Quaternion facing = FlatFacing(room.Start != null ? room.Start.forward : room.Entry.forward);
            PlacePlayer(spot, facing);
            if (room.Start != null && generator != null && generator.PlayerStartMarker != null)
            {
                // Falls bring her back to the room's start rather than the misty edge
                generator.PlayerStartMarker.SetPositionAndRotation(Ground(room.Start.position) + Vector3.up * standHeight, facing);
            }

            return spot;
        }

        private void Update()
        {
            switch (CurrentPhase)
            {
                case Phase.Waiting:
                    bool walkedIn = player != null && FlatDistance(player.position, arrival) >= (room != null ? room.StartDistance : startDistance);
                    bool waitedLongEnough = startAfter > 0f && Time.time - arrivedAt >= startAfter;
                    if (walkedIn || (player != null && waitedLongEnough))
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
            if (pending.Count > 0)
            {
                FeedWave();
                return;
            }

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
            usedMarkers.Clear();
            pending.Clear();
            int budget = BudgetFor(MoorRun.MoorNumber, wave);
            Dictionary<EnemyEntry, int> inWave = new Dictionary<EnemyEntry, int>();
            while (budget > 0)
            {
                EnemyEntry pick = Pick(budget, inWave);
                if (pick == null)
                {
                    break;
                }

                inWave.TryGetValue(pick, out int count);
                inWave[pick] = count + pick.groupSize;
                budget -= pick.cost;
                waveSize += pick.groupSize;
                pending.Add(pick);
            }

            // The toughest come first so the wave's threat is on screen straight away
            pending.Sort((a, b) => b.cost.CompareTo(a.cost));
            nextFeedTime = Time.time;
            FeedWave();
            WaveStarted?.Invoke(this, wave);
        }

        // Sends the wave's next group in once there is room under the cap, a few at a time like reinforcements
        private void FeedWave()
        {
            while (pending.Count > 0 && Time.time >= nextFeedTime)
            {
                // First waiting group that fits under both caps, so a held back Clerk does not block the wolves
                int index = pending.FindIndex(entry => !OverLimit(entry));
                if (index < 0)
                {
                    return;
                }

                EnemyEntry next = pending[index];
                int up = alive.Count + incoming;
                if (up > 0 && up + next.groupSize > MaxAlive)
                {
                    return;
                }

                pending.RemoveAt(index);
                StartCoroutine(SpawnGroup(next, room != null ? RoomSpawnPoint(next) : SpawnPoint()));
                nextFeedTime = Time.time + trickleGap;
            }
        }

        // Whether one more group of this enemy would go over its own limit on how many are up at once
        private bool OverLimit(EnemyEntry entry)
        {
            if (entry.limit <= 0)
            {
                return false;
            }

            int up = 0;
            foreach (Tracked tracked in alive)
            {
                if (tracked.Entry == entry)
                {
                    up++;
                }
            }

            incomingOf.TryGetValue(entry, out int coming);
            return up + coming + entry.groupSize > entry.limit;
        }

        private EnemyEntry Pick(int budget, Dictionary<EnemyEntry, int> inWave)
        {
            float total = 0f;
            foreach (EnemyEntry entry in enemies)
            {
                total += Usable(entry, budget, inWave) ? entry.weight : 0f;
            }

            if (total <= 0f)
            {
                return null;
            }

            float roll = Random.value * total;
            foreach (EnemyEntry entry in enemies)
            {
                if (!Usable(entry, budget, inWave))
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

        private static bool Usable(EnemyEntry entry, int budget, Dictionary<EnemyEntry, int> inWave)
        {
            if (entry == null || entry.prefab == null || entry.weight <= 0f || entry.cost > budget || entry.fromMoor > MoorRun.MoorNumber)
            {
                return false;
            }

            inWave.TryGetValue(entry, out int count);
            return entry.limit <= 0 || count + entry.groupSize <= entry.limit;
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

                // Nothing comes out of the mist
                if (border != null && !border.Contains(candidate, 1f))
                {
                    continue;
                }

                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }

            return NavMesh.SamplePosition(centre, out NavMeshHit near, spawnMaxDistance, NavMesh.AllAreas) ? near.position : centre;
        }

        // A marker of the enemy's kind away from the witch, each used once a wave while there are enough
        private Vector3 RoomSpawnPoint(EnemyEntry entry)
        {
            room.SpawnPoints(entry.spawnAt, markers);
            if (markers.Count == 0)
            {
                return SpawnPoint();
            }

            Vector3 witch = player != null ? player.position : room.transform.position;
            List<Transform> best = new List<Transform>();

            // Free markers on screen but not on top of her first
            foreach (Transform marker in markers)
            {
                float distance = FlatDistance(marker.position, witch);
                if (!usedMarkers.Contains(marker) && distance >= roomSpawnClearance && distance <= roomSpawnReach)
                {
                    best.Add(marker);
                }
            }

            if (best.Count == 0)
            {
                foreach (Transform marker in markers)
                {
                    if (!usedMarkers.Contains(marker) && FlatDistance(marker.position, witch) >= roomSpawnClearance)
                    {
                        best.Add(marker);
                    }
                }
            }

            if (best.Count == 0)
            {
                foreach (Transform marker in markers)
                {
                    if (!usedMarkers.Contains(marker))
                    {
                        best.Add(marker);
                    }
                }
            }

            if (best.Count == 0)
            {
                best.AddRange(markers);
            }

            Transform picked = best[Random.Range(0, best.Count)];
            usedMarkers.Add(picked);
            return NavMesh.SamplePosition(picked.position, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : picked.position;
        }

        private IEnumerator SpawnGroup(EnemyEntry entry, Vector3 point)
        {
            spawning++;
            incoming += entry.groupSize;
            incomingOf.TryGetValue(entry, out int coming);
            incomingOf[entry] = coming + entry.groupSize;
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

            incoming -= entry.groupSize;
            incomingOf[entry] -= entry.groupSize;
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

            alive.Add(new Tracked { Health = health, LastSeen = spot, Entry = entry });
        }

        private void FinishMoor()
        {
            CurrentPhase = Phase.Reward;
            int kind = MoorRun.PendingReward >= 0 && MoorRun.PendingReward < rewards.Count
                ? MoorRun.PendingReward
                : Random.Range(0, Mathf.Max(1, rewards.Count));
            RewardKind reward = rewards.Count > 0 ? rewards[kind] : new RewardKind();
            Vector3 rewardAt = room != null && room.Reward != null ? room.Reward.position : lastDeath;
            orb = RewardOrb.Create(Ground(rewardAt), kind, reward.name, reward.color);
            orb.Collected += HandleRewardCollected;
            foreach (MistPath path in paths)
            {
                path.Reveal();
            }

            Cleared?.Invoke(this);
        }

        private void HandleRewardCollected(RewardOrb taken)
        {
            CurrentPhase = Phase.Choosing;
            foreach (MistPath path in paths)
            {
                path.Open();
            }

            RewardCollected?.Invoke(this, taken.Kind);
        }

        // Paths through the mist side by side on the far edge from where the witch came in
        private void PlacePaths(MoorMistBorder.Side? cameFrom)
        {
            foreach (MistPath old in paths)
            {
                if (old != null)
                {
                    Destroy(old.gameObject);
                }
            }

            paths.Clear();
            if (border == null || border.Slots.Count == 0)
            {
                Debug.LogWarning("[Waves] No mist border so there are no paths to the next moor.", this);
                return;
            }

            List<MoorMistBorder.Slot> picked = room != null ? RoomExitSlots() : PickPathSlots(cameFrom);

            // Shuffled rounds of every reward so paths only repeat one when there are more paths than rewards
            List<int> kinds = new List<int>();
            while (kinds.Count < picked.Count && rewards.Count > 0)
            {
                List<int> round = new List<int>();
                for (int k = 0; k < rewards.Count; k++)
                {
                    round.Add(k);
                }

                Shuffle(round);
                kinds.AddRange(round);
            }

            for (int i = 0; i < picked.Count; i++)
            {
                int kind = kinds.Count > i ? kinds[i] : 0;
                RewardKind reward = rewards.Count > kind ? rewards[kind] : new RewardKind();
                MistPath path = MistPath.Create(border, picked[i], pathWidth, kind, reward.name, reward.color);
                path.transform.SetParent(transform, true);
                path.Chosen += HandlePathChosen;
                paths.Add(path);
            }
        }

        // A room's own doors, given to the border after its entry
        private List<MoorMistBorder.Slot> RoomExitSlots()
        {
            List<MoorMistBorder.Slot> doors = new List<MoorMistBorder.Slot>();
            foreach (MoorMistBorder.Slot slot in border.Slots)
            {
                if (slot.Index >= 1)
                {
                    doors.Add(slot);
                }
            }

            return doors;
        }

        // Neighbouring stretches round the middle of the far side, spilling onto the sides next to it only if it runs short
        private List<MoorMistBorder.Slot> PickPathSlots(MoorMistBorder.Side? cameFrom)
        {
            MoorMistBorder.Side far = cameFrom.HasValue
                ? MoorMistBorder.OppositeSide(cameFrom.Value)
                : (MoorMistBorder.Side)Random.Range(0, 4);
            List<MoorMistBorder.Slot> side = new List<MoorMistBorder.Slot>();
            List<MoorMistBorder.Slot> spare = new List<MoorMistBorder.Slot>();
            foreach (MoorMistBorder.Slot slot in border.Slots)
            {
                if (slot.Side == far)
                {
                    side.Add(slot);
                }
                else if (slot.Side != cameFrom)
                {
                    spare.Add(slot);
                }
            }

            side.Sort((a, b) => a.Index.CompareTo(b.Index));
            int count = Random.Range(minPaths, Mathf.Max(minPaths, maxPaths) + 1);
            List<MoorMistBorder.Slot> picked = new List<MoorMistBorder.Slot>();
            int take = Mathf.Min(count, side.Count);

            // The stretch at each end of a side meets the corner so it is only used when the middle is too short
            int skip = side.Count - take >= 2 ? 1 : 0;
            int lowest = skip;
            int highest = side.Count - take - skip;
            int start = Mathf.Clamp((side.Count - take) / 2 + Random.Range(-1, 2), lowest, highest);
            for (int i = 0; i < take; i++)
            {
                picked.Add(side[start + i]);
            }

            if (picked.Count < count)
            {
                Vector3 farCentre = side.Count > 0 ? side[side.Count / 2].Centre : border.Centre;
                spare.Sort((a, b) => FlatDistance(a.Centre, farCentre).CompareTo(FlatDistance(b.Centre, farCentre)));
                for (int i = 0; i < spare.Count && picked.Count < count; i++)
                {
                    picked.Add(spare[i]);
                }
            }

            return picked;
        }

        private void HandlePathChosen(MistPath chosen)
        {
            if (CurrentPhase != Phase.Choosing)
            {
                return;
            }

            CurrentPhase = Phase.Leaving;
            foreach (MistPath path in paths)
            {
                if (path != chosen)
                {
                    path.Close();
                }
            }

            PathChosen?.Invoke(this, chosen.Kind);
            StartCoroutine(MoveOn(chosen.Slot, chosen.Kind));
        }

        // Fills the screen with mist, builds the next moor behind it and lets the witch walk out the other side
        private IEnumerator MoveOn(MoorMistBorder.Slot leaving, int kind)
        {
            yield return FadeMist(1f, mistIn);

            MoorRun.Advance(kind);
            border.ClosePaths();
            MoorMistBorder.Side arriveSide = MoorMistBorder.OppositeSide(leaving.Side);
            MoorMistBorder.Slot arriveAt = border.Opposite(leaving);
            float standHeight = player != null ? player.position.y - Ground(player.position).y : 1f;
            Vector3 spot;
            MoorMistBorder.Side cameFrom;
            if (UsesRoom(MoorRun.MoorNumber))
            {
                spot = EnterRoom(arriveSide, standHeight);
                cameFrom = arriveSide;
            }
            else
            {
                ClearRoom();
                if (generator != null)
                {
                    generator.Generate();
                }

                // The border builds again with the new moor so its slots are fresh
                MoorMistBorder.Slot fresh = border.Nearest(arriveAt.Centre);
                spot = Ground(border.ArrivalPoint(fresh)) + Vector3.up * standHeight;
                cameFrom = fresh.Side;
                PlacePlayer(spot, Quaternion.LookRotation(fresh.Inward));
            }

            wave = 0;
            waveSize = 0;
            nextWaveTime = -1f;
            alive.Clear();
            pending.Clear();
            orb = null;
            arrival = spot;
            arrivedAt = Time.time;
            waveCount = WavesFor(MoorRun.MoorNumber);
            CurrentPhase = Phase.Waiting;
            PlacePaths(cameFrom);
            Arrived?.Invoke(this);

            yield return FadeMist(0f, mistOut);
        }

        private bool UsesRoom(int level)
        {
            if (level < roomsFrom)
            {
                return false;
            }

            foreach (MoorRoom candidate in rooms)
            {
                if (candidate != null)
                {
                    return true;
                }
            }

            return false;
        }

        // Swaps whatever level is standing for a fresh room turned so its entry faces the side the witch comes in from
        private void BuildRoom(MoorMistBorder.Side arriveSide)
        {
            ClearRoom();
            if (generator != null)
            {
                generator.Clear();
            }

            MoorRoom prefab = PickRoom();
            int turns = MoorRoom.TurnsToFace(prefab.EntrySide, arriveSide);
            Vector3 centre = generator != null ? generator.Centre : border.Centre;
            room = Instantiate(prefab, centre, Quaternion.Euler(0f, 90f * turns, 0f));
            room.name = prefab.name;
            lastRoom = prefab;
            Physics.SyncTransforms();
            room.BakeNavMesh();

            List<Vector3> doors = new List<Vector3> { room.Entry.position };
            foreach (Transform exit in room.Exits)
            {
                if (exit != null)
                {
                    doors.Add(exit.position);
                }
            }

            border.WrapRoom(room.transform.position, room.MistArea, room.MistDepth, doors);
        }

        // A different room from last time when there is a choice
        private MoorRoom PickRoom()
        {
            List<MoorRoom> options = new List<MoorRoom>();
            foreach (MoorRoom candidate in rooms)
            {
                if (candidate != null && (candidate != lastRoom || rooms.Count < 2))
                {
                    options.Add(candidate);
                }
            }

            if (options.Count == 0)
            {
                options.Add(lastRoom);
            }

            return options[Random.Range(0, options.Count)];
        }

        private void ClearRoom()
        {
            if (room == null)
            {
                return;
            }

            // Switched off first so its floor and navmesh are gone before the next level is built this frame
            room.gameObject.SetActive(false);
            Destroy(room.gameObject);
            room = null;
        }

        private static Quaternion FlatFacing(Vector3 forward)
        {
            forward.y = 0f;
            return forward.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity;
        }

        private void PlacePlayer(Vector3 spot, Quaternion facing)
        {
            if (player == null)
            {
                return;
            }

            Rigidbody body = player.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.position = spot;
                body.rotation = facing;
            }

            player.SetPositionAndRotation(spot, facing);
            Physics.SyncTransforms();

            // Respawns happen where the witch came in
            Transform start = generator != null ? generator.PlayerStartMarker : null;
            if (start != null)
            {
                start.SetPositionAndRotation(spot, facing);
            }

            IsometricCameraRig rig = FindAnyObjectByType<IsometricCameraRig>();
            if (rig != null)
            {
                rig.SnapToTarget();
            }
        }

        private IEnumerator FadeMist(float target, float seconds)
        {
            float from = mistCover;
            float time = 0f;
            while (time < seconds)
            {
                time += Time.deltaTime;
                mistCover = Mathf.Lerp(from, target, Mathf.Clamp01(time / seconds));
                yield return null;
            }

            mistCover = target;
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

        private static void Shuffle<T>(List<T> list)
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
            // The mist fade and status line would draw over the pause menu
            if (MenuOverlay.IsOpen)
            {
                return;
            }

            if (mistCover > 0f)
            {
                if (mistTexture == null)
                {
                    mistTexture = Texture2D.whiteTexture;
                }

                Color mist = border != null ? border.MistColor : Color.white;
                GUI.color = new Color(mist.r, mist.g, mist.b, mistCover);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), mistTexture);
                GUI.color = Color.white;
            }

            if (!showStatus || mistCover > 0.5f)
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
                    text = "Choose a path through the mist";
                    break;
                default:
                    text = "";
                    break;
            }

            // Dark shadow so the text reads against pale mist
            statusStyle.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(new Rect(2f, 14f, Screen.width, 30f), text, statusStyle);
            statusStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(0f, 12f, Screen.width, 30f), text, statusStyle);
        }
    }
}
