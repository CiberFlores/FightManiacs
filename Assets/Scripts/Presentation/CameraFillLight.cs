using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Orienta la luz de relleno con la cámara principal: ilumina lo que se ve de frente, venga la cámara del lado que venga.</summary>
    public sealed class CameraFillLight : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var f = cam.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(32f, Vector3.Cross(Vector3.up, f.normalized)) * f.normalized);
        }
    }
}
