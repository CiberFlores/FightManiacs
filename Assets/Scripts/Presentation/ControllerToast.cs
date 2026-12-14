using System.Collections.Generic;
using FightManiacs.Input;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Aviso en pantalla al conectar o desconectar un mando (en cualquier escena): «MANDO CONECTADO · Mando de PS4 (DualShock 4) ·
    /// Jugador 1». Si ya había mandos al abrir el juego, avisa de que se detectaron. Baja desde arriba, se queda 3 s y se recoge.
    /// Solo presentación: la asignación de mandos la lleva <see cref="PlayerSlots"/>.
    /// </summary>
    public sealed class ControllerToast : MonoBehaviour
    {
        public const float HoldSeconds = 3.2f, SlideSeconds = 0.28f;

        public static ControllerToast Instance { get; private set; }
        /// <summary>Último aviso mostrado (para las pruebas) y número de avisos desde el arranque.</summary>
        public static string LastTitle { get; private set; } = "";
        public static string LastDetail { get; private set; } = "";
        public static int Shown { get; private set; }

        struct Pending { public InputDevice Device; public bool Added, Startup; public int Slot; public float Delay; }

        readonly List<Pending> _pending = new List<Pending>();
        readonly Queue<(string title, string detail, Color color)> _queue = new Queue<(string, string, Color)>();
        RectTransform _panel;
        Image _accent, _icon;
        Text _title, _detail;
        float _t = 99f;
        bool _active;

        public bool Visible => _active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Instance != null) return;
            var go = new GameObject("ControllerToast");
            DontDestroyOnLoad(go);
            go.AddComponent<ControllerToast>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Build();
            PlayerSlots.Hook();
            // Se comparan los mandos presentes cada fotograma (no depende de suscripciones a eventos que otros sistemas reinician).
            foreach (var pad in AnyPad.All)
            {
                _known[pad.deviceId] = (PadNames.Kind(pad), -1);
                _pending.Add(new Pending { Device = pad, Added = true, Startup = true, Slot = -1, Delay = 0.8f });
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        readonly Dictionary<int, (string kind, int slot)> _known = new Dictionary<int, (string, int)>();
        readonly List<int> _gone = new List<int>();

        /// <summary>Mandos que aparecen o desaparecen desde el fotograma anterior (con el jugador que tenía cada uno).</summary>
        void ScanDevices()
        {
            foreach (var pad in AnyPad.All)
            {
                int slot = PlayerSlots.Shared.SlotOfGamepad(pad.deviceId);
                if (!_known.ContainsKey(pad.deviceId))
                    _pending.Add(new Pending { Device = pad, Added = true, Slot = -1, Delay = 0.15f }); // la asignación ya estará hecha
                _known[pad.deviceId] = (PadNames.Kind(pad), slot);
            }
            _gone.Clear();
            foreach (var kv in _known)
            {
                bool present = false;
                foreach (var pad in AnyPad.All) if (pad.deviceId == kv.Key) { present = true; break; }
                if (!present) _gone.Add(kv.Key);
            }
            foreach (int id in _gone)
            {
                var (kind, slot) = _known[id];
                _known.Remove(id);
                string who = slot >= 0 ? "Jugador " + (slot + 1) + " sigue con el teclado" : "";
                Notify("MANDO DESCONECTADO", kind + (who.Length > 0 ? "  ·  " + who : ""), new Color(1f, 0.55f, 0.15f));
            }
        }

        /// <summary>Pruebas: vacía la cola y oculta el aviso en curso (los de pruebas anteriores no se mezclan).</summary>
        public static void ResetForTests()
        {
            if (Instance == null) return;
            Instance._pending.Clear();
            Instance._queue.Clear();
            Instance._known.Clear();
            foreach (var pad in AnyPad.All) Instance._known[pad.deviceId] = (PadNames.Kind(pad), PlayerSlots.Shared.SlotOfGamepad(pad.deviceId));
            Instance._active = false;
            if (Instance._panel != null) Instance._panel.gameObject.SetActive(false);
        }

        /// <summary>Muestra un aviso (también lo usan las pruebas).</summary>
        public void Notify(string title, string detail, Color color) => _queue.Enqueue((title, detail, color));

        static Color SlotColor(int slot) => slot == 0 ? new Color(0.25f, 0.55f, 1f) : slot == 1 ? new Color(1f, 0.25f, 0.18f) : new Color(0.6f, 0.6f, 0.65f);

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            ScanDevices();
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                var p = _pending[i];
                p.Delay -= dt;
                if (p.Delay > 0f) { _pending[i] = p; continue; }
                _pending.RemoveAt(i);
                string kind = PadNames.Kind(p.Device);
                if (p.Added && !p.Device.added) continue; // se desconectó antes de avisar
                if (p.Added)
                {
                    int slot = PlayerSlots.Shared.SlotOfGamepad(p.Device.deviceId);
                    string who = slot >= 0 ? "Jugador " + (slot + 1) : "sin jugador (ya hay dos mandos)";
                    Notify(p.Startup ? "MANDO DETECTADO" : "MANDO CONECTADO", kind + "  ·  " + who, SlotColor(slot));
                }
                else
                {
                    string who = p.Slot >= 0 ? "Jugador " + (p.Slot + 1) + " sigue con el teclado" : "";
                    Notify("MANDO DESCONECTADO", kind + (who.Length > 0 ? "  ·  " + who : ""), new Color(1f, 0.55f, 0.15f));
                }
            }

            if (!_active && _queue.Count > 0)
            {
                var (title, detail, color) = _queue.Dequeue();
                _title.text = title;
                _detail.text = detail;
                _accent.color = color;
                _icon.color = color;
                LastTitle = title; LastDetail = detail; Shown++;
                _t = 0f;
                _active = true;
                _panel.gameObject.SetActive(true);
            }
            if (!_active) return;

            _t += dt;
            float total = SlideSeconds * 2f + HoldSeconds;
            bool still = HudPreferences.Motion == HudMotionLevel.Off;
            float k = still ? 1f : _t < SlideSeconds ? Mathf.SmoothStep(0f, 1f, _t / SlideSeconds) : _t > total - SlideSeconds ? Mathf.SmoothStep(0f, 1f, (total - _t) / SlideSeconds) : 1f;
            _panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(130f, -24f, k));
            if (_t >= total) { _active = false; _panel.gameObject.SetActive(false); }
        }

        void Build()
        {
            var canvas = UiKit.MakeCanvas("ControllerToastCanvas", transform, 200);
            _panel = UiKit.MakeRect("Toast", canvas.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 130f), new Vector2(720f, 104f));
            var back = _panel.gameObject.AddComponent<Image>();
            back.color = new Color(0.03f, 0.03f, 0.04f, 0.92f);
            back.raycastTarget = false;
            var edge = UiKit.MakeImage("Edge", _panel, new Color(0.75f, 0.75f, 0.8f, 0.7f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(720f, 2f));
            edge.rectTransform.pivot = new Vector2(0.5f, 0f);
            _accent = UiKit.MakeImage("Accent", _panel, Color.white, new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(8f, 104f));
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var shape = PauseIcons.Shape(FlowAction.ControlsInfo);
            var px = new Color32[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) px[y * 64 + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(shape(x + 0.5f, y + 0.5f)) * 255f));
            tex.SetPixels32(px); tex.Apply(false, true);
            _icon = UiKit.MakeImage("Icon", _panel, Color.white, new Vector2(0f, 0.5f), new Vector2(62f, 0f), new Vector2(64f, 64f));
            _icon.sprite = Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
            _title = UiKit.MakeText("Title", _panel, new Vector2(0f, 0.5f), new Vector2(400f, 20f), new Vector2(560f, 44f), 34, Color.white, TextAnchor.MiddleLeft, true);
            _title.font = HudFonts.Display;
            _title.fontStyle = FontStyle.BoldAndItalic;
            _detail = UiKit.MakeText("Detail", _panel, new Vector2(0f, 0.5f), new Vector2(400f, -22f), new Vector2(560f, 32f), 22, new Color(0.9f, 0.9f, 0.93f), TextAnchor.MiddleLeft);
            _detail.font = HudFonts.Display;
            _panel.gameObject.SetActive(false);
        }
    }
}
