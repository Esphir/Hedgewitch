// The chunk prefabs a moor can be built from with how often each turns up
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Moors
{
    [CreateAssetMenu(menuName = "Hedgewitch/Moors/Chunk Database", fileName = "MoorChunkDatabase")]
    public class ChunkDatabase : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public MoorChunk prefab;

            [Tooltip("Relative chance of being picked against other chunks of the same role.")]
            [Min(0f)] public float weight = 1f;

            [Tooltip("Most copies in one moor. 0 means no limit.")]
            [Min(0)] public int maxPerLevel;
        }

        [SerializeField] private List<Entry> chunks = new List<Entry>();

        public IReadOnlyList<Entry> Chunks => chunks;

        public void Query(ChunkRole role, List<Entry> results)
        {
            results.Clear();
            foreach (Entry entry in chunks)
            {
                if (entry != null && entry.prefab != null && entry.weight > 0f && entry.prefab.Role == role)
                {
                    results.Add(entry);
                }
            }
        }

        public bool HasAny(ChunkRole role)
        {
            foreach (Entry entry in chunks)
            {
                if (entry != null && entry.prefab != null && entry.weight > 0f && entry.prefab.Role == role)
                {
                    return true;
                }
            }

            return false;
        }

#if UNITY_EDITOR
        public void EditorSetChunks(IEnumerable<Entry> entries)
        {
            chunks = new List<Entry>(entries);
        }
#endif
    }
}
