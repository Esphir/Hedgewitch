// Fills a grid with moor chunks so the level is one open seamless area with a start and a far off exit
using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using Random = System.Random;

namespace Hedgewitch.Moors
{
    // Runs before other scripts so the player and markers are in place before anything reads them
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public class MoorGenerator : MonoBehaviour
    {
        private const string GeneratedRootName = "Generated Moor";

        [Header("Data")]
        [SerializeField] private ChunkDatabase database;

        [Tooltip("Baked mountain prefab placed around the moor. Sculpt it with the terrain tools.")]
        [SerializeField] private MoorMountainRing mountainPrefab;

        [Tooltip("Builds the mountains in code when there is no prefab or it was baked for a different moor size. Also sets the wall height.")]
        [SerializeField] private MountainProfile mountains;

        [Header("Grid")]
        [Min(1)] [SerializeField] private int width = 5;
        [Min(1)] [SerializeField] private int depth = 5;

        [Tooltip("Must match the Size on every chunk prefab.")]
        [Min(1f)] [SerializeField] private float chunkSize = 40f;

        [Header("Rules")]
        [Tooltip("Places the End chunk as the way out. When off no End chunk is used, for levels left through the mist instead.")]
        [SerializeField] private bool placeExitChunk = true;

        [Tooltip("Levels every chunk's hills and hollows and settles its rocks and buildings onto the flat ground. The chunk prefabs keep their shapes.")]
        [SerializeField] private bool flatGround;

        [Tooltip("Fewest grid steps between the start chunk and the exit chunk.")]
        [Min(1)] [SerializeField] private int minExitDistance = 3;

        [Tooltip("Weight multiplier for each neighbour that is already the same chunk. Lower means fewer repeats side by side.")]
        [Range(0f, 1f)] [SerializeField] private float repeatPenalty = 0.25f;

        [Tooltip("Turn chunks in 90 degree steps where the chunk allows it.")]
        [SerializeField] private bool allowRotation = true;

        [Header("Seed")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int seed;

        [Header("Lifecycle")]
        [SerializeField] private bool generateOnAwake = true;
        [SerializeField] private bool buildNavMesh = true;

        [Tooltip("Moves the object tagged Player to the start chunk's spawn.")]
        [SerializeField] private bool movePlayerToStart = true;

        [Tooltip("Moved onto the player spawn after generating, such as the respawn point.")]
        [SerializeField] private Transform playerStartMarker;

        [Tooltip("Each moved to a different random chunk away from the start, such as enemy spawn points.")]
        [SerializeField] private Transform[] scatterPoints = new Transform[0];

        [Tooltip("Pieces of the start chunk only built on the first moor of a run, such as the cottage.")]
        [SerializeField] private string[] firstMoorOnly = { "Cottage" };

        // Set before loading a scene to replay one layout
        public static int? PendingSeed;

        // Set once the witch has left her first moor so later moors leave out the first moor pieces
        public static bool LaterMoor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRunFlags()
        {
            PendingSeed = null;
            LaterMoor = false;
        }

        private readonly List<ChunkDatabase.Entry> candidates = new List<ChunkDatabase.Entry>();
        private readonly Dictionary<MoorChunk, int> placedCounts = new Dictionary<MoorChunk, int>();
        private MoorChunk[,] grid;
        private Random random;
        private Transform generatedRoot;
        private NavMeshSurface surface;
        private TerrainData turnedMountainData;

        public int Width => width;

        public int Depth => depth;

        public float ChunkSize => chunkSize;

        public int LastSeed { get; private set; }

        public Vector2Int StartCell { get; private set; }

        public Vector2Int EndCell { get; private set; }

        public MoorChunk StartChunk => ChunkAt(StartCell);

        public MoorChunk EndChunk => ChunkAt(EndCell);

        public bool PlacesExitChunk => placeExitChunk;

        public bool FlatGround => flatGround;

        public Transform PlayerStartMarker => playerStartMarker;

        // Centre of the moor at ground level and its full width and depth
        public Vector3 Centre => transform.position;

        public Vector2 Size => new Vector2(width * chunkSize, depth * chunkSize);

        public Transform GeneratedRoot => generatedRoot;

        public Terrain Mountains { get; private set; }

        // Quarter turns the mountain prefab was placed with this level
        public int MountainTurns { get; private set; }

        public event Action<MoorGenerator> Generated;

#if UNITY_EDITOR
        public void EditorConfigure(ChunkDatabase chunks, MountainProfile mountainProfile, int gridWidth, int gridDepth, float size, bool runOnAwake)
        {
            database = chunks;
            mountains = mountainProfile;
            width = gridWidth;
            depth = gridDepth;
            chunkSize = size;
            generateOnAwake = runOnAwake;
        }

        public void EditorSetMountainPrefab(MoorMountainRing prefab)
        {
            mountainPrefab = prefab;
        }

        public void EditorSetExitChunk(bool place, int exitDistance)
        {
            placeExitChunk = place;
            minExitDistance = exitDistance;
        }

        public void EditorSetFlatGround(bool flat)
        {
            flatGround = flat;
        }

        public void EditorSetMarkers(Transform start, Transform[] scatter)
        {
            playerStartMarker = start;
            scatterPoints = scatter;
        }
#endif

        private void Awake()
        {
            if (generateOnAwake && Application.isPlaying)
            {
                Generate();
            }
        }

        public MoorChunk ChunkAt(Vector2Int cell)
        {
            if (grid == null || cell.x < 0 || cell.y < 0 || cell.x >= grid.GetLength(0) || cell.y >= grid.GetLength(1))
            {
                return null;
            }

            return grid[cell.x, cell.y];
        }

        // World position of a cell's centre with the grid centred on this object
        public Vector3 CellCentre(Vector2Int cell)
        {
            float x = (cell.x - (width - 1) * 0.5f) * chunkSize;
            float z = (cell.y - (depth - 1) * 0.5f) * chunkSize;
            return transform.TransformPoint(new Vector3(x, 0f, z));
        }

        public void Generate()
        {
            int chosen = PendingSeed ?? (useFixedSeed ? seed : Environment.TickCount);
            PendingSeed = null;
            Generate(chosen);
        }

        public void Generate(int layoutSeed)
        {
            if (database == null)
            {
                Debug.LogError("[Moor] The generator needs a Chunk Database.", this);
                return;
            }

            if (!database.HasAny(ChunkRole.Start) || (placeExitChunk && !database.HasAny(ChunkRole.End)) || !database.HasAny(ChunkRole.Moor))
            {
                Debug.LogError("[Moor] The database needs at least one Start, one End and one Moor chunk.", this);
                return;
            }

            Clear();
            LastSeed = layoutSeed;
            random = new Random(layoutSeed);
            grid = new MoorChunk[width, depth];
            placedCounts.Clear();
            generatedRoot = new GameObject(GeneratedRootName).transform;
            generatedRoot.SetParent(transform, false);

            StartCell = PickStartCell();
            Place(ChunkRole.Start, StartCell);
            if (placeExitChunk)
            {
                EndCell = PickEndCell(StartCell);
                Place(ChunkRole.End, EndCell);
            }
            else
            {
                EndCell = new Vector2Int(-1, -1);
            }
            LeaveOutFirstMoorPieces();

            for (int y = 0; y < depth; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (grid[x, y] == null)
                    {
                        Place(ChunkRole.Moor, new Vector2Int(x, y));
                    }
                }
            }

            BuildBoundary();
            Physics.SyncTransforms();

            if (buildNavMesh)
            {
                BakeNavMesh();
            }

            MoveMarkers();
            KeepPreviewOutOfScene();
            Debug.Log(placeExitChunk
                ? $"[Moor] Seed {layoutSeed}: {width}x{depth} chunks, start {StartCell}, exit {EndCell} ({GridDistance(StartCell, EndCell)} steps apart)."
                : $"[Moor] Seed {layoutSeed}: {width}x{depth} chunks, start {StartCell}, no exit chunk.", this);
            Generated?.Invoke(this);
        }

        // Hidden before the navmesh bakes so nothing walks round a house that is not there
        private void LeaveOutFirstMoorPieces()
        {
            MoorChunk start = StartChunk;
            if (!LaterMoor || start == null || firstMoorOnly == null)
            {
                return;
            }

            foreach (Transform piece in start.GetComponentsInChildren<Transform>(true))
            {
                if (piece != null && Array.IndexOf(firstMoorOnly, piece.name) >= 0)
                {
                    piece.gameObject.SetActive(false);
                    if (Application.isPlaying)
                    {
                        Destroy(piece.gameObject);
                    }
                    else
                    {
                        DestroyImmediate(piece.gameObject);
                    }
                }
            }
        }

        public void Clear()
        {
            Transform existing = generatedRoot != null ? generatedRoot : transform.Find(GeneratedRootName);
            if (existing != null)
            {
                // Detach first so the new layout can be built in the same frame
                existing.SetParent(null, false);
                existing.gameObject.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(existing.gameObject);
                }
                else
                {
                    DestroyImmediate(existing.gameObject);
                }
            }

            generatedRoot = null;
            grid = null;
            Mountains = null;
            MountainTurns = 0;
            if (turnedMountainData != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(turnedMountainData);
                }
                else
                {
                    DestroyImmediate(turnedMountainData);
                }

                turnedMountainData = null;
            }
            if (surface != null)
            {
                surface.RemoveData();
            }
        }

        private Vector2Int PickStartCell()
        {
            List<Vector2Int> edge = new List<Vector2Int>();
            for (int y = 0; y < depth; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (x == 0 || y == 0 || x == width - 1 || y == depth - 1)
                    {
                        edge.Add(new Vector2Int(x, y));
                    }
                }
            }

            return edge[random.Next(edge.Count)];
        }

        // Far side of the moor but with some randomness among the farthest cells
        private Vector2Int PickEndCell(Vector2Int start)
        {
            int farthest = 0;
            for (int y = 0; y < depth; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    farthest = Mathf.Max(farthest, GridDistance(start, new Vector2Int(x, y)));
                }
            }

            int wanted = Mathf.Max(1, Mathf.Min(farthest, Mathf.Max(minExitDistance, farthest - 1)));
            if (farthest < minExitDistance)
            {
                Debug.LogWarning($"[Moor] A {width}x{depth} grid cannot put the exit {minExitDistance} steps away; using {farthest}.", this);
            }

            List<Vector2Int> options = new List<Vector2Int>();
            for (int y = 0; y < depth; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (cell != start && GridDistance(start, cell) >= wanted)
                    {
                        options.Add(cell);
                    }
                }
            }

            return options[random.Next(options.Count)];
        }

        private void Place(ChunkRole role, Vector2Int cell)
        {
            ChunkDatabase.Entry entry = Pick(role, cell);
            MoorChunk chunk = Instantiate(entry.prefab, generatedRoot);
            int turns = allowRotation && entry.prefab.AllowRotation ? random.Next(4) : 0;

            chunk.transform.SetPositionAndRotation(CellCentre(cell), transform.rotation * Quaternion.Euler(0f, 90f * turns, 0f));
            chunk.name = $"{cell.x},{cell.y} {entry.prefab.name}";
            chunk.Cell = cell;
            chunk.QuarterTurns = turns;
            chunk.SourceName = entry.prefab.name;
            grid[cell.x, cell.y] = chunk;
            if (flatGround)
            {
                MoorGround ground = chunk.GetComponent<MoorGround>();
                if (ground != null)
                {
                    ground.Flatten();
                }
            }

            placedCounts.TryGetValue(entry.prefab, out int count);
            placedCounts[entry.prefab] = count + 1;
        }

        // Weighted pick that respects per level caps and shies away from repeating a neighbour
        private ChunkDatabase.Entry Pick(ChunkRole role, Vector2Int cell)
        {
            database.Query(role, candidates);

            float total = 0f;
            float[] weights = new float[candidates.Count];
            for (int i = 0; i < candidates.Count; i++)
            {
                ChunkDatabase.Entry entry = candidates[i];
                placedCounts.TryGetValue(entry.prefab, out int used);
                if (entry.maxPerLevel > 0 && used >= entry.maxPerLevel)
                {
                    continue;
                }

                float weight = entry.weight;
                foreach (Vector2Int step in Neighbours)
                {
                    MoorChunk neighbour = ChunkAt(cell + step);
                    if (neighbour != null && neighbour.SourceName == entry.prefab.name)
                    {
                        weight *= repeatPenalty;
                    }
                }

                weights[i] = weight;
                total += weight;
            }

            // Every option capped or penalised to nothing so fall back to plain weights
            if (total <= 0f)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    weights[i] = candidates[i].weight;
                    total += weights[i];
                }
            }

            double roll = random.NextDouble() * total;
            for (int i = 0; i < candidates.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0d && weights[i] > 0f)
                {
                    return candidates[i];
                }
            }

            return candidates[candidates.Count - 1];
        }

        private static readonly Vector2Int[] Neighbours =
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right
        };

        // Invisible walls just past every edge with terrain mountains rising behind them
        private void BuildBoundary()
        {
            Transform parent = new GameObject("Boundary").transform;
            parent.SetParent(generatedRoot, false);

            float halfX = width * chunkSize * 0.5f;
            float halfZ = depth * chunkSize * 0.5f;
            float wallHeight = mountains != null ? mountains.wallHeight : 30f;
            const float thickness = 4f;
            const float gap = 0.5f;
            float spanX = halfX * 2f + (thickness + gap) * 2f;
            float spanZ = halfZ * 2f + (thickness + gap) * 2f;
            float pushX = halfX + gap + thickness * 0.5f;
            float pushZ = halfZ + gap + thickness * 0.5f;

            AddWall(parent, "Moor Wall North", new Vector3(0f, 0f, pushZ), new Vector3(spanX, wallHeight, thickness));
            AddWall(parent, "Moor Wall South", new Vector3(0f, 0f, -pushZ), new Vector3(spanX, wallHeight, thickness));
            AddWall(parent, "Moor Wall East", new Vector3(pushX, 0f, 0f), new Vector3(thickness, wallHeight, spanZ));
            AddWall(parent, "Moor Wall West", new Vector3(-pushX, 0f, 0f), new Vector3(thickness, wallHeight, spanZ));

            if (mountainPrefab == null && mountains == null)
            {
                return;
            }

            if (Quaternion.Angle(transform.rotation, Quaternion.identity) > 0.1f)
            {
                Debug.LogWarning("[Moor] Terrain cannot rotate, so the mountains only line up when the generator is not rotated.", this);
            }

            if (mountainPrefab != null && mountainPrefab.Fits(halfX * 2f, halfZ * 2f))
            {
                // Own random so the turn never shifts the layout or markers a seed gives
                MountainTurns = mountainPrefab.TurnEachLevel ? new Random(LastSeed ^ 0x5eed).Next(4) : 0;
                MoorMountainRing ring = mountainPrefab.Place(parent, transform.position, MountainTurns, out turnedMountainData);
                Mountains = ring.Terrain;
                return;
            }

            if (mountainPrefab != null)
            {
                Debug.LogWarning($"[Moor] {mountainPrefab.name} was baked for a {mountainPrefab.MoorSize.x}x{mountainPrefab.MoorSize.y} m moor but this one is {halfX * 2f}x{halfZ * 2f} m, so the mountains are built from the profile instead.", this);
            }

            if (mountains != null)
            {
                Mountains = MoorMountains.Build(parent, transform.position, halfX, halfZ, mountains, LastSeed);
            }
        }

        public const int WallLayer = 2;

        private void AddWall(Transform parent, string wallName, Vector3 localCentre, Vector3 size)
        {
            GameObject wall = new GameObject(wallName);

            // Ignore Raycast so the cursor and shots reach the ground in the mist instead of the wall's face
            wall.layer = WallLayer;
            wall.transform.SetParent(parent, false);
            wall.transform.localPosition = localCentre + Vector3.up * (size.y * 0.5f - 1f);
            wall.AddComponent<BoxCollider>().size = size;
            wall.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        }

        // An editor preview is never saved into the scene because play always builds a fresh moor
        private void KeepPreviewOutOfScene()
        {
            if (Application.isPlaying || generatedRoot == null)
            {
                return;
            }

            foreach (Transform child in generatedRoot.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.hideFlags |= HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            }
        }

        private void BakeNavMesh()
        {
            if (surface == null)
            {
                surface = GetComponent<NavMeshSurface>();
                if (surface == null)
                {
                    surface = gameObject.AddComponent<NavMeshSurface>();
                }
            }

            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;

            // Ignore Raycast holds triggers like the exit which must not block paths
            surface.layerMask = ~(1 << 2);
            surface.BuildNavMesh();
        }

        private void MoveMarkers()
        {
            MoorChunk start = StartChunk;
            Transform spawn = start != null ? start.PlayerSpawn : null;
            Vector3 spawnPosition = spawn != null ? spawn.position : CellCentre(StartCell) + Vector3.up * 1.1f;
            Quaternion spawnRotation = spawn != null ? spawn.rotation : transform.rotation;

            if (playerStartMarker != null)
            {
                playerStartMarker.SetPositionAndRotation(spawnPosition, spawnRotation);
            }

            if (movePlayerToStart && Application.isPlaying)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null)
                {
                    Rigidbody body = player.GetComponent<Rigidbody>();
                    if (body != null)
                    {
                        body.linearVelocity = Vector3.zero;
                        body.position = spawnPosition;
                        body.rotation = spawnRotation;
                    }

                    player.transform.SetPositionAndRotation(spawnPosition, spawnRotation);
                }
            }

            ScatterMarkers();
        }

        private void ScatterMarkers()
        {
            if (scatterPoints == null || scatterPoints.Length == 0)
            {
                return;
            }

            List<Vector2Int> cells = new List<Vector2Int>();
            for (int y = 0; y < depth; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (cell != StartCell)
                    {
                        cells.Add(cell);
                    }
                }
            }

            for (int i = cells.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (cells[i], cells[j]) = (cells[j], cells[i]);
            }

            for (int i = 0; i < scatterPoints.Length; i++)
            {
                if (scatterPoints[i] == null || cells.Count == 0)
                {
                    continue;
                }

                Vector3 point = CellCentre(cells[i % cells.Count]);
                if (Physics.Raycast(point + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f, ~0, QueryTriggerInteraction.Ignore))
                {
                    point = hit.point;
                }

                scatterPoints[i].position = point;
            }
        }

        public static int GridDistance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0.9f, 0.5f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(width * chunkSize, 0.1f, depth * chunkSize));
        }
    }
}
