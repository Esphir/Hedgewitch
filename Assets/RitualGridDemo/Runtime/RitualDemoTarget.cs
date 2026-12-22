using System.Collections;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed class RitualDemoTarget : MonoBehaviour, IDamageable
    {
        public float maximumHealth = 200f;
        public TextMesh label;
        private float health;
        private Renderer body;
        private Collider hitbox;
        private Color normalColour;
        private float flashUntil;
        private bool resetting;

        private void Start()
        {
            health = maximumHealth;
            body = GetComponent<Renderer>();
            hitbox = GetComponent<Collider>();
            if (body != null)
            {
                // .material makes an instance, so the shared asset is never changed.
                Material material = body.material;
                normalColour = material.HasProperty("_BaseColor") ?
                    material.GetColor("_BaseColor") : material.color;
            }
            RefreshLabel();
        }

        public void TakeDamage(float amount)
        {
            if (resetting || amount <= 0f) return;
            health = Mathf.Max(0f, health - amount);
            flashUntil = Time.time + 0.1f;
            SetColour(Color.white);
            RitualDemoDamageText.Show(transform.position + Vector3.up * 1.6f, amount);
            RefreshLabel();
            if (health <= 0f) StartCoroutine(ResetTarget());
        }

        private void LateUpdate()
        {
            if (label != null && Camera.main != null)
                label.transform.rotation = Camera.main.transform.rotation;
            if (!resetting && Time.time >= flashUntil) SetColour(normalColour);
        }

        private IEnumerator ResetTarget()
        {
            resetting = true;
            if (body != null) body.enabled = false;
            if (hitbox != null) hitbox.enabled = false;
            if (label != null) label.text = "Resets in 1 second";
            yield return new WaitForSeconds(1f);
            health = maximumHealth;
            if (body != null) body.enabled = true;
            if (hitbox != null) hitbox.enabled = true;
            resetting = false;
            SetColour(normalColour);
            RefreshLabel();
        }

        private void RefreshLabel()
        {
            if (label != null) label.text = "Target " + health.ToString("0") + "/" + maximumHealth.ToString("0");
        }

        private void SetColour(Color colour)
        {
            if (body == null) return;
            if (body.material.HasProperty("_BaseColor")) body.material.SetColor("_BaseColor", colour);
            if (body.material.HasProperty("_Color")) body.material.SetColor("_Color", colour);
        }
    }
}
