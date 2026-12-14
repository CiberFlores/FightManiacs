using System.Collections.Generic;
using FightManiacs.Runtime;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Escenario 3D del menú: dos (o un) luchadores en idle con la animación real de su conjunto de clips, vistos por una cámara propia
    /// que dibuja en una RenderTexture (la interfaz la muestra como imagen). Todo vive lejos del origen, así que la cámara principal no
    /// lo ve. Mientras no haya modelos definitivos se usa X Bot; sin modelo el escenario no se activa y la interfaz muestra siluetas.
    /// </summary>
    public sealed partial class MenuStage : MonoBehaviour
    {
        public const int TextureWidth = 1500, TextureHeight = 1260;
        public const int WideWidth = 1920, WideHeight = 1080;
        static readonly Vector3 DefaultOrigin = new Vector3(4000f, 0f, 0f);
        Vector3 Origin = DefaultOrigin;

        /// <summary>Panorámico (antes de <see cref="Build"/>): textura 16:9 y los dos luchadores grandes en los extremos, de frente (selección y pausa).</summary>
        public bool Wide;
        /// <summary>Panorámico: distancia de cada luchador al centro (m) y giro hacia el rival (90 = de perfil, 180 = de cara a la cámara).
        /// La selección los pone juntos, casi de perfil; la pausa, abiertos a los lados y en tres cuartos.</summary>
        public float Separation = 1.05f, Facing = 108f;
        const float CastLookY = 1.18f;
        /// <summary>
        /// Selección «Corte final» (2026-11-16, antes de <see cref="Build"/>): cada luchador en la guardia de SU arte, en tres
        /// cuartos hacia la cámara, P2 reflejado (como en los juegos de lucha: si no, la guardia de perfil le enseña la espalda),
        /// plano contrapicado con deriva lenta, focos de cine y charcos de luz del color de cada jugador.
        /// </summary>
        public bool Casting;
        /// <summary>Sin cámara, textura ni luces propias: lo encuadra otra cámara (el diorama del escenario).</summary>
        public bool Headless;
        /// <summary>Centro del escenario (si no, el de por defecto lejos del origen).</summary>
        public Vector3? OriginOverride;
        public Vector3 Center => Origin;
        /// <summary>Portada (2026-11-18): el fondo es un escenario real en 3D (StageDresser) con los dos luchadores en plano medio y de frente.</summary>
        public StageProfileAsset ArenaProfile;
        bool Arena => ArenaProfile != null && (!Wide || Showcase); // el plató de la selección (Showcase) también es la arena real
        /// <summary>Clip que hace el luchador del hueco en reposo (en la selección, la guardia provocadora del roster).</summary>
        readonly float[] _pulse = { 99f, 99f };
        /// <summary>El luchador del hueco aparece con un impulso (crece desde un poco más pequeño con un giro corto).</summary>
        public void Pulse(int slot) => _pulse[slot] = 0f;
        /// <summary>
        /// Foto del luchador de un hueco (panorámico): recorte vertical del render alrededor de él, con el fondo transparente.
        /// Para los retratos de la pantalla VS. Null si no hay render.
        /// </summary>
        public Texture2D Snapshot(int slot)
        {
            if (_rt == null || _cam == null || _slots[slot].Root == null || !_slots[slot].Root.activeSelf) return null;
            _cam.Render(); // el fotograma actual, con la pose de ahora
            Vector3 sp = _cam.WorldToViewportPoint(_slots[slot].Root.transform.position + Vector3.up * 1.0f);
            // Retrato de cintura para arriba: de las rodillas a un poco por encima de la cabeza.
            int w = Mathf.RoundToInt(_rt.width * 0.34f), h = Mathf.RoundToInt(_rt.height * 0.7f);
            int x = Mathf.Clamp(Mathf.RoundToInt(sp.x * _rt.width) - w / 2, 0, _rt.width - w);
            int y = Mathf.Clamp(Mathf.RoundToInt(_rt.height * 0.24f), 0, _rt.height - h);
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "VsShot" + slot, hideFlags = HideFlags.DontSave };
            tex.ReadPixels(new Rect(x, y, w, h), 0, 0);
            tex.Apply(false, false);
            RenderTexture.active = prev;
            return tex;
        }

        /// <summary>Oscurece al luchador del hueco (perdedor en la pantalla de Victoria); 1 = su color normal. No se acumula.</summary>
        public void Shade(int slot, float factor)
        {
            var s = _slots[slot];
            if (_prefab == null || s.Fighter < 0 || s.Renderers == null) return;
            var def = _roster.Get(s.Fighter);
            Tint(s, def != null ? def.HudAccent : Color.white, Wide ? 0.5f : 0.30f);
            foreach (var r in s.Renderers)
            {
                var m = r.material;
                if (m.HasProperty("_BaseColor")) { var c = m.GetColor("_BaseColor"); m.SetColor("_BaseColor", new Color(c.r * factor, c.g * factor, c.b * factor, c.a)); }
                if (m.HasProperty("_Color")) { var c = m.GetColor("_Color"); m.SetColor("_Color", new Color(c.r * factor, c.g * factor, c.b * factor, c.a)); }
            }
        }

        /// <summary>Viste al luchador del hueco con otra apariencia (vista previa de la Galería, rival del Fantasma); null: la equipada.</summary>
        public void Restyle(int slot, Appearance look)
        {
            var s = _slots[slot];
            s.Override = look;
            int f = s.Fighter;
            if (f < 0) return;
            s.Fighter = -1;
            Show(slot, f);
        }

        public Appearance LookOf(int slot) => _slots[slot].Look;

        public Transform SlotRoot(int slot) => _slots[slot].Root != null ? _slots[slot].Root.transform : null;
        public AnimationClip IdleClip(int slot) => _slots[slot].HasGraph ? _slots[slot].Idle.GetAnimationClip() : null;
        /// <summary>Selección: el luchador fijado se ve más iluminado que el que aún se está eligiendo.</summary>
        public float SlotLight(int slot) => _slotLight[slot];
        readonly float[] _slotLight = { 1f, 1f };

        sealed class Slot
        {
            public GameObject Root;
            public Renderer[] Renderers;
            public Animator Animator;
            public PlayableGraph Graph;
            public AnimationMixerPlayable Mixer;
            public AnimationClipPlayable Idle, Move;
            public bool HasGraph, Moving;
            public float IdleT, MoveT, MoveLen, MoveSpeed = 1f;
            public float ClampAt = 999f; // se queda en el último fotograma del clip (pose de elección) hasta MoveLen
            public int Fighter = -1;
            public int MoveCycle;
            // X Bot de base y, si el luchador tiene apariencia propia, su modelo (que lo sustituye).
            public GameObject BaseModel, Skin, SkinPrefab;
            public Animator BaseAnimator;
            public Renderer[] BaseRenderers;
            public bool Textured;
            public Appearance Look, Override;
        }

        GameObject _prefab;
        RosterAsset _roster;
        Camera _cam;
        RenderTexture _rt;
        Light _key, _fill, _rim;
        readonly Slot[] _slots = { new Slot(), new Slot() };
        bool _single;
        float _demoTimer = 3f;
        int _demoSlot;

        public RenderTexture Texture => _rt;
        /// <summary>Cámara propia del plató (para proyectar el cuerpo y encuadrarlo en la interfaz: Galería, 2026-11-30).</summary>
        public Camera StageCamera => _cam;
        public bool Ready => _prefab != null && (_rt != null || Headless);
        public int FighterIn(int slot) => _slots[slot].Fighter;
        public bool SlotVisible(int slot) => _slots[slot].Root != null && _slots[slot].Root.activeSelf;
        /// <summary>Solo capturas: congela los golpes en esa fracción de su duración (≈ impacto con 0,38). -1 = normal.</summary>
        public static float DebugHoldMove = -1f;
        /// <summary>Golpes de muestra automáticos (se apagan mientras la pausa enseña un golpe concreto).</summary>
        public bool DemoEnabled = true;
        /// <summary>Anima aunque la animación de interfaz esté apagada (demostración de golpes de la pausa: es contenido, no adorno).</summary>
        public bool AlwaysAnimate;
        /// <summary>Corta el golpe en curso (vuelve a la guardia).</summary>
        public void StopMove(int slot) { var s = _slots[slot]; if (!s.Moving) return; s.Moving = false; s.Mixer.SetInputWeight(0, 1f); s.Mixer.SetInputWeight(1, 0f); }
        public bool Moving(int slot) => _slots[slot].Moving;

        /// <summary>Cambia el bucle de reposo del hueco por otro clip (la celebración de la pantalla de victoria). false si no hay clip.</summary>
        public bool SetIdleClip(int slot, AnimationClip clip)
        {
            var s = _slots[slot];
            if (!s.HasGraph || clip == null) return false;
            if (s.Moving) StopMove(slot);
            s.Graph.DestroyPlayable(s.Idle);
            s.Idle = AnimationClipPlayable.Create(s.Graph, clip);
            s.Idle.SetApplyFootIK(false);
            s.Mixer.DisconnectInput(0);
            s.Mixer.ConnectInput(0, s.Idle, 0, 1f);
            s.IdleT = 0f;
            return true;
        }

        /// <summary>Clip del bucle de reposo del hueco (guardia, provocación o celebración).</summary>
        public string IdleClipName(int slot) => _slots[slot].HasGraph && _slots[slot].Idle.IsValid() ? _slots[slot].Idle.GetAnimationClip().name : null;
        /// <summary>Clip del golpe que está haciendo el hueco (null si está en guardia).</summary>
        public string CurrentMoveClip(int slot) => _slots[slot].Moving && _slots[slot].Move.IsValid() ? _slots[slot].Move.GetAnimationClip().name : null;

        public void Build(GameObject prefab, RosterAsset roster)
        {
            _prefab = prefab;
            _roster = roster;
            if (_prefab == null || _roster == null || _roster.Count == 0) { _prefab = null; return; }

            if (Wide) Origin = DefaultOrigin + new Vector3(0f, 0f, 60f); // otro sitio: puede convivir con el escenario del menú
            if (OriginOverride.HasValue) Origin = OriginOverride.Value;
            if (Headless) { BuildSlots(); Layout(false); return; }
            _rt = new RenderTexture(Wide || Arena ? WideWidth : TextureWidth, Wide || Arena ? WideHeight : TextureHeight, 24, RenderTextureFormat.ARGB32) { name = "MenuStageRT", antiAliasing = 4 };
            _rt.Create();

            var camGo = new GameObject("MenuStageCamera");
            camGo.transform.SetParent(transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.fieldOfView = 24f;
            _cam.nearClipPlane = 0.3f;
            _cam.farClipPlane = 30f;
            _cam.targetTexture = _rt;
            _cam.allowHDR = false;
            _cam.depth = -50f;
            if (Wide && Casting)
            {
                // Contrapicado heroico: cámara a la altura de la cadera, los pies quedan por encima de la tira de retratos.
                // 2026-11-18: plano de muslo a cabeza; la tira de retratos tapa las piernas.
                _cam.fieldOfView = 30f;
                _castCamBase = Origin + new Vector3(0f, 1.0f, -3.95f);
                camGo.transform.position = _castCamBase;
                camGo.transform.LookAt(Origin + new Vector3(0f, CastLookY, 0f));
            }
            else if (Wide)
            {
                // Selección: plano más cerrado; los luchadores ocupan dos tercios del alto y dejan arriba sitio para su nombre.
                _cam.fieldOfView = 31f;
                camGo.transform.position = Origin + new Vector3(0f, 1.1f, -5.0f);
                camGo.transform.LookAt(Origin + new Vector3(0f, 1.05f, 0f));
            }
            else
            {
                camGo.transform.position = Origin + new Vector3(0f, 1.0f, -7.4f);
                camGo.transform.LookAt(Origin + new Vector3(0f, 0.72f, 0f));
            }

            _key = MakeLight("Key", LightType.Directional, new Color(1f, 0.93f, 0.86f), 1.25f, Quaternion.Euler(28f, -32f, 0f));
            _fill = MakeLight("Fill", LightType.Directional, new Color(0.42f, 0.55f, 1f), 0.55f, Quaternion.Euler(10f, 140f, 0f));
            _rim = MakeLight("Rim", LightType.Point, new Color(1f, 0.10f, 0.06f), 14f, Quaternion.identity);
            _rim.range = 9f;
            _rim.transform.position = Origin + new Vector3(0f, 2.2f, 2.6f);
            if (Casting)
            {
                _key.intensity = 1.05f; _key.transform.rotation = Quaternion.Euler(22f, -8f, 0f);
                _rim.intensity = 0f;
                for (int p = 0; p < 2; p++)
                {
                    // Contraluz del color de cada jugador detrás de su luchador: recorta la silueta sobre el fondo.
                    var l = MakeLight("Rim" + p, LightType.Point, p == 0 ? new Color(0.25f, 0.55f, 1f) : new Color(1f, 0.22f, 0.12f), 9f, Quaternion.identity);
                    l.range = 4.5f;
                    l.transform.position = Origin + new Vector3((p == 0 ? -1f : 1f) * (Separation + 0.5f), 2.1f, 1.3f);
                }
            }
            BuildSlots();
            BuildSet();
            Layout(false);
        }

        Vector3 _castCamBase;
        float _castClock;

        void BuildSlots()
        {
            for (int i = 0; i < 2; i++)
            {
                var s = _slots[i];
                s.Root = new GameObject("Fighter" + i);
                s.Root.transform.SetParent(transform, false);
                var model = Instantiate(_prefab, s.Root.transform);
                model.name = "Model";
                model.SetActive(true);
                // Clon de un modelo de la escena de combate: fuera los componentes de juego y el material extra del aura.
                foreach (var mb in model.GetComponentsInChildren<MonoBehaviour>(true)) if (!(mb is MenuStage)) DestroyImmediate(mb);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterials.Length > 1) r.sharedMaterials = new[] { r.sharedMaterials[0] };
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                s.Animator = model.GetComponentInChildren<Animator>();
                if (s.Animator == null) s.Animator = model.AddComponent<Animator>();
                s.Animator.applyRootMotion = false;
                s.Animator.runtimeAnimatorController = null;
                s.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                s.Renderers = model.GetComponentsInChildren<Renderer>();
                s.BaseModel = model; s.BaseAnimator = s.Animator; s.BaseRenderers = s.Renderers;
                if ((Casting || Arena) && i == 1) model.transform.localScale = new Vector3(-1f, 1f, 1f);
                s.Root.SetActive(false);
            }
        }

        Light MakeLight(string name, LightType type, Color color, float intensity, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.rotation = rotation;
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>Dos luchadores frente a frente, o uno solo en tres cuartos (galería).</summary>
        public void Layout(bool single)
        {
            _single = single;
            if (_prefab == null) return;
            if (Showcase) { LayoutShowcase(single); return; }
            if (Wide && !single)
            {
                // Frente a frente, en tres cuartos: cada uno mira al rival (no a la cámara) y ninguno se sale del encuadre.
                _slots[0].Root.transform.position = Origin + new Vector3(-Separation, 0f, 0f);
                _slots[0].Root.transform.rotation = Quaternion.Euler(0f, Facing, 0f);
                _slots[1].Root.transform.position = Origin + new Vector3(Separation, 0f, 0f);
                _slots[1].Root.transform.rotation = Quaternion.Euler(0f, -Facing, 0f);
                if (_slots[1].Fighter >= 0) _slots[1].Root.SetActive(true);
                return;
            }
            if (single)
            {
                _slots[0].Root.transform.position = Origin;
                _slots[0].Root.transform.rotation = Quaternion.Euler(0f, 160f, 0f);
                _slots[1].Root.SetActive(false);
            }
            else
            {
                _slots[0].Root.transform.position = Origin + new Vector3(Arena ? -0.4f : -0.78f, 0f, Arena ? 0.1f : 0f);
                _slots[0].Root.transform.rotation = Quaternion.Euler(0f, Arena ? 157f : 118f, 0f);
                _slots[1].Root.transform.position = Origin + new Vector3(Arena ? 0.4f : 0.78f, 0f, Arena ? 0.1f : 0f);
                _slots[1].Root.transform.rotation = Quaternion.Euler(0f, Arena ? -157f : -118f, 0f);
                if (_slots[1].Fighter >= 0) _slots[1].Root.SetActive(true);
            }
        }

        /// <summary>Pone a un luchador del roster en un hueco (índice negativo = oculto). Cambiar de luchador reconstruye su animación.</summary>
        public void Show(int slot, int fighterIndex)
        {
            if (_prefab == null) return;
            var s = _slots[slot];
            if (fighterIndex < 0 || (_single && slot == 1))
            {
                s.Fighter = fighterIndex < 0 ? -1 : fighterIndex;
                s.Root.SetActive(false);
                return;
            }
            fighterIndex = ((fighterIndex % _roster.Count) + _roster.Count) % _roster.Count;
            s.Root.SetActive(true);
            if (s.Fighter == fighterIndex && s.HasGraph) return;
            s.Fighter = fighterIndex;

            var def = _roster.Get(fighterIndex);
            var look = s.Override ?? Wardrobe.Equipped(def);
            UseModel(s, Wardrobe.ModelFor(def, look));
            s.Look = look;
            if (s.Skin != null) Wardrobe.ApplyFinish(s.Skin, look);
            Tint(s, def != null ? def.HudAccent : Color.white, Wide ? 0.5f : 0.30f);
            BuildGraph(s, def != null ? def.clipSet : null);
        }

        /// <summary>Apariencia propia del luchador en el hueco (o el X Bot de base si no tiene).</summary>
        void UseModel(Slot s, GameObject prefab)
        {
            if (prefab == s.SkinPrefab && (prefab == null || s.Skin != null)) return;
            if (s.HasGraph) { s.Graph.Destroy(); s.HasGraph = false; }
            if (s.Skin != null) { Destroy(s.Skin); s.Skin = null; }
            s.SkinPrefab = prefab;
            if (prefab == null)
            {
                s.BaseModel.SetActive(true);
                s.Animator = s.BaseAnimator; s.Renderers = s.BaseRenderers; s.Textured = false;
                return;
            }
            var skin = Instantiate(prefab, s.Root.transform);
            skin.name = "Skin";
            foreach (var mb in skin.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
            skin.transform.localPosition = Vector3.zero;
            skin.transform.localRotation = Quaternion.identity;
            if ((Casting || Arena) && s == _slots[1]) skin.transform.localScale = new Vector3(-1f, 1f, 1f); // P2 reflejado
            SetLayer(skin, s.BaseModel.layer);
            var anim = skin.GetComponentInChildren<Animator>();
            if (anim == null) anim = skin.AddComponent<Animator>();
            anim.applyRootMotion = false; anim.runtimeAnimatorController = null; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            skin.AddComponent<FootGrounder>();
            s.BaseModel.SetActive(false);
            s.Skin = skin; s.Animator = anim; s.Renderers = skin.GetComponentsInChildren<Renderer>(); s.Textured = true;
        }

        static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        void Tint(Slot s, Color accent, float amount)
        {
            // Una apariencia con textura se ve con sus colores; el X Bot se tiñe con el color del luchador.
            // En el plató de cine el X Bot (sin apariencia propia) va en grafito: el blanco puro se quemaba con los focos.
            var tint = s.Textured ? Wardrobe.BaseColor(s.Look) : Casting ? Color.Lerp(new Color(0.24f, 0.25f, 0.29f), accent, 0.3f) : Color.Lerp(new Color(0.62f, 0.64f, 0.70f), accent, amount);
            foreach (var r in s.Renderers)
            {
                var m = r.material; // instancia propia: no toca el material del modelo
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
                if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            }
        }

        void BuildGraph(Slot s, FighterClipSetAsset set)
        {
            if (s.HasGraph) { s.Graph.Destroy(); s.HasGraph = false; }
            if (set == null || set.idle == null) return;
            // En la selección (panorámica) los dos se miran con la guardia alta provocadora; si falta, su guardia de combate.
            // En el «Corte final» cada uno en la guardia de su propio arte (la provocación genérica se hizo sobre el X Bot y, al ser
            // asimétrica, a P2 lo dejaba de espaldas y a los cuerpos grandes con la cadera torcida).
            var idle = Wide && !Casting && !Showcase && _roster.selectTaunt != null ? _roster.selectTaunt : set.idle; // Showcase: también su guardia

            s.Graph = PlayableGraph.Create("MenuStage" + s.Fighter);
            s.Graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(s.Graph, "Anim", s.Animator);
            s.Mixer = AnimationMixerPlayable.Create(s.Graph, 2);
            s.Idle = AnimationClipPlayable.Create(s.Graph, idle);
            s.Idle.SetApplyFootIK(false);
            s.Mixer.ConnectInput(0, s.Idle, 0, 1f);
            var move = PickMove(s, set, out s.MoveLen, out s.MoveSpeed);
            s.Move = AnimationClipPlayable.Create(s.Graph, move != null ? move : set.idle);
            s.Move.SetApplyFootIK(false);
            s.Mixer.ConnectInput(1, s.Move, 0, 0f);
            output.SetSourcePlayable(s.Mixer);
            s.HasGraph = true;
            s.Moving = false;
            s.IdleT = Random.value * idle.length;
            Evaluate(s);
        }

        static bool IsStrike(string clip)
        {
            string n = clip.ToLowerInvariant();
            foreach (var bad in new[] { "throw", "grab", "takedown", "slam", "suplex", "sweep", "fall", "knock", "agarre", "derribo", "lift", "toss" })
                if (n.Contains(bad)) return false;
            return true;
        }

        static AnimationClip PickMove(Slot s, FighterClipSetAsset set, out float length, out float speed)
        {
            length = 1f; speed = 1f;
            var list = new List<FighterClipSetAsset.MoveClip>();
            // En los menús solo golpes: los agarres, derribos y caídas sin rival parecen fallos (se veía a uno cayéndose solo).
            foreach (var m in set.moves) if (m.clip != null && IsStrike(m.clip.name) && MenuShowcase.ShowcaseSafe(m.clip.name)) list.Add(m);
            if (list.Count == 0) foreach (var m in set.moves) if (m.clip != null) list.Add(m);
            if (list.Count == 0) return null;
            var pick = list[s.MoveCycle++ % list.Count];
            speed = pick.timeScale > 0.01f ? pick.timeScale : 1f;
            length = pick.clip.length / speed;
            return pick.clip;
        }

        /// <summary>
        /// El luchador del hueco hace un clip cualquiera una vez (presentación de su arte al pasar el cursor, celebración al
        /// elegirlo) y vuelve a su guardia con fundido. <paramref name="maxSeconds"/> recorta clips largos. false si no hay clip.
        /// </summary>
        public bool PlayClip(int slot, AnimationClip clip, float speed = 1f, float maxSeconds = 99f, float holdAtEnd = 0f)
        {
            var s = _slots[slot];
            if (!s.HasGraph || s.Fighter < 0 || clip == null) return false;
            if (s.Moving) StopMove(slot);
            s.MoveSpeed = Mathf.Max(0.05f, speed);
            s.MoveLen = Mathf.Min(clip.length / s.MoveSpeed, maxSeconds);
            s.Graph.DestroyPlayable(s.Move);
            s.Move = AnimationClipPlayable.Create(s.Graph, clip);
            s.Move.SetApplyFootIK(false);
            s.Mixer.DisconnectInput(1);
            s.Mixer.ConnectInput(1, s.Move, 0, 0f);
            s.MoveT = 0f; s.ClampAt = 999f;
            s.Moving = true;
            if (holdAtEnd > 0f) { s.ClampAt = clip.length / s.MoveSpeed; s.MoveLen = s.ClampAt + holdAtEnd; }
            _demoTimer = Mathf.Max(_demoTimer, s.MoveLen + 1.2f); // que el golpe de muestra no la pise
            return true;
        }

        /// <summary>Clip que está haciendo el hueco (presentación, celebración o golpe); null si está en guardia.</summary>
        public string CurrentClip(int slot) => _slots[slot].Moving && _slots[slot].Move.IsValid() ? _slots[slot].Move.GetAnimationClip().name : null;

        // Cámara de la selección: se acerca al luchador que acaba de entrar o de ser elegido y vuelve sola.
        int _focusSlot = -1;
        float _focusT = 99f, _focusDur = 1f, _focusAmount;
        /// <summary>Acerca la cámara al hueco durante <paramref name="seconds"/> (0..1 = cuánto).</summary>
        public void Focus(int slot, float amount, float seconds) { _focusSlot = slot; _focusAmount = amount; _focusDur = Mathf.Max(0.2f, seconds); _focusT = 0f; }
        public float FocusLevel => _focusT < _focusDur ? Mathf.Sin(Mathf.Clamp01(_focusT / _focusDur) * Mathf.PI) * _focusAmount : 0f;

        /// <summary>El luchador del hueco hace un golpe concreto (lista de movimientos de la pausa); false si no tiene clip.</summary>
        public bool PlayMoveId(int slot, int moveId)
        {
            var s = _slots[slot];
            if (!s.HasGraph || s.Fighter < 0) return false;
            var def = _roster.Get(s.Fighter);
            if (def == null || def.clipSet == null) return false;
            FighterClipSetAsset.MoveClip pick = default; bool found = false;
            foreach (var m in def.clipSet.moves) if (m.moveId == moveId && m.clip != null) { pick = m; found = true; break; }
            if (!found) return false;
            if (s.Moving) StopMove(slot);
            s.MoveSpeed = pick.timeScale > 0.01f ? pick.timeScale : 1f;
            s.MoveLen = pick.clip.length / s.MoveSpeed;
            s.Graph.DestroyPlayable(s.Move);
            s.Move = AnimationClipPlayable.Create(s.Graph, pick.clip);
            s.Move.SetApplyFootIK(false);
            s.Mixer.DisconnectInput(1);
            s.Mixer.ConnectInput(1, s.Move, 0, 0f);
            s.MoveT = 0f; s.ClampAt = 999f;
            s.Moving = true;
            return true;
        }

        /// <summary>El luchador del hueco hace uno de sus golpes (con la animación real de su conjunto de clips) y vuelve a idle.</summary>
        public bool PlayMove(int slot)
        {
            var s = _slots[slot];
            if (!s.HasGraph || s.Moving || s.Fighter < 0) return false;
            var def = _roster.Get(s.Fighter);
            if (def == null || def.clipSet == null) return false;
            var clip = PickMove(s, def.clipSet, out s.MoveLen, out s.MoveSpeed);
            if (clip == null) return false;
            s.Graph.DestroyPlayable(s.Move);
            s.Move = AnimationClipPlayable.Create(s.Graph, clip);
            s.Move.SetApplyFootIK(false);
            s.Mixer.DisconnectInput(1);
            s.Mixer.ConnectInput(1, s.Move, 0, 0f);
            s.MoveT = 0f; s.ClampAt = 999f;
            s.Moving = true;
            return true;
        }

        void Update()
        {
            if (_prefab == null) return;
            float dt = Time.unscaledDeltaTime;
            bool animate = AlwaysAnimate || HudPreferences.Motion != HudMotionLevel.Off;
            TickHall(Time.unscaledTime);

            if (animate && DemoEnabled)
            {
                _demoTimer -= dt;
                if (_demoTimer <= 0f)
                {
                    _demoTimer = 2.6f;
                    int attacker = _single ? 0 : _demoSlot;
                    // En el escaparate del menú el rival reacciona (bloquea o encaja); la selección y la pausa no lo tienen.
                    if (PlayMove(attacker) && _set != null && !Wide) ScheduleReaction(attacker);
                    _demoSlot = 1 - _demoSlot;
                }
            }
            if (animate) TickReactions(dt);
            TickSet(dt, animate);
            if (Casting && _cam != null)
            {
                // Deriva lenta de la cámara (travelling y grúa mínimos): el plano respira sin marear.
                if (animate) _castClock += dt;
                _focusT += dt;
                float f = animate ? FocusLevel : 0f;
                float side = _focusSlot == 0 ? -1f : 1f;
                // Acercamiento: la cámara avanza hacia el luchador y lo encuadra un poco más arriba (busto).
                var push = new Vector3(side * Separation * 0.5f, 0.18f, 0.9f) * f;
                _cam.transform.position = _castCamBase + push + new Vector3(Mathf.Sin(_castClock * 0.21f) * 0.08f, Mathf.Sin(_castClock * 0.33f) * 0.03f, Mathf.Sin(_castClock * 0.17f) * 0.1f);
                _cam.transform.LookAt(Origin + new Vector3(Mathf.Sin(_castClock * 0.21f) * 0.04f + side * Separation * 0.6f * f, CastLookY + 0.15f * f, 0f));
            }

            if (Showcase && _cam != null) TickShowcase(dt, animate);

            for (int i = 0; i < _slots.Length; i++)
            {
                var root = _slots[i].Root;
                if (root == null) continue;
                _pulse[i] += dt;
                float t = Mathf.Clamp01(_pulse[i] / 0.32f);
                float e = 1f - (1f - t) * (1f - t);
                root.transform.localScale = Vector3.one * (animate ? Mathf.Lerp(0.82f, 1f, e) : 1f);
            }
            foreach (var s in _slots)
            {
                if (!s.HasGraph || !s.Root.activeSelf) continue;
                if (animate)
                {
                    var idleClip = s.Idle.GetAnimationClip();
                    s.IdleT += dt;
                    if (idleClip != null && idleClip.length > 0.01f) s.IdleT %= idleClip.length;
                    if (s.Moving)
                    {
                        s.MoveT += dt;
                        if (DebugHoldMove >= 0f) s.MoveT = Mathf.Min(s.MoveT, s.MoveLen * DebugHoldMove);
                        float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s.MoveT / 0.12f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s.MoveLen - s.MoveT) / 0.18f));
                        s.Mixer.SetInputWeight(0, 1f - w);
                        s.Mixer.SetInputWeight(1, w);
                        if (s.MoveT >= s.MoveLen) { s.Moving = false; s.Mixer.SetInputWeight(0, 1f); s.Mixer.SetInputWeight(1, 0f); }
                    }
                }
                Evaluate(s);
            }
        }

        static void Evaluate(Slot s)
        {
            s.Idle.SetTime(s.IdleT);
            if (s.Moving) s.Move.SetTime(Mathf.Min(s.MoveT, s.ClampAt) * s.MoveSpeed);
            s.Graph.Evaluate(0f);
        }

        void OnDestroy()
        {
            foreach (var s in _slots) if (s.HasGraph) { s.Graph.Destroy(); s.HasGraph = false; }
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            DisposeSet();
        }
    }
}
