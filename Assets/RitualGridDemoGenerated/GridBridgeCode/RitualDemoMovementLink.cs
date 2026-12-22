using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

namespace RitualGridSystem
{
    // Optional adapter for the team's EXISTING movement script.
    // It changes one float; it never adds a second movement controller.
    public sealed class RitualDemoMovementLink : MonoBehaviour
    {
        public MonoBehaviour movementScript;
        [Tooltip("Exact float field/property name in your controller, for example moveSpeed.")]
        public string speedMemberName = "moveSpeed";
        [Tooltip("Alternative: connect a public method that accepts the multiplier.")]
        public UnityEvent<float> onMultiplierReady = new UnityEvent<float>();
        private bool applied;

        private IEnumerator Start()
        {
            // Let the team's controller finish setting its starting speed first.
            yield return null;
            ApplySavedSpeed();
        }

        public void ApplySavedSpeed()
        {
            if (applied || !RitualDemoBuildData.HasBuild) return;
            applied = true;
            float multiplier = RitualDemoBuildData.MovementMultiplier;
            onMultiplierReady.Invoke(multiplier);
            if (movementScript == null) return;

            // Reflection is confined to this small optional adapter so that your
            // teammate does not have to change their controller under the deadline.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var type = movementScript.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(speedMemberName, flags | BindingFlags.DeclaredOnly);
                if (field != null && field.FieldType == typeof(float) && !field.IsInitOnly)
                {
                    float baseSpeed = (float)field.GetValue(movementScript);
                    field.SetValue(movementScript, baseSpeed * multiplier);
                    return;
                }
                type = type.BaseType;
            }
            PropertyInfo property = movementScript.GetType().GetProperty(speedMemberName, flags);
            if (property != null && property.PropertyType == typeof(float) &&
                property.CanRead && property.CanWrite)
            {
                float baseSpeed = (float)property.GetValue(movementScript, null);
                property.SetValue(movementScript, baseSpeed * multiplier, null);
                return;
            }
            Debug.LogWarning("Movement bonus was not applied: '" + speedMemberName +
                "' is not a writable float on " + movementScript.GetType().Name +
                ". Assign the correct member name or use On Multiplier Ready.", this);
        }
    }
}
