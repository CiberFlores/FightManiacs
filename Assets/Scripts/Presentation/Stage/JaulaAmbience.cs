using System;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Jaula de Hierro (2026-11-29): dos detalles ambientales con Feel, solo de presentación (lee la simulación, no escribe en ella).
    /// <list type="bullet">
    /// <item><b>Vapor</b>: una bocanada ocasional de la caldera (<see cref="steamEvery"/>) con <c>MMF_Particles</c>; sale junto a un haz de
    /// luz fría para que se vea al cruzarlo.</item>
    /// <item><b>Farol</b>: cuando un luchador golpeado llega al borde del círculo con velocidad hacia fuera (choque contra la reja), el farol
    /// más cercano da un parpadeo breve (<c>MMF_Light</c>, sobre su propia intensidad) y una sacudida pequeña (<c>MMF_Scale</c>).</item>
    /// </list>
    /// Las luces de los faroles solo alumbran la capa del escenario (las crea el ensamblador): la luz de los luchadores no cambia.
    /// </summary>
    public sealed class JaulaAmbience : MonoBehaviour
    {
        [Serializable] public struct Lantern { public Transform body; public Light light; }

        [Header("Vapor de la caldera")]
        public ParticleSystem steam;
        [Tooltip("Segundos entre bocanadas (mínimo, máximo).")] public Vector2 steamEvery = new Vector2(7f, 14f);
        [Tooltip("Partículas por bocanada.")] public int steamCount = 18;

        [Header("Faroles de la reja")]
        public Lantern[] lanterns = new Lantern[0];
        [Tooltip("Velocidad hacia fuera (m/s) a partir de la cual llegar al borde cuenta como choque contra la reja. Los empujes de los golpes van de 0,36 a 0,84 m/s.")] public float impactSpeed = 0.25f;
        [Tooltip("Margen (m) respecto al radio del círculo de combate.")] public float edgeMargin = 0.08f;
        [Tooltip("Subida del farol en el parpadeo (fracción de su intensidad).")] public float flash = 1.1f;

        [SerializeField] FixedStepDriver driver;
        MMF_Player _steam; MMF_Player[] _lanterns = new MMF_Player[0];
        float _nextSteam; int _lastTick = -1; readonly float[] _prevR = new float[2], _cool = new float[2];

        public int SteamPuffs { get; private set; }
        public int Impacts { get; private set; }
        public int LastLantern { get; private set; } = -1;

        void Awake()
        {
            if (steam != null)
            {
                _steam = NewPlayer("Feel_Vapor_caldera");
                var f = (MMF_Particles)_steam.AddFeedback(typeof(MMF_Particles));
                f.Label = "Bocanada"; f.BoundParticleSystem = steam; f.Mode = MMF_Particles.Modes.Emit; f.EmitCount = steamCount;
                f.StopSystemOnInit = false; f.Timing.TimescaleMode = TimescaleModes.Unscaled;
                _steam.Initialization();
            }
            _lanterns = new MMF_Player[lanterns.Length];
            for (int i = 0; i < lanterns.Length; i++)
            {
                var p = _lanterns[i] = NewPlayer("Feel_Farol_" + i);
                if (lanterns[i].light != null)
                {
                    var l = (MMF_Light)p.AddFeedback(typeof(MMF_Light));
                    l.Label = "Parpadeo"; l.BoundLight = lanterns[i].light; l.Mode = MMF_Light.Modes.OverTime; l.Duration = 0.45f;
                    l.StartsOff = false; l.DisableOnStop = false; l.RelativeValues = true; l.AllowAdditivePlays = false;
                    l.ModifyColor = false; l.ModifyRange = false; l.ModifyShadowStrength = false; l.ModifyIntensity = true;
                    l.IntensityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.08f, 1f), new Keyframe(0.22f, 0.25f), new Keyframe(0.34f, 0.7f), new Keyframe(1f, 0f));
                    l.RemapIntensityZero = 0f; l.RemapIntensityOne = lanterns[i].light.intensity * flash;
                    l.Timing.TimescaleMode = TimescaleModes.Unscaled;
                }
                if (lanterns[i].body != null)
                {
                    var s = (MMF_Scale)p.AddFeedback(typeof(MMF_Scale));
                    s.Label = "Sacudida"; s.AnimateScaleTarget = lanterns[i].body; s.Mode = MMF_Scale.Modes.Additive; s.UniformScaling = true;
                    s.AnimateScaleDuration = 0.3f; s.Timing.TimescaleMode = TimescaleModes.Unscaled;
                    s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1f), new Keyframe(0.5f, -0.4f), new Keyframe(1f, 0f)));
                    s.RemapCurveZero = 0f; s.RemapCurveOne = 0.03f * lanterns[i].body.localScale.x;
                }
                p.Initialization();
            }
            _nextSteam = Time.time + UnityEngine.Random.Range(2f, 4f);
        }

        MMF_Player NewPlayer(string label)
        {
            var go = new GameObject(label); go.transform.SetParent(transform, false);
            var p = go.AddComponent<MMF_Player>();
            p.InitializationMode = MMFeedbacks.InitializationModes.Script;
            p.ForceTimescaleMode = true; p.ForcedTimescaleMode = TimescaleModes.Unscaled; p.CanPlayWhileAlreadyPlaying = true;
            return p;
        }

        void Update()
        {
            if (_steam != null && Time.time >= _nextSteam)
            {
                _steam.PlayFeedbacks(); SteamPuffs++;
                _nextSteam = Time.time + UnityEngine.Random.Range(steamEvery.x, Mathf.Max(steamEvery.x, steamEvery.y));
            }
            if (driver == null) driver = FindAnyObjectByType<FixedStepDriver>();
            if (driver == null) return;
            var s = driver.State;
            if (s.Tick == _lastTick) return;
            int ticks = _lastTick < 0 ? 1 : Mathf.Max(1, s.Tick - _lastTick); _lastTick = s.Tick;
            float dt = ticks / (float)SimConstants.TickRate, radius = driver.Config.ArenaRadiusMm / 1000f;
            Check(0, s.P1, radius, dt); Check(1, s.P2, radius, dt);
        }

        void Check(int i, in FighterState f, float radius, float dt)
        {
            float x = f.PosX / 1000f, z = f.PosZ / 1000f, r = Mathf.Sqrt(x * x + z * z);
            // velocidad radial: la de la simulación (mm/tick; sigue apuntando hacia fuera aunque el borde ya recorte la posición)
            // o, si no la hay, la que se deduce del avance entre ticks
            float vSim = r > 0.01f ? (f.VelX * x + f.VelZ * z) / r * SimConstants.TickRate / 1000f : 0f;
            float vr = Mathf.Max(vSim, (r - _prevR[i]) / dt); _prevR[i] = r; _cool[i] -= dt;
            bool struck = f.StateId == FighterStateId.Hitstun || f.StateId == FighterStateId.Airborne || f.StateId == FighterStateId.Knockdown || f.StateId == FighterStateId.Thrown;
            if (struck && r >= radius - edgeMargin && vr > impactSpeed && _cool[i] <= 0f) { _cool[i] = 0.8f; ImpactAt(new Vector3(x, 0f, z)); }
        }

        /// <summary>Bocanada de vapor ahora (además de las que salen solas); para capturas y pruebas.</summary>
        public void Puff()
        {
            if (_steam == null) return;
            _steam.PlayFeedbacks(); SteamPuffs++; _nextSteam = Time.time + UnityEngine.Random.Range(steamEvery.x, Mathf.Max(steamEvery.x, steamEvery.y));
        }

        /// <summary>Choque contra la reja en <paramref name="point"/> (mundo): reacciona el farol más cercano.</summary>
        public void ImpactAt(Vector3 point)
        {
            Impacts++;
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < lanterns.Length; i++)
            {
                var t = lanterns[i].body != null ? lanterns[i].body : lanterns[i].light != null ? lanterns[i].light.transform : null; if (t == null) continue;
                var d = t.position - point; d.y = 0f; float dd = d.sqrMagnitude; if (dd < bd) { bd = dd; best = i; }
            }
            if (best < 0) return;
            LastLantern = best; _lanterns[best].PlayFeedbacks();
        }
    }
}
