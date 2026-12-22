using UnityEngine;

namespace RitualGridSystem
{
    public abstract class ActiveAbilityAction : MonoBehaviour
    {
        public abstract bool TryUse(AbilitySettings settings);
    }
}
