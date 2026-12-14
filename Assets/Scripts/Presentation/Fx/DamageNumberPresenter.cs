using System.Collections.Generic;
using DamageNumbersPro;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Estilo del número: el mismo orden que <see cref="HitTier"/> (ligero, medio, fuerte, crítico = contraataque, final).</summary>
    public enum DamageNumberKind { Light, Medium, Heavy, Critical, Final }

    /// <summary>Qué número mostrar por un golpe y dónde (puro, sin escena salvo la cámara que se le pase).</summary>
    public static class DamageNumberLogic
    {
        public const int Count = 5;
        static readonly string[] Names = { "FM_Damage_Light", "FM_Damage_Medium", "FM_Damage_Heavy", "FM_Damage_Critical", "FM_Damage_Final" };
        public static string PrefabName(DamageNumberKind k) => Names[(int)k];

        /// <summary>
        /// Solo daño realmente restado: golpes que conectan y, en el Dominio, el daño residual de un bloqueo (con los brazos quebrados);
        /// nunca fallos, parry, agarres sin daño ni bloqueos que no cuestan vida.
        /// </summary>
        public static bool ShouldShow(in HitEvent e) => (e.Result == HitResult.Hit || e.Result == HitResult.Blocked) && e.Damage > 0;

        /// <summary>Por <see cref="CombatTiers.Tier"/>: final, contraataque, fuerte, medio o ligero según el daño real.</summary>
        public static DamageNumberKind Kind(in HitEvent e) => (DamageNumberKind)(int)CombatTiers.Tier(e);

        /// <summary>Clave única del impacto: el mismo golpe re-simulado o retransmitido no repite número.</summary>
        public static long Key(in HitEvent e) => ((long)e.Tick << 4) | ((long)(e.Attacker & 1) << 1) | (long)(e.Defender & 1);

        /// <summary>
        /// Punto de partida: el centro de la hitbox (mm → m), un poco por encima para no tapar el contacto. El del golpe final va algo
        /// más bajo: la cámara del KO rodea al derrotado mirando bajo.
        /// </summary>
        public static Vector3 Position(in HitEvent e, DamageNumberKind k)
            => new Vector3(e.PointX, e.PointY, e.PointZ) * 0.001f + Vector3.up * (k == DamageNumberKind.Final ? -0.15f : 0.08f);

        /// <summary>Zona de la pantalla donde puede vivir un número: lejos de los bordes y por debajo de la franja del HUD (vida, retratos, tiempo).</summary>
        public static readonly Rect SafeViewport = Rect.MinMaxRect(0.06f, 0.12f, 0.94f, 0.74f);

        /// <summary>Separación lateral respecto al impacto (m): el número sale junto a la cara del que recibe, no encima.</summary>
        public const float SideOffset = 0.24f;

        /// <summary>
        /// Lleva el número a <paramref name="safe"/> sin cambiar su profundidad, contando con lo que sube durante su vida
        /// (<paramref name="rise"/>, en metros): así nunca acaba bajo las barras de vida ni fuera de la pantalla. Sin cámara, o con el
        /// punto detrás de ella, no lo toca.
        /// </summary>
        public static Vector3 KeepInView(Vector3 world, Camera cam, float rise, Rect safe)
        {
            if (cam == null) return world;
            var vp = cam.WorldToViewportPoint(world);
            if (vp.z <= 0.1f) return world;
            float riseVp = cam.WorldToViewportPoint(world + Vector3.up * Mathf.Max(0f, rise)).y - vp.y;
            float x = Mathf.Clamp(vp.x, safe.xMin, safe.xMax);
            float y = Mathf.Clamp(vp.y, safe.yMin, Mathf.Max(safe.yMin, safe.yMax - Mathf.Max(0f, riseVp)));
            if (Mathf.Abs(x - vp.x) < 1e-4f && Mathf.Abs(y - vp.y) < 1e-4f) return world;
            return cam.ViewportToWorldPoint(new Vector3(x, y, vp.z));
        }

        /// <summary>Punto final: el de partida, apartado de la cara hacia el lado contrario al atacante (en ejes de cámara) y dentro de la zona segura.</summary>
        public static Vector3 Place(Vector3 start, Vector3 attacker, Vector3 defender, Camera cam, float rise)
        {
            if (cam == null) return start;
            var right = cam.transform.right; right.y = 0f;
            if (right.sqrMagnitude > 1e-6f)
            {
                right.Normalize();
                float side = Mathf.Sign(Vector3.Dot(defender - attacker, right));
                if (side == 0f) side = 1f;
                start += right * side * SideOffset;
            }
            return KeepInView(start, cam, rise, SafeViewport);
        }

        /// <summary>
        /// Un número ya en pantalla, con la cámara de este fotograma: si la cámara se movió (acercamiento del K.O., encuadre de la
        /// victoria) y el número salió de <paramref name="safe"/>, lo devuelve a ella reservando lo que le queda por subir
        /// (<paramref name="target"/> es donde acabará su subida). Devuelve false si no hace falta tocarlo.
        /// </summary>
        public static bool Reframe(Vector3 position, Vector3 target, Camera cam, Rect safe, out Vector3 reframed)
        {
            reframed = KeepInView(position, cam, Mathf.Max(0f, target.y - position.y), safe);
            return reframed != position;
        }

        /// <summary>
        /// La zona segura para lo que se dibuja ahora de ese número: la de siempre sin la franja de arriba que necesitará para acabar
        /// de subir (medida a su profundidad real, no a la del plano cercano donde DNP lo dibuja).
        /// </summary>
        public static Rect SafeFor(Vector3 position, Vector3 target, Camera cam, Rect safe)
        {
            if (cam == null) return safe;
            var vp = cam.WorldToViewportPoint(position);
            if (vp.z <= 0.1f) return safe;
            float riseVp = Mathf.Max(0f, cam.WorldToViewportPoint(position + Vector3.up * Mathf.Max(0f, target.y - position.y)).y - vp.y);
            return Rect.MinMaxRect(safe.xMin, safe.yMin, safe.xMax, Mathf.Max(safe.yMin, safe.yMax - riseVp));
        }
    }

    /// <summary>
    /// Damage Numbers Pro integrado con el daño real (2026-11-24): escucha los golpes confirmados del driver (ya sin duplicados por
    /// re-simulación) y lanza el número del daño realmente restado (<see cref="HitEvent.Damage"/>). No calcula ni altera nada del combate.
    /// Prefabs propios en <c>Resources/DamageNumbers</c> (copias ajustadas de las demos de DNP, con pooling); opción «Números de daño».
    /// Los números viven en el mundo: mientras están en pantalla se mantienen en la zona segura aunque la cámara se mueva (se corrige en
    /// <see cref="LateUpdate"/>, que va después de la cámara de combate y de DNP por el orden de ejecución).
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class DamageNumberPresenter : MonoBehaviour
    {
        public const string Folder = "DamageNumbers/";

        readonly DamageNumber[] _prefabs = new DamageNumber[DamageNumberLogic.Count];
        readonly HashSet<long> _shown = new HashSet<long>();
        readonly Queue<long> _order = new Queue<long>();
        readonly List<DamageNumber> _alive = new List<DamageNumber>(8);
        FixedStepDriver _driver;
        bool _subscribed;
        int _lastTick = int.MaxValue;

        public int Spawned { get; private set; }
        public int Duplicates { get; private set; }
        public int LastValue { get; private set; } = -1;
        public DamageNumberKind LastKind { get; private set; }
        public Vector3 LastPosition { get; private set; }
        public DamageNumber LastNumber { get; private set; }
        public int Loaded { get; private set; }
        /// <summary>Fotogramas en los que un número vivo tuvo que volver a la zona segura porque se movió la cámara (diagnóstico y pruebas).</summary>
        public int Reframes { get; private set; }

        public void Configure(FixedStepDriver driver)
        {
            if (_subscribed && _driver != null) _driver.HitOccurred -= OnHit;
            _driver = driver;
            if (driver != null) { driver.HitOccurred += OnHit; _subscribed = true; }
            if (Loaded == 0) Load();
        }

        void Load()
        {
            for (int i = 0; i < DamageNumberLogic.Count; i++)
            {
                _prefabs[i] = Resources.Load<DamageNumber>(Folder + DamageNumberLogic.PrefabName((DamageNumberKind)i));
                if (_prefabs[i] == null) continue;
                Loaded++;
                if (_prefabs[i].enablePooling) _prefabs[i].PrewarmPool();
            }
        }

        void OnDestroy()
        {
            if (_subscribed && _driver != null) _driver.HitOccurred -= OnHit;
        }

        void Update()
        {
            if (_driver == null) return;
            int t = _driver.State.Tick;
            if (t < _lastTick) Clear(); // revancha o reinicio: claves nuevas
            _lastTick = t;
        }

        /// <summary>
        /// Después de mover la cámara y de que DNP coloque sus números, el que se haya salido de la zona segura vuelve a ella:
        /// 1) su posición en el mundo, de la que parte DNP en sus próximas actualizaciones (reservando lo que le queda por subir);
        /// 2) lo que se dibuja en este fotograma: DNP lo recoloca en su propio LateUpdate desde su última actualización, que no llega
        /// en cada fotograma, y lo acerca al plano cercano en la misma dirección para verlo a través de los luchadores (se conserva esa
        /// profundidad). Así no hay ni un fotograma sobre el HUD ni saltos entre actualizaciones.
        /// </summary>
        void LateUpdate()
        {
            if (_alive.Count == 0) return;
            var cam = Camera.main;
            var safe = DamageNumberLogic.SafeViewport;
            for (int i = _alive.Count - 1; i >= 0; i--)
            {
                var n = _alive[i];
                if (n == null || !n.isActiveAndEnabled) { _alive.RemoveAt(i); continue; }
                if (cam == null) continue;
                bool moved = false;
                if (DamageNumberLogic.Reframe(n.position, n.GetTargetPosition(), cam, safe, out var fixedPos)) { n.position = fixedPos; moved = true; }

                var tr = n.transform;
                var draw = cam.WorldToViewportPoint(tr.position);
                var room = DamageNumberLogic.SafeFor(n.position, n.GetTargetPosition(), cam, safe);
                if (draw.z > 0f && (draw.x < room.xMin || draw.x > room.xMax || draw.y < room.yMin || draw.y > room.yMax))
                {
                    tr.position = cam.ViewportToWorldPoint(new Vector3(Mathf.Clamp(draw.x, room.xMin, room.xMax), Mathf.Clamp(draw.y, room.yMin, room.yMax), draw.z));
                    moved = true;
                }
                if (moved) Reframes++;
            }
        }

        public void Clear()
        {
            _shown.Clear();
            _order.Clear();
        }

        /// <summary>Muestra el número de un golpe (también lo usan las pruebas). Devuelve false si no corresponde o ya se mostró.</summary>
        public bool Show(in HitEvent e)
        {
            if (!GameSettings.DamageNumbers || !DamageNumberLogic.ShouldShow(e)) return false;
            long key = DamageNumberLogic.Key(e);
            if (!_shown.Add(key)) { Duplicates++; return false; }
            _order.Enqueue(key);
            while (_order.Count > 256) _shown.Remove(_order.Dequeue());

            var kind = DamageNumberLogic.Kind(e);
            var prefab = _prefabs[(int)kind] ?? _prefabs[(int)DamageNumberKind.Light];
            if (prefab == null) return false;
            var pos = DamageNumberLogic.Position(e, kind);
            if (_driver != null)
            {
                var s = _driver.State;
                var atk = (e.Attacker & 1) == 0 ? s.P1 : s.P2;
                var def = (e.Defender & 1) == 0 ? s.P1 : s.P2;
                pos = DamageNumberLogic.Place(pos, new Vector3(atk.PosX, 0f, atk.PosZ) * 0.001f, new Vector3(def.PosX, 0f, def.PosZ) * 0.001f,
                    Camera.main, prefab.enableLerp ? prefab.lerpSettings.maxY : 0f);
            }
            LastNumber = prefab.Spawn(pos, e.Damage);
            if (LastNumber != null && !_alive.Contains(LastNumber)) _alive.Add(LastNumber);
            LastValue = e.Damage;
            LastKind = kind;
            LastPosition = pos;
            Spawned++;
            return true;
        }

        void OnHit(HitEvent e) => Show(e);
    }
}
