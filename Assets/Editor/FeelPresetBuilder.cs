using System.Collections.Generic;
using System.IO;
using System.Text;
using DamageNumbersPro;
using FightManiacs.Presentation;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Crea los assets de la secuencia de KO con Feel y Damage Numbers Pro (2026-11-24). Solo crea lo que falta salvo que se fuerce,
    /// así los ajustes hechos a mano en el Inspector no se pierden:
    /// - <c>Resources/Feel/FMF_*.prefab</c>: un <see cref="MMF_Player"/> por momento (golpes, bloqueo, golpe final, KO, victoria,
    ///   estadísticas y botones). Los feedbacks con etiqueta «@Clave» se enlazan en tiempo de ejecución (<see cref="FightFeelBinder"/>).
    /// - <c>Resources/Feel/KO_Letters.prefab</c>: letras 3D (KO3D.fbx) con material cromado, esquirlas, chispas y su
    ///   <c>FMF_KO_LogoReveal</c>.
    /// - <c>Resources/DamageNumbers/FM_Damage_*.prefab</c>: copias ajustadas de las demos 3D de DNP (pooling, tiempo no escalado).
    /// </summary>
    public static class FeelPresetBuilder
    {
        const string FeelFolder = "Assets/Resources/Feel";
        const string DnpFolder = "Assets/Resources/DamageNumbers";
        const string KoArt = "Assets/Art/Cinematics/KO";
        const string KoModel = "Assets/Art/Cinematics/KO3D.fbx";

        [MenuItem("Fight Maniacs/Feel/Crear presets que falten")]
        static void BuildMissingMenu() => Debug.Log(BuildAll(false));

        [MenuItem("Fight Maniacs/Feel/Regenerar todos los presets")]
        static void BuildAllMenu() { if (EditorUtility.DisplayDialog("Feel", "¿Regenerar todos los presets? Se pierden los ajustes manuales.", "Sí", "No")) Debug.Log(BuildAll(true)); }

        /// <summary>Rehace solo los presets que llevan luces (mismo archivo: conserva el GUID).</summary>
        [MenuItem("Fight Maniacs/Feel/Regenerar presets con luces")]
        public static string RebuildLightPresets()
        {
            var sb = new StringBuilder();
            Preset(true, sb, FightFeelPreset.HitHeavy, HitHeavy);
            Preset(true, sb, FightFeelPreset.HitCritical, HitCritical);
            Preset(true, sb, FightFeelPreset.Block, Block);
            Preset(true, sb, FightFeelPreset.FinalHit, FinalHit);
            Preset(true, sb, FightFeelPreset.VictoryCelebration, VictoryCelebration);
            Preset(true, sb, FightFeelPreset.HitMedium, HitMedium);
            Preset(true, sb, FightFeelPreset.BlockHeavy, BlockHeavy);
            Preset(true, sb, FightFeelPreset.Parry, Parry);
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        public static string BuildAll(bool force)
        {
            var sb = new StringBuilder();
            Ensure(FeelFolder); Ensure(DnpFolder); Ensure(KoArt);
            Preset(force, sb, FightFeelPreset.HitLight, HitLight);
            Preset(force, sb, FightFeelPreset.HitHeavy, HitHeavy);
            Preset(force, sb, FightFeelPreset.HitCritical, HitCritical);
            Preset(force, sb, FightFeelPreset.Block, Block);
            Preset(force, sb, FightFeelPreset.FinalHit, FinalHit);
            Preset(force, sb, FightFeelPreset.KoImpact, KoImpact);
            Preset(force, sb, FightFeelPreset.VictoryCelebration, VictoryCelebration);
            Preset(force, sb, FightFeelPreset.VictoryStats, VictoryStats);
            Preset(force, sb, FightFeelPreset.ResultButtonSelect, ButtonSelect);
            Preset(force, sb, FightFeelPreset.ResultConfirm, Confirm);
            Preset(force, sb, FightFeelPreset.ResultTransition, Transition);
            Preset(force, sb, FightFeelPreset.HitMedium, HitMedium);
            Preset(force, sb, FightFeelPreset.BlockHeavy, BlockHeavy);
            Preset(force, sb, FightFeelPreset.Parry, Parry);
            sb.AppendLine(BuildKoLetters(force));
            sb.AppendLine(BuildDamageNumbers(force));
            sb.Append(BuildHud(force));
            sb.Append(BuildFighter(force));
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return sb.ToString();
        }

        static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        // ---------------- Presets de Feel ----------------

        static void Preset(bool force, StringBuilder sb, FightFeelPreset p, System.Action<GameObject, MMF_Player> fill)
        {
            string name = FightFeelLogic.PrefabName(p);
            string path = FeelFolder + "/" + name + ".prefab";
            if (!force && File.Exists(path)) { sb.AppendLine(name + ": ya existe"); return; }
            var go = new GameObject(name);
            var player = NewPlayer(go);
            fill(go, player);
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            sb.AppendLine(name + ": " + player.FeedbacksList.Count + " feedbacks");
        }

        static MMF_Player NewPlayer(GameObject go)
        {
            var player = go.AddComponent<MMF_Player>();
            player.InitializationMode = MMFeedbacks.InitializationModes.Script; // lo inicializa quien lo usa (tras enlazar objetivos)
            player.ForceTimescaleMode = true;
            player.ForcedTimescaleMode = TimescaleModes.Unscaled;                // funciona con el juego en pausa o a cámara lenta
            player.CanPlayWhileAlreadyPlaying = true;
            return player;
        }

        static T Add<T>(MMF_Player p, string label, float delay = 0f) where T : MMF_Feedback
        {
            var f = (T)p.AddFeedback(typeof(T));
            f.Label = label;
            f.Timing.InitialDelay = delay;
            f.Timing.TimescaleMode = TimescaleModes.Unscaled;
            return f;
        }

        static void Shake(MMF_Player p, string label, float seconds, float amplitude, float frequency, float delay = 0f)
        {
            var f = Add<MMF_CameraShake>(p, label, delay);
            f.CameraShakeProperties = new MMCameraShakeProperties(seconds, amplitude, frequency, amplitude, amplitude * 0.8f, 0f);
        }

        static void Zoom(MMF_Player p, string label, float degreesIn, float transition, float hold, float delay = 0f)
        {
            var f = Add<MMF_CameraZoom>(p, label, delay);
            f.ZoomMode = MMCameraZoomModes.For;
            f.RelativeFieldOfView = true;
            f.ZoomFieldOfView = -degreesIn;
            f.ZoomTransitionDuration = transition;
            f.ZoomDuration = hold;
        }

        static void Flash(MMF_Player p, string label, Color c, float seconds, float alpha, float delay = 0f)
        {
            var f = Add<MMF_Flash>(p, label, delay);
            f.FlashColor = c; f.FlashDuration = seconds; f.FlashAlpha = alpha; f.FlashID = 0;
        }

        static void Rumble(MMF_Player p, string label, FightRumbleTarget target, float low, float high, float seconds, float delay = 0f)
        {
            var f = Add<MMF_FightRumble>(p, label, delay);
            f.Target = target; f.Low = low; f.High = high; f.Seconds = seconds;
        }

        static void Sound(MMF_Player p, string label, UiSound s, float volume, float pitch = 1f, float delay = 0f)
        {
            var f = Add<MMF_FightSound>(p, label, delay);
            f.Source = FightSoundSource.Interface; f.InterfaceSound = s; f.Volume = volume; f.Pitch = pitch;
        }

        static Light PointLight(GameObject parent, string name, Vector3 local, Color c, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = local;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = 0f; l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        static void LightBurst(MMF_Player p, string label, Light l, float seconds, float peak, bool hold = false, float delay = 0f)
        {
            var f = Add<MMF_Light>(p, label, delay);
            f.BoundLight = l;
            f.Mode = MMF_Light.Modes.OverTime;
            f.Duration = seconds;
            f.StartsOff = true;
            f.RelativeValues = false;
            f.ModifyColor = false;
            f.ModifyRange = false; // Feel lo trae activado (curva 0→1→0 sobre 0–10 m): al acabar dejaba la luz con alcance 0 y no iluminaba
            f.ModifyIntensity = true;
            f.IntensityCurve = hold
                ? new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.25f, 1f), new Keyframe(1f, 1f))
                : new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 1f), new Keyframe(1f, 0f));
            f.RemapIntensityZero = 0f;
            f.RemapIntensityOne = peak;
            f.ResetTargetValuesAfterShake = !hold;
            f.DisableOnStop = !hold; // las sostenidas siguen encendidas en los resultados (se apagan al destruir el preset)
        }

        static void HitLight(GameObject go, MMF_Player p)
        {
            Shake(p, "Sacudida ligera", 0.12f, 0.022f, 26f);
            Zoom(p, "Zoom ligero", 0.7f, 0.035f, 0.02f);
            Rumble(p, "Vibración (defensor)", FightRumbleTarget.Defender, 0.20f, 0.40f, 0.09f);
            Rumble(p, "Vibración (atacante)", FightRumbleTarget.Attacker, 0.05f, 0.15f, 0.05f);
        }

        static void HitHeavy(GameObject go, MMF_Player p)
        {
            var l = PointLight(go, "LuzImpacto", Vector3.zero, new Color(1f, 0.86f, 0.7f), 3.5f);
            Shake(p, "Sacudida fuerte", 0.2f, 0.05f, 22f);
            Zoom(p, "Zoom fuerte", 2.2f, 0.045f, 0.06f);
            Flash(p, "Destello breve", Color.white, 0.07f, 0.07f);
            LightBurst(p, "Luz del impacto", l, 0.18f, 5f);
            Rumble(p, "Vibración (defensor)", FightRumbleTarget.Defender, 0.55f, 0.85f, 0.16f);
            Rumble(p, "Vibración (atacante)", FightRumbleTarget.Attacker, 0.15f, 0.35f, 0.08f);
        }

        static void HitCritical(GameObject go, MMF_Player p)
        {
            var l = PointLight(go, "LuzCritico", Vector3.zero, new Color(1f, 0.32f, 0.18f), 4f);
            Shake(p, "Sacudida de contraataque", 0.24f, 0.065f, 20f);
            Zoom(p, "Zoom de contraataque", 3.2f, 0.05f, 0.08f);
            Flash(p, "Destello rojo-blanco", new Color(1f, 0.82f, 0.78f), 0.09f, 0.1f);
            LightBurst(p, "Luz roja", l, 0.24f, 7f);
            Rumble(p, "Vibración (defensor)", FightRumbleTarget.Defender, 0.85f, 1f, 0.22f);
            Rumble(p, "Vibración (atacante)", FightRumbleTarget.Attacker, 0.25f, 0.5f, 0.1f);
        }

        static void Block(GameObject go, MMF_Player p)
        {
            var l = PointLight(go, "LuzBloqueo", Vector3.zero, new Color(0.65f, 0.8f, 1f), 2.5f);
            Shake(p, "Sacudida de bloqueo", 0.08f, 0.012f, 30f);
            LightBurst(p, "Chispa fría", l, 0.12f, 2.2f);
            Rumble(p, "Vibración (defensor)", FightRumbleTarget.Defender, 0.12f, 0.3f, 0.07f);
        }

        // ---- Módulo 1 del encargo «Ultimate Feel» (2026-11-24) ----

        /// <summary>Golpe medio (50–74 de daño real): entre el ligero y el fuerte; luz cálida corta y sin destello a pantalla completa.</summary>
        static void HitMedium(GameObject go, MMF_Player p)
        {
            var l = PointLight(go, "LuzImpactoMedio", Vector3.zero, new Color(1f, 0.72f, 0.4f), 3f);
            Shake(p, "Sacudida media", 0.16f, 0.034f, 24f);
            Zoom(p, "Zoom medio", 1.4f, 0.04f, 0.04f);
            LightBurst(p, "Luz del impacto medio", l, 0.14f, 3f);
            Rumble(p, "Vibración (defensor)", FightRumbleTarget.Defender, 0.35f, 0.6f, 0.12f);
            Rumble(p, "Vibración (atacante)", FightRumbleTarget.Attacker, 0.1f, 0.25f, 0.06f);
        }

        /// <summary>Bloqueo de un ataque fuerte, rotura de guardia o daño residual: más chispa y retumbe, nunca un golpe recibido.</summary>
        static void BlockHeavy(GameObject go, MMF_Player p)
        {
            var l = PointLight(go, "LuzBloqueoFuerte", Vector3.zero, new Color(0.6f, 0.78f, 1f), 3.2f);
            Shake(p, "Sacudida de bloqueo fuerte", 0.12f, 0.026f, 28f);
            Zoom(p, "Zoom de bloqueo fuerte", 0.6f, 0.03f, 0.02f);
            LightBurst(p, "Chispa fría grande", l, 0.16f, 4f);
            Rumble(p, "Vibración (defensor)", FightRumbleTarget.Defender, 0.4f, 0.55f, 0.12f);
            Rumble(p, "Vibración (atacante)", FightRumbleTarget.Attacker, 0.12f, 0.25f, 0.06f);
        }

        /// <summary>Parry (el ataque rebota y el atacante queda aturdido): destello frío muy breve, zoom corto y vibración en los dos mandos.</summary>
        static void Parry(GameObject go, MMF_Player p)
        {
            var l = PointLight(go, "LuzParry", Vector3.zero, new Color(0.55f, 0.95f, 1f), 3.5f);
            Shake(p, "Sacudida de parry", 0.1f, 0.02f, 32f);
            Zoom(p, "Zoom de parry", 1f, 0.03f, 0.05f);
            Flash(p, "Destello frío", new Color(0.75f, 0.95f, 1f), 0.05f, 0.06f);
            LightBurst(p, "Luz del parry", l, 0.18f, 6f);
            Rumble(p, "Vibración de los dos mandos", FightRumbleTarget.Both, 0.3f, 0.5f, 0.1f);
        }

        static void FinalHit(GameObject go, MMF_Player p)
        {
            var l = PointLight(go, "LuzGolpeFinal", Vector3.zero, new Color(1f, 0.45f, 0.3f), 5f);
            Shake(p, "Sacudida corta del golpe final", 0.32f, 0.09f, 18f);
            Zoom(p, "Zoom al contacto", 6f, 0.06f, 0.2f);
            Flash(p, "Destello blanco", Color.white, 0.07f, 0.12f);
            Flash(p, "Destello rojo", new Color(0.9f, 0.05f, 0.03f), 0.18f, 0.07f, 0.07f);
            LightBurst(p, "Luz roja y blanca del contacto", l, 0.4f, 10f);
            Rumble(p, "Vibración de los dos mandos", FightRumbleTarget.Both, 1f, 1f, 0.45f);
        }

        static void KoImpact(GameObject go, MMF_Player p)
        {
            Shake(p, "Sacudida del K.O.", 0.3f, 0.07f, 16f);
            Flash(p, "Destello rojo del K.O.", new Color(0.85f, 0.04f, 0.02f), 0.15f, 0.08f);
            Sound(p, "Golpe metálico", UiSound.Slam, 1f, 0.92f);
            Rumble(p, "Vibración del K.O.", FightRumbleTarget.AllPlayers, 0.75f, 0.9f, 0.3f);
        }

        static void VictoryCelebration(GameObject go, MMF_Player p)
        {
            var key = PointLight(go, "LuzClaveGanador", new Vector3(-0.9f, 2.3f, -1.4f), new Color(1f, 0.9f, 0.82f), 6f);
            // Contraluz al costado y algo por detrás (no alineado con la cámara): roza el borde de la silueta, como en la referencia.
            var rim = PointLight(go, "LuzRojaContra", new Vector3(1.5f, 1.5f, 0.9f), new Color(1f, 0.12f, 0.06f), 6f);
            var embers = Embers(go, "BrasasVictoria", 1.1f, 14f);
            LightBurst(p, "Luz de victoria (clave)", key, 1.2f, 2.4f, true);
            LightBurst(p, "Contraluz rojo", rim, 1.2f, 14f, true);
            var pe = Add<MMF_Particles>(p, "Brasas alrededor del ganador");
            pe.BoundParticleSystem = embers; pe.Mode = MMF_Particles.Modes.Play;
            // La interfaz llega tras unos segundos de celebración (el preset se reproduce al abrirse los resultados).
            const float ui = 2f;
            UiEntrance(p, "@Banner", ui, 1.7f, new Vector3(0f, -70f, 0f), 0.42f);
            Sound(p, "Golpe metálico del cartel", UiSound.Slam, 0.85f, 1.05f, ui + 0.08f);
            Flash(p, "Destello rojo controlado", new Color(1f, 0.15f, 0.08f), 0.16f, 0.04f, ui + 0.1f);
            UiEntrance(p, "@Winner", ui + 0.35f, 1.25f, new Vector3(-240f, 0f, 0f), 0.36f);
            Sound(p, "Barrido del nombre", UiSound.Whoosh, 0.6f, 1f, ui + 0.35f);
            UiEntrance(p, "@Card", ui + 0.6f, 1.15f, new Vector3(0f, -60f, 0f), 0.34f);
            UiEntrance(p, "@Buttons", ui + 2.2f, 1f, new Vector3(0f, -110f, 0f), 0.4f);
            Sound(p, "Entrada de los botones", UiSound.Whoosh, 0.5f, 1.2f, ui + 2.2f);
        }

        /// <summary>Entrada de un elemento de interfaz: opacidad, desplazamiento y escala con rebote (todo editable en el Inspector).</summary>
        static void UiEntrance(MMF_Player p, string key, float delay, float fromScale, Vector3 fromOffset, float seconds)
        {
            var a = Add<MMF_CanvasGroup>(p, key + " opacidad", delay);
            a.Mode = MMF_FeedbackBase.Modes.OverTime; a.Duration = seconds * 0.6f;
            a.AlphaCurve = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
            a.RemapZero = 0f; a.RemapOne = 1f;
            var s = Add<MMF_Scale>(p, key + " escala", delay);
            s.Mode = MMF_Scale.Modes.Absolute; s.UniformScaling = true; s.AnimateScaleDuration = seconds;
            s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.6f, 1.08f), new Keyframe(0.8f, 0.97f), new Keyframe(1f, 1f)));
            s.RemapCurveZero = fromScale; s.RemapCurveOne = 1f;
            var m = Add<MMF_Position>(p, key + " desplazamiento", delay);
            // Posiciones calculadas al inicializar (tras enlazar): con DeterminePositionsOnPlay y punto inicial relativo distinto
            // de cero, Feel 5.9 no las calcula y lleva el objeto a (0,0).
            m.Space = MMF_Position.Spaces.RectTransform; m.Mode = MMF_Position.Modes.AtoB; m.RelativePosition = true; m.DeterminePositionsOnPlay = false;
            m.InitialPosition = fromOffset; m.DestinationPosition = Vector3.zero; m.AnimatePositionDuration = seconds;
            m.AnimatePositionTween = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f, 2.6f, 2.6f), new Keyframe(1f, 1f, 0f, 0f)));
        }

        static void VictoryStats(GameObject go, MMF_Player p)
        {
            UiEntrance(p, "@Panel", 0f, 1.12f, new Vector3(260f, 0f, 0f), 0.34f);
            Sound(p, "Tic del panel", UiSound.Move, 0.55f, 1.1f, 0.05f);
        }

        static void ButtonSelect(GameObject go, MMF_Player p)
        {
            var s = Add<MMF_Scale>(p, "@Button pulso");
            s.Mode = MMF_Scale.Modes.Absolute; s.UniformScaling = true; s.AnimateScaleDuration = 0.18f;
            s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0f)));
            s.RemapCurveZero = 1f; s.RemapCurveOne = 1.07f;
            Sound(p, "Mover selección", UiSound.Move, 0.8f);
        }

        static void Confirm(GameObject go, MMF_Player p)
        {
            var s = Add<MMF_Scale>(p, "@Button confirmación");
            s.Mode = MMF_Scale.Modes.Absolute; s.UniformScaling = true; s.AnimateScaleDuration = 0.22f;
            s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)));
            s.RemapCurveZero = 1f; s.RemapCurveOne = 1.14f;
            Flash(p, "Destello de confirmación", Color.white, 0.1f, 0.08f);
            Sound(p, "Confirmar", UiSound.Confirm, 1f);
            Rumble(p, "Vibración de confirmación", FightRumbleTarget.AllPlayers, 0.3f, 0.5f, 0.12f);
        }

        static void Transition(GameObject go, MMF_Player p)
        {
            var a = Add<MMF_CanvasGroup>(p, "@Root fundido de salida");
            a.Mode = MMF_FeedbackBase.Modes.OverTime; a.Duration = 0.3f;
            a.AlphaCurve = new MMTweenType(new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
            a.RemapZero = 0f; a.RemapOne = 1f;
            Sound(p, "Barrido de salida", UiSound.Whoosh, 0.8f);
            Flash(p, "Destello oscuro", Color.black, 0.3f, 0.35f);
        }

        // ---------------- Presets del HUD (Módulo 2 de Ultimate Feel) ----------------
        // Etiquetas: «@Clave» = objeto del HUD al que se enlaza (MatchHud.BindSide); «~mov» = movimiento (solo con animación completa);
        // «~flash» = destello (no con animación apagada ni con «Destellos» apagado). Unidades de posición: la referencia 1920×1080.

        [MenuItem("Fight Maniacs/Feel/Crear presets del HUD que falten")]
        public static string BuildHudPresets() => BuildHud(false);

        [MenuItem("Fight Maniacs/Feel/Regenerar presets del HUD")]
        public static string RebuildHudPresets() => BuildHud(true);

        static string BuildHud(bool force)
        {
            var sb = new StringBuilder();
            Ensure(FeelFolder);
            HudPreset(force, sb, HudFeelPreset.HealthDamage, HudDamage);
            HudPreset(force, sb, HudFeelPreset.HealthCritical, HudCritical);
            HudPreset(force, sb, HudFeelPreset.HealthRecover, HudRecover);
            HudPreset(force, sb, HudFeelPreset.RoundStart, HudRoundStart);
            HudPreset(force, sb, HudFeelPreset.TimerWarning, HudTimerWarning);
            HudPreset(force, sb, HudFeelPreset.ComboCounter, HudCombo);
            HudPreset(force, sb, HudFeelPreset.Ko, HudKo);
            HudPreset(force, sb, HudFeelPreset.Victory, HudVictory);
            HudPreset(force, sb, HudFeelPreset.ChainBreak, HudChainBreak);
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        /// <summary>
        /// Rediseño del HUD (2026-11-30, acabado neutro y lava): rehace los presets que movían la barra (daño, vida crítica y K.O.:
        /// ahora una onda en el relleno, con los marcos quietos) y el de la cadena rota, sin tocar los demás presets del HUD.
        /// </summary>
        [MenuItem("Fight Maniacs/Feel/Onda de las barras del HUD")]
        public static string BuildHudImpulse()
        {
            var sb = new StringBuilder();
            Ensure(FeelFolder);
            HudPreset(true, sb, HudFeelPreset.HealthDamage, HudDamage);
            HudPreset(true, sb, HudFeelPreset.HealthCritical, HudCritical);
            HudPreset(true, sb, HudFeelPreset.Ko, HudKo);
            HudPreset(true, sb, HudFeelPreset.ChainBreak, HudChainBreak);
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        static void HudPreset(bool force, StringBuilder sb, HudFeelPreset p, System.Action<MMF_Player> fill)
        {
            string name = HudFeelLogic.PrefabName(p);
            string path = FeelFolder + "/" + name + ".prefab";
            if (!force && File.Exists(path)) { sb.AppendLine(name + ": ya existe"); return; }
            var go = new GameObject(name);
            var player = NewPlayer(go);
            fill(player);
            PrefabUtility.SaveAsPrefabAsset(go, path); // mismo archivo al regenerar: conserva el GUID
            Object.DestroyImmediate(go);
            sb.AppendLine(name + ": " + player.FeedbacksList.Count + " feedbacks");
        }

        // ---------------- Presets del cuerpo del luchador (Módulo 3, 2026-11-25) ----------------
        // FighterFeel los instancia como hijos de cada luchador: el aura y el polvo se buscan en él y «@Estela» es su TrailRenderer.
        // Discretos a propósito: una esquiva o una guardia no son explosiones. Sin sonido donde el HUD ya suena en el mismo instante
        // (vida crítica y arranque de ronda).

        [MenuItem("Fight Maniacs/Feel/Crear presets del luchador que falten")]
        public static string BuildFighterPresets() => BuildFighter(false);

        [MenuItem("Fight Maniacs/Feel/Regenerar presets del luchador")]
        public static string RebuildFighterPresets() => BuildFighter(true);

        static string BuildFighter(bool force)
        {
            var sb = new StringBuilder();
            Ensure(FeelFolder);
            FighterPreset(force, sb, FighterFeelPreset.Dodge, FighterDodge);
            FighterPreset(force, sb, FighterFeelPreset.Recovery, FighterRecovery);
            FighterPreset(force, sb, FighterFeelPreset.Guard, FighterGuard);
            FighterPreset(force, sb, FighterFeelPreset.LowHealth, FighterLowHealth);
            FighterPreset(force, sb, FighterFeelPreset.Spawn, FighterSpawn);
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        static void FighterPreset(bool force, StringBuilder sb, FighterFeelPreset p, System.Action<MMF_Player> fill)
        {
            string name = FighterFeelLogic.PrefabName(p);
            string path = FeelFolder + "/" + name + ".prefab";
            if (!force && File.Exists(path)) { sb.AppendLine(name + ": ya existe"); return; }
            var go = new GameObject(name);
            var player = NewPlayer(go);
            fill(player);
            PrefabUtility.SaveAsPrefabAsset(go, path); // mismo archivo al regenerar: conserva el GUID
            Object.DestroyImmediate(go);
            sb.AppendLine(name + ": " + player.FeedbacksList.Count + " feedbacks");
        }

        /// <summary>Alarga la estela del pecho (de 0 a <paramref name="trailSeconds"/> y vuelta a 0): solo su duración, no su ancho ni su color.</summary>
        static void Trail(MMF_Player p, string label, float seconds, float trailSeconds, float delay = 0f)
        {
            var f = Add<MMF_TrailRenderer>(p, label, delay);
            f.Duration = seconds;
            f.Transition = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 1f), new Keyframe(0.55f, 1f), new Keyframe(1f, 0f)));
            f.ModifyWidth = false;
            f.ModifyColor = false;
            f.ModifyTime = true;
            f.NewTime = trailSeconds;
        }

        static void BodyFlash(MMF_Player p, string label, Color hdr, float seconds, bool entrance = false, float delay = 0f)
        {
            var f = Add<MMF_FighterAura>(p, label, delay);
            f.FlashColor = hdr; f.Seconds = seconds; f.Entrance = entrance;
        }

        static void FeetDust(MMF_Player p, string label, int count, float radius, float delay = 0f)
        {
            var f = Add<MMF_FighterDust>(p, label, delay);
            f.Count = count; f.Radius = radius;
        }

        static void CombatSound(MMF_Player p, string label, SfxKind s, float volume, float pitch = 1f, float delay = 0f)
        {
            var f = Add<MMF_FightSound>(p, label, delay);
            f.Source = FightSoundSource.Combat; f.CombatSound = s; f.Volume = volume; f.Pitch = pitch;
        }

        /// <summary>Esquiva (paso lateral o retroceso rápido): estela corta, «fiu» de aire, dos motas de polvo y un brillo frío muy leve.</summary>
        static void FighterDodge(MMF_Player p)
        {
            Trail(p, "Estela @Estela", 0.38f, 0.16f);
            CombatSound(p, "Aire desplazado", SfxKind.Dash, 0.8f, 1f);
            FeetDust(p, "Polvo del pie de apoyo", 4, 0.28f);
            BodyFlash(p, "Brillo frío", new Color(0.22f, 0.4f, 0.75f), 0.14f);
        }

        /// <summary>Levantarse del suelo: polvo al apoyar, aire más grave y un brillo neutro que marca que vuelve a la pelea.</summary>
        static void FighterRecovery(MMF_Player p)
        {
            FeetDust(p, "Polvo al levantarse", 8, 0.5f);
            CombatSound(p, "Impulso al levantarse", SfxKind.Dash, 0.55f, 0.72f);
            BodyFlash(p, "Brillo de vuelta", new Color(0.7f, 0.7f, 0.8f), 0.2f, false, 0.05f);
        }

        /// <summary>Agacharse a bloquear: un roce seco y dos motas (pasa a menudo: casi imperceptible a propósito).</summary>
        static void FighterGuard(MMF_Player p)
        {
            CombatSound(p, "Roce de la guardia", SfxKind.Dash, 0.22f, 1.55f);
            FeetDust(p, "Polvo de la guardia", 2, 0.22f);
        }

        /// <summary>Entrar en vida crítica: destello rojo del cuerpo (el pulso que sigue lo hace FighterAura; el aviso sonoro es del HUD).</summary>
        static void FighterLowHealth(MMF_Player p)
        {
            BodyFlash(p, "Destello de peligro", FighterFeelLogic.DangerColor, 0.55f);
        }

        /// <summary>Aparición al empezar la ronda (si la presentación no hizo ya la entrada): llamas del aura y un anillo de polvo.</summary>
        static void FighterSpawn(MMF_Player p)
        {
            BodyFlash(p, "Llamas de aparición", new Color(1f, 1f, 1.1f), 0.25f, true);
            FeetDust(p, "Anillo de polvo", 10, 0.6f);
        }

        /// <summary>Rebote aditivo (escala 1 → 1 + amount → 1): parte siempre del reposo y se gradúa con la intensidad.</summary>
        static void UiPunch(MMF_Player p, string label, float seconds, float amount, float delay = 0f)
        {
            var s = Add<MMF_Scale>(p, label, delay);
            s.Mode = MMF_Scale.Modes.Additive; s.UniformScaling = true; s.AnimateScaleDuration = seconds;
            s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
            s.RemapCurveZero = 0f; s.RemapCurveOne = amount;
        }

        /// <summary>Sacudida amortiguada de un elemento de interfaz (píxeles de la referencia), graduada por la intensidad.</summary>
        static void UiShake(MMF_Player p, string label, float seconds, float amplitude, bool vertical = false, float delay = 0f)
        {
            var m = Add<MMF_Position>(p, label, delay);
            m.Space = MMF_Position.Spaces.RectTransform; m.Mode = MMF_Position.Modes.AlongCurve;
            m.RelativePosition = true; m.DeterminePositionsOnPlay = false;
            m.AnimatePositionDuration = seconds;
            m.AnimateX = !vertical; m.AnimateY = vertical; m.AnimateZ = false;
            var curve = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.08f, 1f), new Keyframe(0.2f, -0.8f),
                new Keyframe(0.33f, 0.55f), new Keyframe(0.47f, -0.35f), new Keyframe(0.62f, 0.2f), new Keyframe(0.8f, -0.08f), new Keyframe(1f, 0f)));
            if (vertical) m.AnimatePositionTweenY = curve; else m.AnimatePositionTweenX = curve;
            m.RemapCurveZero = 0f; m.RemapCurveOne = amplitude;
        }

        /// <summary>
        /// Impulso de un elemento de interfaz (píxeles de la referencia), graduado por la intensidad: sale enseguida en un sentido y
        /// vuelve a su sitio sin rebotar al otro lado. Relativo a la posición de reposo tomada al iniciarse: varios seguidos (un combo)
        /// se enlazan sin acumular desplazamiento.
        /// </summary>
        /// <summary>
        /// Onda del relleno de la barra (2026-11-30): anima la fuerza de <c>HudBarWave.Wave</c> con un <c>FloatController</c>
        /// (sube enseguida, baja con calma y vuelve a 0); la intensidad del golpe escala la fuerza. El HUD la dibuja en la lava.
        /// </summary>
        static void UiWave(MMF_Player p, string label, float seconds, float strength, float delay = 0f)
        {
            var f = Add<MMF_FloatController>(p, label, delay);
            f.Mode = MMF_FloatController.Modes.OneTime;
            f.OneTimeDuration = seconds; f.OneTimeAmplitude = 1f;
            f.OneTimeRemapMin = 0f; f.OneTimeRemapMax = strength;
            f.OneTimeCurve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 12f), new Keyframe(0.12f, 1f), new Keyframe(0.55f, 0.35f), new Keyframe(1f, 0f));
            f.RevertToInitialValueAfterEnd = true;
        }

        static void UiImpulse(MMF_Player p, string label, float seconds, float pixels, bool vertical = false, float delay = 0f)
        {
            var m = Add<MMF_Position>(p, label, delay);
            m.Space = MMF_Position.Spaces.RectTransform; m.Mode = MMF_Position.Modes.AlongCurve;
            m.RelativePosition = true; m.DeterminePositionsOnPlay = false;
            m.AnimatePositionDuration = seconds;
            m.AnimateX = !vertical; m.AnimateY = vertical; m.AnimateZ = false;
            var curve = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f, 0f, 10f), new Keyframe(0.14f, 1f), new Keyframe(0.58f, -0.07f), new Keyframe(1f, 0f)));
            if (vertical) m.AnimatePositionTweenY = curve; else m.AnimatePositionTweenX = curve;
            m.RemapCurveZero = 0f; m.RemapCurveOne = pixels;
        }

        static void UiFlash(MMF_Player p, string label, Color c, float seconds, float peak, float delay = 0f) => UiFlash(p, label, c, c, seconds, peak, delay);

        /// <summary>Destello de una capa del HUD: sube enseguida al color y se apaga (acaba transparente).</summary>
        static void UiFlash(MMF_Player p, string label, Color from, Color to, float seconds, float peak, float delay = 0f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(from, 0.12f), new GradientColorKey(to, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, 0.12f), new GradientAlphaKey(0f, 1f) });
            UiColor(p, label, g, seconds, delay);
        }

        /// <summary>Cambio de tinte que conserva la opacidad (una medalla que destella en oro y vuelve a su color).</summary>
        static void UiTint(MMF_Player p, string label, Color from, Color to, float seconds, float delay = 0f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            UiColor(p, label, g, seconds, delay);
        }

        /// <summary>Aparece y se queda (la grieta del K.O.; el HUD la borra al empezar la ronda siguiente).</summary>
        static void UiReveal(MMF_Player p, string label, Color c, float seconds, float alpha, float delay = 0f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 1f) });
            UiColor(p, label, g, seconds, delay);
        }

        static void UiColor(MMF_Player p, string label, Gradient g, float seconds, float delay)
        {
            var f = Add<MMF_Image>(p, label, delay);
            f.Mode = MMF_Image.Modes.OverTime; f.Duration = seconds; f.ModifyColor = true;
            f.ColorOverTime = g;
        }

        static readonly Color HudRed = new Color(1f, 0.1f, 0.05f), HudGreen = new Color(0.38f, 1f, 0.48f);

        /// <summary>
        /// Golpe recibido (5.1–5.2 del encargo): la barra y el retrato reaccionan; la intensidad (nivel del golpe) gradúa movimientos.
        /// 2026-11-30, segunda versión (acabado neutro y lava): marcos, cadenas y números quedan quietos; una onda breve («@Onda»)
        /// recorre el relleno del lado golpeado y vuelve al flujo lento, más marcada cuanto más fuerte es el golpe. Con Dominio la
        /// onda sale del punto de choque mientras se desplaza, y la unión central solo da un golpe pequeño.
        /// </summary>
        static void HudDamage(MMF_Player p)
        {
            UiWave(p, "@Onda golpe ~mov", 0.7f, 1f);
            UiPunch(p, "@Retrato reacción ~mov", 0.22f, 0.09f);
            UiShake(p, "@Retrato temblor ~mov", 0.2f, 4f);
            UiFlash(p, "@DestelloBarra borde ~flash", Color.white, 0.18f, 0.18f);
            UiFlash(p, "@DestelloRetrato ~flash", new Color(1f, 0.93f, 0.86f), 0.18f, 0.3f);
            UiPunch(p, "@Choque golpe ~mov", 0.3f, 0.16f);
            UiFlash(p, "@DestelloDominio ~flash", Color.white, 0.16f, 0.08f);
        }

        /// <summary>Cadena rota (Dominio, 2026-11-30): su candado salta un poco hacia el lado que pierde terreno, cae y vuelve.</summary>
        static void HudChainBreak(MMF_Player p)
        {
            UiImpulse(p, "@Candado impulso ~mov", 0.5f, 14f);
            UiImpulse(p, "@Candado caída ~mov", 0.5f, -6f, true);
            UiPunch(p, "@Candado golpe ~mov", 0.45f, 0.3f);
        }

        /// <summary>Entrada en vida crítica (5.4): latido del retrato, onda lenta en la lava y aviso sonoro, una vez por cambio de estado.</summary>
        static void HudCritical(MMF_Player p)
        {
            UiPunch(p, "@Retrato latido ~mov", 0.4f, 0.14f);
            UiWave(p, "@Onda crítica ~mov", 0.9f, 0.7f);
            UiFlash(p, "@DestelloBarra rojo ~flash", HudRed, 0.55f, 0.35f);
            UiFlash(p, "@DestelloRetrato rojo ~flash", HudRed, 0.55f, 0.55f);
            UiFlash(p, "@DestelloDominio rojo ~flash", HudRed, 0.45f, 0.32f);
            Sound(p, "Aviso de vida crítica", UiSound.Denied, 0.7f, 0.72f);
        }

        /// <summary>Salida de la vida crítica al recuperarse (por encima del umbral con histéresis).</summary>
        static void HudRecover(MMF_Player p)
        {
            UiPunch(p, "@Retrato alivio ~mov", 0.32f, 0.08f);
            UiFlash(p, "@DestelloBarra verde ~flash", HudGreen, 0.5f, 0.65f);
            UiFlash(p, "@DestelloRetrato verde ~flash", HudGreen, 0.5f, 0.4f);
            Sound(p, "Fuera de peligro", UiSound.Confirm, 0.55f, 1.2f);
        }

        /// <summary>Arranque de ronda: el reloj entra con un golpe y un destello cálido.</summary>
        static void HudRoundStart(MMF_Player p)
        {
            UiPunch(p, "@Reloj entrada ~mov", 0.38f, 0.16f);
            UiFlash(p, "@DestelloReloj ~flash", new Color(1f, 0.9f, 0.7f), 0.45f, 0.7f);
            Sound(p, "Arranque de ronda", UiSound.Whoosh, 0.45f, 1.1f);
        }

        /// <summary>Últimos segundos: aviso una vez (el pulso rojo de cada segundo lo sigue haciendo el HUD).</summary>
        static void HudTimerWarning(MMF_Player p)
        {
            UiShake(p, "@Reloj aviso ~mov", 0.38f, 6f);
            UiPunch(p, "@Reloj aviso escala ~mov", 0.32f, 0.12f);
            UiFlash(p, "@DestelloReloj rojo ~flash", HudRed, 0.65f, 0.85f);
            Sound(p, "Aviso de tiempo", UiSound.Denied, 0.6f, 1.35f);
        }

        /// <summary>Cada golpe más del combo (desde 2): el contador golpea más fuerte cuanto más largo es.</summary>
        static void HudCombo(MMF_Player p)
        {
            UiPunch(p, "@Combo golpe ~mov", 0.2f, 0.22f);
            Sound(p, "Tic de combo", UiSound.Move, 0.4f, 1.3f);
        }

        /// <summary>Vida a cero (5.2 K.O.): rotura visual (grieta en el retrato), onda fuerte en la lava y destello que vira a rojo.</summary>
        static void HudKo(MMF_Player p)
        {
            UiWave(p, "@Onda rotura ~mov", 0.9f, 1.5f);
            UiPunch(p, "@Retrato impacto ~mov", 0.32f, 0.16f);
            UiShake(p, "@Retrato temblor ~mov", 0.45f, 8f);
            UiFlash(p, "@DestelloBarra rotura ~flash", Color.white, HudRed, 0.6f, 0.45f);
            UiFlash(p, "@DestelloRetrato rotura ~flash", Color.white, HudRed, 0.6f, 0.75f);
            UiReveal(p, "@Grieta del K.O.", new Color(0.07f, 0.02f, 0.02f), 0.12f, 0.92f, 0.04f);
            UiFlash(p, "@DestelloDominio rotura ~flash", Color.white, HudRed, 0.5f, 0.25f);
            Sound(p, "Rotura del marcador", UiSound.Slam, 0.8f, 0.78f);
        }

        /// <summary>Ronda ganada: la medalla nueva golpea, destella en oro y suena (el HUD ya hace su aparición).</summary>
        static void HudVictory(MMF_Player p)
        {
            UiPunch(p, "@Anillo victoria ~mov", 0.5f, 0.55f);
            UiTint(p, "@Gema destello ~flash", new Color(1f, 0.82f, 0.3f), Color.white, 0.6f);
            Sound(p, "Marcador de ronda", UiSound.Slam, 0.65f, 1.3f);
            Sound(p, "Ronda ganada", UiSound.Confirm, 0.55f, 1.05f, 0.08f);
        }

        // ---------------- Partículas ----------------

        static Material _sparkMat;

        static Material SparkMaterial()
        {
            if (_sparkMat != null) return _sparkMat;
            string texPath = KoArt + "/KO_Spark.png";
            if (!File.Exists(texPath))
            {
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)); a = a * a;
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels(px); tex.Apply();
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
                ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.SaveAndReimport();
            }
            string matPath = KoArt + "/KO_Spark.mat";
            _sparkMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (_sparkMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                _sparkMat = new Material(shader);
                _sparkMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
                _sparkMat.SetFloat("_Surface", 1f);   // transparente
                _sparkMat.SetFloat("_Blend", 2f);     // aditivo
                _sparkMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _sparkMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                _sparkMat.SetFloat("_ZWrite", 0f);
                _sparkMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _sparkMat.renderQueue = 3000;
                _sparkMat.SetColor("_BaseColor", Color.white);
                AssetDatabase.CreateAsset(_sparkMat, matPath);
            }
            return _sparkMat;
        }

        static ParticleSystem Sparks(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.5f), new Color(1f, 0.25f, 0.08f));
            main.gravityModifier = 0.9f;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 160;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 90) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(2.6f, 0.9f, 0.2f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.2f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 2f;
            r.sharedMaterial = SparkMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        static ParticleSystem Embers(GameObject parent, string name, float radius, float rate)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.2f), new Color(1f, 0.1f, 0.04f));
            main.gravityModifier = -0.08f;
            main.useUnscaledTime = true;
            main.maxParticles = 120;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius; sh.rotation = new Vector3(-90f, 0f, 0f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.6f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.7f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.1f, 0.03f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SparkMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        // ---------------- Letras K.O. ----------------

        static string BuildKoLetters(bool force)
        {
            string path = FeelFolder + "/KO_Letters.prefab";
            if (!force && File.Exists(path)) return "KO_Letters: ya existe";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(KoModel);
            if (model == null) return "KO_Letters: falta " + KoModel;
            var matcap = MatcapTexture();
            var shader = Shader.Find("FightManiacs/KO/ChromeMatcap");
            var face = MaterialAsset(KoArt + "/KO_Face.mat", shader, matcap, new Color(0.86f, 0.86f, 0.9f), 1.0f, 1f);
            var edge = MaterialAsset(KoArt + "/KO_Edge.mat", shader, matcap, new Color(1f, 0.97f, 0.95f), 1.25f, 0f);

            var root = new GameObject("KO_Letters");
            var frame = new GameObject("Frame").transform; frame.SetParent(root.transform, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            // Las caras frontales del FBX miran a +Z en Unity: girado 180° para que la cámara (que mira a +Z) lea «K.O.» y no en espejo.
            var flip = new GameObject("Flip").transform; flip.SetParent(frame, false); flip.localRotation = Quaternion.Euler(0f, 180f, 0f);
            inst.transform.SetParent(flip, false);
            inst.transform.localPosition = Vector3.zero;

            var slots = new List<Transform>();
            var renderers = new List<Renderer>();
            var chips = new List<Transform>();
            foreach (var letter in new[] { "K", "Punto1", "O", "Punto2" })
            {
                var t = FindDeep(inst.transform, letter);
                if (t == null) continue;
                var slot = new GameObject("Slot_" + letter).transform;
                slot.SetParent(inst.transform, false);
                slot.localPosition = t.localPosition;
                t.SetParent(slot, true);
                slots.Add(slot);
            }
            Bounds b = new Bounds(); bool any = false;
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool chip = mr.name.StartsWith("Chip_");
                var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
                var mats = new Material[Mathf.Max(1, mesh != null ? mesh.subMeshCount : 1)];
                for (int i = 0; i < mats.Length; i++) mats[i] = chip ? edge : (i == FrontSubmesh(mesh) ? face : edge);
                mr.sharedMaterials = mats;
                renderers.Add(mr);
                if (chip) { chips.Add(mr.transform); continue; }
                if (!any) { b = mr.bounds; any = true; } else b.Encapsulate(mr.bounds);
            }
            // Centro del conjunto en el origen del marco.
            inst.transform.localPosition = -flip.InverseTransformVector(b.center - frame.position);
            float width = b.size.x;

            var sparks = Sparks(root, "Chispas");
            sparks.transform.SetParent(frame, false);
            var embers = Embers(root, "Brasas", 1.4f, 10f);
            embers.transform.SetParent(frame, false);
            var esh = embers.shape; esh.shapeType = ParticleSystemShapeType.Box; esh.scale = new Vector3(width, 1f, 0.3f); esh.rotation = Vector3.zero;

            var revealGo = new GameObject(FightFeelLogic.PrefabName(FightFeelPreset.KoLogoReveal));
            revealGo.transform.SetParent(root.transform, false);
            var reveal = NewPlayer(revealGo);
            float[] delays = { 0f, 0.07f, 0.12f, 0.19f };
            for (int i = 0; i < slots.Count; i++)
            {
                var s = Add<MMF_Scale>(reveal, "Caída de " + slots[i].name.Substring(5), delays[i]);
                s.AnimateScaleTarget = slots[i];
                s.Mode = MMF_Scale.Modes.Absolute; s.UniformScaling = true; s.AnimateScaleDuration = 0.3f;
                s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f, 0f, 3.2f), new Keyframe(0.62f, 1.06f), new Keyframe(0.82f, 0.98f), new Keyframe(1f, 1f)));
                s.RemapCurveZero = 3.2f; s.RemapCurveOne = 1f;
            }
            var drop = Add<MMF_Position>(reveal, "Bajada del conjunto");
            drop.AnimatePositionTarget = inst; drop.Space = MMF_Position.Spaces.Local; drop.Mode = MMF_Position.Modes.AtoB;
            drop.RelativePosition = true; drop.DeterminePositionsOnPlay = false;
            drop.InitialPosition = new Vector3(0f, 0.55f, 0f); drop.DestinationPosition = Vector3.zero; drop.AnimatePositionDuration = 0.24f;
            drop.AnimatePositionTween = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2.4f, 2.4f)));
            var sp = Add<MMF_Particles>(reveal, "Chispas del impacto", 0.22f);
            sp.BoundParticleSystem = sparks; sp.Mode = MMF_Particles.Modes.Play;
            var em = Add<MMF_Particles>(reveal, "Brasas que flotan", 0.3f);
            em.BoundParticleSystem = embers; em.Mode = MMF_Particles.Modes.Play;

            var ko = root.AddComponent<KoLetters>();
            ko.Wire(frame, slots.ToArray(), renderers.ToArray(), chips.ToArray(), sparks, embers, reveal, width);
            root.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return "KO_Letters: " + slots.Count + " letras, " + chips.Count + " esquirlas, ancho " + width.ToString("0.00") + " m, centro " + b.center;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }

        /// <summary>Submalla de las caras planas: la de normales más alineadas con Z (Unity no siempre conserva el orden).</summary>
        static int FrontSubmesh(Mesh m)
        {
            if (m == null || m.subMeshCount < 2 || !m.isReadable) return 0;
            var nr = m.normals;
            int best = 0; float bestZ = -1f;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var tri = m.GetTriangles(s);
                float z = 0f;
                for (int i = 0; i < tri.Length; i++) z += Mathf.Abs(nr[tri[i]].z);
                z /= Mathf.Max(1, tri.Length);
                if (z > bestZ) { bestZ = z; best = s; }
            }
            return best;
        }

        static Material MaterialAsset(string path, Shader shader, Texture2D matcap, Color tint, float brightness, float cracks)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_MatCap", matcap);
            m.SetColor("_Tint", tint);
            m.SetFloat("_Brightness", brightness);
            m.SetFloat("_Cracks", cracks);
            m.SetFloat("_CrackScale", 1.7f);
            m.SetFloat("_CrackWidth", 0.03f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Rehace el reflejo de las letras K.O. sobre el mismo archivo (conserva el GUID y el material sigue enlazado).</summary>
        [MenuItem("Fight Maniacs/Feel/Regenerar reflejo de las letras K.O.")]
        public static void RegenerateKoMatcap()
        {
            WriteMatcap(KoArt + "/KO_MatcapChrome.png");
            Debug.Log("[Feel] Reflejo de las letras K.O. regenerado.");
        }

        /// <summary>Paso suave de 0 a 1 entre a y b, como el smoothstep de los shaders (Mathf.SmoothStep interpola entre a y b, no es esto).</summary>
        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static Texture2D MatcapTexture()
        {
            string path = KoArt + "/KO_MatcapChrome.png";
            if (!File.Exists(path)) WriteMatcap(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// Cromo plateado de estudio (matcap): metal claro en el centro, que es lo que ve la cara plana de cada letra al mirar a
        /// cámara; cielo blanco arriba, banda oscura algo por debajo del centro para los biseles, suelo con reflejo rojo, brillo duro
        /// arriba a la izquierda y anillo rojo en los cantos. Como la referencia: plata con el rojo solo en grietas y bordes.
        /// </summary>
        static void WriteMatcap(string path)
        {
            {
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float nx = (x + 0.5f) / n * 2f - 1f, ny = (y + 0.5f) / n * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    if (r2 > 1f) { px[y * n + x] = Color.black; continue; }
                    float nz = Mathf.Sqrt(1f - r2);
                    // Reflejo de la vista (0,0,1) en la normal.
                    float ry = 2f * nz * ny;
                    float rx = 2f * nz * nx;
                    Color silver = new Color(0.80f, 0.81f, 0.84f), dark = new Color(0.28f, 0.28f, 0.31f);
                    Color c;
                    if (ry > 0.05f) c = Color.Lerp(silver, new Color(0.99f, 0.99f, 1f), Smooth(0.05f, 0.85f, ry));
                    else if (ry > -0.35f) c = Color.Lerp(dark, silver, Smooth(-0.35f, 0.05f, ry));
                    else c = Color.Lerp(dark, new Color(0.62f, 0.16f, 0.10f), Smooth(-0.35f, -0.95f, ry));
                    float spec = Mathf.Exp(-((rx + 0.45f) * (rx + 0.45f) + (ry - 0.62f) * (ry - 0.62f)) * 22f);
                    c += Color.white * spec * 1.1f;
                    float edge = Smooth(0.70f, 1f, Mathf.Sqrt(r2));
                    c = Color.Lerp(c, new Color(0.95f, 0.18f, 0.08f), edge * 0.55f);
                    c.a = 1f;
                    px[y * n + x] = c;
                }
                tex.SetPixels(px); tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.SaveAndReimport();
            }
        }

        // ---------------- Damage Numbers Pro ----------------

        // Estilos por nivel (Módulo 1, 2026-11-24). Ligero: plata; medio: ámbar elástico; fuerte: rojo con temblor; contraataque: oro
        // llameante; final: blanco cálido con brillo rojo. El color sale del degradado del texto (las demos de DNP traen el suyo y manda
        // sobre el color simple: por eso el ligero se veía granate). Arriba / abajo de cada letra:
        static readonly Color[] GradTop = { new Color(1f, 1f, 1f), new Color(1f, 0.88f, 0.4f), new Color(1f, 0.42f, 0.34f), new Color(1f, 0.95f, 0.6f), new Color(1f, 0.96f, 0.88f) };
        static readonly Color[] GradBottom = { new Color(0.72f, 0.76f, 0.85f), new Color(1f, 0.5f, 0.05f), new Color(0.78f, 0.03f, 0.02f), new Color(1f, 0.55f, 0.1f), new Color(1f, 0.64f, 0.42f) };
        static readonly float[] NumberScale = { 0.2f, 0.23f, 0.27f, 0.3f, 0.42f };
        static readonly float[] NumberLife = { 0.85f, 0.95f, 1.1f, 1.15f, 1.4f };
        static readonly string[] NumberDemo = { "Red Shadow", "Red Shadow", "Red Glow", "Flames", "Red Glow" };

        static string BuildDamageNumbers(bool force)
        {
            var sb = new StringBuilder("DNP:");
            foreach (DamageNumberKind kind in System.Enum.GetValues(typeof(DamageNumberKind))) Number(force, sb, kind);
            return sb.ToString();
        }

        static void Number(bool force, StringBuilder sb, DamageNumberKind kind)
        {
            string path = DnpFolder + "/" + DamageNumberLogic.PrefabName(kind) + ".prefab";
            if (!force && File.Exists(path)) { sb.Append(" " + kind + "=ya existe"); return; }
            string demo = NumberDemo[(int)kind];
            string src = "Assets/DamageNumbersPro/Demo/Prefabs/3D/" + demo + ".prefab";
            if (!File.Exists(src)) { sb.Append(" " + kind + "=falta " + demo); return; }
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(src, path);
            var root = PrefabUtility.LoadPrefabContents(path);
            Style(root.GetComponent<DamageNumber>(), kind);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            sb.Append(" " + kind + "=" + demo);
        }

        /// <summary>Todo lo que define el aspecto y la vida de un número de un nivel (se puede reaplicar sobre el prefab existente).</summary>
        static void Style(DamageNumber dn, DamageNumberKind kind)
        {
            int k = (int)kind;
            bool heavy = kind == DamageNumberKind.Heavy, crit = kind == DamageNumberKind.Critical, final = kind == DamageNumberKind.Final;
            dn.unscaledTime = true;                 // la cámara lenta del KO no los congela
            dn.enable3DGame = true;
            dn.faceCameraView = true;
            dn.lookAtCamera = false;
            dn.renderThroughWalls = true;
            dn.enablePooling = true;
            dn.poolSize = final ? 4 : 16;
            dn.lifetime = NumberLife[k];
            dn.enableNumber = true;
            dn.enableLeftText = false;              // sin «-»: la cifra es el daño restado
            dn.enableCombination = false;           // cada impacto es su número: sin sumar ni inventar cifras
            dn.enableColorByNumber = false;
            dn.spamGroup = "";
            dn.digitSettings.decimals = 0;
            // Mismo tamaño en pantalla a cualquier distancia (a 4,5 m se ve como el prefab): legible lejos y sin tapar en los primeros planos.
            dn.consistentScreenSize = true;
            dn.distanceScalingSettings = new DistanceScalingSettings(0) { baseDistance = 4.5f, closeDistance = 0.2f, farDistance = 80f, closeScale = 1f, farScale = 1f };
            SingleCopyFades(dn);
            dn.durationFadeIn = kind == DamageNumberKind.Light ? 0.1f : 0.14f;
            dn.enableScaleFadeIn = true;
            float pop = kind == DamageNumberKind.Light ? 1.7f : kind == DamageNumberKind.Medium ? 2.3f : heavy ? 2.8f : crit ? 2.6f : 2.2f;
            dn.scaleFadeIn = new Vector2(pop, pop);
            dn.enableCrossScaleFadeIn = kind == DamageNumberKind.Medium;    // aparición elástica
            dn.crossScaleFadeIn = new Vector2(1f, 1.6f);
            dn.enableShakeFadeIn = heavy || crit;                          // vibración al aparecer
            dn.shakeOffsetFadeIn = new Vector2(0.18f, 0.12f);
            dn.shakeFrequencyFadeIn = 9f;
            dn.durationFadeOut = heavy || crit || final ? 0.28f : 0.2f;
            dn.enableScaleFadeOut = heavy || final;                        // desvanecido expresivo
            dn.scaleFadeOut = new Vector2(1.5f, 1.5f);
            dn.enableCrossScaleFadeOut = false;
            dn.enableShakeFadeOut = false;
            // Subida corta: más los ligeros, casi nada el final (la cámara del K.O. va muy cerca).
            dn.enableLerp = true;
            float riseMin = kind == DamageNumberKind.Light ? 0.25f : kind == DamageNumberKind.Medium ? 0.2f : final ? 0.10f : 0.14f;
            float riseMax = kind == DamageNumberKind.Light ? 0.4f : kind == DamageNumberKind.Medium ? 0.32f : final ? 0.20f : 0.24f;
            float sway = kind == DamageNumberKind.Light ? 0.15f : kind == DamageNumberKind.Medium ? 0.12f : 0.08f;
            dn.lerpSettings.minY = riseMin; dn.lerpSettings.maxY = riseMax;
            dn.lerpSettings.minX = -sway; dn.lerpSettings.maxX = sway;
            dn.transform.localScale = Vector3.one * NumberScale[k];
            foreach (var tmp in dn.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                tmp.color = Color.white;
                tmp.enableVertexGradient = true;
                tmp.colorGradient = new TMPro.VertexGradient(GradTop[k], GradTop[k], GradBottom[k], GradBottom[k]);
            }
        }

        /// <summary>
        /// Sin el desvanecido «por desplazamiento» de los ejemplos de DNP: al aparecer y al irse parte la cifra en dos copias que se
        /// separan, y un 4 se lee «44» (una cifra que no existe). Se conservan los desvanecidos de escala, deformación y temblor.
        /// </summary>
        static void SingleCopyFades(DamageNumber dn)
        {
            dn.enableOffsetFadeIn = false;
            dn.enableOffsetFadeOut = false;
        }

        /// <summary>
        /// Crea los prefabs de nivel que falten y reaplica <see cref="Style"/> a todos sin regenerarlos (los existentes conservan su GUID
        /// y cualquier ajuste del Inspector que el estilo no toque).
        /// </summary>
        [MenuItem("Fight Maniacs/Feel/Ajustar números de daño")]
        public static string TuneDamageNumbers()
        {
            var sb = new StringBuilder(BuildDamageNumbers(false));
            foreach (DamageNumberKind kind in System.Enum.GetValues(typeof(DamageNumberKind)))
            {
                string path = DnpFolder + "/" + DamageNumberLogic.PrefabName(kind) + ".prefab";
                if (!File.Exists(path)) { sb.Append(" | falta " + path); continue; }
                var root = PrefabUtility.LoadPrefabContents(path);
                var dn = root.GetComponent<DamageNumber>();
                Style(dn, kind);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                sb.Append(" | " + kind + ": escala " + NumberScale[(int)kind] + ", vida " + NumberLife[(int)kind] + " s, subida " + dn.lerpSettings.minY + "–" + dn.lerpSettings.maxY + " m");
            }
            return sb.ToString();
        }
    }

}
