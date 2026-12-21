// Teaches the dash and each enemy's attack on the open moor, freezing on each lesson to read it, then opens one path through the mist to the rooms with an arrow to it
using System.Collections;
using System.Collections.Generic;
using Hedgewitch.Combat;
using Hedgewitch.Moors;
using UnityEngine;
using UnityEngine.AI;

namespace Hedgewitch.Run
{
    [DisallowMultipleComponent]
    public class MoorTutorial : MonoBehaviour
    {
        public enum Step
        {
            Dash,
            Wolf,
            Clerk,
            Together,
            Leave,
            Gone
        }

        [SerializeField] private GameObject wolfPrefab;
        [SerializeField] private GameObject clerkPrefab;

        [Tooltip("Scene the path through the mist leads to.")]
        [SerializeField] private string roomsScene = "MoorRooms";

        [Min(1)] [SerializeField] private int dashesNeeded = 2;

        [Tooltip("How far from the witch each lesson's enemies turn up.")]
        [SerializeField] private Vector2 spawnDistance = new Vector2(7f, 10f);

        [Tooltip("Wolves and Clerks in the last fight.")]
        [Min(0)] [SerializeField] private int finalWolves = 2;

        [Min(0)] [SerializeField] private int finalClerks = 1;

        [SerializeField] private float pathWidth = 7f;
        [SerializeField] private Color pathColour = new Color(0.75f, 0.85f, 1f);

        [Tooltip("Seconds before the first lesson so the fade from the cottage can finish.")]
        [Min(0f)] [SerializeField] private float startDelay = 1f;

        private readonly List<Health> enemies = new List<Health>();
        private TutorialPrompt prompt;
        private Transform player;
        private PlayerDash dash;
        private MoorMistBorder border;
        private MistPath path;
        private GuideArrow arrow;
        private int dashes;

        public Step Current { get; private set; } = Step.Dash;

        public TutorialPrompt Prompt => prompt;

        public MistPath Path => path;

        public GuideArrow Arrow => arrow;

        public IReadOnlyList<Health> Enemies => enemies;

        private void Awake()
        {
            prompt = TutorialPrompt.Create();

            // The tutorial runs this moor instead of the waves
            foreach (WaveDirector director in FindObjectsByType<WaveDirector>())
            {
                director.enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (prompt != null)
            {
                Destroy(prompt.gameObject);
            }

            if (dash != null)
            {
                dash.Started -= HandleDash;
            }
        }

        private IEnumerator Start()
        {
            GameObject found = GameObject.FindWithTag("Player");
            player = found != null ? found.transform : null;
            dash = found != null ? found.GetComponent<PlayerDash>() : null;
            if (dash != null)
            {
                dash.Started += HandleDash;
            }

            border = FindAnyObjectByType<MoorMistBorder>();
            yield return new WaitForSeconds(startDelay);

            Current = Step.Dash;
            dashes = 0;
            prompt.Show("Press Space to dash", "Press A to dash", $"Dash to get out of danger. You can dash through enemies  (0/{dashesNeeded})");
            yield return prompt.HoldUntilContinue();
            dashes = 0;
            while (dashes < dashesNeeded)
            {
                yield return null;
            }

            yield return Finish();

            Current = Step.Wolf;
            Spawn(wolfPrefab, 1);
            prompt.Show("A wolf! Watch for red", "When it flashes red and marks the ground, dash out of the way, then hit back");
            yield return prompt.HoldUntilContinue();
            yield return WaitForAllDown();
            yield return Finish();

            Current = Step.Clerk;
            Spawn(clerkPrefab, 1);
            prompt.Show("A Clerk spits acid from far away", "Get close to hit it. Stay out of the green puddles");
            yield return prompt.HoldUntilContinue();
            yield return WaitForAllDown();
            yield return Finish();

            Current = Step.Together;
            Spawn(wolfPrefab, finalWolves);
            Spawn(clerkPrefab, finalClerks);
            prompt.Show("Now all at once", "Hit an enemy 3 times in a row and its next attack glows orange. You can't stop it, so dash away");
            yield return prompt.HoldUntilContinue();
            yield return WaitForAllDown();
            yield return Finish();

            Current = Step.Leave;
            OpenPath();
            prompt.Show("The way is open", "Follow the arrow to the lantern and walk into the mist");
        }

        private IEnumerator Finish()
        {
            prompt.Done();
            yield return new WaitForSeconds(prompt.DoneTime);
        }

        private IEnumerator WaitForAllDown()
        {
            while (AnyAlive())
            {
                yield return null;
            }
        }

        private bool AnyAlive()
        {
            foreach (Health enemy in enemies)
            {
                if (enemy != null && enemy.IsAlive)
                {
                    return true;
                }
            }

            return false;
        }

        private void HandleDash(PlayerDash started, DashStyle style)
        {
            if (Current == Step.Dash)
            {
                dashes++;
                prompt.Show("Press Space to dash", "Press A to dash", $"Dash to get out of danger. You can dash through enemies  ({Mathf.Min(dashes, dashesNeeded)}/{dashesNeeded})");
            }
        }

        private void Spawn(GameObject prefab, int count)
        {
            if (prefab == null || player == null)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 spot = SpawnSpot(i, count);
                CapsuleCollider capsule = prefab.GetComponent<CapsuleCollider>();
                spot.y += capsule != null ? capsule.height * 0.5f * prefab.transform.localScale.y : 1f;
                Vector3 facing = player.position - spot;
                facing.y = 0f;
                GameObject enemy = Instantiate(prefab, spot, facing.sqrMagnitude > 0.01f ? Quaternion.LookRotation(facing) : Quaternion.identity);
                enemy.name = $"{prefab.name} (Tutorial)";

                // Kept under the tutorial so they go with this scene
                enemy.transform.SetParent(transform, true);
                GroundEnemyAgent agent = enemy.GetComponent<GroundEnemyAgent>();
                if (agent != null)
                {
                    agent.Provoke(player);
                }

                Health health = enemy.GetComponent<Health>();
                if (health != null)
                {
                    enemies.Add(health);
                }
            }
        }

