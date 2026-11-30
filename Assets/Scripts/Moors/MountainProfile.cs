// How the terrain mountains around the moor look and how high they climb
using UnityEngine;

namespace Hedgewitch.Moors
{
    [CreateAssetMenu(menuName = "Hedgewitch/Moors/Mountain Profile", fileName = "MoorMountains")]
    public class MountainProfile : ScriptableObject
    {
        [Header("Shape")]
        [Tooltip("Least distance in metres the terrain reaches past the moor on every side.")]
        [Min(10f)] public float margin = 100f;

        [Tooltip("Height of the tallest peaks in metres.")]
        [Min(1f)] public float peakHeight = 70f;

        [Tooltip("Metres of gentle grassy rise right outside the moor before the climb starts.")]
        [Min(0f)] public float footWidth = 8f;

        [Tooltip("Height reached at the end of the gentle rise.")]
        [Min(0f)] public float footHeight = 2.5f;

        [Tooltip("Metres over which the mountains climb from the foot to full height.")]
        [Min(1f)] public float riseDistance = 70f;

        [Tooltip("Size of the big shapes. Smaller means broader mountains.")]
        [Min(0.0001f)] public float noiseScale = 0.012f;

        [Tooltip("Size of the sharp ridgelines.")]
        [Min(0.0001f)] public float ridgeScale = 0.03f;

        [Tooltip("How far below the moor the terrain sits under the chunks so it never shows through hollows.")]
        [Min(0.5f)] public float sunkenDepth = 6f;

        [Header("Look")]
        public Material terrainMaterial;
        public TerrainLayer grass;
        public TerrainLayer heath;
        public TerrainLayer rock;

        [Tooltip("Slope in degrees where bare rock takes over.")]
        [Range(5f, 80f)] public float rockSlope = 30f;

        [Header("Boundary")]
        [Tooltip("Height of the invisible walls that keep the player on the moor.")]
        [Min(1f)] public float wallHeight = 30f;
    }
}
