using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Capa de animación por clips de un luchador humanoide. Cada frame recibe el <see cref="FighterState"/> de la simulación
    /// (<see cref="Apply"/>), pide el clip y el instante a <see cref="ClipPoseSelector"/> y los muestrea con un PlayableGraph
    /// (sin AnimatorController). No lee entradas, no decide nada de combate y no guarda estado de partida: solo un fundido corto
    /// entre clips cuando cambia el estado, que es puramente visual. Con rollback basta con volver a llamar a <see cref="Apply"/>.
    /// </summary>
    public sealed class FighterClipAnimator : MonoBehaviour
    {
        public Animator animator;
        public FighterClipSetAsset clips;
        [Tooltip("Fundido entre clips al cambiar de estado (segundos). Solo visual; 0,06 s = 4 frames.")]
        [Range(0f, 0.3f)] public float crossFade = 0.06f;

        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        readonly AnimationClipPlayable[] _slots = new AnimationClipPlayable[2];
        readonly AnimationClip[] _slotClip = new AnimationClip[2];
        int _cur = -1;
        float _fade = 1f;

        public ClipRequest LastRequest { get; private set; }
        public AnimationClip CurrentClip => _cur >= 0 ? _slotClip[_cur] : null;
        public float CurrentTime => _cur >= 0 && _slotClip[_cur] != null ? (float)_slots[_cur].GetTime() : 0f;

        void OnEnable()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            _graph = PlayableGraph.Create("FighterClipAnimator");
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            AnimationPlayableOutput.Create(_graph, "Animation", animator).SetSourcePlayable(_mixer);
            _graph.Play();
        }

        void OnDisable()
        {
            if (_graph.IsValid()) _graph.Destroy();
            _slotClip[0] = _slotClip[1] = null;
            _cur = -1;
        }

        /// <summary>Muestrea la pose que corresponde a este estado de la simulación.</summary>
        public void Apply(in FighterState state, in MoveSet moves, float subFrame = 0f)
        {
            if (clips == null || !_graph.IsValid()) return;

            var request = clips.Adapt(ClipPoseSelector.Select(state, moves, subFrame));
            LastRequest = request;
            var clip = clips.Resolve(request);
            if (clip == null) return;

            // Volver a la guardia tras un golpe con un fundido algo más largo: cada arte tiene su postura y así no da un salto.
            if (_cur < 0 || _slotClip[_cur] != clip) StartClip(clip, request.Kind == ClipKind.Idle ? Mathf.Max(crossFade, ReturnToGuardFade) : crossFade, clips.freeFootClips == null || !clips.freeFootClips.Contains(clip));

            float seconds = request.Seconds * clips.TimeScaleFor(request);
            float t = request.Loop ? Mathf.Repeat(seconds, clip.length) : Mathf.Min(seconds, clip.length);
            _slots[_cur].SetTime(t);
        }

        /// <summary>Muestrea un clip concreto fuera de la simulación (entrada del luchador). No cambia <see cref="LastRequest"/>.</summary>
        public void ApplyClip(AnimationClip clip, float seconds, bool loop) => ApplyClip(clip, seconds, loop, crossFade);

        /// <summary>Igual que <see cref="ApplyClip(AnimationClip, float, bool)"/> con un fundido propio al cambiar de clip (cinemáticas).</summary>
        public void ApplyClip(AnimationClip clip, float seconds, bool loop, float fade)
        {
            if (clip == null || !_graph.IsValid()) return;
            // Los clips de patada «de pie libre» también van sin la meta de pie del clip en las cinemáticas.
            if (_cur < 0 || _slotClip[_cur] != clip) StartClip(clip, fade, clips == null || clips.freeFootClips == null || !clips.freeFootClips.Contains(clip));
            float t = loop ? Mathf.Repeat(seconds, clip.length) : Mathf.Clamp(seconds, 0f, clip.length);
            _slots[_cur].SetTime(t);
        }

        void Update()
        {
            if (_cur < 0 || _fade >= 1f) return;

            _fade = _fadeTime <= 0f ? 1f : Mathf.Min(1f, _fade + Time.unscaledDeltaTime / _fadeTime);
            _mixer.SetInputWeight(_cur, _fade);
            int other = 1 - _cur;
            if (_slotClip[other] != null)
            {
                _mixer.SetInputWeight(other, 1f - _fade);
                if (_fade >= 1f) Release(other);
            }
        }

        public const float ReturnToGuardFade = 0.16f;
        float _fadeTime;

        void StartClip(AnimationClip clip) => StartClip(clip, crossFade);

        void StartClip(AnimationClip clip, float fade) => StartClip(clip, fade, true);

        /// <param name="footIk">false: sin las metas de IK de pies del clip (clips retocados, ver <see cref="FighterClipSetAsset.freeFootClips"/>).</param>
        void StartClip(AnimationClip clip, float fade, bool footIk)
        {
            _fadeTime = fade;
            int next = _cur < 0 ? 0 : 1 - _cur;
            if (_slotClip[next] != null) Release(next);

            var p = AnimationClipPlayable.Create(_graph, clip);
            p.SetSpeed(0); // el tiempo lo fija la simulación en cada Apply
            if (!footIk) p.SetApplyFootIK(false);
            _graph.Connect(p, 0, _mixer, next);
            _slots[next] = p;
            _slotClip[next] = clip;

            bool first = _cur < 0 || _slotClip[_cur] == null || fade <= 0f;
            _mixer.SetInputWeight(next, first ? 1f : 0f);
            if (first && _cur >= 0 && _slotClip[_cur] != null) Release(_cur);
            else if (!first) _mixer.SetInputWeight(_cur, 1f);
            _fade = first ? 1f : 0f;
            _cur = next;
        }

        void Release(int slot)
        {
            if (_slotClip[slot] == null) return;
            _graph.Disconnect(_mixer, slot);
            _slots[slot].Destroy();
            _slotClip[slot] = null;
        }
    }
}
