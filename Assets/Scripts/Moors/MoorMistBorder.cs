// Mist banks along the moor's edges in front of the invisible walls, with paths through them that can open to the next moor
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Hedgewitch.Moors
{
    [DisallowMultipleComponent]
    public class MoorMistBorder : MonoBehaviour
    {
        public enum Side
        {
            North,
            East,
            South,
            West
        }

        // One stretch of edge the width of a chunk that a path can open through
        public readonly struct Slot : IEquatable<Slot>
        {
            public readonly Side Side;
            public readonly int Index;

            // On the edge at ground level
            public readonly Vector3 Centre;

            // Flat direction into the moor
            public readonly Vector3 Inward;
            public readonly float Width;

            public Slot(Side side, int index, Vector3 centre, Vector3 inward, float width)
            {
                Side = side;
                Index = index;
                Centre = centre;
                Inward = inward;
                Width = width;
            }

            public bool Equals(Slot other) => Side == other.Side && Index == other.Index;

            public override bool Equals(object obj) => obj is Slot other && Equals(other);

            public override int GetHashCode() => ((int)Side * 397) ^ Index;
        }

        private class Bank
        {
            public Slot Slot;
            public ParticleSystem PathMist;
            public Light Glow;
            public Transform Host;
            public Renderer Trail;
            public ParticleSystem Wisps;
            public Color Colour;
        }

        // One side's soft mist as a single mesh, each vertex remembering where it sits along the edge so paths can fade it
        private class Veil
        {
            public Side Side;
            public Mesh Mesh;
            public Vector3 EdgeCentre;
            public Vector3 Along;
            public readonly List<float> Position = new List<float>();
            public readonly List<float> Strength = new List<float>();
            public readonly List<float> Inward = new List<float>();
        }

        private const string RootName = "Mist Border";

        [Tooltip("Uses the generator's size and builds again with every new moor. Leave empty to use the size below.")]
        [SerializeField] private MoorGenerator generator;

        [Tooltip("Width and depth of the moor when there is no generator.")]
        [SerializeField] private Vector2 size = new Vector2(80f, 80f);

        [Tooltip("Width of each stretch of edge a path can open through. Narrower stretches let paths sit closer together.")]
        [Min(1f)] [SerializeField] private float slotWidth = 16f;

        [Header("Mist")]
        [SerializeField] private Color mistColor = new Color(0.78f, 0.8f, 0.8f, 1f);

        [Tooltip("Metres the mist reaches into the moor from the edge.")]
        [Min(0.5f)] [SerializeField] private float depth = 6f;

        [Tooltip("Height of the mist banks in metres.")]
        [Min(0.5f)] [SerializeField] private float height = 7f;

        [Tooltip("How thick the mist is at the edge itself. It thins toward the moor.")]
        [Range(0f, 1f)] [SerializeField] private float thickness = 0.85f;

        [Tooltip("Drifting puffs per metre of edge.")]
        [Min(0f)] [SerializeField] private float puffsPerMetre = 0.6f;

        [Tooltip("Metres of mist coloured ground laid past the edges so nothing ends in the void.")]
        [Min(0f)] [SerializeField] private float floorMargin = 60f;

        [Tooltip("Also sets the scene's fog and the camera background to the mist colour.")]
        [SerializeField] private bool tintFogAndSky = true;

        [Header("Paths")]
        [Tooltip("Width of the gap that opens in the mist for a path.")]
        [Min(1f)] [SerializeField] private float pathWidth = 7f;

        [Tooltip("How much of the mist stays in an open path.")]
        [Range(0f, 1f)] [SerializeField] private float openPathMist = 0.05f;

        [Tooltip("How bright the glowing trail along an open path is.")]
        [Range(0f, 2f)] [SerializeField] private float trailBrightness = 0.5f;

        [Tooltip("Metres the glowing trail reaches into the moor past the mist.")]
        [Min(0f)] [SerializeField] private float trailReach = 1f;

        [Tooltip("Brightness of the light over an open path.")]
        [Min(0f)] [SerializeField] private float glowIntensity = 3.5f;

        [Tooltip("Seconds for one slow pulse of an open path's light and trail.")]
        [Min(0.1f)] [SerializeField] private float pulseTime = 2.4f;

        // Heights of the soft blobs as a share of the mist height and how thick each layer is
        private static readonly float[] LayerHeights = { 0.05f, 0.2f, 0.4f, 0.65f };
        private static readonly float[] LayerStrength = { 0.7f, 0.55f, 0.4f, 0.25f };

        private readonly List<Slot> slots = new List<Slot>();
        private readonly List<Bank> banks = new List<Bank>();
        private readonly List<Veil> veils = new List<Veil>();
        private readonly List<Slot> openSlots = new List<Slot>();
        private readonly List<Bank> openBanks = new List<Bank>();
        private readonly List<Mesh> trailMeshes = new List<Mesh>();
        private readonly List<Vector3> roomPoints = new List<Vector3>();
        private bool wrapsRoom;
        private Vector3 roomCentre;
        private Vector2 roomSize;
        private float moorDepth = -1f;
        private Transform root;
        private Material veilMaterial;
        private Material puffMaterial;
        private Material floorMaterial;
        private Material trailMaterial;
        private Material wispMaterial;
        private MaterialPropertyBlock trailTint;

        public IReadOnlyList<Slot> Slots => slots;

        public float Depth => depth;

        public Color MistColor => mistColor;

        public Vector3 Centre => wrapsRoom ? roomCentre : generator != null ? generator.Centre : transform.position;

        public Vector2 Extent => wrapsRoom ? roomSize : generator != null ? generator.Size : size;

        // True while the mist surrounds a handmade room instead of the generator's moor
        public bool WrapsRoom => wrapsRoom;

        public event Action<MoorMistBorder> Rebuilt;

#if UNITY_EDITOR
        public void EditorConfigure(MoorGenerator moor, Vector2 moorSize, float slot)
        {
            generator = moor;
            size = moorSize;
            slotWidth = slot;
        }
#endif

        private void OnEnable()
        {
            if (generator != null)
            {
                generator.Generated += HandleGenerated;
            }
        }

        private void OnDisable()
        {
            if (generator != null)
            {
                generator.Generated -= HandleGenerated;
            }
        }

        private void OnDestroy()
        {
            foreach (Veil veil in veils)
            {
                Discard(veil.Mesh);
            }

            veils.Clear();
            DiscardTrails();
        }

        private void Start()
        {
            EnsureBuilt();
        }

        // The generator builds its first moor before this wakes up so anything needing the slots early can ask
        public void EnsureBuilt()
        {
            if (root == null)
            {
                Rebuild();
            }
        }

        private void HandleGenerated(MoorGenerator moor)
        {
            LeaveRoom();
            Rebuild();
        }

        // Surrounds a handmade room with mist of its own depth, with a path stretch centred on each point such as its doors
        public void WrapRoom(Vector3 centre, Vector2 area, float mistDepth, IEnumerable<Vector3> pathPoints)
        {
            if (!wrapsRoom)
            {
                moorDepth = depth;
            }

            wrapsRoom = true;
            roomCentre = centre;
            roomSize = area;
            depth = Mathf.Max(0.5f, mistDepth);
            roomPoints.Clear();
            roomPoints.AddRange(pathPoints);
            Rebuild();
        }

        private void LeaveRoom()
        {
            if (!wrapsRoom)
            {
                return;
            }

            wrapsRoom = false;
            depth = moorDepth;
            roomPoints.Clear();
        }

        // Inside the moor and clear of the mist by the margin
        public bool Contains(Vector3 point, float margin = 0f)
        {
            Vector3 centre = Centre;
            Vector2 half = Extent * 0.5f;
            float inset = depth + margin;
            return Mathf.Abs(point.x - centre.x) <= half.x - inset && Mathf.Abs(point.z - centre.z) <= half.y - inset;
        }

        public static Side OppositeSide(Side side)
        {
            return (Side)(((int)side + 2) % 4);
        }

        public Slot Opposite(Slot slot)
        {
            Side side = OppositeSide(slot.Side);
            foreach (Slot candidate in slots)
            {
                if (candidate.Side == side && candidate.Index == slot.Index)
                {
                    return candidate;
                }
            }

            return slot;
        }

        // Edge stretch closest to a point, such as where the witch arrived
        public Slot Nearest(Vector3 point)
        {
            Slot best = slots.Count > 0 ? slots[0] : default;
            float bestDistance = float.MaxValue;
            foreach (Slot slot in slots)
            {
                float distance = (slot.Centre - point).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = slot;
                }
            }

            return best;
        }

        // Just inside the mist so the witch seems to walk out of it
        public Vector3 ArrivalPoint(Slot slot)
        {
            return slot.Centre + slot.Inward * (depth + 1f);
        }

        // True once a path shows its glowing trail
        public bool ShowsPath(Slot slot)
        {
            Bank bank = BankFor(slot);
            return bank != null && bank.Trail != null && bank.Trail.enabled;
        }

        public void OpenPath(Slot slot, Color glow)
        {
            Bank bank = BankFor(slot);
            if (bank == null)
            {
                return;
            }

            if (!openSlots.Contains(slot))
            {
                openSlots.Add(slot);
            }

            if (!openBanks.Contains(bank))
            {
                openBanks.Add(bank);
            }

            foreach (Veil veil in veils)
            {
                if (veil.Side == slot.Side)
                {
                    Recolour(veil);
                }
            }

            // Flat puffs cut a hard line where they meet the ground so the open gap goes without them
            if (bank.PathMist != null)
            {
                bank.PathMist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            bank.Colour = glow;
            bank.Glow.color = glow;
            bank.Glow.enabled = true;
            if (bank.Trail == null)
            {
                bank.Trail = BuildTrail(bank.Host);
            }

            bank.Trail.enabled = true;
            if (bank.Wisps == null)
            {
                bank.Wisps = BuildWisps(bank.Host);
            }

            ParticleSystem.MainModule wisps = bank.Wisps.main;
            wisps.startColor = new Color(glow.r, glow.g, glow.b, 0.7f);
            bank.Wisps.Play();
            Pulse();
        }

        // Thickens the mist over every open path and puts out its glow
        public void ClosePaths()
        {
            openSlots.Clear();
            foreach (Bank bank in openBanks)
            {
                bank.Glow.enabled = false;
                if (bank.Trail != null)
                {
                    bank.Trail.enabled = false;
                }

                if (bank.Wisps != null)
                {
                    bank.Wisps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                if (bank.PathMist != null)
                {
                    bank.PathMist.Play();
                }
            }

            openBanks.Clear();
            foreach (Veil veil in veils)
            {
                Recolour(veil);
            }
        }

        private void Update()
        {
            if (openBanks.Count > 0)
            {
                Pulse();
            }
        }

        // Open paths breathe slowly so the eye catches them
        private void Pulse()
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / pulseTime);
            trailTint ??= new MaterialPropertyBlock();
            foreach (Bank bank in openBanks)
            {
                if (bank.Glow == null || bank.Trail == null)
                {
                    continue;
                }

                bank.Glow.intensity = glowIntensity * Mathf.Lerp(0.7f, 1.1f, wave);
                Color tint = bank.Colour * (trailBrightness * Mathf.Lerp(0.65f, 1f, wave));
                tint.a = 1f;
                trailTint.SetColor("_BaseColor", tint);
                trailTint.SetColor("_Color", tint);
                bank.Trail.SetPropertyBlock(trailTint);
            }
        }

        private Bank BankFor(Slot slot)
        {
            foreach (Bank bank in banks)
            {
                if (bank.Slot.Equals(slot))
                {
                    return bank;
                }
            }

            return null;
        }

        public void Rebuild()
        {
            if (root != null)
            {
                Discard(root.gameObject);
            }

            root = new GameObject(RootName).transform;
            root.SetParent(transform, false);
            slots.Clear();
            banks.Clear();
            foreach (Veil old in veils)
            {
                Discard(old.Mesh);
            }

            veils.Clear();
            DiscardTrails();
            openSlots.Clear();
            openBanks.Clear();
            MakeMaterials();
            BuildSlots();
            BuildFloor();
            for (int side = 0; side < 4; side++)
            {
                veils.Add(BuildVeil((Side)side));
            }

            foreach (Slot slot in slots)
            {
                banks.Add(BuildBank(slot, !wrapsRoom));
            }

            if (wrapsRoom)
            {
                BuildDriftAlongEdges();
            }

            if (tintFogAndSky)
            {
                RenderSettings.fogColor = mistColor;
                Camera view = Camera.main;
                if (view != null)
                {
                    view.clearFlags = CameraClearFlags.SolidColor;
                    view.backgroundColor = mistColor;
                }
            }

            Rebuilt?.Invoke(this);
        }

        private void BuildSlots()
        {
            if (wrapsRoom)
            {
                BuildRoomSlots();
                return;
            }

            Vector3 centre = Centre;
            Vector2 extent = Extent;
            float width = slotWidth;
            int across = Mathf.Max(1, Mathf.RoundToInt(extent.x / width));
            int deep = Mathf.Max(1, Mathf.RoundToInt(extent.y / width));
            float halfX = extent.x * 0.5f;
            float halfZ = extent.y * 0.5f;

            for (int i = 0; i < across; i++)
            {
                float x = -halfX + (i + 0.5f) * extent.x / across;
                slots.Add(new Slot(Side.North, i, centre + new Vector3(x, 0f, halfZ), Vector3.back, extent.x / across));
                slots.Add(new Slot(Side.South, i, centre + new Vector3(x, 0f, -halfZ), Vector3.forward, extent.x / across));
            }

            for (int i = 0; i < deep; i++)
            {
                float z = -halfZ + (i + 0.5f) * extent.y / deep;
                slots.Add(new Slot(Side.East, i, centre + new Vector3(halfX, 0f, z), Vector3.left, extent.y / deep));
                slots.Add(new Slot(Side.West, i, centre + new Vector3(-halfX, 0f, z), Vector3.right, extent.y / deep));
            }
        }

        private void DiscardTrails()
        {
            foreach (Mesh mesh in trailMeshes)
            {
                Discard(mesh);
            }

            trailMeshes.Clear();
        }

        // One stretch per point on whichever edge it sits closest to, numbered in the order given
        private void BuildRoomSlots()
        {
            Vector3 centre = Centre;
            Vector2 half = Extent * 0.5f;
            for (int i = 0; i < roomPoints.Count; i++)
            {
                Vector3 offset = roomPoints[i] - centre;
                float toNorth = half.y - offset.z;
                float toSouth = half.y + offset.z;
                float toEast = half.x - offset.x;
                float toWest = half.x + offset.x;
                float nearest = Mathf.Min(Mathf.Min(toNorth, toSouth), Mathf.Min(toEast, toWest));
                float alongX = Mathf.Clamp(offset.x, -half.x, half.x);
                float alongZ = Mathf.Clamp(offset.z, -half.y, half.y);
                if (Mathf.Approximately(nearest, toNorth))
                {
                    slots.Add(new Slot(Side.North, i, centre + new Vector3(alongX, 0f, half.y), Vector3.back, slotWidth));
                }
                else if (Mathf.Approximately(nearest, toSouth))
                {
                    slots.Add(new Slot(Side.South, i, centre + new Vector3(alongX, 0f, -half.y), Vector3.forward, slotWidth));
                }
                else if (Mathf.Approximately(nearest, toEast))
                {
                    slots.Add(new Slot(Side.East, i, centre + new Vector3(half.x, 0f, alongZ), Vector3.left, slotWidth));
                }
                else
                {
                    slots.Add(new Slot(Side.West, i, centre + new Vector3(-half.x, 0f, alongZ), Vector3.right, slotWidth));
                }
            }
        }

        // Drifting puffs all along a room's edges since its stretches only sit at the doors
        private void BuildDriftAlongEdges()
        {
            Vector3 centre = Centre;
            Vector2 half = Extent * 0.5f;
            foreach (Side side in new[] { Side.North, Side.East, Side.South, Side.West })
            {
                bool acrossX = side == Side.North || side == Side.South;
                float length = acrossX ? Extent.x : Extent.y;
                int pieces = Mathf.Max(1, Mathf.RoundToInt(length / slotWidth));
                for (int i = 0; i < pieces; i++)
                {
                    float along = -length * 0.5f + (i + 0.5f) * length / pieces;
                    Vector3 edge;
                    Vector3 inward;
                    switch (side)
                    {
                        case Side.North:
                            edge = new Vector3(along, 0f, half.y);
                            inward = Vector3.back;
                            break;
                        case Side.South:
                            edge = new Vector3(along, 0f, -half.y);
                            inward = Vector3.forward;
                            break;
                        case Side.East:
                            edge = new Vector3(half.x, 0f, along);
                            inward = Vector3.left;
                            break;
                        default:
                            edge = new Vector3(-half.x, 0f, along);
                            inward = Vector3.right;
                            break;
                    }

                    Transform host = new GameObject($"Mist Drift {side} {i}").transform;
                    host.SetParent(root, false);
                    host.SetPositionAndRotation(centre + edge, Quaternion.LookRotation(inward));
                    float width = length / pieces;
                    Puffs(host, new Vector3(0f, 0f, depth * 0.5f), new Vector3(width, height * 0.5f, depth), width * puffsPerMetre, mistColor);
                }
            }
        }

        private static void Discard(Object item)
        {
            if (Application.isPlaying)
            {
                Destroy(item);
            }
            else
            {
                DestroyImmediate(item);
            }
        }

        // Mist coloured ground past the edges so the moor fades out instead of ending, kept off the moor so hollows stay clear
        private void BuildFloor()
        {
            Vector3 centre = Centre;
            Vector2 half = Extent * 0.5f;
            float outer = floorMargin;
            FloorPiece(centre + new Vector3(0f, 0f, half.y + outer * 0.5f), new Vector2(half.x * 2f + outer * 2f, outer));
            FloorPiece(centre + new Vector3(0f, 0f, -half.y - outer * 0.5f), new Vector2(half.x * 2f + outer * 2f, outer));
            FloorPiece(centre + new Vector3(half.x + outer * 0.5f, 0f, 0f), new Vector2(outer, half.y * 2f));
            FloorPiece(centre + new Vector3(-half.x - outer * 0.5f, 0f, 0f), new Vector2(outer, half.y * 2f));
        }

        private void FloorPiece(Vector3 position, Vector2 extent)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name = "Mist Floor";
            Discard(floor.GetComponent<Collider>());
            floor.transform.SetParent(root, false);
            floor.transform.position = position + Vector3.down * 0.02f;
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = new Vector3(extent.x, extent.y, 1f);
            Renderer renderer = floor.GetComponent<Renderer>();
            renderer.sharedMaterial = floorMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private Bank BuildBank(Slot slot, bool widePuffs)
        {
            Transform host = new GameObject($"Mist {slot.Side} {slot.Index}").transform;
            Bank bank = new Bank { Slot = slot, Host = host };
            host.SetParent(root, false);
            host.position = slot.Centre;
            host.rotation = Quaternion.LookRotation(slot.Inward);

            if (widePuffs)
            {
                Puffs(host, new Vector3(0f, 0f, depth * 0.5f), new Vector3(slot.Width, height * 0.5f, depth), slot.Width * puffsPerMetre, mistColor);
            }

            bank.PathMist = Puffs(host, new Vector3(0f, 0f, depth * 0.3f), new Vector3(pathWidth, height * 0.4f, depth * 0.6f), pathWidth * puffsPerMetre, mistColor);

            GameObject glowHost = new GameObject("Path Glow");
            glowHost.transform.SetParent(host, false);
            glowHost.transform.localPosition = new Vector3(0f, 1.6f, depth * 0.2f);
            bank.Glow = glowHost.AddComponent<Light>();
            bank.Glow.range = depth * 2.5f;
            bank.Glow.intensity = glowIntensity;
            bank.Glow.enabled = false;
            return bank;
        }

        // Soft glowing strip on the ground from the moor through the gap and fading into the mist
        private Renderer BuildTrail(Transform host)
        {
            float near = -depth * 0.8f;
            float far = depth + trailReach;
            float brightFrom = 0f;
            float brightTo = depth * 0.45f;
            const int across = 9;
            int along = Mathf.CeilToInt(far - near) + 1;
            List<Vector3> vertices = new List<Vector3>();
            List<Color> colours = new List<Color>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            float half = pathWidth * 0.5f;
            for (int a = 0; a < along; a++)
            {
                float z = Mathf.Lerp(near, far, a / (float)(along - 1));

                // Faint at the mist's inner edge, brightest deep in the mist by the edge and gone past it
                float strength = z > brightTo
                    ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(brightTo, far, z))
                    : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(near, brightFrom, z));
                for (int c = 0; c < across; c++)
                {
                    float x = Mathf.Lerp(-half, half, c / (float)(across - 1));
                    float side = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(x) / half);
                    vertices.Add(new Vector3(x, 0.06f, z));
                    colours.Add(new Color(1f, 1f, 1f, strength * side));
                    uvs.Add(new Vector2(0.5f, 0.5f));
                    if (a > 0 && c > 0)
                    {
                        int here = vertices.Count - 1;
                        int left = here - 1;
                        int back = here - across;
                        int backLeft = back - 1;
                        triangles.Add(backLeft);
                        triangles.Add(left);
                        triangles.Add(here);
                        triangles.Add(backLeft);
                        triangles.Add(here);
                        triangles.Add(back);
                    }
                }
            }

            Mesh mesh = new Mesh { name = "Path Trail" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            trailMeshes.Add(mesh);

            GameObject trail = new GameObject("Path Trail");
            trail.transform.SetParent(host, false);
            trail.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = trail.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = trailMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        // Small glowing motes drifting from the moor into the gap as if leading the way
        private ParticleSystem BuildWisps(Transform host)
        {
            GameObject holder = new GameObject("Path Wisps");
            holder.transform.SetParent(host, false);
            holder.transform.localPosition = new Vector3(0f, 0.6f, depth * 0.3f);
            ParticleSystem wisps = holder.AddComponent<ParticleSystem>();
            wisps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = wisps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;

            ParticleSystem.EmissionModule emission = wisps.emission;
            emission.rateOverTime = 6f;

            ParticleSystem.ShapeModule shape = wisps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(pathWidth * 0.7f, 0.6f, depth);

            // Drift outward into the mist and float up a little
            ParticleSystem.VelocityOverLifetimeModule drift = wisps.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.Local;
            drift.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            drift.y = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
            drift.z = new ParticleSystem.MinMaxCurve(-1.2f, -0.6f);

            ParticleSystem.ColorOverLifetimeModule fade = wisps.colorOverLifetime;
            fade.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = wispMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return wisps;
        }

        // A ground strip fading from solid at the edge to nothing inside, under overlapping soft blobs at a few heights
        private Veil BuildVeil(Side side)
        {
            Vector3 centre = Centre;
            Vector2 half = Extent * 0.5f;
            Vector3 inward;
            Vector3 along;
            float length;
            switch (side)
            {
                case Side.North:
                    inward = Vector3.back;
                    along = Vector3.right;
                    length = Extent.x;
                    break;
                case Side.South:
                    inward = Vector3.forward;
                    along = Vector3.right;
                    length = Extent.x;
                    break;
                case Side.East:
                    inward = Vector3.left;
                    along = Vector3.forward;
                    length = Extent.y;
                    break;
                default:
                    inward = Vector3.right;
                    along = Vector3.forward;
                    length = Extent.y;
                    break;
            }

            float reach = side == Side.North || side == Side.South ? half.y : half.x;
            Veil veil = new Veil { Side = side, EdgeCentre = centre - inward * reach, Along = along };
            List<Vector3> vertices = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            System.Random random = new System.Random(((int)side + 1) * 7919 + Mathf.RoundToInt(centre.x * 13f + centre.z * 31f));
            float seed = (float)random.NextDouble() * 100f;

            // Ground strip, past the corners so neighbouring sides overlap there
            float[] rows = { -2f, 0f, 0.2f, 0.45f, 0.7f, 1f };
            float start = -length * 0.5f - depth;
            int columns = Mathf.CeilToInt((length + depth * 2f) / 1f) + 1;
            for (int c = 0; c < columns; c++)
            {
                float u = start + c;
                float ragged = 0.75f + 0.5f * Mathf.PerlinNoise(u * 0.12f, seed);
                for (int r = 0; r < rows.Length; r++)
                {
                    float d = r == 0 ? rows[0] : rows[r] * depth * ragged;
                    float t = Mathf.Clamp01(d / depth);
                    vertices.Add(veil.EdgeCentre + along * u + inward * d + Vector3.up * 0.03f);
                    uvs.Add(new Vector2(0.5f, 0.5f));
                    veil.Position.Add(u);
                    veil.Inward.Add(d);
                    veil.Strength.Add(d <= 0f ? 1f : Mathf.Pow(1f - t, 1.6f));
                    if (c > 0 && r > 0)
                    {
                        int a = vertices.Count - 1;
                        int b = a - 1;
                        int pa = a - rows.Length;
                        int pb = b - rows.Length;
                        triangles.Add(pb);
                        triangles.Add(b);
                        triangles.Add(a);
                        triangles.Add(pb);
                        triangles.Add(a);
                        triangles.Add(pa);
                    }
                }
            }

            // Soft round blobs that thin out toward the moor
            for (float u = start + 1f; u < -start - 1f; u += 2.2f)
            {
                for (int layer = 0; layer < LayerHeights.Length; layer++)
                {
                    for (int n = 0; n < 2; n++)
                    {
                        float place = u + ((float)random.NextDouble() - 0.5f) * 1.6f;
                        float d = Mathf.Lerp(-1.5f, depth * 0.9f, (float)random.NextDouble());
                        float size = Mathf.Lerp(3f, 5.5f, (float)random.NextDouble());
                        float strength = thickness * LayerStrength[layer] * Mathf.Pow(1f - Mathf.Clamp01(d / depth), 1.3f);
                        Vector3 middle = veil.EdgeCentre + along * place + inward * d + Vector3.up * (LayerHeights[layer] * height);
                        Blob(vertices, uvs, triangles, middle, size, (float)random.NextDouble() * 360f);
                        for (int k = 0; k < 4; k++)
                        {
                            veil.Position.Add(place);
                            veil.Inward.Add(d);
                            veil.Strength.Add(strength);
                        }
                    }
                }
            }

            veil.Mesh = new Mesh { name = $"Mist {side}" };
            veil.Mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            veil.Mesh.SetVertices(vertices);
            veil.Mesh.SetUVs(0, uvs);
            veil.Mesh.SetTriangles(triangles, 0);
            veil.Mesh.RecalculateBounds();
            Recolour(veil);

            GameObject host = new GameObject($"Mist Veil {side}");
            host.transform.SetParent(root, false);
            host.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            host.transform.localScale = Vector3.one;
            host.AddComponent<MeshFilter>().sharedMesh = veil.Mesh;
            MeshRenderer renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = veilMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return veil;
        }

        private static void Blob(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, Vector3 middle, float size, float turn)
        {
            Quaternion spin = Quaternion.Euler(0f, turn, 0f);
            int first = vertices.Count;
            float h = size * 0.5f;
            vertices.Add(middle + spin * new Vector3(-h, 0f, -h));
            vertices.Add(middle + spin * new Vector3(-h, 0f, h));
            vertices.Add(middle + spin * new Vector3(h, 0f, h));
            vertices.Add(middle + spin * new Vector3(h, 0f, -h));
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(1f, 0f));
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        // Mist colour with each vertex's strength, thinned with soft edges wherever a path is open
        private void Recolour(Veil veil)
        {
            Color[] colours = new Color[veil.Position.Count];

            // Vertex colours skip the colour space conversion materials get, so match the mist floor by hand
            Color tint = QualitySettings.activeColorSpace == ColorSpace.Linear ? mistColor.linear : mistColor;
            float inner = pathWidth * 0.5f - 0.5f;
            float outer = pathWidth * 0.5f + 2.5f;
            for (int i = 0; i < colours.Length; i++)
            {
                float keep = 1f;
                foreach (Slot open in openSlots)
                {
                    if (open.Side != veil.Side)
                    {
                        continue;
                    }

                    float offset = Mathf.Abs(veil.Position[i] - Vector3.Dot(open.Centre - veil.EdgeCentre, veil.Along));
                    float cut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, offset));

                    // The mist stays solid over the moor's edge so the ground never shows where it ends
                    cut *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, depth * 0.6f, veil.Inward[i]));
                    keep *= Mathf.Lerp(1f, openPathMist, cut);
                }

                colours[i] = new Color(tint.r, tint.g, tint.b, veil.Strength[i] * keep);
            }

            veil.Mesh.colors = colours;
        }

        private ParticleSystem Puffs(Transform host, Vector3 localPosition, Vector3 box, float count, Color color)
        {
            GameObject holder = new GameObject("Mist Puffs");
            holder.transform.SetParent(host, false);
            holder.transform.localPosition = localPosition + Vector3.up * (box.y * 0.5f);
            ParticleSystem puffs = holder.AddComponent<ParticleSystem>();
            puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = puffs.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(color.r, color.g, color.b, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(4, Mathf.CeilToInt(count * 1.5f));

            ParticleSystem.EmissionModule emission = puffs.emission;
            emission.rateOverTime = count / 10f;

            ParticleSystem.ShapeModule shape = puffs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;

            ParticleSystem.ColorOverLifetimeModule fade = puffs.colorOverLifetime;
            fade.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = puffMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            puffs.Play();
            return puffs;
        }

        private void MakeMaterials()
        {
            if (veilMaterial != null)
            {
                return;
            }

            veilMaterial = SeeThrough("Mist Veil (Runtime)", PuffTexture());
            puffMaterial = SeeThrough("Mist Puff (Runtime)", PuffTexture());
            floorMaterial = SeeThrough("Mist Floor (Runtime)", null);
            floorMaterial.color = mistColor;
            floorMaterial.renderQueue = (int)RenderQueue.Geometry;

            // Added light drawn after the mist so open paths shine through it
            trailMaterial = SeeThrough("Path Trail (Runtime)", null);
            Glowing(trailMaterial);
            wispMaterial = SeeThrough("Path Wisp (Runtime)", PuffTexture());
            Glowing(wispMaterial);
        }

        private static void Glowing(Material material)
        {
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.renderQueue = (int)RenderQueue.Transparent + 10;
        }

        // Unlit see through material tinted by colour
        private static Material SeeThrough(string materialName, Texture2D texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material material = new Material(shader) { name = materialName };
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            if (texture != null)
            {
                material.SetTexture("_BaseMap", texture);
                material.mainTexture = texture;
            }

            return material;
        }

        // Soft round blob for each drifting puff
        private static Texture2D PuffTexture()
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Mist Puff" };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - size * 0.5f) / (size * 0.5f);
                    float dy = (y - size * 0.5f) / (size * 0.5f);
                    float alpha = Mathf.SmoothStep(1f, 0f, Mathf.Sqrt(dx * dx + dy * dy));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
                }
            }

            texture.Apply();
            return texture;
        }
    }
}
