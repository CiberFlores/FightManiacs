using FightManiacs.Sim;

namespace FightManiacs.Presentation
{
    /// <summary>Lo que hay que reproducir por un impacto. Se calcula a partir del evento y los ajustes; no toca la simulación.</summary>
    public struct HitFeedbackPlan
    {
        public float HitStopSeconds;
        public float ShakeAmplitude;
        public float ShakeSeconds;
        public RumbleSettings AttackerRumble;
        public RumbleSettings DefenderRumble;
        public int SparkCount;
        public bool Blocked;
        public bool Ko;
        /// <summary>Retroceso visual del que recibe (m): el cuerpo se va hacia atrás y vuelve (solo presentación).</summary>
        public float RecoilMeters;
        /// <summary>Golpe de zoom de la cámara (grados de campo de visión que se cierran y vuelven).</summary>
        public float PunchDegrees;
        /// <summary>Cámara lenta breve tras los golpes más fuertes (s; 0 = sin ella).</summary>
        public float SlowMoSeconds;
        /// <summary>Destello blanco del que recibe (s).</summary>
        public float FlashSeconds;
    }

    /// <summary>Cálculo del feedback (puro, sin Unity), para poder probarlo en EditMode.</summary>
    public static class FeedbackLogic
    {
        /// <summary>
        /// Los golpes que conectan se intensifican según su daño; los lanzamientos y los counter hits aún más (×1,25).
        /// Bloqueos y KO usan su valor tal cual.
        /// </summary>
        public static float DamageScale(in HitEvent e)
        {
            if (e.Result != HitResult.Hit || e.Ko) return 1f;

            float scale = 0.7f + 0.6f * Clamp01(e.Damage / 90f);
            if (e.CounterHit || e.Launched) scale *= 1.25f;
            return scale;
        }

        /// <summary>
        /// Frames de pausa de impacto (2026-11-22, «golpes con más impacto»): un golpe que conecta para más cuanto más daño hace
        /// (de ×0,75 en un jab a ×1,7 en un golpe de 90+) y los counter hit y lanzamientos suman 3 frames; bloqueo y KO, los suyos.
        /// </summary>
        public static float HitStopFrames(in HitEvent e, in ImpactFeedback category)
        {
            if (e.Result != HitResult.Hit || e.Ko) return category.hitStopFrames;
            float k = 0.75f + 0.95f * Clamp01(e.Damage / 90f);
            return category.hitStopFrames * k + (e.CounterHit || e.Launched ? 3f : 0f);
        }

        /// <summary>Golpe fuerte: <see cref="CombatTiers.HeavyDamage"/>+ de daño (75), counter hit o lanzamiento.</summary>
        public static bool IsHeavy(in HitEvent e) => e.Result == HitResult.Hit && (e.Damage >= CombatTiers.HeavyDamage || e.CounterHit || e.Launched);

        public static HitFeedbackPlan PlanHit(in HitEvent e, in FeedbackSettings s)
        {
            ImpactFeedback category = e.Ko ? s.ko : e.Result != HitResult.Hit ? s.block : s.hit; // bloqueo y parry: sin daño
            float scale = DamageScale(e);
            bool hit = e.Result == HitResult.Hit;
            float power = Clamp01(e.Damage / 100f);

            return new HitFeedbackPlan
            {
                HitStopSeconds = s.hitStop ? HitStopFrames(e, category) / SimConstants.TickRate : 0f,
                RecoilMeters = e.Ko ? 0.3f : hit ? 0.05f + 0.17f * power + (e.CounterHit ? 0.05f : 0f) : 0.03f,
                PunchDegrees = s.cameraShake ? (e.Ko ? 4.5f : hit ? 0.6f + 2.6f * power * (e.CounterHit || e.Launched ? 1.3f : 1f) : 0.4f) : 0f,
                SlowMoSeconds = !e.Ko && IsHeavy(e) && (e.CounterHit || e.Launched || e.Damage >= 90) ? 0.22f : 0f,
                FlashSeconds = hit ? 0.07f + 0.05f * power : 0f,
                ShakeAmplitude = s.cameraShake ? category.shakeAmplitude * scale : 0f,
                ShakeSeconds = s.cameraShake ? category.shakeSeconds : 0f,
                AttackerRumble = s.rumble ? Scale(category.attackerRumble, scale) : default,
                DefenderRumble = s.rumble ? Scale(category.defenderRumble, scale) : default,
                SparkCount = s.impactSparks ? (int)(category.sparks * scale + 0.5f) : 0,
                Blocked = e.Result != HitResult.Hit,
                Ko = e.Ko,
            };
        }

