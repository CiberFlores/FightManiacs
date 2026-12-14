using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Módulo 2 de «Ultimate Feel» (2026-11-24): el HUD reacciona con presets de Feel (<see cref="HudFeelPreset"/>, prefabs editables en
    /// <c>Resources/Feel</c>, creados por <c>FeelPresetBuilder</c>) a lo que ya decidió la simulación: daño real (graduado por
    /// <see cref="CombatTiers"/>, también en los golpes ligeros), vida crítica con histéresis (<see cref="CriticalTracker"/>), K.O.,
    /// combo, ronda ganada, arranque de ronda y últimos segundos. Feel mueve envolturas propias (barra, retrato y reloj) y destellos
    /// superpuestos; el código sigue moviendo lo de dentro, así que no se pisan. Respeta «Animación de interfaz» (sin movimientos en
    /// reducida; ni movimientos ni destellos en apagada) y «Destellos». Nunca toca la vida real ni el estado de la simulación.
    /// </summary>
    public sealed partial class MatchHud
    {
        /// <summary>Con false el HUD se comporta como antes de Feel (comparaciones antes/después y respaldo si faltan los presets).</summary>
        public static bool UseFeel = true;

        sealed class FeelSide
        {
            public RectTransform Bar, Portrait;
            public Image BarFlash, PortraitFlash, PortraitCrit, Crack;
            public CanvasGroup BarFlashGroup, PortraitFlashGroup;
            public readonly MMF_Player[] Players = new MMF_Player[HudFeelLogic.Count];
            public readonly CriticalTracker Critical = new CriticalTracker();
            public CriticalChange Change;
            public int Health = SimConstants.MaxHealth, ComboShown;
            public float DropTimer;
        }

        readonly FeelSide[] _f = { new FeelSide(), new FeelSide() };
        readonly MMF_Player[] _sharedFeel = new MMF_Player[HudFeelLogic.Count];
        readonly int[] _feelPlays = new int[HudFeelLogic.Count];
        readonly float[] _feelIntensity = new float[HudFeelLogic.Count];
        RectTransform _timerFeel;
        Image _timerFlash, _domFlash;
        CanvasGroup _timerFlashGroup, _domFlashGroup;
        BloodUiLayer _hudBloodLayer;
        Sprite _crackSprite;
        Vector2 _domBarRest;
        bool _hudFeelReady, _feelBuilt, _feelSubscribed, _wasUrgent, _ambientCritical, _roundStartPending = true;

        // ---------- Lectura para pruebas ----------

        public bool HudFeelReady => _hudFeelReady;
        public int HudFeelPlays(HudFeelPreset p) => _feelPlays[(int)p];
        /// <summary>Intensidad con la que se reprodujo por última vez (la del daño sale del nivel real del golpe).</summary>
        public float HudFeelLastIntensity(HudFeelPreset p) => _feelIntensity[(int)p];
        /// <summary>Algún preset del HUD sigue reproduciéndose (para pruebas: esperar a que el HUD quede quieto).</summary>
        public bool HudFeelBusy
        {
            get
            {
                foreach (var f in _f) foreach (var pl in f.Players) if (pl != null && pl.IsPlaying) return true;
                foreach (var pl in _sharedFeel) if (pl != null && pl.IsPlaying) return true;
                return false;
            }
        }
        public bool CriticalActive(int player) => _f[player].Critical.Active;
        public float CrackAlpha(int player) => _f[player].Crack != null ? _f[player].Crack.color.a : 0f;
        public float PortraitCriticalAlpha(int player) => _f[player].PortraitCrit != null ? _f[player].PortraitCrit.color.a : 0f;
        public float BarFlashAlpha(int player) => _f[player].BarFlash != null ? _f[player].BarFlash.color.a : 0f;
        public float PortraitFlashAlpha(int player) => _f[player].PortraitFlash != null ? _f[player].PortraitFlash.color.a : 0f;
        public float PortraitPunch(int player) => _f[player].Portrait != null ? _f[player].Portrait.localScale.x : 1f;
        public float TimerFeelScale => _timerFeel != null ? _timerFeel.localScale.x : 1f;
        public float TimerFeelOffset => _timerFeel != null ? _timerFeel.anchoredPosition.x : 0f;
        public float TimerFlashAlpha => _timerFlash != null ? _timerFlash.color.a : 0f;
        public float DominanceShake => _domBar != null ? _domBar.anchoredPosition.y - _domBarRest.y : 0f;
        public float ComboPunch(int player) => _s[player].Combo != null ? _s[player].Combo.rectTransform.localScale.x : 1f;
        public float PipScale(int player, int index) => _s[player].Rings != null && index >= 0 && index < _s[player].Rings.Length ? _s[player].Rings[index].rectTransform.localScale.x : 1f;
        public bool AmbientCritical => _ambientCritical;
        public MMF_Player HudFeelPlayer(HudFeelPreset p, int player = 0) => HudFeelLogic.PerSide(p) ? _f[player].Players[(int)p] : _sharedFeel[(int)p];

        // ---------- Construcción ----------

        /// <summary>Envoltura a pantalla completa de su padre: la mueve Feel; lo de dentro lo sigue moviendo el código.</summary>
        static RectTransform FeelWrapper(RectTransform parent)
        {
            var r = Rt("Feel", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        void BuildFeelLayers()
        {
            _crackSprite = MakeCrackSprite();
            for (int p = 0; p < 2; p++)
            {
                var s = _s[p];
                var f = _f[p];
                // Barra: destello blanco sobre la media barra (dentro de la ventana; la reacción al impacto).
                f.BarFlash = Img("FeelFlash", s.Gfx, _whiteSprite, new Color(1f, 1f, 1f, 0f));
                f.BarFlashGroup = f.BarFlash.gameObject.AddComponent<CanvasGroup>();
                // Retrato (dentro del recorte del marco): destello, pulso rojo de la vida crítica y grieta del K.O.
                f.PortraitFlash = Img("FeelFlash", s.PortraitCanvas, null, new Color(1f, 1f, 1f, 0f));
                f.PortraitFlashGroup = f.PortraitFlash.gameObject.AddComponent<CanvasGroup>();
                f.PortraitCrit = Img("FeelCritical", s.PortraitCanvas, null, new Color(1f, 0.06f, 0.04f, 0f));
                f.Crack = Img("FeelCrack", s.PortraitCanvas, _crackSprite, new Color(0.07f, 0.02f, 0.02f, 0f));
            }
            // Reloj: halo sobre el cristal y bajo los números.
            _timerFlash = Img("FeelFlash", _timerGfx, _glowSprite, new Color(1f, 1f, 1f, 0f));
            var tr = _timerFlash.rectTransform;
            tr.anchorMin = new Vector2(0.04f, 0.04f); tr.anchorMax = new Vector2(0.96f, 1f);
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            _timerFlashGroup = _timerFlash.gameObject.AddComponent<CanvasGroup>();
            // Barra compartida del Dominio: destello con la forma de la ventana (dentro de su máscara).
            _domFlash = Img("FeelFlash", _barMask, null, new Color(1f, 1f, 1f, 0f));
            _domFlashGroup = _domFlash.gameObject.AddComponent<CanvasGroup>();
            _domBarRest = _domBar.anchoredPosition;

            // Las capas pasan casi todo el tiempo transparentes: así no se dibujan (ni cuentan en el lote del lienzo) hasta que destellan.
            foreach (var img in new[] { _timerFlash, _domFlash, _f[0].BarFlash, _f[0].PortraitFlash, _f[0].PortraitCrit, _f[0].Crack,
                                        _f[1].BarFlash, _f[1].PortraitFlash, _f[1].PortraitCrit, _f[1].Crack })
                img.canvasRenderer.cullTransparentMesh = true;
        }

        /// <summary>Solo si cambia: escribir la opacidad de un CanvasGroup marca su lienzo para reconstruirse aunque sea el mismo valor.</summary>
        static void SetGroup(CanvasGroup g, float a)
        {
            if (g != null && Mathf.Abs(g.alpha - a) > 1e-4f) g.alpha = a;
        }

        void SetupFeel()
        {
            if (!UseFeel || _feelBuilt || _f[0].Bar == null) return;
            _feelBuilt = true;
            for (int p = 0; p < 2; p++)
                for (int i = 0; i < HudFeelLogic.Count; i++)
                {
                    var preset = (HudFeelPreset)i;
                    if (!HudFeelLogic.PerSide(preset)) continue;
                    var pl = FightFeelBinder.Spawn(HudFeelLogic.PrefabName(preset), transform);
                    if (pl == null) continue;
                    pl.name += "_P" + (p + 1);
                    BindSide(pl, p);
                    OrientImpulses(pl, p);
                    // La medalla de la ronda ganada aún no existe (las gemas se crean con la partida) y el candado cambia con cada
                    // cadena: esos presets se inician al enlazarlos (PlayRoundWon, PlayChainBreak). Iniciarlos ahora dejaría a Feel
                    // avisando de una imagen sin enlazar.
                    if (preset != HudFeelPreset.Victory && preset != HudFeelPreset.ChainBreak) pl.Initialization();
                    _f[p].Players[i] = pl;
                }
            foreach (var preset in new[] { HudFeelPreset.RoundStart, HudFeelPreset.TimerWarning })
            {
                var pl = FightFeelBinder.Spawn(HudFeelLogic.PrefabName(preset), transform);
                if (pl == null) continue;
                FightFeelBinder.Bind(pl, "Reloj", _timerFeel);
                FightFeelBinder.Bind(pl, "DestelloReloj", _timerFlash.transform);
                pl.Initialization();
                _sharedFeel[(int)preset] = pl;
            }
            // Sin el preset de daño no se apagan la sacudida y el rebote propios (seguirían siendo el único movimiento).
            _hudFeelReady = _f[0].Players[(int)HudFeelPreset.HealthDamage] != null && _f[1].Players[(int)HudFeelPreset.HealthDamage] != null;
            if (driver != null && !_feelSubscribed) { driver.HitOccurred += OnFeelHit; _feelSubscribed = true; }
        }

        /// <summary>
        /// <see cref="UseFeel"/> se puede cambiar en marcha (comparar con el HUD de antes en la misma partida): sin Feel se paran sus
        /// presets, todo vuelve a reposo y regresan la sacudida y el rebote propios.
        /// </summary>
        void SyncUseFeel()
        {
            if (UseFeel && !_feelBuilt) SetupFeel();
            bool ready = UseFeel && _f[0].Players[(int)HudFeelPreset.HealthDamage] != null && _f[1].Players[(int)HudFeelPreset.HealthDamage] != null;
            if (ready == _hudFeelReady) return;
            _hudFeelReady = ready;
            if (ready) return;
            foreach (var f in _f)
            {
                foreach (var pl in f.Players) if (pl != null && pl.IsPlaying) pl.StopFeedbacks();
                RestFeel(f.Bar); RestFeel(f.Portrait);
                SetAlpha(f.BarFlash, 0f); SetAlpha(f.PortraitFlash, 0f);
            }
            foreach (var pl in _sharedFeel) if (pl != null && pl.IsPlaying) pl.StopFeedbacks();
            RestFeel(_timerFeel);
            RestImpulses();
            SetAlpha(_timerFlash, 0f); SetAlpha(_domFlash, 0f);
            if (_domBar != null) _domBar.anchoredPosition = _domBarRest;
        }

        /// <summary>
        /// Los impulsos se crean hacia +X (lado del P2, que pierde vida hacia la derecha); los del P1 se invierten: cada barra se
        /// empuja hacia el lado por el que pierde vida y el punto de choque, hacia el jugador que pierde terreno.
        /// </summary>
        static void OrientImpulses(MMF_Player pl, int p)
        {
            if (HudFeelLogic.ImpulseSign(p) > 0f) return;
            foreach (var fb in pl.FeedbacksList)
                if (fb is MMF_Position pos && pos.AnimateX && fb.Label != null && fb.Label.Contains(HudFeelLogic.ImpulseTag))
                    pos.RemapCurveOne = -pos.RemapCurveOne;
        }

        /// <summary>Chispa y candados en reposo (sus envolturas de Feel).</summary>
        void RestImpulses()
        {
            RestFeel(_sparkFeel);
            foreach (var d in _d) foreach (var lf in d.LockFeel) RestFeel(lf);
        }

        /// <summary>
        /// Ronda nueva o reinicio: se paran los presets del HUD que estuvieran en marcha y todo vuelve a reposo (barras, retratos,
        /// reloj, chispa y candados), para que ninguna animación de la ronda anterior siga en la nueva.
        /// </summary>
        void ResetHudFeel()
        {
            foreach (var f in _f)
            {
                foreach (var pl in f.Players) if (pl != null && pl.IsPlaying) pl.StopFeedbacks();
                RestFeel(f.Bar); RestFeel(f.Portrait);
                SetAlpha(f.BarFlash, 0f); SetAlpha(f.PortraitFlash, 0f); SetAlpha(f.Crack, 0f);
            }
            foreach (var pl in _sharedFeel) if (pl != null && pl.IsPlaying && pl != _sharedFeel[(int)HudFeelPreset.RoundStart]) pl.StopFeedbacks();
            RestImpulses();
            ResetWaves();
            SetAlpha(_domFlash, 0f);
            if (_domBar != null) _domBar.anchoredPosition = _domBarRest;
            _sparkKick = 0f;
        }

        /// <summary>Claves sin prefijos comunes («@Barra» no está dentro de «@DestelloBarra»): cada feedback va a su objeto.</summary>
        void BindSide(MMF_Player pl, int p)
        {
            var s = _s[p];
            var f = _f[p];
            FightFeelBinder.Bind(pl, "Barra", f.Bar);
            FightFeelBinder.Bind(pl, "DestelloBarra", f.BarFlash.transform);
            FightFeelBinder.Bind(pl, "Retrato", f.Portrait);
            FightFeelBinder.Bind(pl, "DestelloRetrato", f.PortraitFlash.transform);
            FightFeelBinder.Bind(pl, "Grieta", f.Crack.transform);
            FightFeelBinder.Bind(pl, "Combo", s.Combo.rectTransform);
            FightFeelBinder.Bind(pl, "Dominio", _domBar);
            FightFeelBinder.Bind(pl, "DestelloDominio", _domFlash.transform);
            FightFeelBinder.Bind(pl, "Choque", _sparkFeel); // punto de choque: la chispa central
            if (_waves[p] != null) FightFeelBinder.Bind(pl, "Onda", _waves[p].transform); // onda de la lava del relleno de ese jugador
        }

        void DisposeFeel()
        {
            if (_feelSubscribed && driver != null) driver.HitOccurred -= OnFeelHit;
            _feelSubscribed = false;
            if (_crackSprite != null)
            {
                if (_crackSprite.texture != null) Destroy(_crackSprite.texture);
                Destroy(_crackSprite);
                _crackSprite = null;
            }
        }

        // ---------- Reproducción ----------

        /// <summary>Daño real (ya sin duplicados por re-simulación). El golpe del K.O. lo presenta FMF_HUD_KO al llegar la vida a cero.</summary>
        void OnFeelHit(HitEvent e)
        {
            if (!_hudFeelReady || e.Damage <= 0 || e.Ko) return;
            PlaySide(e.Defender & 1, HudFeelPreset.HealthDamage, HudFeelLogic.DamageIntensity(e));
        }

        void PlaySide(int p, HudFeelPreset preset, float intensity)
        {
            var f = _f[p];
            var pl = f.Players[(int)preset];
            if (pl == null) return;
            // En reposo antes de empezar: el rebote aditivo de Feel parte de la escala actual y, sin esto, un golpe que llega a mitad
            // del anterior lo dejaría algo más grande para siempre.
            // Igual con los impulsos (relativos al reposo): en un combo cada golpe arranca desde el sitio y no se acumula desplazamiento.
            RestFeel(f.Bar); RestFeel(f.Portrait); RestFeel(_sparkFeel);
            if (_domBar != null) _domBar.anchoredPosition = _domBarRest;
            Play(pl, preset, intensity);
        }

        /// <summary>Cadena rota (Dominio): su candado recibe el impulso (FMF_HUD_ChainBreak), una sola vez por cadena.</summary>
        void PlayChainBreak(int player, int chain)
        {
            if (!_hudFeelReady) return;
            var pl = _f[player].Players[(int)HudFeelPreset.ChainBreak];
            var target = _d[player].LockFeel[chain];
            if (pl == null || target == null) return;
            // El candado cambia con cada cadena: se para el anterior (vuelve a su sitio), se enlaza este y se inicia ya enlazado.
            if (pl.IsPlaying) pl.StopFeedbacks();
            foreach (var lf in _d[player].LockFeel) RestFeel(lf);
            FightFeelBinder.Bind(pl, "Candado", target);
            pl.Initialization(true);
            Play(pl, HudFeelPreset.ChainBreak, 1f);
        }

        void PlayRoundWon(int player, int index)
        {
            if (!_hudFeelReady) return;
            var s = _s[player];
            var pl = _f[player].Players[(int)HudFeelPreset.Victory];
            if (pl == null || s.Rings == null || index < 0 || index >= s.Rings.Length) return;
            // La medalla cambia en cada ronda: se enlaza la que se acaba de ganar (y se inicia el preset ya enlazado).
            if (pl.IsPlaying) pl.StopFeedbacks();
            FightFeelBinder.Bind(pl, "Anillo", s.Rings[index].rectTransform);
            FightFeelBinder.Bind(pl, "Gema", s.Gems[index].transform);
            s.Rings[index].rectTransform.localScale = Vector3.one;
            pl.Initialization(true);
            Play(pl, HudFeelPreset.Victory, 1f);
        }

        /// <summary>Movimientos (~mov) solo con animación completa; destellos (~flash) salvo con animación apagada o «Destellos» apagado.</summary>
        void Play(MMF_Player pl, HudFeelPreset preset, float intensity)
        {
            if (pl == null || intensity <= 0f) return;
            var level = HudPreferences.Motion;
            bool motion = HudFeelLogic.Motion(level), flash = HudFeelLogic.Flashes(level, GameSettings.FlashScale);
            foreach (var fb in pl.FeedbacksList)
            {
                if (fb == null || fb.Label == null) continue;
                if (fb.Label.Contains(HudFeelLogic.MotionTag)) fb.Active = motion;
                else if (fb.Label.Contains(HudFeelLogic.FlashTag)) fb.Active = flash;
            }
            pl.PlayFeedbacks(pl.transform.position, intensity);
            _feelPlays[(int)preset]++;
            _feelIntensity[(int)preset] = intensity;
        }

        static void RestFeel(RectTransform r)
        {
            if (r == null) return;
            r.localScale = Vector3.one;
            r.anchoredPosition = Vector2.zero;
        }

        static void SetAlpha(Image img, float a)
        {
            if (img == null) return;
            var c = img.color;
            if (Mathf.Abs(c.a - a) < 1e-4f) return;
            c.a = a;
            img.color = c;
        }

        void UpdateFeel(in SimState s, HudMotionLevel level, bool restarted)
        {
            if (_f[0].Bar == null) return;
            SyncUseFeel();
            float flashScale = GameSettings.FlashScale;
            bool fighting = s.Phase == MatchPhase.Fighting;
            bool anyCritical = false;
            if (restarted) ResetHudFeel(); // ronda nueva: nada de la anterior sigue moviéndose
            for (int p = 0; p < 2; p++)
            {
                var f = _f[p];
                int health = p == 0 ? s.P1.Health : s.P2.Health;
                int combo = p == 0 ? s.P2.ComboHits : s.P1.ComboHits; // el combo de un jugador son los golpes que recibe su rival
                if (restarted)
                {
                    SetAlpha(f.Crack, 0f);
                    RestFeel(f.Bar); RestFeel(f.Portrait);
                }
                else if (_hudFeelReady)
                {
                    // Cada cambio entra una vez (CriticalTracker con histéresis); el K.O., al llegar la vida a cero.
                    if (f.Change == CriticalChange.Entered) PlaySide(p, HudFeelPreset.HealthCritical, 1f);
                    else if (f.Change == CriticalChange.Recovered) PlaySide(p, HudFeelPreset.HealthRecover, 1f);
                    if (f.Health > 0 && health <= 0) PlaySide(p, HudFeelPreset.Ko, 1f);
                    if (combo >= 2 && combo > f.ComboShown)
                    {
                        _s[p].Combo.rectTransform.localScale = Vector3.one;
                        Play(f.Players[(int)HudFeelPreset.ComboCounter], HudFeelPreset.ComboCounter, HudFeelLogic.ComboIntensity(combo));
                    }
                }
                f.Change = CriticalChange.None;
                f.Health = health;
                f.ComboShown = combo;

                // Pulso rojo del retrato durante la vida crítica (también con Dominio, que no tiene barras individuales). Es del
                // Módulo 2: sin UseFeel el HUD queda como antes.
                bool crit = UseFeel && f.Critical.Active && health > 0;
                anyCritical |= crit;
                float a = !crit || level == HudMotionLevel.Off ? 0f
                        : level == HudMotionLevel.Reduced ? 0.14f
                        : 0.08f + 0.2f * HudMotion.LowPulse(_time, level);
                SetAlpha(f.PortraitCrit, a);
                // Pequeñas gotas que caen del retrato de vez en cuando (respetan el nivel de sangre y la calidad de efectos).
                if (crit && fighting && level == HudMotionLevel.Full && _hudFeelReady)
                {
                    f.DropTimer -= Time.unscaledDeltaTime;
                    if (f.DropTimer <= 0f) { f.DropTimer = 0.55f; DripFromPortrait(p, level); }
                }
                else f.DropTimer = 0.25f;

                SetGroup(f.BarFlashGroup, flashScale);
                SetGroup(f.PortraitFlashGroup, flashScale);
            }
            SetGroup(_timerFlashGroup, flashScale);
            SetGroup(_domFlashGroup, flashScale);

            // Efecto ambiental sutil: el marco de sangre del HUD se intensifica mientras alguien está en vida crítica.
            if (anyCritical != _ambientCritical)
            {
                _ambientCritical = anyCritical;
                if (_hudBloodLayer != null) _hudBloodLayer.SetPreset(anyCritical ? BloodUiPreset.HudCritical : BloodUiPreset.Hud);
            }

            if (!_hudFeelReady) { _wasUrgent = _urgent; return; }
            // Reloj: aviso al entrar en los últimos segundos (una vez por ronda) y arranque de ronda cuando el HUD acaba de entrar.
            if (HudFeelLogic.TimerWarningStarts(_wasUrgent, _urgent))
            {
                RestFeel(_timerFeel);
                Play(_sharedFeel[(int)HudFeelPreset.TimerWarning], HudFeelPreset.TimerWarning, 1f);
            }
            _wasUrgent = _urgent;
            if (restarted) _roundStartPending = true;
            // Con la compuerta de la carga o la cuenta atrás de MatchIntro, espera a que empiece la pelea de verdad.
            if (_roundStartPending && fighting && !EntranceDirector.Running && !MatchGate.Locked && (_hudIntro >= 0.95f || level == HudMotionLevel.Off))
            {
                _roundStartPending = false;
                RestFeel(_timerFeel);
                Play(_sharedFeel[(int)HudFeelPreset.RoundStart], HudFeelPreset.RoundStart, 1f);
            }
        }

        void DripFromPortrait(int p, HudMotionLevel level)
        {
            var r = _s[p].PortraitRoot;
            var rect = r.rect;
            Spray(r.TransformPoint(new Vector3(rect.center.x, rect.yMin + 14f, 0f)), p == 0 ? 1f : -1f, 0.03f, level);
        }

        // ---------- Grieta del K.O. (textura propia, sin imágenes externas) ----------

        static Sprite MakeCrackSprite()
        {
            const int N = 128;
            var cover = new float[N * N];
            var rng = new System.Random(20261124);
            var center = new Vector2(N * 0.6f, N * 0.58f);
            const int Rays = 7;
            for (int k = 0; k < Rays; k++)
            {
                float ang = k * (Mathf.PI * 2f / Rays) + (float)rng.NextDouble() * 0.7f;
                float len = N * (0.32f + 0.3f * (float)rng.NextDouble());
                var p0 = center;
                const int Steps = 6;
                for (int s = 0; s < Steps; s++)
                {
                    ang += ((float)rng.NextDouble() - 0.5f) * 0.8f;
                    var p1 = p0 + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (len / Steps);
                    CrackLine(cover, N, p0, p1, s == 0 ? 2.2f : 1.5f - 0.12f * s);
                    if (s == 2 && rng.NextDouble() < 0.7)
                    {
                        float b = ang + (rng.NextDouble() < 0.5 ? 0.9f : -0.9f);
                        CrackLine(cover, N, p1, p1 + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * (len * 0.28f), 0.9f);
                    }
                    p0 = p1;
                }
            }
            var px = new Color32[N * N];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(cover[i]) * 255f));
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "HudCrack", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, N, N), new Vector2(0.5f, 0.5f), 100f);
        }

        static void CrackLine(float[] cover, int n, Vector2 a, Vector2 b, float width)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - width - 1f)), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + width + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - width - 1f)), y1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + width + 1f));
            var d = b - a;
            float len2 = Mathf.Max(1e-4f, d.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var q = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(q - a, d) / len2);
                    float dist = Vector2.Distance(q, a + d * t);
                    float c = Mathf.Clamp01(width + 0.5f - dist);
                    int i = y * n + x;
                    if (c > cover[i]) cover[i] = c;
                }
        }
    }
}
