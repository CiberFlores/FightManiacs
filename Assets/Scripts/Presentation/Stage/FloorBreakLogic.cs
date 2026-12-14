using System;
using System.Collections.Generic;
using FightManiacs.Sim;

namespace FightManiacs.Presentation
{
    public enum FloorSurface { Dry = 0, Wet = 1, Puddle = 2 }

    /// <summary>Cómo llegó el cuerpo al suelo.</summary>
    public enum FloorImpactKind
    {
        /// <summary>Lanzado al aire, cae y queda tumbado (Airborne → Knockdown).</summary>
        AirLanding = 0,
        /// <summary>Estrellado contra el suelo por un golpe de rebote: aterriza tras rebotar, con la fuerza del estrellado.</summary>
        BoundSlam = 1,
        /// <summary>Derribado desde de pie (barrido, agarre): el cuerpo toca el suelo unos frames después.</summary>
        Knockdown = 2,
        /// <summary>Caída del K.O. (el juego ya le pone sonido, sacudida y polvo).</summary>
        KoFall = 3,
    }

    public struct FloorImpact
    {
        public int Player, Tick;
        /// <summary>Punto del suelo donde golpea el cuerpo, en mm de la simulación.</summary>
        public int X, Z;
        /// <summary>Fuerza de la caída, 0..1.</summary>
        public float Force;
        public FloorImpactKind Kind;
        public bool Breaks => Force >= FloorBreakLogic.BreakForce;
    }

    /// <summary>Cuánto efecto corresponde a una caída según su fuerza y la superficie.</summary>
    public struct FloorBreakPlan
    {
        public int Chunks, Chips, Dust, Splash;
        public float CrackRadius, ShakeAmplitude, ShakeSeconds, Volume;
    }

    /// <summary>
    /// Mapa de superficies de una zona de losas (rectángulo en el plano XZ, en metros): seco, húmedo o charco. Lo usan a la vez
    /// la pintura de la textura y la respuesta del efecto, así lo que se ve y lo que pasa coinciden.
    /// </summary>
    public struct FloorSurfaceMap
    {
        public float MinX, MinZ, SizeX, SizeZ;
        /// <summary>A partir de esta X la losa está húmeda (el borde es irregular).</summary>
        public float WetFromX;
        /// <summary>Charcos: (x, z, radio) en metros.</summary>
        public UnityEngine.Vector3[] Puddles;
        /// <summary>Anchura del cerco húmedo alrededor de cada charco, en radios del charco (0 = sin cerco).</summary>
        public float DampHalo;

        public bool Contains(float x, float z) => x >= MinX && x <= MinX + SizeX && z >= MinZ && z <= MinZ + SizeZ;

        /// <summary>0 = seco, 1 = húmedo; transición de medio metro con borde ondulado.</summary>
        public float Wetness(float x, float z)
        {
            float edge = x + 0.35f * (float)Math.Sin(z * 2.1f) + 0.2f * (float)Math.Sin(z * 5.3f + 1f);
            float t = (edge - (WetFromX - 0.25f)) / 0.5f;
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * (3f - 2f * t);
        }

        /// <summary>0 fuera del charco; sube hasta 1 en su centro (borde irregular).</summary>
        public float PuddleDepth(float x, float z)
        {
            float best = 0f;
            if (Puddles == null) return 0f;
            for (int i = 0; i < Puddles.Length; i++)
            {
                float dx = x - Puddles[i].x, dz = (z - Puddles[i].y) * 1.35f, r = Puddles[i].z;
                float wobble = 1f + 0.12f * (float)Math.Sin(Math.Atan2(dz, dx) * 3f + i * 1.7f);
                float d = (float)Math.Sqrt(dx * dx + dz * dz) / (r * wobble);
                if (d < 1f) best = Math.Max(best, 1f - d);
            }
            return best;
        }

        /// <summary>Humedad alrededor de los charcos: 1 en su orilla y baja hasta 0 al acabar el cerco.</summary>
        public float Damp(float x, float z)
        {
            if (Puddles == null || DampHalo <= 0f) return 0f;
            float best = 0f;
            for (int i = 0; i < Puddles.Length; i++)
            {
                float dx = x - Puddles[i].x, dz = (z - Puddles[i].y) * 1.35f, r = Puddles[i].z;
                float wobble = 1f + 0.12f * (float)Math.Sin(Math.Atan2(dz, dx) * 3f + i * 1.7f);
                float d = (float)Math.Sqrt(dx * dx + dz * dz) / (r * wobble);
                float k = 1f - (d - 1f) / DampHalo;
                if (k > best) best = k;
            }
            return best < 0f ? 0f : best > 1f ? 1f : best;
        }

        public FloorSurface Kind(float x, float z)
            => PuddleDepth(x, z) > 0f ? FloorSurface.Puddle : (Wetness(x, z) > 0.5f || Damp(x, z) > 0.35f) ? FloorSurface.Wet : FloorSurface.Dry;
    }