        // Spread round the side of the witch facing the middle of the moor, inside the mist
        private Vector3 SpawnSpot(int index, int count)
        {
            Vector3 centre = border != null ? border.Centre : Vector3.zero;
            Vector3 toward = centre - player.position;
            toward.y = 0f;
            if (toward.sqrMagnitude < 1f)
            {
                toward = player.forward;
            }

            float spread = count > 1 ? Mathf.Lerp(-50f, 50f, index / (float)(count - 1)) : 0f;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float angle = spread + (attempt == 0 ? 0f : Random.Range(-70f, 70f));
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * toward.normalized;
                Vector3 spot = player.position + direction * Random.Range(spawnDistance.x, spawnDistance.y);
                if (border != null && !border.Contains(spot, 2f))
                {
                    continue;
                }

                if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }

            return NavMesh.SamplePosition(player.position + toward.normalized * spawnDistance.x, out NavMeshHit near, 6f, NavMesh.AllAreas)
                ? near.position
                : player.position + toward.normalized * spawnDistance.x;
        }

        // One lit path on the far side of the moor from the cottage
        private void OpenPath()
        {
            if (border == null || border.Slots.Count == 0)
            {
                Debug.LogWarning("[Tutorial] No mist border so there is no path to the rooms.", this);
                return;
            }

            MoorMistBorder.Slot slot = border.Opposite(border.Nearest(player.position));
            path = MistPath.Create(border, slot, pathWidth, 0, "Onward", pathColour);
            path.transform.SetParent(transform, true);
            path.Open();
            path.Chosen += HandlePathChosen;

            // The moor is big so an arrow at her feet points the way until the lantern is in view
            arrow = GuideArrow.Create(player, path.transform.position);
            arrow.transform.SetParent(transform, true);
        }

        private void HandlePathChosen(MistPath chosen)
        {
            if (Current != Step.Leave)
            {
                return;
            }

            Current = Step.Gone;
            prompt.Hide();
            if (arrow != null)
            {
                arrow.gameObject.SetActive(false);
            }

            MoorRun.Reset();
            SceneTravel.Go(roomsScene, border != null ? border.MistColor : Color.white);
        }
    }
}
