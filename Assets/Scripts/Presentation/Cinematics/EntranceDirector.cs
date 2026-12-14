using System;
using System.Collections;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Cinemáticas de entrada de la Ronda 1 (20 s por luchador): primero P1 con el rival aún fuera de escena, luego P2 con P1
    /// esperando en guardia. Cada una sigue su guion (<see cref="EntranceCatalog"/>): pista de cuerpo, pista de cámara y efectos.
    /// Solo presentación: la simulación sigue en pausa y la compuerta cerrada, y al terminar todo vuelve a su sitio de combate.
    /// Confirmar salta la cinemática en curso; Start/Esc las salta todas.
    /// </summary>
    public sealed class EntranceDirector : MonoBehaviour
    {
        /// <summary>Apagado en pruebas de flujo que no tratan de las entradas (si no, cada carga de combate tardaría 40 s).</summary>
        public static bool Enabled = true;
        /// <summary>Solo capturas: congela la cinemática en este instante (segundos; -1 = normal).</summary>
        public static float DebugHoldAt = -1f;
        /// <summary>Solo capturas: congela solo la cinemática de este jugador (0 o 1).</summary>
        public static int DebugHoldPlayer = 0;
        /// <summary>Solo pruebas: acelera el reloj de la cinemática (1 = tiempo real).</summary>
        public static float SpeedForTests = 1f;
        /// <summary>Hay una cinemática de entrada en pantalla (el HUD se esconde).</summary>
        public static bool Running { get; private set; }

        public bool Active { get; private set; }
        public int Played { get; private set; }
        public int Skipped { get; private set; }
        /// <summary>Jugador cuya cinemática se ve (-1 = ninguna).</summary>
        public int Current { get; private set; } = -1;
        public float Elapsed { get; private set; }
        public EntranceScript CurrentScript { get; private set; }

        const float FadeIn = 0.45f, FadeOut = 0.35f, BarFraction = 0.105f;
        /// <summary>Velocidad (m/s) a la que avanzan los pies en los clips <c>Paseo_*</c> (specs_entradas.py): el clip se reproduce
        /// según la distancia recorrida, así los pies no patinan aunque cada guion camine a otra velocidad.</summary>
        public const float WalkClipSpeed = 1.2f;
        /// <summary>Segundos que se mantiene la pose final antes de volver a la guardia.</summary>
        public const float PoseHold = 1.6f;

        FightCamera _cam;
        ImpactFxDirector _fx;
        CombatSfxPlayer _sfx;
        readonly MenuInput _input = new MenuInput();
        Coroutine _run;
        bool _skipOne, _skipAll;

        // Interfaz
        Canvas _canvas;
        RectTransform _barTop, _barBottom;
        Image _fade, _flash;
        CanvasGroup _titleGroup;
        RectTransform _titleRoot, _accent;
        Text _name, _art, _taunt, _hint;
        // Rótulo y destello medidos en tiempo del guion (deterministas: se ven igual al congelar un instante para capturas).
        float _t, _flashAt = -1f, _flashSeconds, _flashPeak, _titleAt = -1f, _titleTotal;

        public void Configure(FightCamera cam, ImpactFxDirector fx) { _cam = cam; _fx = fx; }

        /// <summary>Reproduce las dos entradas y llama a <paramref name="done"/> al terminar (o al saltarlas).</summary>
        public bool Play(FighterView v1, FighterDefinitionAsset d1, FighterView v2, FighterDefinitionAsset d2, Action done)
        {
            if (Active || v1 == null || v2 == null) return false;
            if (_canvas == null) Build();
            if (_sfx == null) _sfx = new CombatSfxPlayer(transform);
            _run = StartCoroutine(Run(v1, d1, v2, d2, done));
            return true;
        }

        public void AbortForTests()
        {
            if (_run != null) StopCoroutine(_run);
            _run = null;
            Finish(_v1, _v2);
        }

        FighterView _v1, _v2;

        IEnumerator Run(FighterView v1, FighterDefinitionAsset d1, FighterView v2, FighterDefinitionAsset d2, Action done)
        {
            _v1 = v1; _v2 = v2;
            Active = Running = true;
            _skipOne = _skipAll = false;
            _canvas.enabled = true;
            v1.BeginCinematic(); v2.BeginCinematic();
            v2.SetHidden(true);

            yield return One(v1, v2, d1, EntranceCatalog.For(d1 != null ? d1.Id : null));
            v2.SetHidden(false);
            if (!_skipAll) yield return One(v2, v1, d2, EntranceCatalog.For(d2 != null ? d2.Id : null));

            Finish(v1, v2);
            done?.Invoke();
        }

        void Finish(FighterView v1, FighterView v2)
        {
            if (v1 != null) v1.EndCinematic();
            if (v2 != null) v2.EndCinematic();
            if (_cam != null) _cam.ClearOverride();
            if (_canvas != null) _canvas.enabled = false;
            SetLights(false);
            Active = Running = false;
            Current = -1;
            CurrentScript = null;
        }

        IEnumerator One(FighterView me, FighterView rival, FighterDefinitionAsset def, EntranceScript script)
        {
            Current = me.Player;
            CurrentScript = script;
            Elapsed = 0f;
            _skipOne = false;
            int nextCue = 0;
            var fired = new bool[script.Anim.Count];
            SetTitle(def, me.Player);
            _titleAt = _flashAt = -1f;
            var accent = me.Player == 0 ? FmTheme.Crimson : FmTheme.P2Steel;
            _accent.GetComponent<Image>().color = accent;
            _art.color = accent;

            float fadeOutAt = -1f;
            while (true)
            {
                PollSkip();
                bool hold = DebugHoldAt >= 0f && DebugHoldPlayer == me.Player;
                if (hold) Elapsed = Mathf.Min(DebugHoldAt, EntranceScript.Duration);
                else Elapsed += Time.unscaledDeltaTime * Mathf.Max(0.01f, SpeedForTests);
                if ((_skipOne || _skipAll) && fadeOutAt < 0f) { fadeOutAt = Elapsed; Skipped++; }
                float end = fadeOutAt >= 0f ? fadeOutAt + FadeOut : EntranceScript.Duration;
                if (!hold && Elapsed >= end) break;

                float t = _t = Mathf.Min(Elapsed, EntranceScript.Duration);
                PoseBody(me, rival, script, t, fired, hold);
                // El que ya entró espera en su guardia, respirando (con la simulación en pausa su guardia estaría congelada).
                if (rival.InCinematic && !rival.IsHidden && rival.ClipSet != null)
                    rival.CinematicPose(rival.ClipSet.idle, Time.unscaledTime, true, 0.25f, Vector3.zero, 0f);
                PoseCamera(me, rival, script, t);
                PoseLights(me, rival, script, t, accent);
                while (nextCue < script.Cues.Count && script.Cues[nextCue].At <= t)
                {
                    if (!hold || script.Cues[nextCue].Kind == EntranceCue.Title) FireCue(me, script.Cues[nextCue]);
                    nextCue++;
                }

                // Negro al empezar y al acabar (o al saltar).
                float fade = Mathf.Clamp01(1f - t / FadeIn);
                if (fadeOutAt >= 0f) fade = Mathf.Max(fade, Mathf.Clamp01((Elapsed - fadeOutAt) / FadeOut));
                else fade = Mathf.Max(fade, Mathf.Clamp01((t - (EntranceScript.Duration - FadeOut)) / FadeOut));
                TickOverlay(t, fade, hold);
                yield return null;
            }
            Played++;
            _titleAt = _flashAt = -1f;
            me.SetHidden(false);
        }

        void PollSkip()
        {
            _input.Poll();
            if (_input.PausePressed) _skipAll = true;
            foreach (var p in _input.Presses) if (p.Command == MenuCommand.Confirm) _skipOne = true;
        }

        // ---------- Cuerpo ----------
        void PoseBody(FighterView me, FighterView rival, EntranceScript s, float t, bool[] fired, bool hold)
        {
            var set = me.ClipSet;
            if (set == null) return;
            int i = s.AnimAt(t, out float local);
            if (i < 0) return;
            var b = s.Anim[i];
            AnimationClip clip; bool loop = false; float time = local * (b.Speed > 0f ? b.Speed : 1f);
            switch (b.Kind)
            {
                case EntranceAnim.Walk:
                    if (set.entranceWalk != null)
                    {
                        clip = set.entranceWalk; loop = true;
                        s.BodyAt(t, out var walked, out _);
                        float clipSpeed = set.entranceWalkSpeed > 0f ? set.entranceWalkSpeed : WalkClipSpeed;
                        time = Vector3.Distance(b.From, walked) / clipSpeed / Mathf.Max(0.5f, me.transform.lossyScale.y);
                    }
                    else
                    {
                        clip = set.walkBack != null ? set.walkBack : set.idle; loop = true;
                        if (clip != null && clip == set.walkBack) time = clip.length - Mathf.Repeat(time * 1.1f, clip.length); // atrás al revés = avanzar
                    }
                    break;
                case EntranceAnim.Ritual: clip = set.entranceRitual != null ? set.entranceRitual : set.idle; loop = set.entranceRitual == null; break;
                case EntranceAnim.Pose:
                    clip = set.entrancePose != null ? set.entrancePose : (set.furyRoar != null ? set.furyRoar : set.idle);
                    // La pose no se queda congelada hasta el final: tras mantenerla un momento vuelve a su guardia, viva, que es
                    // además como empieza el combate (sin salto al acabar la cinemática).
                    if (clip != null && clip != set.idle && set.idle != null && time > clip.length + PoseHold)
                    {
                        float into = time - (clip.length + PoseHold);
                        s.BodyAt(t, out var poseOff, out float poseYaw);
                        EntranceScript.Axes(me.transform.position, rival.transform.position, out var pf, out var ps);
                        me.CinematicPose(set.idle, into, true, 0.5f, ps * poseOff.x + Vector3.up * poseOff.y + pf * poseOff.z, poseYaw);
                        return;
                    }
                    break;
                case EntranceAnim.Roar: clip = set.furyRoar != null ? set.furyRoar : set.idle; break;
                case EntranceAnim.Move:
                    {
                        var req = new ClipRequest(ClipKind.Move, b.MoveId, 0f, false);
                        clip = set.Resolve(req);
                        time *= set.TimeScaleFor(req);
                        break;
                    }
                default: clip = set.idle; loop = true; break;
            }
            s.BodyAt(t, out var off, out float yaw);
            EntranceScript.Axes(me.transform.position, rival.transform.position, out var fwd, out var side);
            Vector3 world = side * off.x + Vector3.up * off.y + fwd * off.z;
            me.CinematicPose(clip, time, loop, b.Fade, world, yaw);

            // Impacto del golpe: sonido, sacudida y, en el remate, destello. Una vez por tramo.
            if (!hold && b.Kind == EntranceAnim.Move && b.Impact > 0 && !fired[i] && clip != null && clip != set.idle && time >= clip.length * 0.42f)
            {
                fired[i] = true;
                var kind = b.Impact >= 3 ? SfxKind.HitCounter : b.Impact == 2 ? SfxKind.HitHeavy : SfxKind.HitLight;
                PlaySfx(kind, b.Impact >= 3 ? 0.95f : 0.8f, b.Speed < 0.6f ? 0.82f : 1f);
                if (_cam != null && HudPreferences.Motion != HudMotionLevel.Off) _cam.Shake(b.Impact >= 3 ? 0.16f : b.Impact == 2 ? 0.08f : 0.035f, b.Impact >= 3 ? 0.4f : 0.18f);
                if (b.Impact >= 3) Flash(0.55f, 0.22f);
            }
        }

        // ---------- Cámara ----------
        void PoseCamera(FighterView me, FighterView rival, EntranceScript s, float t)
        {
            if (_cam == null) return;
            int i = s.ShotAt(t, out float local);
            if (i < 0) return;
            var shot = s.Shots[i];
            EntranceScript.Evaluate(shot, local, out var lp, out var ll, out float fov);
            // Al empezar cada plano: si desde ese lado se le vería la espalda (cada arte tiene la guardia hacia un lado), se usa
            // el plano en espejo. Se decide una vez por plano para que no salte a mitad.
            if (_shotOf != me || _shotIndex != i)
            {
                _shotOf = me; _shotIndex = i;
                _mirror = SeesTheBack(me, rival, lp, ll, s, t);
            }
            if (_mirror) { lp.x = -lp.x; ll.x = -ll.x; }
            Vector3 spot = me.transform.position;
            EntranceScript.Axes(spot, rival.transform.position, out var fwd, out var side);
            s.BodyAt(t, out var off, out _);
            Vector3 origin = spot + (side * off.x + Vector3.up * off.y + fwd * off.z) * shot.Track;
            float scale = Mathf.Max(0.5f, me.transform.lossyScale.y); // los luchadores grandes, plano algo más abierto
            var pos = EntranceScript.ToWorld(lp * scale, origin, fwd, side);
            var look = EntranceScript.ToWorld(ll * scale, origin, fwd, side);
            // Siempre lo graba a él: si el clip (ritual, golpes con desplazamiento) lo saca del sitio que espera el plano, la cámara
            // y su mira lo acompañan; y nunca sube por encima del luchador.
            Vector3 drift = BodyDrift(me, spot + side * off.x + Vector3.up * off.y + fwd * off.z);
            pos += drift; look += drift;
            float top = spot.y + EntranceScript.MaxCameraHeight * scale;
            if (pos.y > top) pos.y = top;
            if (pos.y < 0.12f) pos.y = 0.12f; // nunca bajo el suelo
            _cam.SetOverride(pos, look, fov, 1f);
        }

        FighterView _shotOf; int _shotIndex = -1; bool _mirror;
        Transform _armL, _armR;
        /// <summary>El último plano se dio la vuelta para grabarlo de frente (pruebas y diagnóstico).</summary>
        public bool Mirrored => _mirror;

        bool SeesTheBack(FighterView me, FighterView rival, Vector3 lp, Vector3 ll, EntranceScript off0, float t)
        {
            BodyDrift(me, me.transform.position); // asegura los huesos en caché
            if (_armL == null || _armR == null) return false;
            Vector3 across = _armR.position - _armL.position; across.y = 0f;
            if (across.sqrMagnitude < 1e-4f) return false;
            Vector3 chest = Vector3.Cross(across.normalized, Vector3.up); // hacia donde mira el pecho
            EntranceScript.Axes(me.transform.position, rival.transform.position, out var fwd, out var side);
            Vector3 cam = side * (lp.x - ll.x) + fwd * (lp.z - ll.z);
            if (cam.sqrMagnitude < 1e-4f) return false;
            cam.Normalize();
            Vector3 mirrored = side * -(lp.x - ll.x) + fwd * (lp.z - ll.z); mirrored.Normalize();
            float now = Vector3.Dot(chest, cam), other = Vector3.Dot(chest, mirrored);
            return now < -0.15f && other > now + 0.2f;
        }

        FighterView _hipsOf; Transform _hips;
        /// <summary>Desvío horizontal real de las caderas respecto al sitio previsto, descontada una holgura.</summary>
        Vector3 BodyDrift(FighterView me, Vector3 expected)
        {
            if (_hipsOf != me)
            {
                _hipsOf = me; _hips = null; _armL = _armR = null;
                var model = me.ClipModel;
                foreach (var a in model != null ? model.GetComponentsInChildren<Animator>(true) : new Animator[0])
                    if (a.isHuman && a.gameObject.activeInHierarchy)
                    {
                        _hips = a.GetBoneTransform(HumanBodyBones.Hips);
                        _armL = a.GetBoneTransform(HumanBodyBones.LeftUpperArm); _armR = a.GetBoneTransform(HumanBodyBones.RightUpperArm);
                        if (_hips != null) break;
                    }
            }
            if (_hips == null) return Vector3.zero;
            Vector3 d = _hips.position - expected;
            // Altura: las caderas de pie quedan a ~0,95 m; si la pose baja al suelo o salta, el plano baja o sube con él.
            float dy = d.y - 0.95f * Mathf.Max(0.5f, me.transform.lossyScale.y); d.y = 0f;
            float m = d.magnitude;
            LastDrift = m;
            Vector3 r = m > EntranceScript.FollowSlack ? d * ((m - EntranceScript.FollowSlack) / m) : Vector3.zero;
            r.y = dy < -EntranceScript.FollowSlack ? dy * 0.9f : dy > 0.45f ? dy - 0.45f : 0f; // en el suelo, casi todo el descenso: si no, queda en el borde
            return r;
        }
        /// <summary>Último desvío medido de las caderas (m; pruebas y diagnóstico).</summary>
        public float LastDrift { get; private set; }

        // ---------- Luz de cine ----------
        // Principal cálida desde delante y arriba, y contraluz del color del jugador desde detrás: separan al luchador del fondo.
        Light _key, _rim;

        void SetLights(bool on)
        {
            if (_key != null) _key.enabled = on;
            if (_rim != null) _rim.enabled = on;
        }

        static Light MakeSpot(string name, Transform parent, float angle, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot; l.spotAngle = angle; l.innerSpotAngle = angle * 0.55f; l.range = range;
            l.shadows = LightShadows.None; l.enabled = false;
            return l;
        }

        void PoseLights(FighterView me, FighterView rival, EntranceScript s, float t, Color accent)
        {
            if (_key == null)
            {
                _key = MakeSpot("LuzPrincipal", transform, 46f, 9f); _rim = MakeSpot("Contraluz", transform, 58f, 8f);
                _key.shadows = LightShadows.Soft; _key.shadowStrength = 0.85f; // sombra de contacto bajo los pies
            }
            EntranceScript.Axes(me.transform.position, rival.transform.position, out var fwd, out var side);
            s.BodyAt(t, out var off, out _);
            Vector3 body = me.transform.position + side * off.x + Vector3.up * off.y + fwd * off.z;
            Vector3 chest = body + Vector3.up * 1.25f;
            float up = Mathf.Clamp01(t / 0.8f) * Mathf.Clamp01((EntranceScript.Duration - t) / 0.5f);

            _key.transform.position = body + side * 2.2f + fwd * 1.6f + Vector3.up * 3.3f;
            _key.transform.rotation = Quaternion.LookRotation(chest - _key.transform.position);
            _key.color = new Color(1f, 0.9f, 0.8f);
            _key.intensity = 7.5f * up;

            _rim.transform.position = body - fwd * 2.0f - side * 1.3f + Vector3.up * 2.7f;
            _rim.transform.rotation = Quaternion.LookRotation(chest - _rim.transform.position);
            _rim.color = Color.Lerp(accent, Color.white, 0.8f); // casi blanco: el color del jugador teñía la piel de rojo o morado
            _rim.intensity = 5f * up;
            SetLights(true);
        }

        // ---------- Efectos ----------
        void FireCue(FighterView me, in CueAt c)
        {
            bool motion = HudPreferences.Motion != HudMotionLevel.Off;
            switch (c.Kind)
            {
                case EntranceCue.Title:
                    _titleAt = c.At; _titleTotal = Mathf.Max(1f, c.Value);
                    UiSfx.Play(UiSound.Slam, 0.8f);
                    break;
                case EntranceCue.Aura:
                    me.AuraBurst();
                    break;
                case EntranceCue.Shake:
                    if (_cam != null && motion) _cam.Shake(c.Value, 0.3f);
                    break;
                case EntranceCue.Flash:
                    Flash(c.Value, 0.25f);
                    break;
                case EntranceCue.Stomp:
                    {
                        float k = Mathf.Clamp01(c.Value);
                        PlaySfx(SfxKind.BodyFall, Mathf.Lerp(0.5f, 0.95f, k), 0.8f);
                        if (_cam != null && motion) _cam.Shake(Mathf.Lerp(0.04f, 0.14f, k), 0.3f);
                        if (_fx != null) _fx.GroundImpact(me.transform.position + Vector3.up * 0.02f, Mathf.Min(0.85f, k), Time.frameCount, 20 + me.Player);
                        break;
                    }
                case EntranceCue.Whoosh: UiSfx.Play(UiSound.Whoosh, Mathf.Clamp01(c.Value)); break;
                case EntranceCue.Slam: UiSfx.Play(UiSound.Slam, Mathf.Clamp01(c.Value)); break;
            }
        }

        void PlaySfx(SfxKind kind, float volume, float pitch)
            => _sfx?.Play(new SfxPlan { Kind = kind, Variant = Time.frameCount % CombatSfxLogic.Variants, Volume = volume, Pitch = pitch },
                          GameSettings.Volume(GameSettings.BusSfx));

        void Flash(float peak, float seconds)
        {
            if (HudPreferences.Motion == HudMotionLevel.Off) peak *= 0.4f;
            _flashPeak = Mathf.Clamp01(peak);
            _flashAt = _t; _flashSeconds = Mathf.Max(0.05f, seconds);
        }

        // ---------- Interfaz ----------
        void SetTitle(FighterDefinitionAsset def, int player)
        {
            string name = def != null ? def.ShownName : "";
            string art = def != null ? (string.IsNullOrEmpty(def.martialArts) ? def.styleName : def.martialArts) : "";
            string taunt = def != null ? FighterSignatures.For(def).Taunt : "";
            _name.text = name.ToUpperInvariant();
            _art.text = art.ToUpperInvariant();
            _taunt.text = string.IsNullOrEmpty(taunt) ? "" : "«" + taunt + "»";
            bool left = player == 0;
            var anchor = left ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
            _titleRoot.anchorMin = _titleRoot.anchorMax = _titleRoot.pivot = anchor;
            _titleRoot.anchoredPosition = new Vector2(left ? 110f : -110f, -170f);
            var align = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            _name.alignment = _art.alignment = _taunt.alignment = align;
            foreach (var r in new[] { _name.rectTransform, _art.rectTransform, _taunt.rectTransform, _accent })
            {
                r.anchorMin = r.anchorMax = r.pivot = anchor;
                r.anchoredPosition = new Vector2(0f, r.anchoredPosition.y);
            }
        }

        void TickOverlay(float t, float fade, bool hold)
        {
            // Bandas de cine: entran en el primer medio segundo.
            float bars = FmTheme.EaseOutCubic(Mathf.Clamp01(t / 0.6f));
            float h = 1080f * BarFraction * bars;
            _barTop.sizeDelta = new Vector2(0f, h);
            _barBottom.sizeDelta = new Vector2(0f, h);
            _fade.color = new Color(0f, 0f, 0f, fade);

            float flash = _flashAt >= 0f ? 1f - (t - _flashAt) / _flashSeconds : 0f;
            _flash.color = new Color(1f, 0.97f, 0.92f, _flashPeak * Mathf.Clamp01(flash) * Mathf.Clamp01(flash));

            // Rótulo: entra deslizándose, la línea de acento se estira y sale con un fundido.
            float shown = _titleAt >= 0f ? t - _titleAt : -1f, left = _titleTotal - shown;
            bool on = shown >= 0f && left > 0f;
            float inK = on ? FmTheme.EaseOutCubic(Mathf.Clamp01(shown / 0.45f)) : 0f;
            float outK = on ? Mathf.Clamp01(left / 0.4f) : 0f;
            _titleGroup.alpha = inK * outK;
            float slide = (1f - inK) * 90f * (Current == 0 ? -1f : 1f);
            _titleRoot.anchoredPosition = new Vector2((Current == 0 ? 110f : -110f) + slide, -170f);
            _accent.sizeDelta = new Vector2(560f * FmTheme.EaseOutCubic(Mathf.Clamp01((shown - 0.1f) / 0.5f)), 6f);
            _name.rectTransform.localScale = Vector3.one * (1f + 0.12f * (1f - inK));
            _hint.enabled = !hold && t > 0.8f;
        }

        void Build()
        {
            _canvas = UiKit.MakeCanvas("EntranceCinematic", transform, 180);
            UiKit.AttachToCamera(_canvas);
            _canvas.planeDistance = 0.5f;
            var root = _canvas.transform;

            _flash = UiKit.MakeBackdrop("Destello", root, new Color(1f, 1f, 1f, 0f));

            _titleRoot = UiKit.MakeRect("Rotulo", root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1100f, 320f));
            _titleGroup = _titleRoot.gameObject.AddComponent<CanvasGroup>();
            _art = UiKit.MakeText("Arte", _titleRoot, Vector2.zero, new Vector2(0f, 96f), new Vector2(1100f, 50f), FmTheme.TypeH2, FmTheme.Crimson, TextAnchor.MiddleLeft, true);
            _art.fontStyle = FontStyle.Bold;
            _name = UiKit.MakeText("Nombre", _titleRoot, Vector2.zero, new Vector2(0f, 20f), new Vector2(1100f, 140f), 132, FmTheme.Silver, TextAnchor.MiddleLeft, true);
            _name.fontStyle = FontStyle.BoldAndItalic;
            var o = _name.GetComponent<Outline>(); o.effectDistance = new Vector2(5f, -5f);
            _accent = UiKit.MakeImage("Acento", _titleRoot, FmTheme.Crimson, Vector2.zero, new Vector2(0f, -56f), new Vector2(0f, 6f)).rectTransform;
            _taunt = UiKit.MakeText("Frase", _titleRoot, Vector2.zero, new Vector2(0f, -100f), new Vector2(1100f, 50f), FmTheme.TypeH3, FmTheme.SilverDim, TextAnchor.MiddleLeft, true);
            _taunt.fontStyle = FontStyle.Italic;

            _barTop = UiKit.MakeRect("BandaArriba", root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 0f));
            _barTop.gameObject.AddComponent<Image>().color = Color.black;
            _barBottom = UiKit.MakeRect("BandaAbajo", root, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 0f));
            _barBottom.gameObject.AddComponent<Image>().color = Color.black;
            _hint = UiKit.MakeText("Saltar", _barBottom, new Vector2(1f, 0.5f), new Vector2(-260f, 0f), new Vector2(480f, 40f), FmTheme.TypeCaption, FmTheme.SilverDim, TextAnchor.MiddleRight);
            _hint.rectTransform.anchorMin = _hint.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _hint.text = "CONFIRMAR  saltar     START  saltar todo";

            _fade = UiKit.MakeBackdrop("Negro", root, new Color(0f, 0f, 0f, 1f));
            foreach (var g in new Graphic[] { _flash, _fade, _barTop.GetComponent<Image>(), _barBottom.GetComponent<Image>() }) g.raycastTarget = false;
            _titleGroup.alpha = 0f;
            _canvas.enabled = false;
        }

        void OnDestroy() { if (Active) Running = false; }
    }
}