    /// <summary>
    /// Reglas de la rotura del piso por caída. Solo leen estados y eventos que ya existen en el combate; nada se añade a la
    /// simulación. Una caída es «fuerte» por la velocidad con la que el cuerpo llega al suelo o por el daño del golpe que derriba.
    /// De pie (caminar, correr, recibir un golpe sin caer) nunca hay impacto contra el suelo.
    /// </summary>
    public static class FloorBreakLogic
    {
        /// <summary>Desde esta fuerza la losa se rompe; por debajo, la caída es normal y la losa queda intacta.</summary>
        public const float BreakForce = 0.45f;
        /// <summary>Frames que tarda el cuerpo en tocar el suelo tras un derribo desde de pie.</summary>
        public const int KnockdownContactFrames = 8;
        /// <summary>El cuerpo cae hacia atrás: toca el suelo a esta distancia por detrás de los pies (mm).</summary>
        public const int BodyBackOffsetMm = 900;
        /// <summary>Un golpe cuenta como causa del derribo si ocurrió, como mucho, estos ticks antes.</summary>
        public const int HitMemoryTicks = 14;

        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        /// <summary>Velocidad vertical de llegada (mm/tick): 30 = caída corta de un malabar, 60–70 = lanzamiento o estrellado.</summary>
        public static float ForceFromSpeed(int downSpeed) => Clamp01((downSpeed - 20) / 60f);

        /// <summary>Daño real del golpe que derriba: un barrido (60) es una caída normal; 85 o más, fuerte.</summary>
        public static float ForceFromDamage(int damage) => Clamp01((damage - 30) / 90f);

        public static FloorBreakPlan Plan(float force, FloorSurface surface)
        {
            float f = Clamp01((force - BreakForce) / (1f - BreakForce));   // 0 justo al romper, 1 con la caída más fuerte
            var p = new FloorBreakPlan
            {
                Chunks = (int)Math.Round(4 + 8 * f),
                Chips = (int)Math.Round(8 + 16 * f),
                CrackRadius = 0.45f + 0.5f * f,
                ShakeAmplitude = 0.012f + 0.02f * f,
                ShakeSeconds = 0.12f + 0.1f * f,
                Volume = 0.6f + 0.4f * f,
            };
            int dust = (int)Math.Round(12 + 16 * f);
            switch (surface)
            {
                case FloorSurface.Dry: p.Dust = dust; break;
                case FloorSurface.Wet: p.Dust = (int)Math.Round(dust * 0.3f); break;       // el agua apelmaza el polvo
                default: p.Dust = 0; p.Splash = (int)Math.Round(16 + 26 * f); break;       // charco: salpica, no levanta polvo
            }
            return p;
        }
    }

    /// <summary>
    /// Detecta, tick a tick, el instante en que un cuerpo golpea el suelo. Cada contacto se entrega una sola vez
    /// (<see cref="SimEventDeduper"/>). Con reloj de red se puede pedir confirmación: el impacto se entrega unos ticks después y
    /// solo si el luchador sigue en el suelo, para no romper la losa por una predicción que luego se corrige.
    /// </summary>
    public sealed class FloorImpactDetector
    {
        struct Pending { public FloorImpact Impact; public int DueTick; }

        readonly FighterState[] _prev = new FighterState[2];
        readonly bool[] _fromAir = new bool[2];
        readonly int[] _hitDamage = new int[2], _hitTick = { int.MinValue, int.MinValue };
        readonly float[] _slamForce = new float[2];
        readonly FloorImpact[] _now = new FloorImpact[2];
        readonly int[] _nowTick = { int.MinValue, int.MinValue };
        readonly SimEventDeduper _seen = new SimEventDeduper();
        readonly List<Pending> _pending = new List<Pending>();
        bool _hasPrev;
        int _lastTick = int.MinValue;

        public void Reset()
        {
            _hasPrev = false; _lastTick = int.MinValue; _pending.Clear(); _seen.Clear();
            _fromAir[0] = _fromAir[1] = false; _hitTick[0] = _hitTick[1] = int.MinValue; _slamForce[0] = _slamForce[1] = 0f;
        }

        /// <summary>Apunta el golpe que recibió un luchador (para saber con qué fuerza lo derribaron).</summary>
        public void NoteHit(in HitEvent e)
        {
            if (e.Result != HitResult.Hit) return;
            int d = e.Defender & 1;
            _hitDamage[d] = e.Damage; _hitTick[d] = e.Tick;
        }

