using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Cinemática del ultra ataque (el remate que exige la furia, que se activa con 2+4 cuando el luchador ha encajado daño):
    /// al arrancar el golpe, cámara lenta, la cámara rodea a los dos luchadores mientras conecta el combo, bandas negras de cine,
    /// destello del color del jugador y el rótulo «¡ULTRA!» con el nombre del luchador. Solo presentación: la simulación da los
    /// mismos ticks, solo más despacio. Respeta «Reducir movimiento».
    /// <para>Desde 2026-12-12 también acompaña al COMBO FINAL (el ataque cargado de la tecla exclusiva, R1/RB · O · Num 6): salta
    /// cuando su primer golpe conecta y el combo sigue solo. En vez del rótulo y el destello del ultra lleva un AURA: ondas que se
    /// abren por el suelo y anillos que suben por el cuerpo con los colores del luchador (<see cref="PowerAuraWaves"/>), más el
    /// estallido de su aura. Si el primer golpe falla o lo bloquean no hay cinemática.</para>
    /// </summary>
    public sealed class UltraCinematic : MonoBehaviour
    {
        public const float Seconds = 2.6f;

        FixedStepDriver _driver;
        MatchController _match;
        FightCamera _cam;
        Canvas _canvas;
        RectTransform _barTop, _barBottom;
        Image _flash, _streak;
        Text _stamp, _name;
        float _t = 99f;
        readonly bool[] _wasUltra = new bool[2];
        readonly bool[] _powerChain = new bool[2];
        readonly bool[] _powerShown = new bool[2];
        readonly int[] _powerMove = new int[2];

        /// <summary>Veces que se ha lanzado por el combo final (pruebas).</summary>
        public int PlayedPower { get; private set; }
        /// <summary>Ondas del aura del combo final (null hasta la primera vez).</summary>
        public PowerAuraWaves Waves { get; private set; }
        bool _power;
        int _who;

        public int Played { get; private set; }
        public bool Active => _t < Seconds;
        public string StampText => _stamp != null ? _stamp.text : "";

        public void Configure(FixedStepDriver driver, MatchController match)
        {
            _driver = driver;
            _match = match;
            if (_canvas == null) Build();
        }

        void Update()
        {
            if (_driver == null) return;
            if (_cam == null) _cam = FindAnyObjectByType<FightCamera>();
            var s = _driver.State;
            for (int p = 0; p < 2; p++)
            {
                var f = p == 0 ? s.P1 : s.P2;
                bool ultra = false;
                if (f.StateId == FighterStateId.Attack && f.MoveSlot > 0)
                {
                    var mv = _driver.Config.PlayerStats(p).Moves.Get(f.MoveSlot);
                    ultra = mv.IsValid && mv.RequiresFury;
                    // Combo final: empieza con el golpe «PowerStarter»; cuando pasa al siguiente golpe es que conectó.
                    if (mv.IsValid && mv.PowerStarter) { _powerChain[p] = true; _powerMove[p] = mv.Id; }
                    else if (_powerChain[p] && mv.IsValid && mv.Id != _powerMove[p] && !_powerShown[p]) { _powerShown[p] = true; Trigger(p, true); }
                }
                else { _powerChain[p] = false; _powerShown[p] = false; }
                if (ultra && !_wasUltra[p]) Trigger(p);
                _wasUltra[p] = ultra;
            }
            Animate(Time.unscaledDeltaTime);
        }

        /// <summary>Lanza la cinemática para ese jugador (también para pruebas y capturas).</summary>
        public void Trigger(int player) => Trigger(player, false);

        /// <param name="power">true: combo final (ataque cargado); false: ultra de la furia.</param>
        public void Trigger(int player, bool power)
        {
            _power = power;
            _stamp.text = "¡ULTRA!";
            if (power)
            {
                PlayedPower++;
                var view = _match != null ? _match.ViewOf(player) : null;
                if (view != null && HudPreferences.Motion != HudMotionLevel.Off)
                {
                    if (Waves == null) Waves = new GameObject("PowerAuraWaves").AddComponent<PowerAuraWaves>();
                    var sig = view.Signature;
                    Waves.Play(view.transform, sig.Aura, sig.Aura2, Seconds - 0.4f);
                    view.AuraBurst();
                }
            }
            _who = player;
            _t = 0f;
            Played++;
            var def = _match != null ? _match.FighterOf(player) : null;
            string tag = power ? "ATAQUE CARGADO" : "ARREBATO";
            _name.text = def != null ? def.ShownName.ToUpperInvariant() + " · " + tag : tag;
            var col = player == 0 ? new Color(0.35f, 0.65f, 1f) : new Color(1f, 0.3f, 0.2f);
            _streak.color = new Color(col.r, col.g, col.b, 0f);
            if (HudPreferences.Motion == HudMotionLevel.Full && _cam != null) _cam.PlayUltra(player, Seconds);
            if (HudPreferences.Motion != HudMotionLevel.Off && _cam != null) _cam.Shake(0.25f, 0.3f);
            _canvas.enabled = true;
        }

        /// <summary>Velocidad de la simulación durante el ultra: lenta mientras la cámara gira, luego normal.</summary>
        public static float SpeedAt(float t, HudMotionLevel level)
        {
            if (level == HudMotionLevel.Off) return 1f;
            float slow = level == HudMotionLevel.Full ? 0.35f : 0.65f;
            if (t < 0.15f) return 0.1f;
            if (t < 1.9f) return slow;
            if (t < Seconds) return Mathf.Lerp(slow, 1f, (t - 1.9f) / (Seconds - 1.9f));
            return 1f;
        }

        void Animate(float dt)
        {
            if (_t >= Seconds)
            {
                if (_canvas.enabled) { _canvas.enabled = false; if (_driver != null && !KoCinematic.Showing) _driver.Speed = 1f; }
                return;
            }
            _t += dt;
            var level = HudPreferences.Motion;
            if (!KoCinematic.Showing) _driver.Speed = _t < Seconds ? SpeedAt(_t, level) : 1f;
            bool moving = level != HudMotionLevel.Off;
            float inK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / 0.25f));
            float outK = Mathf.Clamp01((Seconds - _t) / 0.35f);
            float bars = 130f * inK * outK;
            _barTop.sizeDelta = new Vector2(0f, bars);
            _barBottom.sizeDelta = new Vector2(0f, bars);
            _flash.color = new Color(1f, 1f, 1f, moving && !_power ? Mathf.Clamp01(0.75f * (1f - _t / 0.18f)) : 0f);
            float k = Mathf.Clamp01((_t - 0.1f) / 0.22f);
            float drop = moving ? Mathf.Lerp(2.8f, 1f, 1f - (1f - k) * (1f - k)) : 1f;
            _stamp.rectTransform.localScale = Vector3.one * drop;
            _stamp.color = new Color(1f, 0.85f, 0.25f, _power ? 0f : k * outK);
            _name.color = new Color(1f, 1f, 1f, Mathf.Clamp01((_t - 0.3f) / 0.2f) * outK);
            _name.rectTransform.anchoredPosition = new Vector2((_who == 0 ? -1f : 1f) * (moving ? Mathf.Lerp(420f, 380f, Mathf.Clamp01(_t)) : 380f), -360f);
            var sc = _streak.color; sc.a = _power ? 0f : 0.45f * inK * outK; _streak.color = sc;
            _streak.rectTransform.localRotation = Quaternion.Euler(0f, 0f, moving ? -12f + _t * 6f : -12f);
        }

        void OnDisable() { if (_driver != null && _t < Seconds) _driver.Speed = 1f; }

        void OnDestroy() { if (Waves != null) Destroy(Waves.gameObject); }

        void Build()
        {
            _canvas = UiKit.MakeCanvas("UltraCanvas", transform, 27);
            UiKit.AttachToCamera(_canvas);
            var root = UiKit.Stretch("Ultra", _canvas.transform);
            _streak = UiKit.MakeImage("Streak", root, Color.clear, UiKit.Center, new Vector2(0f, 40f), new Vector2(2600f, 260f));
            _streak.sprite = HudArt.Get("Glow");
            _barTop = UiKit.MakeRect("BarTop", root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 0f));
            _barTop.gameObject.AddComponent<Image>().color = Color.black;
            _barBottom = UiKit.MakeRect("BarBottom", root, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 0f));
            _barBottom.gameObject.AddComponent<Image>().color = Color.black;
            _stamp = UiKit.MakeText("Stamp", root, UiKit.Center, new Vector2(0f, 300f), new Vector2(1400f, 220f), 190, Color.white, TextAnchor.MiddleCenter);
            _stamp.font = HudFonts.Display; _stamp.fontStyle = FontStyle.BoldAndItalic; _stamp.text = "¡ULTRA!";
            _stamp.horizontalOverflow = HorizontalWrapMode.Overflow;
            var o = _stamp.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.75f, 0.05f, 0.02f, 1f); o.effectDistance = new Vector2(7f, -7f);
            var sh = _stamp.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(12f, -12f);
            _name = UiKit.MakeText("Name", root, UiKit.Center, new Vector2(-380f, -360f), new Vector2(900f, 90f), 56, Color.white, TextAnchor.MiddleCenter);
            _name.font = HudFonts.Display; _name.fontStyle = FontStyle.BoldAndItalic;
            var no = _name.gameObject.AddComponent<Outline>(); no.effectColor = new Color(0f, 0f, 0f, 0.9f); no.effectDistance = new Vector2(3f, -3f);
            _flash = UiKit.MakeBackdrop("Flash", root, Color.clear);
            _canvas.enabled = false;
        }
    }
}
