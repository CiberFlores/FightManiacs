using System;
using System.Collections.Generic;
using FightManiacs.Runtime;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace FightManiacs.Presentation
{
    public enum TestClipKind { Idle, Attack, Locomotion, Block, Reaction, KO }

    /// <summary>Un clip del banco de pruebas: qué es, con qué tecla se lanza y los datos medidos en Blender para juzgarlo.</summary>
    [Serializable]
    public sealed class TestClip
    {
        public string id;
        public string label;
        public AnimationClip clip;
        [Tooltip("Versión derivada con Blender (retiming a MoveData, recortes, bucles). null = no hay.")]
        public AnimationClip derived;
        public Key key;
        public TestClipKind kind;
        [Tooltip("Frame (60 fps, desde 1) en el que empieza el movimiento útil. El retiming recorta hasta aquí menos la anticipación.")]
        public int onsetFrame;
        [Tooltip("Frame del golpe (máxima velocidad del miembro). -1 = no aplica.")]
        public int strikeFrame = -1;
        [Tooltip("Bloqueo: frame en el que se queda congelado mientras se mantiene la tecla.")]
        public int holdFrame;
        [Tooltip("Movimiento de MoveData con el que se compara el timing (startup/active/recovery).")]
        public MoveDataAsset moveRef;
        [Tooltip("Velocidad de la simulación para este desplazamiento (m/s). 0 = no se desplaza.")]
        public float simSpeed;
        public Vector3 localDirection;
        [TextArea] public string note;
    }

    /// <summary>
    /// Banco de pruebas de animación (escena AnimationTestArena): reproduce los clips de Mixamo sobre X Bot con un
    /// PlayableGraph (mezcla con fundido), sin AnimatorController ni tocar la simulación. Sirve para inspeccionar posturas,
    /// duración, deriva de raíz, contacto de pies y retiming frente a un <see cref="MoveDataAsset"/>.
    /// Nada de aquí se usa en el combate: es solo una herramienta de revisión.
    /// </summary>
    public sealed class AnimationTestBench : MonoBehaviour
    {
        const float Fps = 60f;

        public Animator animator;
        public TestClip idle;
        public List<TestClip> clips = new List<TestClip>();
        [Range(0.02f, 0.5f)] public float crossFade = 0.12f;
        [Range(0.1f, 3f)] public float speedMultiplier = 1f;
        [Tooltip("Vista previa de retiming: empieza en el inicio del movimiento y ajusta la velocidad para que el golpe caiga en el startup de MoveData.")]
        public bool retimePreview;
        [Tooltip("Los desplazamientos usan la velocidad de la simulación (el clip se acelera/frena y el modelo se mueve): permite ver el deslizamiento de pies.")]
        public bool simulationSpeed;
        [Tooltip("Usa las versiones derivadas con Blender (ya sincronizadas con MoveData) en lugar de los clips originales de Mixamo.")]
        public bool useDerived;
        public int anticipationFrames = 3;
        public bool showHud = true;

        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        readonly AnimationClipPlayable[] _slots = new AnimationClipPlayable[2];
        readonly bool[] _slotUsed = new bool[2];
        int _cur = -1;
        float _fade = 1f;

        TestClip _current;
        float _baseSpeed = 1f;
        float _endTime = float.MaxValue;
        bool _holding;
        Vector3 _startPosition;
        readonly List<string> _log = new List<string>();

        Transform _hips, _footL, _footR, _toesL, _toesR;
        float _footRefL, _footRefR;

        public TestClip Current => _current;
        public string CurrentId => _current != null ? _current.id : "";
        public float CurrentTime => _cur >= 0 && _slotUsed[_cur] ? (float)_slots[_cur].GetTime() : 0f;
        public int CurrentFrame => Mathf.FloorToInt(CurrentTime * Fps) + 1;
        public bool IsPlaying => _cur >= 0 && _slotUsed[_cur];
        public float EffectiveSpeed => _baseSpeed * speedMultiplier;
        public bool Frozen { get; private set; }
        public Vector3 HipsOffset => _hips != null ? Vector3.Scale(_hips.position - transform.position, new Vector3(1, 0, 1)) : Vector3.zero;
        public float FootLeftHeight => _footL != null ? _footL.position.y : 0f;
        public float FootRightHeight => _footR != null ? _footR.position.y : 0f;
        public IReadOnlyList<string> Log => _log;

        /// <summary>Clip que se reproduce para esta entrada: el derivado si está activado y existe, si no el original.</summary>
        public AnimationClip ClipOf(TestClip tc) => useDerived && tc.derived != null ? tc.derived : tc.clip;
        bool IsDerived(TestClip tc) => useDerived && tc.derived != null;

        public static float FrameToTime(int frame) => Mathf.Max(0, frame - 1) / Fps;

        void OnEnable()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            _footL = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            _footR = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            _toesL = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            _toesR = animator.GetBoneTransform(HumanBodyBones.RightToes);
            _footRefL = FootLeftHeight;
            _footRefR = FootRightHeight;
            _startPosition = transform.position;

            _graph = PlayableGraph.Create("AnimationTestBench");
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            AnimationPlayableOutput.Create(_graph, "Animation", animator).SetSourcePlayable(_mixer);
            _graph.Play();

            if (idle != null && idle.clip != null) Play(idle);
        }

        void OnDisable()
        {
            if (_graph.IsValid()) _graph.Destroy();
            _slotUsed[0] = _slotUsed[1] = false;
            _cur = -1;
        }

        // ---------------- API ----------------

        public bool Play(string id)
        {
            if (idle != null && idle.id == id) return Play(idle);
            var tc = clips.Find(c => c.id == id);
            return tc != null && Play(tc);
        }

        public bool Play(TestClip tc)
        {
            if (tc == null || tc.clip == null || !_graph.IsValid()) return false;
            var clip = ClipOf(tc);

            float start = 0f;
            _baseSpeed = 1f;
            _endTime = clip.length;

            if (tc.kind == TestClipKind.Locomotion && simulationSpeed && tc.simSpeed > 0f && clip.apparentSpeed > 0.05f)
                _baseSpeed = tc.simSpeed / clip.apparentSpeed;

            if (!IsDerived(tc) && retimePreview && tc.kind == TestClipKind.Attack && tc.onsetFrame > 0 && tc.strikeFrame > 0 && tc.moveRef != null)
            {
                int startFrame = Mathf.Max(1, tc.onsetFrame - anticipationFrames);
                var move = tc.moveRef.ToMove();
                start = FrameToTime(startFrame);
                // El golpe del clip debe caer en el frame de startup del movimiento (i10 = 10 frames después de pulsar).
                _baseSpeed = Mathf.Max(0.1f, (tc.strikeFrame - startFrame) / (float)Mathf.Max(1, move.Startup));
                float simSeconds = move.TotalFrames / Fps;
                _endTime = Mathf.Min(clip.length, start + simSeconds * _baseSpeed);
            }

            int next = _cur < 0 ? 0 : 1 - _cur;
            if (_slotUsed[next]) Release(next);
            var p = AnimationClipPlayable.Create(_graph, clip);
            p.SetTime(start);
            p.SetSpeed(_baseSpeed * speedMultiplier);
            _graph.Connect(p, 0, _mixer, next);
            _slots[next] = p;
            _slotUsed[next] = true;

            bool first = _cur < 0 || !_slotUsed[_cur];
            _mixer.SetInputWeight(next, first ? 1f : 0f);
            if (!first) _mixer.SetInputWeight(_cur, 1f);
            _fade = first ? 1f : 0f;
            _cur = next;
            _current = tc;
            _holding = false;
            Frozen = false;

            _log.Add(Time.time.ToString("F2") + "s  " + tc.label + (retimePreview && start > 0 ? " (retiming ×" + _baseSpeed.ToString("F2") + ")" : ""));
            if (_log.Count > 6) _log.RemoveAt(0);
            return true;
        }

        public void ResetAll()
        {
            transform.position = _startPosition;
            Play(idle);
        }

        void Release(int slot)
        {
            if (!_slotUsed[slot]) return;
            _graph.Disconnect(_mixer, slot);
            _slots[slot].Destroy();
            _slotUsed[slot] = false;
        }

        // ---------------- Bucle ----------------

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null) HandleInput(kb);
            UpdateFade();
            UpdateCurrent();
        }

        void HandleInput(Keyboard kb)
        {
            if (kb[Key.Space].wasPressedThisFrame) Play(idle);
            if (kb[Key.R].wasPressedThisFrame) ResetAll();
            if (kb[Key.T].wasPressedThisFrame) retimePreview = !retimePreview;
            if (kb[Key.V].wasPressedThisFrame) simulationSpeed = !simulationSpeed;
            if (kb[Key.G].wasPressedThisFrame) { useDerived = !useDerived; if (_current != null) Play(_current); }
            if (kb[Key.Equals].wasPressedThisFrame || kb[Key.NumpadPlus].wasPressedThisFrame) speedMultiplier = Mathf.Min(3f, speedMultiplier + 0.25f);
            if (kb[Key.Minus].wasPressedThisFrame || kb[Key.NumpadMinus].wasPressedThisFrame) speedMultiplier = Mathf.Max(0.1f, speedMultiplier - 0.25f);
            if (kb[Key.F10].wasPressedThisFrame) showHud = !showHud;

            foreach (var tc in clips)
            {
                if (tc.key == Key.None) continue;
                var k = kb[tc.key];
                if (k.wasPressedThisFrame) Play(tc);
                else if (k.wasReleasedThisFrame && (tc.kind == TestClipKind.Locomotion || tc.kind == TestClipKind.Block) && _current == tc)
                    Play(idle);
                else if (k.isPressed && _current == tc && tc.kind == TestClipKind.Block) _holding = true;
            }
        }

        void UpdateFade()
        {
            if (_cur < 0 || _fade >= 1f) return;
            _fade = Mathf.Min(1f, _fade + Time.deltaTime / Mathf.Max(0.01f, crossFade));
            _mixer.SetInputWeight(_cur, _fade);
            int other = 1 - _cur;
            if (_slotUsed[other])
            {
                _mixer.SetInputWeight(other, 1f - _fade);
                if (_fade >= 1f) Release(other);
            }
        }

        void UpdateCurrent()
        {
            if (!IsPlaying || _current == null) return;
            var p = _slots[_cur];
            double t = p.GetTime();
            var tc = _current;
            float length = ClipOf(tc).length;

            p.SetSpeed(Frozen ? 0f : _baseSpeed * speedMultiplier);

            switch (tc.kind)
            {
                case TestClipKind.Idle:
                    if (t >= length) p.SetTime(t - length);
                    break;

                case TestClipKind.Locomotion:
                    if (t >= length) p.SetTime(t - length); // el giro no cierra bien el bucle: se ve el salto
                    if (simulationSpeed && tc.simSpeed > 0f)
                        transform.position += transform.TransformDirection(tc.localDirection.normalized) * (tc.simSpeed * speedMultiplier * Time.deltaTime);
                    break;

                case TestClipKind.Block:
                    if (tc.holdFrame > 0 && _holding && t >= FrameToTime(tc.holdFrame))
                    {
                        Frozen = true;
                        p.SetSpeed(0f);
                    }
                    else if (t >= length) Play(idle);
                    break;

                case TestClipKind.KO:
                    if (t >= length - 0.001f) { Frozen = true; p.SetTime(length - 0.001f); p.SetSpeed(0f); }
                    break;

                default: // Attack, Reaction
                    if (t >= _endTime - 0.0005f) Play(idle);
                    break;
            }
        }

        // ---------------- HUD ----------------

        void OnGUI()
        {
            if (!showHud || _current == null) return;

            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            var box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 17, richText = true, padding = new RectOffset(12, 12, 8, 8) };

            string controls =
                "<b>Controles</b>\n" +
                "Espacio  Fighting Idle        R  reiniciar\n" +
                "1 Lead Jab   2 Jab Cross   3 Body Jab Cross   4 Uppercut Jab\n" +
                "5 Kicking   6 Roundhouse   7 Mma Kick\n" +
                "B (mantener) bloqueo   H golpe recibido   K KO\n" +
                "S (mantener) atrás   A (mantener) strafe izq.   Q (mantener) giro\n" +
                "G clips derivados (Blender) " + OnOff(useDerived) + "   T retiming " + OnOff(retimePreview) + "   V velocidad sim. " + OnOff(simulationSpeed) + "   + / − velocidad ×" + speedMultiplier.ToString("0.00") + "\n" +
                "Cámara: botón derecho = orbitar · rueda = zoom · F1 lateral · F2 frontal · F3 3/4 · F4 trasera · F10 oculta el panel";
            GUI.Box(new Rect(16, 16, 900, 188), controls, box);

            var tc = _current;
            float t = CurrentTime;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<b>" + tc.label + "</b>" + (IsDerived(tc) ? "  <color=#7CFC9A>[derivado]</color>" : "  [original]") + "   frame " + CurrentFrame + " / " + Mathf.RoundToInt(ClipOf(tc).length * Fps) + "   " + t.ToString("0.00") + " / " + ClipOf(tc).length.ToString("0.00") + " s   velocidad ×" + EffectiveSpeed.ToString("0.00") + (Frozen ? "   (congelado)" : ""));
            if (tc.strikeFrame > 0) sb.AppendLine("Golpe del clip: frame " + tc.strikeFrame + " (inicio del movimiento: frame " + tc.onsetFrame + " → " + (tc.strikeFrame - tc.onsetFrame) + " frames de startup natural)");
            if (tc.moveRef != null)
            {
                var m = tc.moveRef.ToMove();
                sb.AppendLine("MoveData " + tc.moveRef.name + ": i" + m.Startup + " activos " + m.Active + " recovery " + m.Recovery + " (" + m.TotalFrames + " frames = " + (m.TotalFrames / Fps).ToString("0.00") + " s)");
                if (tc.strikeFrame > 0 && tc.onsetFrame > 0)
                {
                    float natural = tc.strikeFrame - Mathf.Max(1, tc.onsetFrame - anticipationFrames);
                    sb.AppendLine("Retiming necesario: ×" + (natural / m.Startup).ToString("0.00") + " (el clip trae " + natural + " frames hasta el golpe; MoveData pide " + m.Startup + ")");
                }
            }
            if (tc.kind == TestClipKind.Locomotion)
                sb.AppendLine("Velocidad de raíz del clip " + ClipOf(tc).apparentSpeed.ToString("0.00") + " m/s · simulación " + tc.simSpeed.ToString("0.00") + " m/s → ×" + (ClipOf(tc).apparentSpeed > 0.05f ? (tc.simSpeed / ClipOf(tc).apparentSpeed).ToString("0.00") : "—"));
            var drift = HipsOffset;
            sb.AppendLine("Cadera: altura " + (_hips != null ? _hips.position.y.ToString("0.00") : "-") + " m · deriva horizontal " + drift.magnitude.ToString("0.00") + " m");
            sb.AppendLine("Pies (cm sobre el suelo): izq. " + (FootLeftHeight * 100f).ToString("0") + " (reposo " + (_footRefL * 100f).ToString("0") + ")   der. " + (FootRightHeight * 100f).ToString("0") + " (reposo " + (_footRefR * 100f).ToString("0") + ")" +
                (_toesL != null ? "   puntas " + (_toesL.position.y * 100f).ToString("0") + " / " + (_toesR.position.y * 100f).ToString("0") : ""));
            if (!string.IsNullOrEmpty(tc.note)) sb.AppendLine("<i>" + tc.note + "</i>");
            GUI.Box(new Rect(16, 214, 1180, 40 + 24 * (sb.ToString().Split('\n').Length)), sb.ToString(), box);

            if (_log.Count > 0)
                GUI.Box(new Rect(16, 214 + 50 + 24 * (sb.ToString().Split('\n').Length), 420, 30 + 24 * _log.Count), "<b>Últimos clips</b>\n" + string.Join("\n", _log), box);
        }

        static string OnOff(bool v) => v ? "<color=#7CFC9A>SÍ</color>" : "no";
    }
}
