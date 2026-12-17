// Carries a run from one moor to the next by counting moors and remembering the reward picked on the way out
using System;
using Hedgewitch.Moors;
using UnityEngine;

namespace Hedgewitch.Run
{
    public static class MoorRun
    {
        // 1 on the first moor of a run
        public static int MoorNumber { get; private set; } = 1;

        // Reward kind picked on the last path or -1 on the first moor
        public static int PendingReward { get; private set; } = -1;

        public static event Action<int> Advanced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Reset();
            Advanced = null;
        }

        public static void Reset()
        {
            MoorNumber = 1;
            PendingReward = -1;
            MoorGenerator.LaterMoor = false;
        }

        // Counts the next moor, which leaves out the first moor pieces such as the cottage
        public static void Advance(int reward)
        {
            MoorNumber++;
            PendingReward = reward;
            MoorGenerator.LaterMoor = true;
            Advanced?.Invoke(MoorNumber);
        }
    }
}