        /// <summary>Procesa un tick hacia delante y añade a <paramref name="output"/> los impactos que tocan ahora. Devuelve cuántos.</summary>
        public int Step(in SimState s, int koFallFrames, int confirmTicks, List<FloorImpact> output)
        {
            if (s.Tick <= _lastTick) Reset();
            _lastTick = s.Tick;
            int before = output.Count;

            for (int p = 0; p < 2; p++)
            {
                var cur = p == 0 ? s.P1 : s.P2;
                _nowTick[p] = int.MinValue;
                if (_hasPrev)
                {
                    var prev = _prev[p];
                    bool hit = Evaluate(prev, cur, p, s.Tick, koFallFrames, out var impact, out float slam);
                    _slamForce[p] = slam;
                    if (hit && _seen.Accept(s.Tick, 8 + p))
                    {
                        _nowTick[p] = s.Tick; _now[p] = impact;
                        if (confirmTicks <= 1) output.Add(impact);
                        else _pending.Add(new Pending { Impact = impact, DueTick = s.Tick + confirmTicks - 1 });
                    }
                    if (prev.StateId == FighterStateId.Airborne && cur.StateId == FighterStateId.Knockdown) _fromAir[p] = true;
                    else if (cur.StateId != FighterStateId.Knockdown) _fromAir[p] = false;
                }
                _prev[p] = cur;
            }
            _hasPrev = true;

            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (s.Tick < _pending[i].DueTick) continue;
                var im = _pending[i].Impact;
                var f = im.Player == 0 ? s.P1 : s.P2;
                bool down = f.StateId == FighterStateId.Knockdown || f.StateId == FighterStateId.KO || f.StateId == FighterStateId.Airborne;
                long dx = f.PosX - (long)im.X, dz = f.PosZ - (long)im.Z;
                if (down && dx * dx + dz * dz <= 1500L * 1500L) output.Add(im);   // sigue ahí: el impacto fue real
                _pending.RemoveAt(i);
            }
            _seen.Prune(s.Tick - 600);
            return output.Count - before;
        }

        /// <summary>
        /// Consulta sin efectos: ¿toca el suelo este luchador en el tick de <paramref name="s"/>? Vale tanto si ese tick ya se
        /// procesó con <see cref="Step"/> como si todavía no (otros efectos del juego pueden preguntar antes o después).
        /// </summary>
        public bool Peek(in SimState s, int player, int koFallFrames, out FloorImpact impact)
        {
            player &= 1;
            impact = default;
            if (s.Tick == _lastTick)
            {
                if (_nowTick[player] != s.Tick) return false;
                impact = _now[player];
                return true;
            }
            if (!_hasPrev || s.Tick != _lastTick + 1) return false;
            return Evaluate(_prev[player], player == 0 ? s.P1 : s.P2, player, s.Tick, koFallFrames, out impact, out _);
        }

        // Pura: no cambia nada. Devuelve en newSlam la fuerza de estrellado que queda pendiente tras este tick.
        bool Evaluate(in FighterState prev, in FighterState cur, int player, int tick, int koFallFrames, out FloorImpact impact, out float newSlam)
        {
            impact = new FloorImpact { Player = player, Tick = tick, X = cur.PosX, Z = cur.PosZ };
            int arriving = -(prev.VelY - SimConstants.GravityMmPerTick2);
            newSlam = cur.StateId != FighterStateId.Airborne && cur.StateId != FighterStateId.Knockdown ? 0f : _slamForce[player];

            if (prev.StateId == FighterStateId.Airborne && cur.StateId == FighterStateId.Airborne && prev.BoundState == 1 && cur.BoundState == 2)
            {
                // El golpe lo estrella y rebota. En la simulación el contacto es inmediato (un tick tras el golpe), cuando el cuerpo
                // aún se ve de pie: se guarda su fuerza y la losa se rompe cuando el cuerpo aterriza de verdad.
                newSlam = FloorBreakLogic.ForceFromSpeed(arriving);
                return false;
            }
            if (prev.StateId == FighterStateId.Airborne && cur.StateId == FighterStateId.Knockdown)
            {
                float landing = FloorBreakLogic.ForceFromSpeed(arriving);
                impact.Kind = newSlam > 0f ? FloorImpactKind.BoundSlam : FloorImpactKind.AirLanding;
                impact.Force = Math.Max(landing, newSlam);
                newSlam = 0f;
                return true;
            }
            bool recentHit = tick - _hitTick[player] <= FloorBreakLogic.HitMemoryTicks + FloorBreakLogic.KnockdownContactFrames;
            if (cur.StateId == FighterStateId.Knockdown && !_fromAir[player] && prev.StateId == FighterStateId.Knockdown
                && cur.StateFrame >= FloorBreakLogic.KnockdownContactFrames && prev.StateFrame < FloorBreakLogic.KnockdownContactFrames)
            {
                impact.Kind = FloorImpactKind.Knockdown;
                impact.Force = recentHit ? FloorBreakLogic.ForceFromDamage(_hitDamage[player]) : 0f;
                Back(ref impact, cur);
                return true;
            }
            if (cur.StateId == FighterStateId.KO && prev.StateId == FighterStateId.KO && cur.StateFrame >= koFallFrames && prev.StateFrame < koFallFrames)
            {
                impact.Kind = FloorImpactKind.KoFall;
                impact.Force = Math.Max(0.6f, recentHit ? FloorBreakLogic.ForceFromDamage(_hitDamage[player]) : 0f);
                Back(ref impact, cur);
                return true;
            }
            return false;
        }

        static void Back(ref FloorImpact impact, in FighterState f)
        {
            impact.X = f.PosX - f.FacingX * FloorBreakLogic.BodyBackOffsetMm / 1000;
            impact.Z = f.PosZ - f.FacingZ * FloorBreakLogic.BodyBackOffsetMm / 1000;
        }
    }
}
