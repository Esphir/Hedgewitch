// Builds a Unity Terrain ring of mountains that meets the moor's edge at height zero and sits hidden under the chunks
using Unity.AI.Navigation;
using UnityEngine;

namespace Hedgewitch.Moors
{
    public static class MoorMountains
    {
        // Height in metres at a point given relative to the moor centre
        public static float HeightAt(float x, float z, float halfX, float halfZ, MountainProfile p, Vector2 noiseOffset)
        {
            // Under the moor the terrain eases down out of sight across the flat seam strip
            float inward = Mathf.Min(halfX - Mathf.Abs(x), halfZ - Mathf.Abs(z));
            if (inward > 0f)
            {
                return -p.sunkenDepth * Smooth(inward / 3f);
            }

            // Rounded distance outside the moor so the corners curve instead of making spikes
            float dx = Mathf.Max(Mathf.Abs(x) - halfX, 0f);
            float dz = Mathf.Max(Mathf.Abs(z) - halfZ, 0f);
            float d = Mathf.Sqrt(dx * dx + dz * dz);

            float foot = p.footHeight * Smooth(d / Mathf.Max(0.01f, p.footWidth));
            float climb = Smooth((d - p.footWidth) / p.riseDistance);

            float nx = (x + noiseOffset.x) * p.noiseScale;
            float nz = (z + noiseOffset.y) * p.noiseScale;
            float broad = Fbm(nx, nz, 4);
            float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise((x + noiseOffset.y) * p.ridgeScale, (z - noiseOffset.x) * p.ridgeScale) * 2f - 1f);
            float mountain = p.peakHeight * climb * Mathf.Clamp01(0.35f + 0.75f * broad + 0.3f * ridge * ridge);

            // Small lumps on the foothills fade in after the first few metres so the join stays flat
            float lumps = (Fbm(nx * 6f, nz * 6f, 2) - 0.5f) * 2f * Smooth(d / 6f);
            return Mathf.Max(0f, foot + mountain + lumps);
        }

        public static Terrain Build(Transform parent, Vector3 centre, float halfX, float halfZ, MountainProfile p, int seed)
        {
            // One metre per heightmap sample so a sample lands exactly on the moor's edge
            int needed = Mathf.CeilToInt(Mathf.Max(halfX, halfZ) * 2f + p.margin * 2f);
            int resolution = 33;
            while (resolution - 1 < needed && resolution < 4097)
            {
                resolution = (resolution - 1) * 2 + 1;
            }

            float size = resolution - 1;
            float rangeY = p.sunkenDepth + p.footHeight + p.peakHeight * 1.2f + 4f;
            System.Random random = new System.Random(seed);
            Vector2 offset = new Vector2(random.Next(-10000, 10000), random.Next(-10000, 10000));

            TerrainData data = new TerrainData { name = "Moor Mountains", heightmapResolution = resolution };
            data.size = new Vector3(size, rangeY, size);

            float[,] heights = new float[resolution, resolution];
            float originX = -size * 0.5f;
            for (int j = 0; j < resolution; j++)
            {
                for (int i = 0; i < resolution; i++)
                {
                    float h = HeightAt(originX + i, originX + j, halfX, halfZ, p, offset);
                    heights[j, i] = (h + p.sunkenDepth) / rangeY;
                }
            }

            data.SetHeights(0, 0, heights);
            Paint(data, p, heights, rangeY, resolution);

            GameObject host = Terrain.CreateTerrainGameObject(data);
            host.name = "Mountains";
            host.transform.SetParent(parent, true);
            host.transform.position = centre + new Vector3(originX, -p.sunkenDepth, originX);

            Terrain terrain = host.GetComponent<Terrain>();
            if (p.terrainMaterial != null)
            {
                terrain.materialTemplate = p.terrainMaterial;
            }

            // Full accuracy so the join with the moor edge never sinks into a crease
            terrain.heightmapPixelError = 1f;
            terrain.basemapDistance = 400f;
            terrain.drawInstanced = true;

            // The navmesh only needs the moor itself
            host.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            return terrain;
        }

        // Grass low down then heath then rock on steep or high ground
        private static void Paint(TerrainData data, MountainProfile p, float[,] heights, float rangeY, int resolution)
        {
            TerrainLayer[] layers = { p.grass, p.heath, p.rock };
            if (layers[0] == null || layers[1] == null || layers[2] == null)
            {
                return;
            }

            data.terrainLayers = layers;
            int alphaSize = resolution - 1;
            data.alphamapResolution = alphaSize;
            float[,,] alphas = new float[alphaSize, alphaSize, 3];
            float rockSlope = Mathf.Tan(p.rockSlope * Mathf.Deg2Rad);

            for (int j = 0; j < alphaSize; j++)
            {
                for (int i = 0; i < alphaSize; i++)
                {
                    float h = heights[j, i] * rangeY - p.sunkenDepth;
                    float gx = (heights[j, i + 1] - heights[j, i]) * rangeY;
                    float gz = (heights[j + 1, i] - heights[j, i]) * rangeY;
                    float slope = Mathf.Sqrt(gx * gx + gz * gz);

                    float rock = Mathf.Max(Mathf.Clamp01((slope - rockSlope) / (rockSlope * 0.5f)), Mathf.Clamp01((h - p.peakHeight * 0.65f) / (p.peakHeight * 0.2f)));
                    float heath = (1f - rock) * Mathf.Clamp01((h - p.footHeight - 2f) / 10f);
                    float grass = Mathf.Max(0f, 1f - rock - heath);

                    alphas[j, i, 0] = grass;
                    alphas[j, i, 1] = heath;
                    alphas[j, i, 2] = rock;
                }
            }

            data.SetAlphamaps(0, 0, alphas);
        }

        private static float Fbm(float x, float z, int octaves)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float total = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Mathf.PerlinNoise(x, z) * amplitude;
                total += amplitude;
                x *= 2.03f;
                z *= 2.03f;
                amplitude *= 0.5f;
            }

            return sum / total;
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
