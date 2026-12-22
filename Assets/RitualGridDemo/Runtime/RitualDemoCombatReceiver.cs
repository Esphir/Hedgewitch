using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RitualGridSystem
{
    // Add to the existing combat player. Keep its CharacterController/movement script.
    public sealed class RitualDemoCombatReceiver : MonoBehaviour
    {
        public RitualDemoSettings settings;
        public Transform firePoint;
        [Tooltip("Turn off if your own input calls FireSequence and weapon selection.")]
        public bool readDemoFireInput = true;
        public bool showDemoHUD = true;
        public string gridSceneOverride;
        public RitualDemoWeapon Weapon { get; private set; }
        private Text readout;
        private float nextReadoutTime;

        private void Awake()
        {
            Weapon = GetComponent<RitualDemoWeapon>();
            if (Weapon == null) Weapon = gameObject.AddComponent<RitualDemoWeapon>();
            if (firePoint == null)
            {
                firePoint = new GameObject("Demo Fire Point - assign real muzzle if available").transform;
                firePoint.SetParent(transform, false);
                firePoint.localPosition = new Vector3(0f, 1.2f, 1f);
            }
            Weapon.firePoint = firePoint;
            Weapon.ownerRoot = transform;
            Weapon.mana = GetComponent<ManaPool>();
            if (Weapon.mana == null) Weapon.mana = gameObject.AddComponent<ManaPool>();
        }

        private void Start()
        {
            Time.timeScale = 1f;
            if (showDemoHUD) BuildHUD();
        }

        private void Update()
        {
            if (readDemoFireInput && Time.timeScale > 0f)
            {
                if (RitualDemoInput.SelectFirst()) SelectBroom();
                if (RitualDemoInput.SelectSecond()) SelectRanged();
                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUI && RitualDemoInput.FireHeld()) FireSequence();
            }
            if (readout == null || Time.unscaledTime < nextReadoutTime) return;
            nextReadoutTime = Time.unscaledTime + 0.15f;
            if (!RitualDemoBuildData.HasBuild)
            {
                readout.text = "No grid build captured.\nUse New grid, place spells, then Continue.\n" +
                    "Pressing Play directly in combat does not create a build.";
                return;
            }
            string text = "LMB: cast sequence    1: broom row    2: ranged row\n" +
                "Movement bonus: " + RitualDemoBuildData.MovementMultiplier.ToString("0.0") + "x\n";
            if (Weapon.TryGetRow(out RowCompilation row))
                text += RitualDemoBuildData.DescribeRow(row,
                    Weapon.RowIndex == 0 ? "Broom row" : "Ranged row");
            if (Weapon.mana != null)
                text += "Mana: " + Weapon.mana.Current.ToString("0") + "/" + Weapon.mana.Maximum.ToString("0") + "\n";
            readout.text = text + Weapon.Status;
        }

        private void BuildHUD()
        {
            RitualDemoUI.EnsureEventSystem();
            Canvas canvas = RitualDemoUI.CreateCanvas("Ritual Demo Combat HUD");
            Image panel = RitualDemoUI.CreatePanel(canvas.transform, "Build readout", new Vector2(0f, 1f),
                new Vector2(16f, -16f), new Vector2(540f, 400f), new Color(0.03f, 0.05f, 0.08f, 0.88f));
            panel.raycastTarget = false;
            readout = RitualDemoUI.CreateText(panel.transform, "Saved build", "Loading saved build...",
                new Vector2(18f, -18f), new Vector2(504f, 364f), 20);
            Button button = RitualDemoUI.CreateButton(canvas.transform, "New grid", "New grid (clears layout)",
                Vector2.zero, new Vector2(16f, 16f), new Vector2(330f, 58f));
            button.onClick.AddListener(ReturnToGrid);
        }

        public void FireSequence() { if (Weapon != null) Weapon.FireSequence(); }
        public void SelectBroom() { if (Weapon != null) Weapon.SelectRow(0); }
        public void SelectRanged() { if (Weapon != null) Weapon.SelectRow(1); }

        public void ReturnToGrid()
        {
            string path = string.IsNullOrWhiteSpace(gridSceneOverride) ?
                (settings == null ? "RitualDemo_Grid" : settings.gridScenePath) : gridSceneOverride;
            path = RitualDemoSceneLink.CleanScenePath(path);
            if (!Application.CanStreamedLevelBeLoaded(path))
            {
                Debug.LogError("Add the grid scene to the active Build Profile: " + path, this);
                return;
            }
            RitualDemoBuildData.Clear();
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(path);
        }
    }
}
