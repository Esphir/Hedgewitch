using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RitualGridSystem
{
    // Put this in the GRID scene. The Continue button calls ContinueToCombat.
    public sealed class RitualDemoGridBridge : MonoBehaviour
    {
        public RitualGridManager manager;
        public RitualDemoSettings settings;
        [Tooltip("Optional. Leave empty to keep your current equipment bindings.")]
        public RitualEquipment[] demoEquipment = new RitualEquipment[0];
        [Tooltip("Leave empty to use the scene in Demo Settings.")]
        public string combatSceneOverride;
        public Text resultsText;
        public Text messageText;
        public Button continueButton;
        private float nextReadoutTime;
        private bool loading;

        private IEnumerator Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (manager == null) manager = FindFirstObjectByType<RitualGridManager>();
            if (continueButton != null) continueButton.onClick.AddListener(ContinueToCombat);

            // Wait for the existing manager's Awake/Start grid setup.
            yield return null;
            if (manager == null)
            {
                ShowMessage("Assign the working RitualGridManager.");
                yield break;
            }

            if (demoEquipment != null && demoEquipment.Length > 0)
            {
                manager.SetEquipmentChangesAllowed(true);
                for (int row = 0; row < demoEquipment.Length; row++)
                {
                    if (demoEquipment[row] == null) continue;
                    RitualEquipment previous = null;
                    if (manager.CurrentInvestment != null && row < manager.CurrentInvestment.rows.Length)
                        previous = manager.CurrentInvestment.rows[row].equipment;
                    if (!manager.TryEquipRow(row, demoEquipment[row]))
                        Debug.LogWarning("Demo equipment could not bind to row " + row, this);
                    else if (previous != null && previous != demoEquipment[row])
                        manager.RemoveCarriedEquipment(previous);
                }
            }
            manager.SelectRangedWeapon();
            manager.RefreshResults();
            ShowMessage("Drag unlimited copies into the grid. Drop the item before continuing.");
            RefreshReadout();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextReadoutTime) return;
            nextReadoutTime = Time.unscaledTime + 0.2f;
            RefreshReadout();
        }

        private void RefreshReadout()
        {
            if (resultsText == null || manager == null || manager.CurrentResult == null ||
                manager.CurrentResult.Rows == null) return;
            var rows = manager.CurrentResult.Rows;
            string text = "CURRENT BUILD\n\n";
            for (int i = 0; i < Mathf.Min(2, rows.Length); i++)
                text += RitualDemoBuildData.DescribeRow(rows[i].compilation,
                    i == 0 ? "Broom row (key 1 in combat)" : "Ranged row (key 2 in combat)") + "\n";
            text += "Movement: " + RitualDemoBuildData.CalculateMovement(manager, settings)
                .ToString("0.0") + "x\n\n";
            text += "Fill a weapon row for its completion bonus.\n" +
                "Gloves row supports the weapons; it does not fire its own spells.\n" +
                "Column abilities are not used in this demo.";
            resultsText.text = text;
        }

        public void ContinueToCombat()
        {
            if (loading) return;
            string scene = combatSceneOverride;
            if (string.IsNullOrWhiteSpace(scene) && settings != null) scene = settings.combatScenePath;
            scene = RitualDemoSceneLink.CleanScenePath(scene);
            if (string.IsNullOrWhiteSpace(scene) || !Application.CanStreamedLevelBeLoaded(scene))
            {
                ShowMessage("Add the combat scene to the active Build Profile scene list, then try again.");
                return;
            }

            if (!RitualDemoBuildData.Capture(manager, settings, out string message))
            {
                ShowMessage(message);
                return;
            }
            loading = true;
            if (continueButton != null) continueButton.interactable = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene);
        }

        private void ShowMessage(string message)
        {
            if (messageText != null) messageText.text = message;
            else Debug.Log(message, this);
        }
    }
}
