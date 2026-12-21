// Flat glowing arrow on the ground beside the witch that points to a target and fades out once she is close enough to see it
using UnityEngine;

namespace Hedgewitch.Run
{
    [DisallowMultipleComponent]
    public class GuideArrow : MonoBehaviour
    {
        [SerializeField] private Color colour = new Color(1f, 0.88f, 0.5f);

        [Tooltip("Metres from the witch's feet to the arrow.")]
        [Min(0f)] [SerializeField] private float offset = 2.2f;

        [Tooltip("Arrow length in metres.")]
        [Min(0.1f)] [SerializeField] private float size = 2f;

        [Tooltip("Hidden once she is this close to the target.")]
        [Min(0f)] [SerializeField] private float hideDistance = 9f;

        [Tooltip("Metres the arrow nudges forward and back to catch the eye.")]
        [Min(0f)] [SerializeField] private float nudge = 0.3f;

        [Min(0f)] [SerializeField] private float nudgeSpeed = 4f;

        private Transform follow;
        private Vector3 target;
        private Renderer body;
        private Material material;
        private float fade;

        public bool IsShowing => body != null && body.enabled;

        public Vector3 Target => target;

        public static GuideArrow Create(Transform follow, Vector3 target)
        {
            GuideArrow arrow = new GameObject("Guide Arrow").AddComponent<GuideArrow>();
            arrow.follow = follow;
            arrow.target = target;
            arrow.Build();
            arrow.Place();
            return arrow;
        }

        public void SetTarget(Vector3 point)
        {
            target = point;
        }

        private void OnDestroy()
        {
            if (material != null)
            {
                Destroy(material);
            }
        }

        private void LateUpdate()
        {
            Place();
        }

        private void Place()
        {
            if (follow == null || body == null)
            {
                return;
            }

            Vector3 to = target - follow.position;
            to.y = 0f;
            float distance = to.magnitude;

            // Fades in and out rather than popping
            float want = distance > hideDistance ? 1f : 0f;
            fade = Mathf.MoveTowards(fade, want, Time.deltaTime * 3f);
            body.enabled = fade > 0.01f;
            if (!body.enabled || distance < 0.01f)
            {
                return;
            }

            Vector3 direction = to / distance;
            float push = offset + nudge * Mathf.Sin(Time.time * nudgeSpeed);
            Vector3 spot = follow.position + direction * push;
            spot.y = follow.position.y - 1f;
            if (Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 5f, ~0, QueryTriggerInteraction.Ignore))
            {
                spot.y = ground.point.y;
            }

            transform.SetPositionAndRotation(spot + Vector3.up * 0.06f, Quaternion.LookRotation(direction, Vector3.up));
            transform.localScale = Vector3.one * (size * fade);
        }

        // Flat arrow lying on the ground pointing along its forward
        private void Build()
        {
            const float shaft = 0.11f;
            const float head = 0.3f;
            Mesh mesh = new Mesh { name = "Guide Arrow" };
            mesh.vertices = new[]
            {
                new Vector3(-shaft, 0f, -0.45f), new Vector3(-shaft, 0f, 0.05f), new Vector3(shaft, 0f, 0.05f), new Vector3(shaft, 0f, -0.45f),
                new Vector3(-head, 0f, 0.05f), new Vector3(0f, 0f, 0.5f), new Vector3(head, 0f, 0.05f)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6 };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.RecalculateBounds();

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
            material = RunVisuals.Solid(colour, 1.6f);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            body = renderer;
            fade = 1f;
        }
    }
}
