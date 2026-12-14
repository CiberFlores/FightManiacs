using System.Collections.Generic;
using System.Reflection;
using FightManiacs.Runtime;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Laboratorio de animaciones (2026-12-05, herramienta de desarrollo; escena <c>Assets/Scenes/AnimationLab.unity</c>, fuera de
    /// las compilaciones). Muestra cualquier luchador del plantel real con cualquiera de sus apariencias y cualquiera de sus clips
    /// (los del conjunto de clips y los de sus movimientos), con reproducción manual: pausa, paso fotograma a fotograma de la
    /// simulación (60 fps), cámara lenta, reinicio, cámaras fijas y de primer plano, esqueleto, cajas de daño del luchador y caja
    /// de golpe del movimiento en sus fotogramas activos, y los eventos del clip. No usa ni altera la simulación del combate.
    /// </summary>
    public sealed class AnimationLab : MonoBehaviour
    {
        public RosterAsset roster;

        /// <summary>Un clip revisable: su etiqueta, el clip y, si acompaña a un movimiento, sus datos.</summary>
        public sealed class Entry
        {
            public string Label, Group;
            public AnimationClip Clip;
            public MoveDataAsset Move;
            /// <summary>Velocidad a la que lo reproduce el juego (1 si no se indica).</summary>
            public float TimeScale = 1f;
        }

        public enum LabCamera : int { ThreeQuarter = 0, Front = 1, Side = 2, Back = 3, Top = 4, LeftHand = 5, RightHand = 6, Feet = 7 }
        public static readonly string[] CameraNames = { "3/4", "Frente", "Perfil", "Espalda", "Cenital", "Mano izq.", "Mano der.", "Pies" };
        public static readonly float[] Speeds = { 1f, 0.5f, 0.25f, 0.1f };
        public const string ScenePath = "Assets/Scenes/AnimationLab.unity";
        const float SimFps = 60f, MmToM = 0.001f;

        readonly List<Entry> _entries = new List<Entry>();
        List<Appearance> _appearances = new List<Appearance>();
        GameObject _model;
        Animator _animator;
        PlayableGraph _graph;
        AnimationClipPlayable _playable;
        Camera _cam;
        Transform _floor;
        Vector3 _modelBase;
        int _fighter, _appearance, _entry, _speed;
        float _time, _orbitYaw, _orbitPitch = 12f, _zoom = 1f;
        bool _playing = true, _built;
        LabCamera _camera = LabCamera.ThreeQuarter;
        Vector2 _scroll;
        Material _lineMat;
        readonly List<LineRenderer> _lines = new List<LineRenderer>();
        int _lineUsed;

        // ---------- Estado visible (pruebas, capturas y la propia interfaz) ----------
        public int FighterCount => roster != null ? roster.Count : 0;
        public int Fighter => _fighter;
        public FighterDefinitionAsset Definition => roster != null && roster.Count > 0 ? roster.Get(_fighter) : null;
        public int AppearanceCount => _appearances.Count;
        public int AppearanceIndex => _appearance;
        public string AppearanceName => _appearances.Count > 0 ? _appearances[_appearance].Name : "";
        public int EntryCount => _entries.Count;
        public int EntryIndex => _entry;
        public Entry Current => _entries.Count > 0 ? _entries[_entry] : null;
        public Entry EntryAt(int i) => _entries[i];
        public float TimeSeconds => _time;
        /// <summary>Duración del clip tal como lo reproduce el juego (s).</summary>
        public float Length => Current != null && Current.Clip != null ? Current.Clip.length / Mathf.Max(0.01f, Current.TimeScale) : 0f;
        /// <summary>Fotograma de la simulación (60 fps) en el que está la reproducción.</summary>
        public int SimFrame => Mathf.FloorToInt(_time * SimFps + 0.0001f);
        public int SimFrames => Mathf.Max(1, Mathf.CeilToInt(Length * SimFps));
        public bool Playing { get => _playing; set => _playing = value; }
        public float Speed => Speeds[_speed];
        public bool ShowSkeleton { get; set; }
        public bool ShowBoxes { get; set; } = true;
        public bool RootMotion { get; set; }
        public bool ShowUi { get; set; } = true;
        public LabCamera CameraMode => _camera;
        public GameObject Model => _model;
        public Animator ModelAnimator => _animator;

        /// <summary>Fase del movimiento en el fotograma actual: «arranque», «activo», «recuperación» o «» si el clip no es de un movimiento.</summary>
        public string Phase
        {
            get
            {
                var m = Current != null ? Current.Move : null;
                if (m == null) return "";
                int f = SimFrame;
                return f < m.startup ? "arranque" : f < m.startup + m.active ? "activo" : f < m.startup + m.active + m.recovery ? "recuperación" : "fin";
            }
        }

        public bool HitboxActive => Phase == "activo";

        void Start()
        {
            Build();
            SelectFighter(0);
        }

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_lineMat != null) Destroy(_lineMat);
        }

        void Build()
        {
            if (_built) return;
            _built = true;
            _cam = Camera.main;
            if (_cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                _cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.13f, 0.13f, 0.15f, 1f);
            _cam.fieldOfView = 30f; _cam.nearClipPlane = 0.05f; _cam.farClipPlane = 60f;
            if (FindAnyObjectByType<Light>() == null)
            {
                var key = new GameObject("Luz principal").AddComponent<Light>();
                key.type = LightType.Directional; key.intensity = 1.25f; key.shadows = LightShadows.Soft;
                key.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                var fill = new GameObject("Luz de relleno").AddComponent<Light>();
                fill.type = LightType.Directional; fill.intensity = 0.45f; fill.shadows = LightShadows.None;
                fill.transform.rotation = Quaternion.Euler(20f, 150f, 0f);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.45f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Suelo";
            floor.transform.localScale = new Vector3(1.2f, 1f, 1.2f);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null)
            {
                var fm = new Material(lit);
                fm.SetColor("_BaseColor", new Color(0.3f, 0.3f, 0.33f));
                fm.SetFloat("_Smoothness", 0.1f);
                floor.GetComponent<Renderer>().sharedMaterial = fm;
            }
            _floor = floor.transform;
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            _lineMat = new Material(unlit != null ? unlit : Shader.Find("Sprites/Default"));
            _lineMat.SetColor("_BaseColor", Color.white);
        }

        // ---------- Selección ----------

        public void SelectFighter(int index)
        {
            if (FighterCount == 0) return;
            Build();
            _fighter = ((index % FighterCount) + FighterCount) % FighterCount;
            var def = Definition;
            _appearances = Wardrobe.For(def) ?? new List<Appearance>();
            _appearance = 0;
            BuildEntries(def, _entries);
            _entry = 0;
            Spawn();
        }

        public void SelectAppearance(int index)
        {
            if (_appearances.Count == 0) return;
            _appearance = ((index % _appearances.Count) + _appearances.Count) % _appearances.Count;
            Spawn();
        }

        public void SelectEntry(int index)
        {
            if (_entries.Count == 0) return;
            _entry = ((index % _entries.Count) + _entries.Count) % _entries.Count;
            BindClip();
        }

        /// <summary>Selecciona el primer clip cuya etiqueta contiene el texto (sin distinguir mayúsculas). False si no hay.</summary>
        public bool SelectEntry(string labelPart)
        {
            for (int i = 0; i < _entries.Count; i++)
                if (_entries[i].Label.IndexOf(labelPart, System.StringComparison.OrdinalIgnoreCase) >= 0) { SelectEntry(i); return true; }
            return false;
        }

        public void SetCamera(LabCamera c) { _camera = c; _orbitYaw = 0f; _orbitPitch = 12f; _zoom = 1f; PlaceCamera(); }
        public void CycleSpeed() => _speed = (_speed + 1) % Speeds.Length;

        /// <summary>Coloca la reproducción en un instante (s del clip tal como lo reproduce el juego) y evalúa la pose.</summary>
        public void SetTime(float seconds)
        {
            _time = Mathf.Clamp(seconds, 0f, Mathf.Max(0f, Length));
            Evaluate();
        }

        /// <summary>Avanza o retrocede fotogramas de la simulación y queda en pausa.</summary>
        public void Step(int frames)
        {
            _playing = false;
            SetTime((SimFrame + frames) / SimFps);
        }

        public void Restart() { ResetRoot(); SetTime(0f); }

        /// <summary>Todos los clips revisables de un luchador: los del conjunto de clips (por reflexión, para no olvidar ninguno) y los de sus movimientos.</summary>
        public static void BuildEntries(FighterDefinitionAsset def, List<Entry> into)
        {
            into.Clear();
            if (def == null || def.clipSet == null) return;
            var set = def.clipSet;
            var seen = new HashSet<AnimationClip>();
            foreach (var f in typeof(FighterClipSetAsset).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType == typeof(AnimationClip))
                {
                    var c = f.GetValue(set) as AnimationClip;
                    if (c != null) { into.Add(new Entry { Label = f.Name, Group = "Base", Clip = c }); seen.Add(c); }
                }
                else if (f.FieldType == typeof(AnimationClip[]))
                {
                    var arr = f.GetValue(set) as AnimationClip[];
                    if (arr == null) continue;
                    for (int i = 0; i < arr.Length; i++)
                        if (arr[i] != null) { into.Add(new Entry { Label = f.Name + " " + (i + 1), Group = "Base", Clip = arr[i] }); seen.Add(arr[i]); }
                }
            }
            // Movimientos del luchador con su clip.
            var moves = new List<MoveDataAsset>();
            var st = def.stats;
            if (st != null)
            {
                foreach (var m in new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move })
                    if (m != null && !moves.Contains(m)) moves.Add(m);
                if (st.variantMoves != null) foreach (var m in st.variantMoves) if (m != null && !moves.Contains(m)) moves.Add(m);
            }
            var byId = new Dictionary<int, MoveDataAsset>();
            foreach (var m in moves) byId[m.id] = m;
            foreach (var mc in set.moves)
            {
                if (mc.clip == null) continue;
                byId.TryGetValue(mc.moveId, out var move);
                string label = move != null ? MoveListLogic.NameOf(def, move) : "Movimiento " + mc.moveId;
                into.Add(new Entry { Label = label + "  [" + mc.moveId + "]", Group = move != null ? "Movimientos" : "Clips sin movimiento del luchador", Clip = mc.clip, Move = move, TimeScale = mc.timeScale > 0f ? mc.timeScale : 1f });
            }
            foreach (var mc in set.victimMoves)
                if (mc.clip != null) into.Add(new Entry { Label = "Víctima de " + mc.moveId, Group = "Reacciones a agarres", Clip = mc.clip, TimeScale = mc.timeScale > 0f ? mc.timeScale : 1f });
        }

        // ---------- Modelo y reproducción ----------

        void Spawn()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_model != null) Destroy(_model);
            _model = null; _animator = null;
            var def = Definition;
            var app = _appearances.Count > 0 ? _appearances[_appearance] : null;
            var prefab = Wardrobe.ModelFor(def, app);
            if (prefab == null) return;
            _model = Instantiate(prefab);
            _model.name = prefab.name;
            _model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _model.transform.localScale = Vector3.one * (def.visualScale > 0f ? def.visualScale : 1f);
            Wardrobe.ApplyFinish(_model, app);
            _animator = _model.GetComponentInChildren<Animator>();
            if (_animator == null) _animator = _model.AddComponent<Animator>();
            _animator.runtimeAnimatorController = null;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _modelBase = _animator.transform.localPosition;
            BindClip();
        }

        void BindClip()
        {
            if (_graph.IsValid()) _graph.Destroy(); // un grafo por clip: sin salidas acumuladas
            if (_animator == null) return;
            var e = Current;
            if (e == null || e.Clip == null) return;
            _graph = PlayableGraph.Create("AnimationLab");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _playable = AnimationClipPlayable.Create(_graph, e.Clip);
            _playable.SetApplyFootIK(false);
            var output = AnimationPlayableOutput.Create(_graph, "Lab", _animator);
            output.SetSourcePlayable(_playable);
            _playable.SetSpeed(0);
            ResetRoot();
            SetTime(0f);
        }

        void ResetRoot()
        {
            if (_animator == null) return;
            _animator.transform.localPosition = _modelBase;
            _animator.transform.localRotation = Quaternion.identity;
        }

        void Evaluate()
        {
            if (!_playable.IsValid() || _animator == null) return;
            var e = Current;
            _animator.applyRootMotion = RootMotion;
            _playable.SetTime(_time * e.TimeScale);
            _graph.Evaluate(0f);
        }

        void Update()
        {
            HandleKeys();
            if (_playing && Current != null && Length > 0f)
            {
                _time += Time.unscaledDeltaTime * Speed;
                if (_time >= Length) { _time = 0f; ResetRoot(); }
                Evaluate();
            }
        }

        void LateUpdate()
        {
            PlaceCamera();
            DrawOverlays();
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.spaceKey.wasPressedThisFrame) _playing = !_playing;
            if (kb.rightArrowKey.wasPressedThisFrame) Step(1);
            if (kb.leftArrowKey.wasPressedThisFrame) Step(-1);
            if (kb.downArrowKey.wasPressedThisFrame) SelectEntry(_entry + 1);
            if (kb.upArrowKey.wasPressedThisFrame) SelectEntry(_entry - 1);
            if (kb.pageDownKey.wasPressedThisFrame) SelectFighter(_fighter + 1);
            if (kb.pageUpKey.wasPressedThisFrame) SelectFighter(_fighter - 1);
            if (kb.tabKey.wasPressedThisFrame) SelectAppearance(_appearance + 1);
            if (kb.rKey.wasPressedThisFrame) Restart();
            if (kb.sKey.wasPressedThisFrame) CycleSpeed();
            if (kb.kKey.wasPressedThisFrame) ShowSkeleton = !ShowSkeleton;
            if (kb.hKey.wasPressedThisFrame) ShowBoxes = !ShowBoxes;
            if (kb.mKey.wasPressedThisFrame) { RootMotion = !RootMotion; Restart(); }
            if (kb.f1Key.wasPressedThisFrame) ShowUi = !ShowUi;
            var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key };
            for (int i = 0; i < keys.Length; i++) if (keys[i].wasPressedThisFrame) SetCamera((LabCamera)i);
            var mouse = Mouse.current;
            if (mouse != null && mouse.position.ReadValue().x > 420f)
            {
                if (mouse.rightButton.isPressed) { var d = mouse.delta.ReadValue(); _orbitYaw += d.x * 0.3f; _orbitPitch = Mathf.Clamp(_orbitPitch - d.y * 0.3f, -80f, 85f); }
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) _zoom = Mathf.Clamp(_zoom * (wheel > 0f ? 0.9f : 1.1f), 0.15f, 3f);
            }
        }

        // ---------- Cámara ----------

        Transform Bone(HumanBodyBones b) => _animator != null && _animator.isHuman ? _animator.GetBoneTransform(b) : null;

        void PlaceCamera()
        {
            if (_cam == null) return;
            Vector3 focus = new Vector3(0f, 1.0f, 0f);
            float dist = 6.2f, yaw = 35f, pitch = _orbitPitch;
            var hips = Bone(HumanBodyBones.Hips);
            if (hips != null) focus = new Vector3(hips.position.x, Mathf.Max(0.85f, hips.position.y * 0.95f + 0.1f), hips.position.z);
            switch (_camera)
            {
                case LabCamera.Front: yaw = 0f; break;
                case LabCamera.Side: yaw = 90f; break;
                case LabCamera.Back: yaw = 180f; break;
                case LabCamera.Top: yaw = 0f; pitch = 85f; break;
                case LabCamera.LeftHand: { var t = Bone(HumanBodyBones.LeftHand); if (t != null) focus = t.position; dist = 1.3f; yaw = 30f; break; }
                case LabCamera.RightHand: { var t = Bone(HumanBodyBones.RightHand); if (t != null) focus = t.position; dist = 1.3f; yaw = -30f; break; }
                case LabCamera.Feet: focus = new Vector3(focus.x, 0.25f, focus.z); dist = 2.6f; yaw = 30f; break;
            }
            var rot = Quaternion.Euler(pitch, yaw + 180f + _orbitYaw, 0f);
            _cam.transform.position = focus - rot * Vector3.forward * dist * _zoom;
            _cam.transform.rotation = rot;
        }

        // ---------- Esqueleto y cajas ----------

        LineRenderer Line()
        {
            if (_lineUsed < _lines.Count) { var l0 = _lines[_lineUsed++]; l0.enabled = true; return l0; }
            var go = new GameObject("Linea");
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = _lineMat; l.useWorldSpace = true; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.receiveShadows = false;
            l.numCapVertices = 0; l.alignment = LineAlignment.View;
            _lines.Add(l); _lineUsed++;
            return l;
        }

        MaterialPropertyBlock _paint;

        /// <summary>El sombreador Unlit de URP no usa el color de vértice: el color de cada línea va por bloque de propiedades.</summary>
        void Paint(LineRenderer l, Color c)
        {
            if (_paint == null) _paint = new MaterialPropertyBlock();
            _paint.SetColor("_BaseColor", c);
            _paint.SetColor("_Color", c);
            l.SetPropertyBlock(_paint);
        }

        void Segment(Vector3 a, Vector3 b, Color c, float w)
        {
            var l = Line();
            l.positionCount = 2; l.SetPosition(0, a); l.SetPosition(1, b);
            l.startColor = l.endColor = c; Paint(l, c); l.startWidth = l.endWidth = w; l.loop = false;
        }

        void Circle(Vector3 center, float radius, Vector3 axis, Color c)
        {
            var l = Line();
            const int n = 28;
            l.positionCount = n; l.loop = true;
            var q = Quaternion.FromToRotation(Vector3.up, axis);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                l.SetPosition(i, center + q * new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            l.startColor = l.endColor = c; Paint(l, c); l.startWidth = l.endWidth = 0.012f;
        }

        void Sphere(Vector3 center, float radius, Color c)
        {
            Circle(center, radius, Vector3.up, c); Circle(center, radius, Vector3.right, c); Circle(center, radius, Vector3.forward, c);
        }

        void DrawOverlays()
        {
            _lineUsed = 0;
            var def = Definition;
            if (ShowSkeleton && _animator != null)
            {
                foreach (var t in _animator.GetComponentsInChildren<Transform>())
                {
                    if (t == _animator.transform || t.parent == null || t.GetComponent<Renderer>() != null) continue;
                    if (t.parent == _animator.transform) continue;
                    Segment(t.parent.position, t.position, new Color(0.2f, 1f, 0.5f, 1f), 0.008f);
                }
            }
            if (ShowBoxes && def != null && def.stats != null)
            {
                var st = def.stats;
                var hurt = new Color(0.25f, 0.6f, 1f, 1f);
                Sphere(new Vector3(0f, st.headY * MmToM, 0f), st.headRadius * MmToM, hurt);
                Sphere(new Vector3(0f, st.torsoY * MmToM, 0f), st.torsoRadius * MmToM, hurt);
                Sphere(new Vector3(0f, st.legsY * MmToM, 0f), st.legsRadius * MmToM, hurt);
                var m = Current != null ? Current.Move : null;
                if (m != null)
                {
                    var c = HitboxActive ? new Color(1f, 0.15f, 0.1f, 1f) : new Color(1f, 0.8f, 0.2f, 0.55f);
                    Sphere(new Vector3(0f, m.hitboxY * MmToM, m.hitboxForward * MmToM), m.hitboxRadius * MmToM, c);
                }
            }
            for (int i = _lineUsed; i < _lines.Count; i++) _lines[i].enabled = false;
        }

        // ---------- Interfaz de desarrollo ----------

        void OnGUI()
        {
            if (!ShowUi) return;
            var def = Definition;
            if (def == null) { GUI.Label(new Rect(10, 10, 600, 30), "Laboratorio de animaciones: falta asignar el plantel."); return; }
            float s = Mathf.Max(1f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GUILayout.BeginArea(new Rect(8, 8, 400, 1064), GUI.skin.box);
            GUILayout.Label("LABORATORIO DE ANIMACIONES");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◄", GUILayout.Width(36))) SelectFighter(_fighter - 1);
            GUILayout.Label((_fighter + 1) + "/" + FighterCount + "  " + def.ShownName + " · " + def.martialArts);
            if (GUILayout.Button("►", GUILayout.Width(36))) SelectFighter(_fighter + 1);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◄", GUILayout.Width(36))) SelectAppearance(_appearance - 1);
            GUILayout.Label("Apariencia " + (_appearance + 1) + "/" + Mathf.Max(1, _appearances.Count) + "  " + AppearanceName);
            if (GUILayout.Button("►", GUILayout.Width(36))) SelectAppearance(_appearance + 1);
            GUILayout.EndHorizontal();

            var e = Current;
            GUILayout.Space(4);
            if (e != null && e.Clip != null)
            {
                GUILayout.Label(e.Label + "\nClip: " + e.Clip.name + "  ·  " + e.Clip.length.ToString("F2") + " s a " + e.Clip.frameRate.ToString("F0") + " fps  ·  ×" + e.TimeScale.ToString("F2"));
                GUILayout.Label("Fotograma " + SimFrame + " / " + SimFrames + "   (" + _time.ToString("F3") + " s)" + (e.Move != null ? "   " + Phase.ToUpperInvariant() : ""));
                float nt = GUILayout.HorizontalSlider(_time, 0f, Mathf.Max(0.001f, Length));
                if (Mathf.Abs(nt - _time) > 0.0005f) { _playing = false; SetTime(nt); }
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(_playing ? "Pausa" : "Reproducir")) _playing = !_playing;
                if (GUILayout.Button("◄ 1")) Step(-1);
                if (GUILayout.Button("1 ►")) Step(1);
                if (GUILayout.Button("Reiniciar")) Restart();
                if (GUILayout.Button("×" + Speed.ToString("0.##"))) CycleSpeed();
                GUILayout.EndHorizontal();
                if (e.Move != null)
                {
                    var m = e.Move;
                    GUILayout.Label("Arranque " + m.startup + " · Activos " + m.active + " (" + m.startup + "–" + (m.startup + m.active - 1) + ") · Recuperación " + m.recovery
                        + "\nAltura " + m.height + " · Daño " + m.damage + " · Aturdimiento " + m.hitStun + "/" + m.blockStun
                        + "\nCaja de golpe: " + m.hitboxForward + " mm delante, " + m.hitboxY + " mm de alto, radio " + m.hitboxRadius);
                }
                var evs = e.Clip.events;
                if (evs != null && evs.Length > 0)
                {
                    var sb = new System.Text.StringBuilder("Eventos del clip: ");
                    foreach (var ev in evs) sb.Append(ev.functionName + "@" + ev.time.ToString("F2") + "  ");
                    GUILayout.Label(sb.ToString());
                }
                else GUILayout.Label("El clip no tiene eventos propios" + (e.Move != null ? "; el golpe lo marca el movimiento (fotograma " + e.Move.startup + ")." : "."));
            }
            GUILayout.BeginHorizontal();
            ShowSkeleton = GUILayout.Toggle(ShowSkeleton, "Esqueleto (K)");
            ShowBoxes = GUILayout.Toggle(ShowBoxes, "Cajas (H)");
            bool rm = GUILayout.Toggle(RootMotion, "Desplazamiento (M)");
            if (rm != RootMotion) { RootMotion = rm; Restart(); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 4; i++) if (GUILayout.Toggle(_camera == (LabCamera)i, CameraNames[i], GUI.skin.button) && _camera != (LabCamera)i) SetCamera((LabCamera)i);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            for (int i = 4; i < CameraNames.Length; i++) if (GUILayout.Toggle(_camera == (LabCamera)i, CameraNames[i], GUI.skin.button) && _camera != (LabCamera)i) SetCamera((LabCamera)i);
            GUILayout.EndHorizontal();

            GUILayout.Label("Clips (" + _entries.Count + ")");
            _scroll = GUILayout.BeginScrollView(_scroll);
            string group = null;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Group != group) { group = _entries[i].Group; GUILayout.Label("— " + group + " —"); }
                if (GUILayout.Toggle(i == _entry, _entries[i].Label, GUI.skin.button) && i != _entry) SelectEntry(i);
            }
            GUILayout.EndScrollView();
            GUILayout.Label("Espacio pausa · ←/→ fotograma · ↑/↓ clip · RePág/AvPág luchador · Tab apariencia\nR reinicia · S velocidad · 1–8 cámara · botón derecho orbita · rueda zoom · F1 oculta");
            GUILayout.EndArea();
        }
    }
}
