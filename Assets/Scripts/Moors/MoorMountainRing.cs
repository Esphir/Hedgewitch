// Sits on the baked mountain prefab and places it around a moor turned in 90 degree steps by turning the terrain data
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Moors
{
    [DisallowMultipleComponent]
    public class MoorMountainRing : MonoBehaviour
    {
        [Tooltip("Width and depth in metres of the moor this ring was baked around. The generator only uses the ring when its moor matches.")]
        [SerializeField] private Vector2 moorSize = new Vector2(200f, 200f);

        [Tooltip("Turn the mountains a random quarter turn each level so the same peaks are not always on the same side.")]
        [SerializeField] private bool turnEachLevel = true;

        public Vector2 MoorSize => moorSize;

        public bool TurnEachLevel => turnEachLevel;

        public Terrain Terrain => GetComponentInChildren<Terrain>(true);

#if UNITY_EDITOR
        public void EditorSetMoorSize(Vector2 size)
        {
            moorSize = size;
        }
#endif

        public bool Fits(float width, float depth)
        {
            return Mathf.Abs(moorSize.x - width) < 0.01f && Mathf.Abs(moorSize.y - depth) < 0.01f;
        }

        // Places a copy centred on the moor and returns the turned data copy when one was made so the caller can free it
        public MoorMountainRing Place(Transform parent, Vector3 centre, int quarterTurns, out TerrainData turnedCopy)
        {
            MoorMountainRing ring = Instantiate(this, parent);
            ring.name = name;
            ring.transform.SetPositionAndRotation(centre, Quaternion.identity);
            turnedCopy = null;

            // A long thin moor only lines up again after a half turn
            quarterTurns = ((quarterTurns % 4) + 4) % 4;
            if (Mathf.Abs(moorSize.x - moorSize.y) > 0.01f)
            {
                quarterTurns &= 2;
            }

            Terrain terrain = ring.Terrain;
            if (quarterTurns == 0 || terrain == null || terrain.terrainData == null)
            {
                return ring;
            }

            // Unity terrain cannot rotate so a turned copy of its data is used instead and the prefab's data is never touched
            turnedCopy = Instantiate(terrain.terrainData);
            turnedCopy.name = terrain.terrainData.name + " Turned";
            for (int t = 0; t < quarterTurns; t++)
            {
                TurnOnce(turnedCopy);
            }

            terrain.terrainData = turnedCopy;
            TerrainCollider collider = terrain.GetComponent<TerrainCollider>();
            if (collider != null)
            {
                collider.terrainData = turnedCopy;
            }

            return ring;
        }

        // Turns every map in the data a quarter turn about its centre
        private static void TurnOnce(TerrainData data)
        {
            int size = data.heightmapResolution;
            data.SetHeights(0, 0, Turn(data.GetHeights(0, 0, size, size)));

            if (data.alphamapLayers > 0)
            {
                int alphaSize = data.alphamapResolution;
                float[,,] alphas = data.GetAlphamaps(0, 0, alphaSize, alphaSize);
                float[,,] turned = new float[alphaSize, alphaSize, data.alphamapLayers];
                for (int z = 0; z < alphaSize; z++)
                {
                    for (int x = 0; x < alphaSize; x++)
                    {
                        for (int l = 0; l < data.alphamapLayers; l++)
                        {
                            turned[z, x, l] = alphas[alphaSize - 1 - x, z, l];
                        }
                    }
                }

                data.SetAlphamaps(0, 0, turned);
            }

            int holes = data.holesResolution;
            data.SetHoles(0, 0, Turn(data.GetHoles(0, 0, holes, holes)));

            int detail = data.detailResolution;
            for (int l = 0; l < data.detailPrototypes.Length; l++)
            {
                data.SetDetailLayer(0, 0, l, Turn(data.GetDetailLayer(0, 0, detail, detail, l)));
            }

            List<TreeInstance> trees = new List<TreeInstance>(data.treeInstances);
            for (int i = 0; i < trees.Count; i++)
            {
                TreeInstance tree = trees[i];
                tree.position = new Vector3(1f - tree.position.z, tree.position.y, tree.position.x);
                tree.rotation -= Mathf.PI * 0.5f;
                trees[i] = tree;
            }

            data.SetTreeInstances(trees.ToArray(), false);
        }

        // Maps are indexed z then x and a point at x z moves to minus z x around the centre
        private static T[,] Turn<T>(T[,] map)
        {
            int n = map.GetLength(0);
            T[,] turned = new T[n, n];
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    turned[z, x] = map[n - 1 - x, z];
                }
            }

            return turned;
        }
    }
}
