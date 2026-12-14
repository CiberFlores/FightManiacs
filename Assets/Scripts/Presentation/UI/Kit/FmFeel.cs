using System.Collections.Generic;
using MoreMountains.Feedbacks;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Feel en las pantallas de selección (2026-11-25). Los presets son prefabs editables en <c>Resources/Feel/FMF_Menu_*</c>
    /// (los crea <c>MenuFeelPresetBuilder</c>); cada feedback con «@Clave» se enlaza UNA vez a un objeto persistente de la pantalla
    /// (marco de selección, retrato, nombre, panel…), así que no hay que reiniciar nada al navegar. Etiquetas «~mov» = movimiento
    /// (solo con animación completa) y «~flash» = destello (no con animación apagada ni con «Destellos» apagado), igual que el HUD.
    /// Feel solo presenta: nunca toca datos del combate ni de la selección.
    /// </summary>
    public sealed class FmFeel
    {
        public const string FighterFocus = "FMF_Menu_FighterFocus";
        public const string FighterConfirm = "FMF_Menu_FighterConfirm";
        public const string StageFocus = "FMF_Menu_StageFocus";
        public const string MusicFocus = "FMF_Menu_MusicFocus";
        public const string StageConfirm = "FMF_Menu_StageConfirm";
        public const string Denied = "FMF_Menu_Denied";
        /// <summary>Portada abanico (2026-11-29): destello breve en el borde de la placa elegida y respuesta metálica de JUGAR.</summary>
        public const string PlateFocus = "FMF_Menu_PlateFocus";
        public const string PlayConfirm = "FMF_Menu_PlayConfirm";
        public static readonly string[] Presets = { FighterFocus, FighterConfirm, StageFocus, MusicFocus, StageConfirm, Denied, PlateFocus, PlayConfirm };

        public const string MotionTag = "~mov", FlashTag = "~flash";

        readonly Transform _host;
        readonly Dictionary<string, MMF_Player> _players = new Dictionary<string, MMF_Player>();
        readonly Dictionary<string, List<RectTransform>> _rest = new Dictionary<string, List<RectTransform>>();
        readonly HashSet<string> _ready = new HashSet<string>();
        readonly HashSet<MMF_Feedback> _unbound = new HashSet<MMF_Feedback>();

        /// <summary>Feedbacks «@Clave» que esta pantalla no enlazó y quedaron apagados (pruebas y diagnóstico).</summary>
        public int UnboundCount => _unbound.Count;

        /// <summary>Reproducciones totales y última (pruebas y medición).</summary>
        public int Plays { get; private set; }
        public string LastPlayed { get; private set; }

        public FmFeel(Transform host) { _host = host; }

        /// <summary>Crea (una vez) la instancia <paramref name="instance"/> del preset. Null si el preset no existe.</summary>
        public MMF_Player Spawn(string preset, string instance = null)
        {
            string key = instance ?? preset;
            if (_players.TryGetValue(key, out var p)) return p;
            p = FightFeelBinder.Spawn(preset, _host);
            if (p != null) p.name = key;
            _players[key] = p;
            return p;
        }

        public bool Has(string instance) => _players.TryGetValue(instance, out var p) && p != null;

        /// <summary>
        /// Enlaza los feedbacks «@<paramref name="key"/>» con <paramref name="target"/>. <paramref name="rest"/>: el objetivo se
        /// devuelve a reposo (escala 1, posición 0) antes de cada reproducción, para que un efecto cortado no se acumule.
        /// </summary>
        public int Bind(string instance, string key, Transform target, bool rest = true)
        {
            if (!_players.TryGetValue(instance, out var p) || p == null || target == null) return 0;
            int n = FightFeelBinder.Bind(p, key, target);
            string tag = "@" + key;
            foreach (var f in p.FeedbacksList)
                if (f is MMF_Rotation r && f.Label != null && f.Label.Contains(tag)) { r.AnimateRotationTarget = target; n++; }
            if (rest && target is RectTransform rt)
            {
                if (!_rest.TryGetValue(instance, out var list)) _rest[instance] = list = new List<RectTransform>();
                if (!list.Contains(rt)) list.Add(rt);
            }
            return n;
        }

        /// <summary>Inicia la instancia (tras enlazar: Feel guarda los objetivos al iniciarse).</summary>
        public void Init(string instance)
        {
            if (!_players.TryGetValue(instance, out var p) || p == null || _ready.Contains(instance)) return;
            // Los presets se comparten: lo que esta pantalla no enlazó se apaga antes de iniciar (si no, Feel avisa por consola
            // en cada apertura del menú y el feedback no haría nada de todos modos).
            foreach (var fb in p.FeedbacksList)
                if (fb != null && fb.Label != null && fb.Label.Contains("@") && !FightFeelBinder.HasTarget(fb)) { fb.Active = false; _unbound.Add(fb); }
            p.Initialization();
            _ready.Add(instance);
        }

        public static bool MotionAllowed => HudPreferences.Motion == HudMotionLevel.Full;
        public static bool FlashAllowed => HudPreferences.Motion != HudMotionLevel.Off && GameSettings.FlashScale > 0.01f;

        /// <summary>Reproduce (reemplaza la anterior si seguía sonando: navegar rápido no acumula efectos).</summary>
        public bool Play(string instance, float intensity = 1f)
        {
            if (!_players.TryGetValue(instance, out var p) || p == null) return false;
            if (!_ready.Contains(instance)) Init(instance);
            bool motion = MotionAllowed, flash = FlashAllowed;
            foreach (var fb in p.FeedbacksList)
            {
                if (fb == null || fb.Label == null || _unbound.Contains(fb)) continue;
                if (fb.Label.Contains(MotionTag)) fb.Active = motion;
                else if (fb.Label.Contains(FlashTag)) fb.Active = flash;
            }
            if (p.IsPlaying) p.StopFeedbacks();
            if (_rest.TryGetValue(instance, out var list))
                foreach (var rt in list) if (rt != null) { rt.localScale = Vector3.one; rt.anchoredPosition = Vector2.zero; rt.localRotation = Quaternion.identity; }
            p.PlayFeedbacks(p.transform.position, intensity);
            Plays++;
            LastPlayed = instance;
            return true;
        }

        public void StopAll()
        {
            foreach (var kv in _players)
                if (kv.Value != null && kv.Value.IsPlaying) kv.Value.StopFeedbacks();
            foreach (var kv in _rest)
                foreach (var rt in kv.Value) if (rt != null) { rt.localScale = Vector3.one; rt.anchoredPosition = Vector2.zero; rt.localRotation = Quaternion.identity; }
        }
    }
}
