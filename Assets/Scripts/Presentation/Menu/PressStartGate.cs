using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// «PRESIONA CUALQUIER BOTÓN» (2026-12-04): tras la cinemática del logo y con las opciones y el perfil ya cargados, la
    /// portada espera a que el jugador pulse algo (teclado, mando o ratón) antes de aceptar órdenes. Solo se arma cuando la
    /// cinemática de arranque se reproduce: al volver de un combate, en las capturas y en las pruebas no aparece.
    /// </summary>
    public sealed class PressStartGate
    {
        public static bool Armed { get; private set; }
        public static void Arm() { Armed = true; }
        public static void Disarm() { Armed = false; }
        public const float MinVisible = 0.4f;

        readonly GameObject _go;
        readonly TextMeshProUGUI _text;
        readonly Image _veil;
        float _t;
        public bool Done { get; private set; }
        public string Shown => _text != null ? _text.text : "";

        public PressStartGate()
        {
            _go = new GameObject("PressStartGate", typeof(Canvas), typeof(CanvasScaler));
            var canvas = _go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            var scaler = _go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(FmUi.W, FmUi.H);
            scaler.matchWidthOrHeight = 0.5f;
            var root = FmUi.Fill(_go.transform, "Root");
            _veil = root.gameObject.AddComponent<Image>(); _veil.color = new Color(0f, 0f, 0f, 0.5f); _veil.raycastTarget = false;
            var design = FmFit.Create(root, "Design");
            FmUi.Img(design, "Band", FmArt.Fade(true), new Color(0f, 0f, 0f, 0.8f), 0f, 760f, FmUi.W, 320f);
            _text = FmUi.Text(design, "Text", "PRESIONA CUALQUIER BOTÓN", FmFont.Title, 64f, Color.white, 0f, 860f, FmUi.W, 90f, TextAlignmentOptions.Center, FmTextFx.Shadow);
            // Cargar aquí lo que el menú va a enseñar: si el perfil o las opciones dieran un problema, se ve ya.
            _ = PlayerProfile.Name;
        }

        /// <summary>Un fotograma de espera. Devuelve true cuando el jugador ha pulsado algo (y la pantalla ya se ha retirado).</summary>
        public bool Tick(float dt)
        {
            if (Done) return true;
            _t += dt;
            float pulse = HudPreferences.Motion == HudMotionLevel.Off ? 1f : 0.62f + 0.38f * Mathf.Sin(_t * 3.4f);
            _text.color = new Color(1f, 1f, 1f, pulse);
            if (_t < MinVisible || !AnyPressed()) return false;
            UiSfx.Play(UiSound.Confirm);
            Close();
            return true;
        }

        public void Close()
        {
            Done = true; Armed = false;
            if (_go != null) Object.Destroy(_go);
        }

        static bool AnyPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            var m = Mouse.current;
            if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
            foreach (var pad in Gamepad.all)
                foreach (var c in pad.allControls)
                    if (c is UnityEngine.InputSystem.Controls.ButtonControl b && !b.synthetic && b.wasPressedThisFrame) return true;
            return false;
        }
    }
}
