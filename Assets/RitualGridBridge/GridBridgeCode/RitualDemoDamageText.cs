using UnityEngine;

namespace RitualGridSystem
{
    public sealed class RitualDemoDamageText : MonoBehaviour
    {
        private float timeLeft = 0.8f;
        private void Update()
        {
            transform.position += Vector3.up * Time.deltaTime;

            if (Camera.main != null)
            {
                transform.rotation = Camera.main.transform.rotation;
                timeLeft -= Time.deltaTime;
            }

            if (timeLeft <= 0f)
            {
                Destroy(gameObject);
            }
        }

        public static void Show(Vector3 position, float damage)
        {
            var root = new GameObject("Damage " + damage.ToString("0.#"));
            root.transform.position = position;
            var text = root.AddComponent<TextMesh>();
            text.font = RitualDemoUI.DefaultFont;
            text.fontSize = 64;
            text.characterSize = 0.045f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(1f, 0.86f, 0.22f);
            text.text = damage.ToString("0.#");
            text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            root.AddComponent<RitualDemoDamageText>();
        }
    }
}
