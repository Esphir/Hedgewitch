using UnityEngine;
using UnityEngine.UI;

namespace RitualGridSystem
{
    // A compact 3D test scene. The setup menu saves a scene containing this bootstrap.
    // It is optional: the same saved build can be consumed by your team's combat scene.
    public sealed class RitualDemoArena : MonoBehaviour
    {
        public RitualDemoSettings settings;
        private Transform player;
        private Camera view;
        private readonly Vector3 cameraOffset = new Vector3(0f, 17f, -11f);

        private void Start()
        {
            if (settings == null)
            {
                Debug.LogError("Assign the generated RitualDemoSettings asset to the arena.", this);
                return;
            }
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Box("Floor", new Vector3(0f, -0.25f, 0f), new Vector3(40f, 0.5f, 32f), settings.floorMaterial);
            Box("North wall", new Vector3(0f, 1f, 16f), new Vector3(40f, 2f, 0.5f), settings.wallMaterial);
            Box("South wall", new Vector3(0f, 1f, -16f), new Vector3(40f, 2f, 0.5f), settings.wallMaterial);
            Box("East wall", new Vector3(20f, 1f, 0f), new Vector3(0.5f, 2f, 32f), settings.wallMaterial);
            Box("West wall", new Vector3(-20f, 1f, 0f), new Vector3(0.5f, 2f, 32f), settings.wallMaterial);

            // Floor stripes make changes in movement speed easy to see.
            for (int z = -14; z <= 14; z += 2)
            {
                GameObject stripe = Box("Distance stripe", new Vector3(0f, 0.015f, z),
                    new Vector3(39f, 0.015f, 0.035f), settings.wallMaterial);
                Destroy(stripe.GetComponent<Collider>());
            }

            var actor = new GameObject("Demo Player");
            actor.transform.position = new Vector3(0f, 0.05f, -9f);
            var controller = actor.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.35f;
            controller.center = Vector3.up;
            var mover = actor.AddComponent<RitualDemoArenaPlayer>();
            var movementLink = actor.AddComponent<RitualDemoMovementLink>();
            movementLink.movementScript = mover;
            movementLink.speedMemberName = "moveSpeed";

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Player visual";
            visual.transform.SetParent(actor.transform, false);
            visual.transform.localPosition = Vector3.up;
            visual.transform.localScale = new Vector3(0.65f, 1f, 0.65f);
            visual.GetComponent<Renderer>().sharedMaterial = settings.playerMaterial;
            Destroy(visual.GetComponent<Collider>());

            var muzzle = new GameObject("Fire Point").transform;
            muzzle.SetParent(actor.transform, false);
            muzzle.localPosition = new Vector3(0f, 1.2f, 0.95f);
            var receiver = actor.AddComponent<RitualDemoCombatReceiver>();
            receiver.settings = settings;
            // Awake has already run when AddComponent returns; update the weapon too.
            receiver.firePoint = muzzle;
            receiver.Weapon.firePoint = muzzle;
            player = actor.transform;

            var cameraRoot = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraRoot.tag = "MainCamera";
            view = cameraRoot.GetComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 11f;
            view.nearClipPlane = 0.1f;
            view.farClipPlane = 100f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.035f, 0.045f, 0.065f);
            UpdateCamera(true);

            for (int x = -12; x <= 12; x += 6)
                CreateTarget(new Vector3(x, 1f, 6f));
            CreateTarget(new Vector3(-5f, 1f, 12f));
            CreateTarget(new Vector3(5f, 1f, 12f));

            Canvas canvas = RitualDemoUI.CreateCanvas("Arena instructions");
            Text instruction = RitualDemoUI.CreateText(canvas.transform, "Controls",
                "WASD / arrows: move     Mouse: aim     Hold LMB: cast\n" +
                "Targets show damage and reset automatically. Try Damage, Haste and Boots items.",
                Vector2.zero, new Vector2(1100f, 70f), 22);
            RitualDemoUI.Place(instruction.gameObject, canvas.transform, new Vector2(0.5f, 0f),
                new Vector2(120f, 20f), new Vector2(1100f, 70f));
            instruction.alignment = TextAnchor.MiddleCenter;
        }

        private void LateUpdate() { UpdateCamera(false); }

        private void UpdateCamera(bool instant)
        {
            if (player == null || view == null) return;
            Vector3 desired = player.position + cameraOffset;
            view.transform.position = instant ? desired :
                Vector3.Lerp(view.transform.position, desired, 8f * Time.deltaTime);
            view.transform.LookAt(player.position + Vector3.up * 0.7f);
        }

        private GameObject Box(string label, Vector3 position, Vector3 scale, Material material)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = label;
            obj.transform.position = position;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            return obj;
        }

        private void CreateTarget(Vector3 position)
        {
            var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            target.name = "Damage target";
            target.transform.position = position;
            target.GetComponent<Renderer>().sharedMaterial = settings.targetMaterial;
            var behaviour = target.AddComponent<RitualDemoTarget>();
            var labelRoot = new GameObject("Health label");
            labelRoot.transform.SetParent(target.transform, false);
            labelRoot.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            TextMesh text = labelRoot.AddComponent<TextMesh>();
            text.font = RitualDemoUI.DefaultFont;
            text.fontSize = 64;
            text.characterSize = 0.035f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            behaviour.label = text;
        }
    }
}
