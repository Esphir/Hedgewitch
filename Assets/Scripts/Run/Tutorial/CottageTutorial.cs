// Steps through the cottage lessons, moving, taking the broom and the three broom attacks, then out the door to the moor
using System.Collections;
using Hedgewitch.Combat;
using UnityEngine;

namespace Hedgewitch.Run
{
    [DisallowMultipleComponent]
    public class CottageTutorial : MonoBehaviour
    {
        public enum Step
        {
            Move,
            TakeBroom,
            Sweep,
            Stab,
            Spin,
            Leave,
            Gone
        }

        [SerializeField] private BroomPickup broom;
        [SerializeField] private PracticeSack sack;
        [SerializeField] private CottageDoor door;

        [Tooltip("Glow at the door that lights once she may leave.")]
        [SerializeField] private Light doorGlow;

        [Tooltip("Scene the door leads to.")]
        [SerializeField] private string moorScene = "MoorTest";

        [SerializeField] private Color fadeColour = new Color(0.03f, 0.04f, 0.07f);

        [Tooltip("Metres she walks before the move lesson counts.")]
        [Min(0f)] [SerializeField] private float moveDistance = 3f;

        [Tooltip("Sweeps that must land on the sack.")]
        [Min(1)] [SerializeField] private int sweepsNeeded = 3;

        [Tooltip("Seconds after a swing starts that a hit on the sack still counts for it.")]
        [Min(0.1f)] [SerializeField] private float hitWindow = 0.8f;

        private TutorialPrompt prompt;
        private WeaponInventory inventory;
        private BroomWeapon broomWeapon;
        private string lastMove = "";
        private float lastMoveTime = -10f;
        private int sweeps;
        private bool stabbed;
        private bool spun;

        public Step Current { get; private set; } = Step.Move;

        public TutorialPrompt Prompt => prompt;

        private void Awake()
        {
            prompt = TutorialPrompt.Create();
            GameObject player = GameObject.FindWithTag("Player");
            inventory = player != null ? player.GetComponent<WeaponInventory>() : null;
            if (inventory != null)
            {
                // The broom waits by the hearth so it is not in hand yet
                broomWeapon = inventory.GetWeapon<BroomWeapon>();
                inventory.Lock(broomWeapon);
            }

            if (doorGlow != null)
            {
                doorGlow.enabled = false;
            }
        }

        private void OnEnable()
        {
            if (broomWeapon != null)
            {
                broomWeapon.SwingStarted += HandleSwing;
            }

            if (sack != null)
            {
                sack.Hit += HandleSackHit;
            }

            if (door != null)
            {
                door.Reached += HandleDoor;
            }
        }

        private void OnDisable()
        {
            if (broomWeapon != null)
            {
                broomWeapon.SwingStarted -= HandleSwing;
            }

            if (sack != null)
            {
                sack.Hit -= HandleSackHit;
            }

            if (door != null)
            {
                door.Reached -= HandleDoor;
            }
        }

        private void OnDestroy()
        {
            if (prompt != null)
            {
                Destroy(prompt.gameObject);
            }
        }

        private void Start()
        {
            if (inventory != null && inventory.Current == null)
            {
                inventory.Equip(WeaponSlot.Utility);
            }

            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            Transform player = inventory != null ? inventory.transform : null;

            Current = Step.Move;
            prompt.Show("Move with W A S D", "Move with the left stick", "Your broom leans by the hearth");
            Vector3 last = player != null ? player.position : Vector3.zero;
            float walked = 0f;
            while (walked < moveDistance)
            {
                yield return null;
                if (player != null)
                {
                    Vector3 now = player.position;
                    walked += Vector3.Distance(new Vector3(now.x, 0f, now.z), new Vector3(last.x, 0f, last.z));
                    last = now;
                }
            }

            yield return Finish();

            Current = Step.TakeBroom;
            prompt.Show("Pick up your broom by the hearth", "Walk to the glowing broom to take it");
            while (broom != null && !broom.IsTaken)
            {
                yield return null;
            }

            yield return Finish();

            Current = Step.Sweep;
            prompt.Show("Left click to sweep the sack", "Press X to sweep the sack", $"Keep pressing to chain sweeps  (0/{sweepsNeeded})");
            while (sweeps < sweepsNeeded)
            {
                yield return null;
            }

            yield return Finish();

            Current = Step.Stab;
            prompt.Show("Right click to stab", "Press LT to stab", "A stab reaches further than a sweep");
            while (!stabbed)
            {
                yield return null;
            }

            yield return Finish();

            Current = Step.Spin;
            prompt.Show("Hold left click to spin", "Press Y to spin", "A spin hits everything around you");
            while (!spun)
            {
                yield return null;
            }

            yield return Finish();

            Current = Step.Leave;
            prompt.Show("Head out the door onto the moor", "Something is stirring out there");
            if (door != null)
            {
                door.IsOpen = true;
            }

            if (doorGlow != null)
            {
                doorGlow.enabled = true;
            }
        }

        private IEnumerator Finish()
        {
            prompt.Done();
            yield return new WaitForSeconds(prompt.DoneTime);
        }

        private void HandleSwing(BroomWeapon weapon, MeleeAttackStep step)
        {
            lastMove = step != null ? step.name : "";
            lastMoveTime = Time.time;
        }

        private void HandleSackHit(PracticeSack hitSack, DamageInfo info)
        {
            if (Time.time - lastMoveTime > hitWindow)
            {
                return;
            }

            switch (Current)
            {
                case Step.Sweep when lastMove != "Stab" && lastMove != "Spin":
                    sweeps++;
                    prompt.Show("Left click to sweep the sack", "Press X to sweep the sack", $"Keep pressing to chain sweeps  ({Mathf.Min(sweeps, sweepsNeeded)}/{sweepsNeeded})");
                    lastMoveTime = -10f;
                    break;
                case Step.Stab when lastMove == "Stab":
                    stabbed = true;
                    break;
                case Step.Spin when lastMove == "Spin":
                    spun = true;
                    break;
            }
        }

        private void HandleDoor(CottageDoor reached)
        {
            if (Current != Step.Leave)
            {
                return;
            }

            Current = Step.Gone;
            prompt.Hide();
            SceneTravel.Go(moorScene, fadeColour);
        }
    }
}
