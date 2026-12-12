// Flat glowing lines for the charged musket shot, the aim arrow while charging and the streak that fades after the shot
using UnityEngine;
using UnityEngine.Rendering;

namespace Hedgewitch.Combat
{
    public class MusketStreak : MonoBehaviour
    {
        private static Material sharedMaterial;

        private LineRenderer line;
        private Color color;
        private float life;
        private float age;

        // A line that fades out over the given seconds then removes itself
        public static MusketStreak Create(Vector3 from, Vector3 to, float width, Color color, float seconds, Material material)
        {
            LineRenderer line = CreateLine("Musket Streak", material, false);
            line.widthMultiplier = width;
            line.SetPosition(0, from);
            line.SetPosition(1, to);

            MusketStreak streak = line.gameObject.AddComponent<MusketStreak>();
            streak.line = line;
            streak.color = color;
            streak.life = Mathf.Max(0.01f, seconds);
            streak.SetAlpha(1f);
            return streak;
        }

        // Line used for both the fading streak and the aim arrow, laid flat on the ground when asked
        public static LineRenderer CreateLine(string lineName, Material material, bool flat)
        {
            GameObject host = new GameObject(lineName);
            LineRenderer line = host.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = material != null ? material : DefaultMaterial();

            if (flat)
            {
                // Facing up so the arrow lies on the floor instead of turning to the camera
                line.alignment = LineAlignment.TransformZ;
                host.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }

            return line;
        }

        // Where along the aim arrow its shape changes: the shaft then a pointed head
        private static readonly Vector2[] ArrowShape =
        {
            new Vector2(0f, 0.45f),
            new Vector2(0.8f, 0.8f),
            new Vector2(0.801f, 1.7f),
            new Vector2(1f, 0f)
        };

        public static AnimationCurve ArrowCurve()
        {
            return StraightCurve(ArrowShape);
        }

        // A line only uses its width at its points so the arrow needs one at every corner
        public static void SetArrow(LineRenderer line, Vector3 from, Vector3 to)
        {
            line.positionCount = ArrowShape.Length;
            for (int i = 0; i < ArrowShape.Length; i++)
            {
                line.SetPosition(i, Vector3.Lerp(from, to, ArrowShape[i].x));
            }
        }

        // Smooth tangents overshoot at sharp steps so each segment is kept straight
        private static AnimationCurve StraightCurve(params Vector2[] points)
        {
            Keyframe[] keys = new Keyframe[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                float inSlope = i > 0 ? Slope(points[i - 1], points[i]) : 0f;
                float outSlope = i < points.Length - 1 ? Slope(points[i], points[i + 1]) : 0f;
                keys[i] = new Keyframe(points[i].x, points[i].y, inSlope, outSlope);
            }

            return new AnimationCurve(keys);
        }

        private static float Slope(Vector2 from, Vector2 to)
        {
            return (to.y - from.y) / Mathf.Max(1e-5f, to.x - from.x);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float left = 1f - age / life;
            if (left <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            SetAlpha(left);
        }

        private void SetAlpha(float alpha)
        {
            Color faded = new Color(color.r, color.g, color.b, color.a * alpha);
            line.startColor = faded;
            line.endColor = faded;
        }

        // See through unlit material so the lines tint by their colour
        public static Material DefaultMaterial()
        {
            if (sharedMaterial != null)
            {
                return sharedMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader != null)
            {
                sharedMaterial = new Material(shader) { name = "Musket Line (Runtime)" };
                sharedMaterial.SetFloat("_Surface", 1f);
                sharedMaterial.SetFloat("_Blend", 0f);
                sharedMaterial.SetOverrideTag("RenderType", "Transparent");
                sharedMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                sharedMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                sharedMaterial.SetFloat("_ZWrite", 0f);

                // Both sides so the flat arrow shows whichever way it faces
                sharedMaterial.SetFloat("_Cull", 0f);
                sharedMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                sharedMaterial.renderQueue = (int)RenderQueue.Transparent;
                return sharedMaterial;
            }

            shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                sharedMaterial = new Material(shader) { name = "Musket Line (Runtime)" };
            }

            return sharedMaterial;
        }
    }
}