        static RumbleSettings Scale(in RumbleSettings r, float scale)
            => new RumbleSettings(Clamp01(r.low * scale), Clamp01(r.high * scale), r.seconds);

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>
    /// Sacudida de cámara: un desplazamiento aleatorio (determinista) cuya amplitud decae hasta cero. Un impacto
    /// más fuerte sustituye al actual; uno más débil no lo interrumpe.
    /// </summary>
    public sealed class CameraShake
    {
        float _amplitude, _duration, _time;
        uint _noise = 2463534242u;

        /// <summary>Amplitud actual (decae con el cuadrado del tiempo restante).</summary>
        public float Intensity
        {
            get
            {
                if (_duration <= 0f) return 0f;
                float remaining = 1f - _time / _duration;
                return remaining <= 0f ? 0f : _amplitude * remaining * remaining;
            }
        }

        public bool Active => _duration > 0f;

        public void Trigger(float amplitude, float seconds)
        {
            if (amplitude <= 0f || seconds <= 0f) return;
            if (amplitude < Intensity) return;

            _amplitude = amplitude;
            _duration = seconds;
            _time = 0f;
        }

        public void Evaluate(float deltaSeconds, out float x, out float y)
        {
            if (_duration <= 0f)
            {
                x = y = 0f;
                return;
            }

            float a = Intensity;
            _time += deltaSeconds;
            if (_time >= _duration)
            {
                _amplitude = 0f;
                _duration = 0f;
                _time = 0f;
                x = y = 0f;
                return;
            }

            x = a * Next();
            y = a * Next();
        }

        public void Reset()
        {
            _amplitude = _duration = _time = 0f;
        }

        // xorshift32 → [-1, 1]
        float Next()
        {
            _noise ^= _noise << 13;
            _noise ^= _noise >> 17;
            _noise ^= _noise << 5;
            return (_noise & 0xFFFFFF) / (float)0x7FFFFF - 1f;
        }
    }

    /// <summary>
    /// Vibración de un mando: un pulso con intensidad que decae. Un pulso más fuerte sustituye al actual y uno más
    /// débil no lo interrumpe. <see cref="Update"/> devuelve true mientras haya que enviar valores al mando
    /// (incluida una última vez con ceros al terminar).
    /// </summary>
    public sealed class RumbleChannel
    {
        float _low, _high, _total, _remaining;
        bool _wasActive;

        public float CurrentStrength => _total <= 0f || _remaining <= 0f
            ? 0f
            : System.Math.Max(_low, _high) * (_remaining / _total);

        public void Pulse(in RumbleSettings r)
        {
            if (r.seconds <= 0f || r.Strength <= 0f) return;
            if (r.Strength < CurrentStrength) return;

            _low = r.low;
            _high = r.high;
            _total = r.seconds;
            _remaining = r.seconds;
        }

        public bool Update(float deltaSeconds, out float low, out float high)
        {
            if (_remaining > 0f)
            {
                float factor = _remaining / _total;
                low = _low * factor;
                high = _high * factor;
                _remaining -= deltaSeconds;
                _wasActive = true;
                return true;
            }

            low = high = 0f;
            if (!_wasActive) return false;

            _wasActive = false; // un último envío con ceros
            return true;
        }

        public void Stop()
        {
            _remaining = 0f;
        }
    }
}
