using UnityEngine;

namespace RitualGridSystem
{
    // Used only in the generated test arena, never added to your existing player.
    [RequireComponent(typeof(CharacterController))]
    public sealed class RitualDemoArenaPlayer : MonoBehaviour
    {
        public float moveSpeed = 6f;
        private CharacterController controller;
        private float fallingSpeed;

        private void Awake() { controller = GetComponent<CharacterController>(); }

        private void Update()
        {
            Vector2 input = RitualDemoInput.Movement();
            Vector3 movement = new Vector3(input.x, 0f, input.y) * moveSpeed;
            if (controller.isGrounded && fallingSpeed < 0f) fallingSpeed = -2f;
            fallingSpeed += Physics.gravity.y * Time.deltaTime;
            movement.y = fallingSpeed;
            controller.Move(movement * Time.deltaTime);

            Camera camera = Camera.main;
            if (camera == null) return;
            Ray ray = camera.ScreenPointToRay(RitualDemoInput.PointerPosition());
            var plane = new Plane(Vector3.up, transform.position + Vector3.up * 1.2f);
            if (plane.Raycast(ray, out float distance))
            {
                Vector3 direction = ray.GetPoint(distance) - transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(direction);
            }
        }
    }
}
