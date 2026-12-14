using FightManiacs.Input;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Información de depuración (IMGUI): estados de los luchadores, dispositivos, último golpe y controles.
    /// El HUD de combate real es <see cref="MatchHud"/>. Se oculta con F2.
    /// </summary>
    public sealed class DebugHud : MonoBehaviour
    {
        const float VirtualHeight = 720f;

        [SerializeField] FixedStepDriver driver;
        [SerializeField] LocalInputSource input;

        string _lastHit = "";
        GUIStyle _label, _center;

        void OnEnable()
        {
            if (driver == null) return;
            driver.HitOccurred += OnHit;
            driver.RoundEventOccurred += OnRound;
        }

        void OnDisable()
        {
            if (driver == null) return;
            driver.HitOccurred -= OnHit;
            driver.RoundEventOccurred -= OnRound;
        }

        void OnHit(HitEvent e)
        {
            string who = e.Attacker == 0 ? "P1" : "P2";
            string what = e.Result == HitResult.Thrown ? "AGARRADO" : e.Result == HitResult.Escaped ? "ESCAPE" : e.Result == HitResult.Parried ? "PARADO" : e.Result == HitResult.Blocked ? "BLOQUEADO" : "GOLPE -" + e.Damage;
            _lastHit = $"{who} · ataque {e.MoveId} ({e.Height}) · {what}" + (e.Ko ? " · KO" : "");
        }

        void OnRound(RoundEvent e)
        {
            if (e.Kind == RoundEventKind.RoundStart) _lastHit = "";
        }

        void OnGUI()
        {
            if (driver == null) return;
            EnsureStyles();

            float scale = Screen.height / VirtualHeight;
            float width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            SimState s = driver.State;
            GUI.Label(new Rect(20, 300, 440, 22), $"{s.P1.StateId} · vida {s.P1.Health}", _label);
            GUI.Label(new Rect(width - 460, 300, 440, 22), $"{s.P2.StateId} · vida {s.P2.Health}", _label);

            if (_lastHit.Length > 0)
                GUI.Label(new Rect(width * 0.5f - 300, VirtualHeight - 136, 600, 24), _lastHit, _center);

            GUI.Label(new Rect(20, VirtualHeight - 108, 1200, 22),
                "Especiales: → ↓ ↘ + botón 2 (Y/I) = uppercut lanzador · ↓ ↘ → + botón 4 (B/K) = patada cargada · atrás, soltar, atrás = backdash · el jab (X/U) cancela en patada y especiales", _label);

            string p1 = input != null && input.Provider != null ? input.Provider.Describe(0) : "-";
            string p2 = input != null && input.Provider != null ? input.Provider.Describe(1) : "-";
            GUI.Label(new Rect(20, VirtualHeight - 84, 700, 22), "P1: " + p1 + "   |   P2: " + p2, _label);
            GUI.Label(new Rect(20, VirtualHeight - 60, 1000, 22),
                "Mando: stick/cruceta mueve (Atrás = guardia, Atrás+Abajo = agachado) · X = jab, B = patada", _label);
            GUI.Label(new Rect(20, VirtualHeight - 36, 1000, 22),
                "Teclado P1: WASD + U I J K · P2: flechas + Numpad 4 5 1 2 · R reinicia · P pausa · F1 hitboxes · F2 oculta esto · F3 feedback · F5/F6 cambia el luchador de P1/P2", _label);
        }

        void EnsureStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            _label.normal.textColor = Color.white;
            _center = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter };
        }
    }
}
