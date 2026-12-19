// Debug HUD for the belt reload and broom string, health bars come from a pooled canvas layer
using System.Text;
using Hedgewitch.Combat.UI;
using Hedgewitch.Vacuum;
using UnityEngine;

namespace Hedgewitch.Combat.Demo
{
    [DisallowMultipleComponent]
    public class CombatDebugHud : MonoBehaviour
    {
        [SerializeField] private WeaponInventory inventory;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private bool showControls = true;
        [SerializeField] private bool showHealthBars = true;
        [SerializeField] private Vector2 panelPosition = new Vector2(12f, 284f);
        [SerializeField] private int fontSize = 13;

        [Tooltip("Height above an object's pivot that its health bar floats at, in metres.")]
        [SerializeField] private float healthBarHeight = 1.4f;

        private readonly StringBuilder builder = new StringBuilder(256);
        private GUIStyle boxStyle;
        private GUIStyle labelStyle;

        private void Awake()
        {
            if (inventory == null)
            {
                inventory = FindAnyObjectByType<WeaponInventory>();
            }

            // Scenes set up before the canvas bars get them through here
            if (showHealthBars && FindAnyObjectByType<HealthBarLayer>() == null)
            {
                gameObject.AddComponent<HealthBarLayer>().Configure(worldCamera, healthBarHeight);
            }
        }

        private void OnGUI()
        {
            // The belt panel would draw over the pause menu
            if (MenuOverlay.IsOpen)
            {
                return;
            }

            EnsureStyles();

            if (inventory == null)
            {
                return;
            }

            builder.Clear();
            AppendBelt();
            AppendCurrentWeapon();

            if (showControls)
            {
                builder.AppendLine();
                builder.AppendLine("1 broom · 2 musket · 3 gloves (LB/RB cycle)");
                builder.AppendLine("Broom: LMB sweep · RMB stab · hold LMB to spin");
                builder.AppendLine("Musket: LMB fire");
            }

            GUILayout.BeginArea(new Rect(panelPosition.x, panelPosition.y, 400f, 170f), GUIContent.none, boxStyle);
            GUILayout.Label(builder.ToString(), labelStyle);
            GUILayout.EndArea();
        }

        private void AppendBelt()
        {
            for (int i = 0; i < inventory.Weapons.Count; i++)
            {
                Weapon weapon = inventory.Weapons[i];
                if (weapon == null)
                {
                    continue;
                }

                bool inHand = i == inventory.CurrentIndex;
                builder.Append(inHand ? "[" : " ");
                builder.Append(i + 1).Append(' ').Append(weapon.DisplayName);
                builder.Append(inHand ? "] " : "  ");
            }

            builder.AppendLine();
        }

        private void AppendCurrentWeapon()
        {
            Weapon current = inventory.Current;
            if (current == null)
            {
                builder.AppendLine("Empty-handed");
                return;
            }

            switch (current)
            {
                case BroomWeapon broom:
                {
                    MeleeAttackStep step = broom.CurrentStep;
                    MeleeAttackStep[] combo = broom.Moveset.GetCombo(broom.CurrentAttack);
                    int length = combo != null ? combo.Length : 0;
                    if (broom.SpinChargeProgress > 0f)
                    {
                        builder.Append("Charging spin ").Append(Mathf.RoundToInt(broom.SpinChargeProgress * 100f)).AppendLine("%");
                    }
                    else if (step != null)
                    {
                        builder.Append(broom.CurrentAttack).Append(' ');
                        builder.Append(broom.ComboIndex + 1).Append('/').Append(length).Append(": ").Append(step.name);
                        if (step.finisher)
                        {
                            builder.Append("  (finisher)");
                        }

                        builder.AppendLine();
                    }
                    else
                    {
                        builder.AppendLine(broom.ComboIndex >= 0
                            ? $"String open: {broom.ComboIndex + 1}/{length}"
                            : "Ready");
                    }

                    break;
                }

                case MusketWeapon musket:
                    builder.Append(musket.Mode).Append(": ");
                    if (musket.IsCharging)
                    {
                        builder.AppendLine($"Charging {Bar(musket.ChargeProgress)} {musket.ChargeProgress:P0}");
                        break;
                    }

                    builder.AppendLine(musket.IsLoaded
                        ? "Loaded"
                        : $"Reloading {Bar(musket.ReloadProgress)} {musket.ReloadProgress:P0}");
                    break;

                case GlovesItem gloves:
                    builder.AppendLine(gloves.HasAbility ? $"{gloves.Abilities.Count} ability" : "No ability yet");
                    break;

                case VacuumWeapon vacuum:
                    builder.AppendLine(vacuum.IsBusy ? "Sucking" : "Ready");
                    break;
            }
        }

        private static string Bar(float value01)
        {
            const int width = 12;
            int filled = Mathf.Clamp(Mathf.RoundToInt(value01 * width), 0, width);
            return "[" + new string('|', filled) + new string('.', width - filled) + "]";
        }

        private void EnsureStyles()
        {
            if (boxStyle == null)
            {
                boxStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8) };
            }

            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = fontSize, richText = false, wordWrap = false };
            }
        }
    }
}
