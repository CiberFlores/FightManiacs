using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Aura del luchador con el shader <c>FightManiacs/FighterAura</c>: llamas de furia del color del jugador y destellos al
    /// recibir golpes (blanco), al quebrarse una zona (rojo) o al romperse la guardia (naranja). Solo presentación: lee el
    /// estado y los eventos ya deduplicados del driver; nunca toca la simulación. Se añade sola desde <see cref="FighterView"/>.
    /// </summary>
    public sealed class FighterAura : MonoBehaviour
    {
        public const string ShaderName = "FightManiacs/FighterAura";
        public const float HitFlashSeconds = 0.12f, ZoneFlashSeconds = 0.45f, GuardFlashSeconds = 0.4f;

        static readonly int FuryId = Shader.PropertyToID("_Fury");
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int AuraColorId = Shader.PropertyToID("_AuraColor");
        static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        static readonly int AuraColor2Id = Shader.PropertyToID("_AuraColor2");
        static readonly int StyleId = Shader.PropertyToID("_Style");
        static readonly int DazeId = Shader.PropertyToID("_Daze");
        public const float EntranceSeconds = 2.2f;

        Material _mat;
        FixedStepDriver _driver;
        int _player;
        readonly List<Renderer> _attached = new List<Renderer>();
        float _flash, _flashDuration = 1f, _fury, _burst;
        Color _flashColor = Color.white;
        int _furyPrev;
        float _entrance, _daze;
        AuraStyle _style = AuraStyle.Flames;

        // ---------- Lectura para pruebas ----------
        public bool Ready => _mat != null;
        public float Fury => _fury;
        public float Flash => _flash;
        public Color FlashColor => _flashColor;
        public int AttachedCount => _attached.Count;
        public Material Material => _mat;
        public AuraStyle Style => _style;
        public float Entrance => _entrance;
        public float Daze => _daze;

        public void Bind(FixedStepDriver driver, int player, Color accent)
        {
            Unsubscribe();
            _driver = driver;
            _player = player;
            if (_mat == null)
            {
                var shader = Shader.Find(ShaderName);
                if (shader == null) return; // sin shader: el juego sigue sin aura
                _mat = new Material(shader) { name = "FighterAura (" + (player + 1) + ")", hideFlags = HideFlags.DontSave };
            }
            // Fuego del color del jugador, brillante (HDR) para el bloom.
            var a = Color.Lerp(accent, Color.white, 0.15f);
            _mat.SetColor(AuraColorId, new Color(a.r * 3.6f, a.g * 3.6f, a.b * 3.6f, 1f));
            if (_driver != null) _driver.HitOccurred += OnHit;
        }

        /// <summary>Dibujo y colores propios del luchador; un toque del color del jugador para distinguir un espejo.</summary>
        public void SetSignature(in FighterSignature sig, Color playerAccent)
        {
            _style = sig.Style;
            if (_mat == null) return;
            var a = Color.Lerp(sig.Aura, playerAccent, 0.2f);
            _mat.SetColor(AuraColorId, new Color(a.r * 3.6f, a.g * 3.6f, a.b * 3.6f, 1f));
            _mat.SetColor(AuraColor2Id, new Color(sig.Aura2.r * 3f, sig.Aura2.g * 3f, sig.Aura2.b * 3f, 1f));
            _mat.SetFloat(StyleId, (float)sig.Style);
        }

        /// <summary>Cuánto se infla la malla del aura (0 en apariencias con textura: sus mallas traen triángulos sueltos que se abrían en parches).</summary>
        public void SetInflate(float meters) { if (_mat != null && _mat.HasProperty("_Inflate")) _mat.SetFloat("_Inflate", meters); }

        /// <summary>Estallido del aura de la entrada (sube y se apaga en <see cref="EntranceSeconds"/>).</summary>
        public void PlayEntrance() => _entrance = 1f;

        /// <summary>Destello del cuerpo con color HDR y duración (lo usan los presets de Feel del luchador, <c>MMF_FighterAura</c>).</summary>
        public void TriggerFlash(Color color, float seconds) => Trigger(color, seconds);

        /// <summary>Vida crítica (Módulo 3): pulso rojo leve del cuerpo mientras dura, por debajo de cualquier destello.</summary>
        public bool Danger { get; set; }
        /// <summary>Destello que se ve ahora (el mayor entre el del golpe y el pulso de vida crítica).</summary>
        public float ShownFlash { get; private set; }

        /// <summary>
        /// Cada golpe se distingue en el cuerpo (Módulo 3 de Ultimate Feel): golpe blanco, contraataque magenta, zona quebrada roja,
        /// guardia rota naranja, parry dorado (en quien lo hace), bloqueo fuerte cian intenso y bloqueo cian tenue (FighterFeelLogic).
        /// </summary>
        void OnHit(HitEvent e)
        {
            if ((e.Defender & 1) != _player) return;
            if (!FighterFeel.UseFeel)
            {
                // Respaldo y comparación: los destellos de antes del Módulo 3 (solo golpe, zona quebrada y guardia rota).
                if (e.ZoneBroken && e.Result == HitResult.Hit) Trigger(FighterFeelLogic.ZoneColor, ZoneFlashSeconds);
                else if (e.GuardBreak) Trigger(FighterFeelLogic.GuardBreakColor, GuardFlashSeconds);
                else if (e.Result == HitResult.Hit) Trigger(FighterFeelLogic.HitColor, HitFlashSeconds);
                return;
            }
            bool heavyBlock = false;
            if (e.Result == HitResult.Blocked && _driver != null)
            {
                int baseDamage = CombatTiers.BaseDamage(_driver.Config.PlayerStats(e.Attacker & 1).Moves, e.MoveId);
                heavyBlock = FightFeelLogic.ForHit(e, baseDamage) == FightFeelPreset.BlockHeavy;
            }
            if (FighterFeelLogic.AuraFlashFor(e, heavyBlock, out var flash)) Trigger(flash.Color, flash.Seconds);
        }

        void Trigger(Color c, float seconds)
        {
            // Un destello más importante no lo pisa uno menor que llegue justo después.
            if (_flash > 0.2f && _flashDuration > seconds) return;
            _flashColor = c;
            _flashDuration = seconds;
            _flash = 1f;
        }

        /// <summary>Cada frame desde la vista: renderers visibles del luchador (modelo de clips o primitivas) y su estado.</summary>
        public void Tick(in FighterState f, IReadOnlyList<Renderer> renderers, float daze = 0f)
        {
            if (_mat == null) return;
            Attach(renderers);

            float dt = Time.unscaledDeltaTime;
            bool reduced = FxPreferences.Quality == FxQuality.Low;
            if (f.FuryTicks > _furyPrev + 1) _burst = 1f; // acaba de activar la furia
            _furyPrev = f.FuryTicks;
            _burst = Mathf.Max(0f, _burst - dt / 0.6f);
            float target = f.FuryTicks > 0 ? 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 9f) : 0f;
            _entrance = Mathf.Max(0f, _entrance - dt / (EntranceSeconds * Mathf.Max(1f, MatchIntro.SlowFactor)));
            float entranceGlow = _entrance > 0f ? Mathf.Sin(Mathf.Clamp01(1f - _entrance) * Mathf.PI) * 1.1f : 0f;
            _fury = Mathf.MoveTowards(_fury, Mathf.Max(target + 0.9f * _burst, entranceGlow), dt * 6f);
            _daze = Mathf.MoveTowards(_daze, Mathf.Clamp01(daze), dt * 5f);
            _flash = Mathf.Max(0f, _flash - dt / Mathf.Max(0.05f, _flashDuration));

            // Vida crítica: pulso rojo leve que nunca tapa un destello de golpe (gana el mayor; Opciones › movimiento lo reduce o apaga).
            float danger = FighterFeelLogic.DangerLevel(Danger, Time.unscaledTime, HudPreferences.Motion);
            ShownFlash = Mathf.Max(_flash, danger);

            _mat.SetFloat(FuryId, reduced ? Mathf.Min(_fury, 0.6f) : _fury);
            _mat.SetFloat(FlashId, ShownFlash);
            _mat.SetFloat(DazeId, reduced ? _daze * 0.6f : _daze);
            _mat.SetColor(FlashColorId, _flash >= danger ? _flashColor : FighterFeelLogic.DangerColor);
        }

        void Attach(IReadOnlyList<Renderer> renderers)
        {
            // Si cambian los renderers (modelo de clips ↔ primitivas), se retira el aura de los anteriores.
            for (int i = _attached.Count - 1; i >= 0; i--)
            {
                var r = _attached[i];
                bool keep = false;
                if (renderers != null) for (int k = 0; k < renderers.Count; k++) if (renderers[k] == r) keep = true;
                if (!keep) { Detach(r); _attached.RemoveAt(i); }
            }
            if (renderers == null) return;
            for (int k = 0; k < renderers.Count; k++)
            {
                var r = renderers[k];
                if (r == null || _attached.Contains(r)) continue;
                var mats = new List<Material>(r.sharedMaterials) { _mat };
                r.sharedMaterials = mats.ToArray();
                _attached.Add(r);
            }
        }

        void Detach(Renderer r)
        {
            if (r == null) return;
            var mats = new List<Material>(r.sharedMaterials);
            if (mats.Remove(_mat)) r.sharedMaterials = mats.ToArray();
        }

        void Unsubscribe()
        {
            if (_driver != null) _driver.HitOccurred -= OnHit;
            _driver = null;
        }

        void OnDestroy()
        {
            Unsubscribe();
            foreach (var r in _attached) Detach(r);
            _attached.Clear();
            if (_mat != null) Destroy(_mat);
        }
    }
}
