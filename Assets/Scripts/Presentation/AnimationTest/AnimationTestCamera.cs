using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Presentation
{
    /// <summary>Cámara orbital de la escena de pruebas de animación: botón derecho orbita, rueda acerca, F1–F4 vistas fijas.</summary>
    public sealed class AnimationTestCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 targetOffset = new Vector3(0f, 0.95f, 0f);
        public float distance = 4.3f;
        public float yaw = 150f;
        public float pitch = 8f;
        [Min(0.5f)] public float minDistance = 1.2f;
        public float maxDistance = 9f;
        public float orbitSpeed = 0.25f;

        void LateUpdate()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                if (kb[Key.F1].wasPressedThisFrame) { yaw = 90f; pitch = 4f; }     // lateral
                if (kb[Key.F2].wasPressedThisFrame) { yaw = 180f; pitch = 4f; }    // frontal
                if (kb[Key.F3].wasPressedThisFrame) { yaw = 150f; pitch = 8f; }    // tres cuartos
                if (kb[Key.F4].wasPressedThisFrame) { yaw = 0f; pitch = 4f; }      // trasera
            }
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    var d = mouse.delta.ReadValue();
                    yaw += d.x * orbitSpeed;
                    pitch = Mathf.Clamp(pitch - d.y * orbitSpeed, -10f, 70f);
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) distance = Mathf.Clamp(distance - Mathf.Sign(wheel) * 0.3f, minDistance, maxDistance);
            }

            Vector3 center = (target != null ? target.position : Vector3.zero) + targetOffset;
            transform.position = center + Quaternion.Euler(pitch, yaw, 0f) * new Vector3(0f, 0f, -distance);
            transform.rotation = Quaternion.LookRotation(center - transform.position, Vector3.up);
        }
    }
}
