using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Portada «abanico» (2026-11-29): la arena 3D de la portada se usa solo como fondo (los luchadores son el key art de Blender),
    /// con un encuadre propio más abierto y bajo, que deja la bandera del logo arriba en el centro y las cuerdas del ring a la
    /// altura de los hombros de los luchadores, como en la referencia del usuario. Al ocultarse la portada se recupera el
    /// encuadre clásico (Galería, Opciones y Fantasma siguen usando el plató con sus luchadores 3D).
    /// </summary>
    public sealed partial class MenuStage
    {
        /// <summary>Mientras sea true, los dos luchadores 3D no se dibujan (el key art los sustituye).</summary>
        public bool FightersHidden;

        /// <summary>Encuadre de la portada abanico, relativo al centro del plató (editable en vivo para ajustar).</summary>
        public Vector3 AbanicoCam = new Vector3(0f, 1.45f, -4.6f), AbanicoLook = new Vector3(0f, 1.75f, 2.0f);
        public float AbanicoFov = 50f;

        bool _classicSaved, _abanicoFramed;
        Vector3 _classicPos;
        Quaternion _classicRot;
        float _classicFov;

        /// <summary>
        /// Activa o quita el encuadre de la portada abanico (y oculta o devuelve los luchadores 3D). Con <paramref name="still"/>
        /// la portada usa un fondo renderizado y el plató no se dibuja (ahorra la cámara 3D mientras no se ve).
        /// </summary>
        public void SetAbanico(bool on, bool still = false)
        {
            if (!on && FightersHidden)
            {
                // Galería o sala del Fantasma: vuelven los luchadores que la portada había ocultado (aunque se ocultaran en el
                // mismo fotograma en que la capa los mostró).
                for (int i = 0; i < _slots.Length; i++)
                    if (_slots[i].Root != null && _slots[i].Fighter >= 0 && !(_single && i == 1) && !_slots[i].Root.activeSelf) _slots[i].Root.SetActive(true);
            }
            FightersHidden = on;
            if (_cam == null) return;
            bool render = !(on && still);
            if (_cam.enabled != render) _cam.enabled = render;
            if (on)
            {
                if (!_classicSaved) { _classicPos = _cam.transform.position; _classicRot = _cam.transform.rotation; _classicFov = _cam.fieldOfView; _classicSaved = true; }
                _cam.fieldOfView = AbanicoFov;
                _cam.transform.position = Origin + AbanicoCam;
                _cam.transform.LookAt(Origin + AbanicoLook);
                _abanicoFramed = true;
            }
            else if (_abanicoFramed && _classicSaved)
            {
                _cam.transform.SetPositionAndRotation(_classicPos, _classicRot);
                _cam.fieldOfView = _classicFov;
                _abanicoFramed = false;
            }
        }

        /// <summary>Oculta los luchadores 3D en este fotograma si la portada abanico los sustituye (antes de que se rendericen).</summary>
        void LateUpdate()
        {
            if (!FightersHidden) return;
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i].Root != null && _slots[i].Root.activeSelf) _slots[i].Root.SetActive(false);
        }
    }
}
