using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Cantidad de sangre visual. Solo presentación: no cambia daño, estados ni checksum.</summary>
    public enum BloodLevel : int { Off = 0, Reduced = 1, Full = 2, Intense = 3 }

    /// <summary>Calidad de los efectos de combate: fija los presupuestos de partículas, manchas y fragmentos.</summary>
    public enum FxQuality : int { Low = 0, Medium = 1, High = 2 }

    /// <summary>Tipo de impacto para elegir el efecto. Sale del evento de la simulación (resultado, daño y banderas).</summary>
    public enum ImpactClass : int { Light, Heavy, Uppercut, Counter, Block, Ko }

    /// <summary>Límites duros de los efectos según la calidad.</summary>
    public struct FxBudget
    {
        public int BloodParticles;      // tope de partículas vivas de sangre (todos los sistemas)
        public int Stains;              // manchas simultáneas en el suelo
        public float StainSeconds;      // vida máxima de una mancha
        public int Fragments;           // fragmentos de suelo simultáneos
        public int Waves;               // ondas de impacto simultáneas
        public int Bursts;              // salpicaduras activas a la vez
        public bool ScreenBlood;
        public int DustScalePercent;    // 100 = el polvo de FeedbackSettings

        public static FxBudget For(FxQuality q)
        {
            switch (q)
            {
                case FxQuality.Low:
                    return new FxBudget { BloodParticles = 150, Stains = 10, StainSeconds = 10f, Fragments = 8, Waves = 2, Bursts = 3, ScreenBlood = false, DustScalePercent = 50 };
                case FxQuality.Medium:
                    return new FxBudget { BloodParticles = 800, Stains = 36, StainSeconds = 22f, Fragments = 16, Waves = 3, Bursts = 7, ScreenBlood = true, DustScalePercent = 80 };
                default:
                    return new FxBudget { BloodParticles = 1600, Stains = 64, StainSeconds = 35f, Fragments = 32, Waves = 4, Bursts = 12, ScreenBlood = true, DustScalePercent = 100 };
            }
        }

        /// <summary>El mayor presupuesto: los pools se reservan a este tamaño y el límite activo se aplica por calidad.</summary>
        public static FxBudget Max => For(FxQuality.High);
    }

    /// <summary>Lo que hay que reproducir por un impacto. Calculado desde el evento; nunca toca la simulación.</summary>
    public struct ImpactFxPlan
    {
        public ImpactClass Class;
        /// <summary>0 (rozón) a 1 (KO).</summary>
        public float Intensity;
        public int Drops;       // gotas pequeñas
        public int Spray;       // salpicadura rápida direccional
        public int Stains;      // manchas en el suelo
        public float WaveSize;  // radio de la onda de impacto (m); 0 = ninguna
        public float WaveAlpha;
        public bool GroundDust; // polvo bajo los pies
        public Vector3 Direction; // dirección de salida de la sangre (unitaria)
        public bool HasBlood => Drops + Spray + Stains > 0;
    }

    /// <summary>Planificación pura (sin escena): clasifica el golpe y reparte la intensidad según daño, tipo y ajustes.</summary>
    public static class ImpactFxPlanner
    {
        public const int HeavyDamage = 70;
        public const float CriticalHealthFraction = 0.25f;

        public static ImpactClass Classify(in HitEvent e)
        {
            if (e.Ko) return ImpactClass.Ko;
            // El agarre que conecta todavía no hace daño (lo hace el golpe que lo resuelve): sin sangre, como un bloqueo.
            if (e.Result == HitResult.Blocked || e.Result == HitResult.Parried || e.Result == HitResult.Escaped || e.Result == HitResult.Thrown) return ImpactClass.Block;
            if (e.Launched) return ImpactClass.Uppercut;
            if (e.CounterHit) return ImpactClass.Counter;
            return e.Damage >= HeavyDamage ? ImpactClass.Heavy : ImpactClass.Light;
        }

        public static float Intensity(in HitEvent e)
        {
            var c = Classify(e);
            if (c == ImpactClass.Block) return 0f;
            if (c == ImpactClass.Ko) return 1f;
            float v = Mathf.Clamp01(e.Damage / 100f);
            if (c == ImpactClass.Counter) v += 0.15f;
            if (c == ImpactClass.Uppercut) v += 0.10f;
            return Mathf.Clamp01(v);
        }

        /// <param name="attackerToDefender">Dirección horizontal del golpe (no hace falta que sea unitaria).</param>
        public static ImpactFxPlan Plan(in HitEvent e, Vector3 attackerToDefender, BloodLevel blood, in FxBudget budget)
        {
            var c = Classify(e);
            float i = Intensity(e);

            var flat = new Vector3(attackerToDefender.x, 0f, attackerToDefender.z);
            flat = flat.sqrMagnitude < 1e-6f ? Vector3.forward : flat.normalized;
            float up = Lift(e, c);

            var plan = new ImpactFxPlan
            {
                Class = c,
                Intensity = i,
                Direction = (flat + Vector3.up * up).normalized,
                WaveSize = WaveRadius(c),
                WaveAlpha = c == ImpactClass.Block ? 0.18f : 0.22f + 0.2f * i,
                GroundDust = c == ImpactClass.Heavy || c == ImpactClass.Uppercut || c == ImpactClass.Counter || c == ImpactClass.Ko,
            };

            if (c != ImpactClass.Block && blood != BloodLevel.Off)
            {
                float k = blood == BloodLevel.Reduced ? 0.4f : blood == BloodLevel.Intense ? 1.6f : 1f;
                plan.Drops = Mathf.RoundToInt(Mathf.Lerp(4f, 22f, i) * k); // más sangre (petición del usuario)
                // Intensa: la salpicadura direccional empieza antes (golpes medios) y hay más manchas, siempre dentro del presupuesto.
                plan.Spray = i >= (blood == BloodLevel.Intense ? 0.3f : 0.45f) ? Mathf.RoundToInt(Mathf.Lerp(14f, 70f, i) * k) : 0;
                plan.Stains = i >= 0.25f ? Mathf.Min(1 + (int)(i * 5f), blood == BloodLevel.Reduced ? 1 : blood == BloodLevel.Intense ? 9 : 6) : 0;
                plan.Drops = Mathf.Min(plan.Drops, budget.BloodParticles / 8);
                plan.Spray = Mathf.Min(plan.Spray, budget.BloodParticles / 5);
                plan.Stains = Mathf.Min(plan.Stains, budget.Stains);
            }
            return plan;
        }

        /// <summary>
        /// Componente vertical de la salida de la sangre (2026-11-24): un lanzamiento la proyecta hacia arriba, el KO un poco menos;
        /// el golpe que rebota al rival contra el suelo (reacción Bound, golpes descendentes) la lleva hacia abajo; por altura, el alto
        /// sale algo hacia arriba, el medio casi recto y el bajo rasante.
        /// </summary>
        public static float Lift(in HitEvent e, ImpactClass c)
        {
            if (c == ImpactClass.Uppercut) return 0.9f;
            if (e.Reaction == ReactionKind.Bound) return -0.6f;
            if (c == ImpactClass.Ko) return 0.5f;
            return e.Height == MoveHeight.Low ? 0.05f : e.Height == MoveHeight.Mid ? 0.15f : 0.3f;
        }

        static float WaveRadius(ImpactClass c)
        {
            switch (c)
            {
                case ImpactClass.Block: return 0.30f;
                case ImpactClass.Light: return 0.40f;
                case ImpactClass.Heavy: return 0.65f;
                case ImpactClass.Uppercut: return 0.75f;
                case ImpactClass.Counter: return 0.85f;
                default: return 1.2f;
            }
        }

        /// <summary>Hay que mostrar sangre en pantalla: el golpe hirió al defensor y su vida ha quedado en nivel crítico (sin KO: ahí ya hay otro efecto).</summary>
        public static bool ScreenBloodTriggered(in HitEvent e, int maxHealth)
            => e.Result == HitResult.Hit && e.Damage > 0 && e.DefenderHealth > 0
               && e.DefenderHealth <= maxHealth * CriticalHealthFraction;

        /// <summary>Intensidad de la sangre en pantalla (0.35–1): más cuanto más crítica la vida y más fuerte el golpe.</summary>
        public static float ScreenBloodIntensity(in HitEvent e, int maxHealth)
        {
            float low = 1f - Mathf.Clamp01(e.DefenderHealth / (maxHealth * CriticalHealthFraction));
            return Mathf.Clamp01(0.35f + 0.4f * low + 0.25f * Mathf.Clamp01(e.Damage / 100f));
        }

        /// <summary>Fuerza de un impacto contra el suelo (0–1): el KO es máximo; un derribo normal, medio.</summary>
        public static float GroundImpactStrength(bool ko) => ko ? 1f : 0.55f;
    }
}
