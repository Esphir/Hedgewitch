// Deep water or a drop that blocks walking for everyone, the witch can only cross it with a dash
using UnityEngine;

namespace Hedgewitch.Combat
{
    // Goes on the solid blocker over the gap, the dash lets the witch pass through it
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public class DashGap : MonoBehaviour
    {
        // Hook for a splash when a dash falls short and she is pushed back out
        public static event System.Action<DashGap, GameObject> FellShort;

        internal void ReportFellShort(GameObject who)
        {
            FellShort?.Invoke(this, who);
        }
    }
}
