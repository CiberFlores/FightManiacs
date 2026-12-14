using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Reglas puras de la sangre sobre el cuerpo: qué zona sangra con cada golpe y cuánto.</summary>
    public static class BloodLogic
    {
        public const int Head = 0, Torso = 1, Arms = 2, Legs = 3;

        /// <summary>Zona del cuerpo del golpe: la del sistema Dominio si la hay; si no, por la altura del impacto.</summary>
        public static int ZoneOf(in HitEvent e)
        {
            if (e.Zone > 0) return Mathf.Clamp(e.Zone - 1, 0, 3);
            if (e.Height == MoveHeight.Low) return Legs;
            if (e.PointY >= 1450) return Head;
            if (e.PointY >= 850) return Torso;
            return Legs;
        }

        /// <summary>Sangre que añade un golpe (0..1 de la zona): ~4 golpes fuertes la cubren; contragolpes y KO más.</summary>
        public static float Amount(in HitEvent e)
        {
            if (e.Result != HitResult.Hit || e.Damage <= 0) return 0f;
            float a = e.Damage / 300f; // cinematográfica (2026-11-22): sangra menos por golpe, se acumula con el combate
            if (e.CounterHit) a *= 1.3f;
            if (e.Ko) a *= 1.5f;
            return Mathf.Min(a, 0.45f);
        }

        /// <summary>Sangre mínima de una zona para que el luchador empiece a gotear.</summary>
        public const float DripThreshold = 0.25f;

        /// <summary>Segundos entre gotas: de 1,6 s con poca sangre a 0,25 s con la zona empapada.</summary>
        public static float DripInterval(float zoneBlood) => Mathf.Lerp(1.6f, 0.25f, Mathf.InverseLerp(DripThreshold, 1f, zoneBlood));

        /// <summary>Tope de sangre por zona según la opción de sangre (Off = nada, Reducida = poca; Normal e Intensa = todo).</summary>
        public static float Cap(BloodLevel level) => level >= BloodLevel.Full ? 1f : level == BloodLevel.Reduced ? 0.45f : 0f;

        /// <summary>
        /// Aplica un golpe a las cuatro zonas: la golpeada recibe la sangre y la que está debajo un poco (chorrea: de la cabeza al
        /// torso, del torso a las piernas).
        /// </summary>
        public static Vector4 Apply(Vector4 zones, in HitEvent e)
        {
            float a = Amount(e);
            if (a <= 0f) return zones;
            int z = ZoneOf(e);
            zones[z] = Mathf.Min(1f, zones[z] + a);
            if (z == Head) zones[Torso] = Mathf.Min(1f, zones[Torso] + a * 0.35f);
            else if (z == Torso) zones[Legs] = Mathf.Min(1f, zones[Legs] + a * 0.15f);
            return zones;
        }
    }

    /// <summary>
    /// Sangre que se queda en el cuerpo del luchador (shader <c>FightManiacs/FighterBlood</c>): cada golpe limpio mancha la zona
    /// golpeada y chorrea hacia abajo; recién hecha brilla húmeda y se va secando. Entre rondas las heridas se quedan a la mitad; en
    /// una partida nueva desaparecen. Respeta la opción de sangre (Off la quita entera). Solo presentación: lee los eventos ya
    /// deduplicados del driver. La malla se copia una vez con la posición de reposo y las zonas horneadas (ver <see cref="Bake"/>).
    /// </summary>
    public sealed class FighterBlood : MonoBehaviour
    {
        public const string ShaderName = "FightManiacs/FighterBlood";
        public const float DrySeconds = 9f, MinWet = 0.25f;

        static readonly int ZonesId = Shader.PropertyToID("_Zones");
        static readonly int WetId = Shader.PropertyToID("_Wet");
        static readonly int SeedId = Shader.PropertyToID("_Seed");
        static readonly Dictionary<Mesh, Mesh> Baked = new Dictionary<Mesh, Mesh>();
        static readonly HashSet<Mesh> Unbakeable = new HashSet<Mesh>();
        const string BakedSuffix = " (sangre)";

        Material _mat;
        FixedStepDriver _driver;
        int _player;
        Vector4 _zones;
        float _wet;
        int _round = -1;
        readonly List<Renderer> _attached = new List<Renderer>();
        float _dripClock;
        ImpactFxDirector _fx;
        float _fxLookup;
        /// <summary>Gotas que este luchador ha dejado caer (pruebas).</summary>
        public int DripsEmitted { get; private set; }

        // ---------- Lectura para pruebas ----------
        public bool Ready => _mat != null;
        public Vector4 Zones => _zones;
        public float Wet => _wet;
        public int AttachedCount => _attached.Count;
        public Material Material => _mat;

        public void Bind(FixedStepDriver driver, int player)
        {
            if (_driver != null) _driver.HitOccurred -= OnHit;
            _driver = driver;
            _player = player;
            _zones = Vector4.zero;
            _round = -1;
            if (_mat == null)
            {
                var shader = Shader.Find(ShaderName);
                if (shader == null) return; // sin shader: sin sangre en el cuerpo
                _mat = new Material(shader) { name = "FighterBlood (" + (player + 1) + ")", hideFlags = HideFlags.DontSave };
                _mat.SetFloat(SeedId, 13.7f * (player + 1));
            }
            if (_driver != null) _driver.HitOccurred += OnHit;
        }

        void OnHit(HitEvent e)
        {
            if ((e.Defender & 1) != _player || e.Result != HitResult.Hit) return;
            _zones = BloodLogic.Apply(_zones, e);
            _wet = 1f;
        }

        /// <summary>Cada frame desde la vista: ronda actual y renderers del modelo con huesos (las primitivas no sangran).</summary>
        public void Tick(int round, IReadOnlyList<Renderer> renderers, Animator animator)
        {
            if (_mat == null) return;
            if (round != _round)
            {
                if (_round >= 0 && round > _round) _zones *= 0.5f; // las heridas de la ronda anterior se quedan a medias
                else if (_round >= 0) _zones = Vector4.zero;       // partida nueva
                _round = round;
            }
            float cap = BloodLogic.Cap(FxPreferences.Blood);
            if (cap <= 0f || _zones == Vector4.zero) { DetachAll(); return; }

            Attach(renderers, animator);
            _wet = Mathf.Max(MinWet, _wet - Time.unscaledDeltaTime / DrySeconds);
            TickDrips(animator, cap);
            _mat.SetVector(ZonesId, Vector4.Min(_zones, new Vector4(cap, cap, cap, cap)));
            _mat.SetFloat(WetId, _wet);
        }

        /// <summary>
        /// El herido gotea (2026-11-22): cuanta más sangre en una zona, más a menudo cae una gota desde ella (cabeza, pecho o mano) al
        /// suelo, donde deja manchas que se acumulan. Solo con la partida en marcha (no en pausa ni con el tiempo parado).
        /// </summary>
        void TickDrips(Animator animator, float cap)
        {
            if (animator == null || !animator.isHuman || (_driver != null && _driver.Paused) || Time.timeScale <= 0.01f) return;
            int zone = 0; float best = 0f;
            for (int z = 0; z < 3; z++) { float v = Mathf.Min(_zones[z], cap); if (v > best) { best = v; zone = z; } }
            if (best < BloodLogic.DripThreshold) { _dripClock = 0f; return; }
            _dripClock += Time.deltaTime;
            float interval = BloodLogic.DripInterval(best);
            if (_dripClock < interval) return;
            _dripClock = 0f;
            if (_fx == null && Time.unscaledTime >= _fxLookup) { _fx = FindAnyObjectByType<ImpactFxDirector>(); _fxLookup = Time.unscaledTime + 2f; }
            if (_fx == null) return;
            var bone = animator.GetBoneTransform(zone == BloodLogic.Head ? HumanBodyBones.Head : zone == BloodLogic.Torso ? HumanBodyBones.Chest : (Random.value < 0.5f ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand));
            if (bone == null) return;
            var p = bone.position + new Vector3(Random.Range(-0.06f, 0.06f), -0.06f, Random.Range(-0.06f, 0.06f));
            if (_fx.Drip(p, Random.Range(0.06f, 0.1f) + 0.08f * best)) DripsEmitted++;
        }

        void Attach(IReadOnlyList<Renderer> renderers, Animator animator)
        {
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
                if (!(renderers[k] is SkinnedMeshRenderer r) || _attached.Contains(r)) continue;
                if (!Bake(r, animator)) continue;
                var mats = new List<Material>(r.sharedMaterials) { _mat };
                r.sharedMaterials = mats.ToArray();
                _attached.Add(r);
            }
        }

        void DetachAll()
        {
            foreach (var r in _attached) Detach(r);
            _attached.Clear();
        }

        void Detach(Renderer r)
        {
            if (r == null) return;
            var mats = new List<Material>(r.sharedMaterials);
            if (mats.Remove(_mat)) r.sharedMaterials = mats.ToArray();
        }

        /// <summary>
        /// Copia la malla con la posición de reposo (UV2, normalizada a ~1,8 m de alto) y el peso de cada zona (UV3, según los
        /// huesos Humanoid que mueven cada vértice), más una submalla final con toda la malla para que la capa de sangre la cubra
        /// entera. Una copia por malla de origen (los dos luchadores con la misma apariencia la comparten).
        /// </summary>
        public static bool Bake(SkinnedMeshRenderer r, Animator animator)
        {
            var src = r.sharedMesh;
            if (src == null) return false;
            if (src.name.EndsWith(BakedSuffix)) return true; // ya es una copia horneada
            if (Unbakeable.Contains(src)) return false;
            // (una copia destruida, p. ej. al salir de Play sin recargar el dominio, se vuelve a hornear)
            if (Baked.TryGetValue(src, out var done) && done != null) { r.sharedMesh = done; return true; }
            if (!src.isReadable) { Unbakeable.Add(src); return false; }
            if (animator == null || !animator.isHuman) return false;

            var zoneOf = new Dictionary<Transform, int>();
            void Map(HumanBodyBones b, int z) { var t = animator.GetBoneTransform(b); if (t != null) zoneOf[t] = z; }
            foreach (var b in new[] { HumanBodyBones.Head, HumanBodyBones.Neck, HumanBodyBones.Jaw, HumanBodyBones.LeftEye, HumanBodyBones.RightEye }) Map(b, BloodLogic.Head);
            foreach (var b in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder }) Map(b, BloodLogic.Torso);
            foreach (var b in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand }) Map(b, BloodLogic.Arms);
            foreach (var b in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes }) Map(b, BloodLogic.Legs);
            var bones = r.bones;
            var boneZone = new int[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                int z = BloodLogic.Torso;
                for (var t = bones[i]; t != null; t = t.parent) if (zoneOf.TryGetValue(t, out var zz)) { z = zz; break; }
                boneZone[i] = z;
            }

            var m = Object.Instantiate(src);
            m.name = src.name + BakedSuffix;
            var verts = src.vertices;
            var weights = src.boneWeights;
            var bounds = src.bounds;
            float scale = 1.8f / Mathf.Max(0.0001f, bounds.size.y);
            var rest = new List<Vector3>(verts.Length);
            var zones = new List<Vector4>(verts.Length);
            for (int i = 0; i < verts.Length; i++)
            {
                rest.Add((verts[i] - bounds.center) * scale);
                var z = Vector4.zero;
                if (weights.Length == verts.Length)
                {
                    var w = weights[i];
                    if (w.boneIndex0 < boneZone.Length) z[boneZone[w.boneIndex0]] += w.weight0;
                    if (w.boneIndex1 < boneZone.Length) z[boneZone[w.boneIndex1]] += w.weight1;
                    if (w.boneIndex2 < boneZone.Length) z[boneZone[w.boneIndex2]] += w.weight2;
                    if (w.boneIndex3 < boneZone.Length) z[boneZone[w.boneIndex3]] += w.weight3;
                }
                else z[BloodLogic.Torso] = 1f;
                zones.Add(z);
            }
            m.SetUVs(2, rest);
            m.SetUVs(3, zones);
            var all = new List<int>();
            for (int s = 0; s < src.subMeshCount; s++) if (src.GetTopology(s) == MeshTopology.Triangles) all.AddRange(src.GetTriangles(s));
            m.subMeshCount = src.subMeshCount + 1;
            m.SetTriangles(all, src.subMeshCount, false);
            Baked[src] = m;
            r.sharedMesh = m;
            return true;
        }

        void OnDestroy()
        {
            if (_driver != null) _driver.HitOccurred -= OnHit;
            DetachAll();
            if (_mat != null) Destroy(_mat);
        }
    }
}
