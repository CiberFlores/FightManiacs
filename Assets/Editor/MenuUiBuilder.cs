using System.Collections.Generic;
using System.IO;
using System.Text;
using FightManiacs.Presentation;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Assets del sistema visual de las pantallas de selección (2026-11-25). Solo crea lo que falta salvo que se fuerce, así los
    /// ajustes hechos a mano en el Inspector se conservan:
    /// - Font Assets de TextMeshPro de Barlow Condensed (<c>Resources/UI/Fonts</c>), con el español precargado y modo dinámico.
    /// - Materiales de interfaz (<c>Resources/UI/Materials</c>): tinta, aditivo y bloqueado, con el shader FightManiacs/UI/FxImage.
    /// - Lista de la rejilla de escenarios (<c>Resources/UI/StageSelectEntries</c>): orden de la referencia y los PENDIENTES.
    /// - Presets de Feel de los menús (<c>Resources/Feel/FMF_Menu_*</c>), editables en el Inspector; «@Clave» = objeto que enlaza
    ///   la pantalla, «~mov» = movimiento, «~flash» = destello (respetan Opciones → animación y destellos).
    /// </summary>
    public static class MenuUiBuilder
    {
        const string FontSrc = "Assets/Art/UI/Fonts/BarlowCondensed";
        const string FontOut = "Assets/Resources/UI/Fonts";
        const string MatOut = "Assets/Resources/UI/Materials";
        const string FeelOut = "Assets/Resources/Feel";
        const string EntriesPath = "Assets/Resources/UI/StageSelectEntries.asset";
        const string ShaderPath = "Assets/Shaders/UI/FM_UI_FxImage.shader";

        [MenuItem("Fight Maniacs/UI/Crear lo que falte del sistema visual de selección")]
        static void BuildMissingMenu() => Debug.Log(BuildAll(false));

        [MenuItem("Fight Maniacs/UI/Regenerar presets de Feel de los menús")]
        static void RebuildFeelMenu() { if (EditorUtility.DisplayDialog("Feel", "¿Regenerar los presets FMF_Menu_*? Se pierden los ajustes manuales.", "Sí", "No")) Debug.Log(BuildFeelPresets(true)); }

        public static string BuildAll(bool force)
        {
            var sb = new StringBuilder();
            sb.Append(BuildFonts(force));
            sb.Append(BuildMaterials(force));
            sb.Append(BuildStageEntries(force));
            sb.Append(BuildFeelPresets(force));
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

        // ---------------- Tipografías ----------------

        public static string BuildFonts(bool force)
        {
            Ensure(FontOut);
            var sb = new StringBuilder();
            var sdf = Shader.Find("TextMeshPro/Distance Field");
            for (int i = 0; i < FmFonts.Count; i++)
            {
                string name = FmFonts.AssetName((FmFont)i);
                string path = FontOut + "/" + name + ".asset";
                if (!force && File.Exists(path)) { sb.AppendLine(name + ": ya existe"); continue; }
                var font = AssetDatabase.LoadAssetAtPath<Font>(FontSrc + "/" + FmFonts.SourceFiles[i]);
                if (font == null) { sb.AppendLine(name + ": FALTA " + FmFonts.SourceFiles[i]); continue; }
                var fa = TMP_FontAsset.CreateFontAsset(font, 96, 10, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                if (fa == null) { sb.AppendLine(name + ": TMP no pudo crear el asset"); continue; }
                fa.name = name;
                if (sdf != null && fa.material != null) fa.material.shader = sdf; // sombra, contorno y brillo (el móvil no tiene brillo)
                if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(fa, path);
                fa.atlasTexture.name = name + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
                fa.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
                bool all = fa.TryAddCharacters(FmFonts.Charset, out string missing);
                var fb = TMP_Settings.defaultFontAsset;
                if (fb != null && fb != fa) fa.fallbackFontAssetTable = new List<TMP_FontAsset> { fb };
                EditorUtility.SetDirty(fa);
                sb.AppendLine(name + ": creado (" + fa.characterTable.Count + " caracteres" + (all ? "" : ", faltan: " + missing) + ")");
            }
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        // ---------------- Materiales ----------------

        public static string BuildMaterials(bool force)
        {
            Ensure(MatOut);
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (sh == null) sh = Shader.Find("FightManiacs/UI/FxImage");
            if (sh == null) return "Materiales: FALTA el shader FightManiacs/UI/FxImage\n";
            var sb = new StringBuilder();
            void Make(string name, System.Action<Material> fill)
            {
                string path = MatOut + "/" + name + ".mat";
                if (!force && File.Exists(path)) { sb.AppendLine(name + ": ya existe"); return; }
                var m = new Material(sh) { name = name };
                fill(m);
                if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(m, path);
                sb.AppendLine(name + ": creado");
            }
            Make("FM_UI_Ink", m => { m.SetFloat("_Saturation", 0f); m.SetFloat("_Contrast", 1.7f); });
            Make("FM_UI_Additive", m =>
            {
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_Saturation", 1f); m.SetFloat("_Contrast", 1f);
            });
            Make("FM_UI_Locked", m =>
            {
                m.SetFloat("_Saturation", 0.15f); m.SetFloat("_Contrast", 1.15f);
                m.SetColor("_InkDark", new Color(0.03f, 0.03f, 0.04f, 1f)); m.SetColor("_InkLight", new Color(0.55f, 0.56f, 0.6f, 1f));
            });
            return sb.ToString();
        }

        // ---------------- Rejilla de escenarios ----------------

        public static string BuildStageEntries(bool force)
        {
            if (!force && File.Exists(EntriesPath)) return "StageSelectEntries: ya existe\n";
            Ensure("Assets/Resources/UI");
            var cat = AssetDatabase.LoadAssetAtPath<StageCatalogAsset>("Assets/Resources/Stages/StageCatalog.asset");
            // Pendientes: nombre y dirección artística del encargo del usuario (2026-11-25), sin historia inventada.
            StageSelectEntriesAsset.Entry Pending(string name, string desc, string amb, Color c) =>
                new StageSelectEntriesAsset.Entry { pendingName = name, pendingDescription = desc, pendingAmbience = amb, pendingAccent = c };
            var a = ScriptableObject.CreateInstance<StageSelectEntriesAsset>();
            if (cat != null)
                foreach (var stage in cat.stages)
                    if (stage != null) a.entries.Add(new StageSelectEntriesAsset.Entry { stage = stage });
            a.entries.Add(Pending("Fábrica Infernal", "Dirección artística prevista: metal fundido, maquinaria pesada y fuego.", "Metal fundido · maquinaria · fuego", new Color(1f, 0.42f, 0.08f)));
            a.entries.Add(Pending("Laboratorio Quimera", "Dirección artística prevista: luz turquesa, cápsulas de contención y tecnología.", "Luz turquesa · cápsulas · tecnología", new Color(0.1f, 0.95f, 0.85f)));
            a.entries.Add(Pending("Desguace del Juicio", "Dirección artística prevista: automóviles, chatarra, grúas y polvo.", "Chatarra · grúas · polvo", new Color(1f, 0.62f, 0.2f)));
            if (File.Exists(EntriesPath)) AssetDatabase.DeleteAsset(EntriesPath);
            AssetDatabase.CreateAsset(a, EntriesPath);
            int linked = 0; foreach (var e in a.entries) if (e.stage != null) linked++;
            return "StageSelectEntries: creado (" + linked + " jugables enlazados, 3 pendientes; el resto del catálogo se añade al final)\n";
        }

        // ---------------- Feel ----------------

        public static string BuildFeelPresets(bool force)
        {
            Ensure(FeelOut);
            var sb = new StringBuilder();
            Preset(force, sb, FmFeel.FighterFocus, FighterFocus);
            Preset(force, sb, FmFeel.FighterConfirm, FighterConfirm);
            Preset(force, sb, FmFeel.StageFocus, StageFocus);
            Preset(force, sb, FmFeel.MusicFocus, MusicFocus);
            Preset(force, sb, FmFeel.StageConfirm, StageConfirm);
            Preset(force, sb, FmFeel.Denied, Denied);
            Preset(force, sb, FmFeel.PlateFocus, PlateFocus);
            Preset(force, sb, FmFeel.PlayConfirm, PlayConfirm);
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        static void Preset(bool force, StringBuilder sb, string name, System.Action<MMF_Player> fill)
        {
            string path = FeelOut + "/" + name + ".prefab";
            if (!force && File.Exists(path)) { sb.AppendLine(name + ": ya existe"); return; }
            var go = new GameObject(name);
            var p = go.AddComponent<MMF_Player>();
            p.InitializationMode = MMFeedbacks.InitializationModes.Script; // lo inicia la pantalla tras enlazar
            p.ForceTimescaleMode = true;
            p.ForcedTimescaleMode = TimescaleModes.Unscaled;
            p.CanPlayWhileAlreadyPlaying = true;
            fill(p);
            PrefabUtility.SaveAsPrefabAsset(go, path); // mismo archivo al regenerar: conserva el GUID
            Object.DestroyImmediate(go);
            sb.AppendLine(name + ": " + p.FeedbacksList.Count + " feedbacks");
        }

        static T Add<T>(MMF_Player p, string label, float delay = 0f) where T : MMF_Feedback
        {
            var f = (T)p.AddFeedback(typeof(T));
            f.Label = label;
            f.Timing.InitialDelay = delay;
            f.Timing.TimescaleMode = TimescaleModes.Unscaled;
            return f;
        }

        /// <summary>Rebote de escala aditivo (1 → 1 + amount → 1).</summary>
        static void Punch(MMF_Player p, string label, float seconds, float amount, float delay = 0f)
        {
            var s = Add<MMF_Scale>(p, label, delay);
            s.Mode = MMF_Scale.Modes.Additive; s.UniformScaling = true; s.AnimateScaleDuration = seconds;
            s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
            s.RemapCurveZero = 0f; s.RemapCurveOne = amount;
        }

        /// <summary>Entrada deslizada desde un desplazamiento (px de la referencia) hasta su sitio.</summary>
        static void Slide(MMF_Player p, string label, Vector3 from, float seconds, float delay = 0f)
        {
            var m = Add<MMF_Position>(p, label, delay);
            m.Space = MMF_Position.Spaces.RectTransform; m.Mode = MMF_Position.Modes.AtoB; m.RelativePosition = true; m.DeterminePositionsOnPlay = false;
            m.InitialPosition = from; m.DestinationPosition = Vector3.zero; m.AnimatePositionDuration = seconds;
            m.AnimatePositionTween = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f, 2.8f, 2.8f), new Keyframe(1f, 1f, 0f, 0f)));
        }

        /// <summary>Barrido: va de <paramref name="from"/> a su posición de reposo (fuera de la máscara) cruzando el panel.</summary>
        static void Sweep(MMF_Player p, string label, Vector3 from, float seconds, float delay = 0f)
        {
            var m = Add<MMF_Position>(p, label, delay);
            m.Space = MMF_Position.Spaces.RectTransform; m.Mode = MMF_Position.Modes.AtoB; m.RelativePosition = true; m.DeterminePositionsOnPlay = false;
            m.InitialPosition = from; m.DestinationPosition = Vector3.zero; m.AnimatePositionDuration = seconds;
            m.AnimatePositionTween = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f, 0.6f, 0.6f), new Keyframe(1f, 1f, 1.6f, 1.6f)));
        }

        static void Fade(MMF_Player p, string label, float from, float to, float seconds, float delay = 0f)
        {
            var a = Add<MMF_CanvasGroup>(p, label, delay);
            a.Mode = MMF_FeedbackBase.Modes.OverTime; a.Duration = seconds;
            a.AlphaCurve = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
            a.RemapZero = from; a.RemapOne = to;
        }

        /// <summary>Destello de una imagen: sube enseguida al color y se apaga (queda transparente).</summary>
        static void Flash(MMF_Player p, string label, Color from, Color to, float seconds, float peak, float delay = 0f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(from, 0.15f), new GradientColorKey(to, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, 0.15f), new GradientAlphaKey(0f, 1f) });
            var f = Add<MMF_Image>(p, label, delay);
            f.Mode = MMF_Image.Modes.OverTime; f.Duration = seconds; f.ModifyColor = true; f.ColorOverTime = g;
        }

        static void Shake(MMF_Player p, string label, float seconds, float amplitude, float delay = 0f)
        {
            var m = Add<MMF_Position>(p, label, delay);
            m.Space = MMF_Position.Spaces.RectTransform; m.Mode = MMF_Position.Modes.AlongCurve;
            m.RelativePosition = true; m.DeterminePositionsOnPlay = false; m.AnimatePositionDuration = seconds;
            m.AnimateX = true; m.AnimateY = false; m.AnimateZ = false;
            m.AnimatePositionTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.1f, 1f), new Keyframe(0.25f, -0.8f),
                new Keyframe(0.4f, 0.5f), new Keyframe(0.58f, -0.3f), new Keyframe(0.78f, 0.12f), new Keyframe(1f, 0f)));
            m.RemapCurveZero = 0f; m.RemapCurveOne = amplitude;
        }

        static void Sound(MMF_Player p, string label, UiSound s, float volume, float pitch = 1f, float delay = 0f)
        {
            var f = Add<MMF_FightSound>(p, label, delay);
            f.Source = FightSoundSource.Interface; f.InterfaceSound = s; f.Volume = volume; f.Pitch = pitch;
        }

        static readonly Color Gold = new Color(1f, 0.86f, 0.3f), Hot = new Color(1f, 0.22f, 0.12f);

        // El controlador del menú ya suena al mover y al confirmar: los presets solo añaden lo que no suena (impacto, barrido).
        static void FighterFocus(MMF_Player p)
        {
            Punch(p, "@Frame pulso de la tarjeta ~mov", 0.2f, 0.07f);
            Flash(p, "@FrameFlash destello de la tarjeta ~flash", Color.white, Gold, 0.24f, 0.55f);
            Slide(p, "@Portrait entrada del retrato ~mov", new Vector3(-90f, 0f, 0f), 0.32f);
            Slide(p, "@Name deslizamiento del nombre ~mov", new Vector3(110f, 0f, 0f), 0.3f, 0.03f);
            Fade(p, "@Info cambio progresivo de la ficha", 0.25f, 1f, 0.34f);
            Sweep(p, "@Sweep barrido metálico ~flash", new Vector3(-1700f, 0f, 0f), 0.5f, 0.04f);
        }

        static void FighterConfirm(MMF_Player p)
        {
            Punch(p, "@Frame pulso de confirmación ~mov", 0.32f, 0.16f);
            Flash(p, "@FrameFlash destello dorado ~flash", Color.white, Gold, 0.45f, 0.9f);
            Flash(p, "@Flash destello dorado de pantalla ~flash", Gold, Gold, 0.5f, 0.14f);
            Punch(p, "@Portrait golpe del retrato ~mov", 0.3f, 0.05f);
            Punch(p, "@Name golpe del nombre ~mov", 0.26f, 0.1f, 0.04f);
            var s = Add<MMF_Scale>(p, "@Ready entrada del sello ~mov", 0.06f);
            s.Mode = MMF_Scale.Modes.Absolute; s.UniformScaling = true; s.AnimateScaleDuration = 0.3f;
            s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.7f, 1.06f), new Keyframe(1f, 1f)));
            s.RemapCurveZero = 1.8f; s.RemapCurveOne = 1f;
            Shake(p, "@Portrait vibración breve ~mov", 0.22f, 7f, 0.02f);
            Sound(p, "Impacto de confirmación", UiSound.Slam, 0.8f, 1.05f, 0.04f);
        }

        static void StageFocus(MMF_Player p)
        {
            Punch(p, "@Frame pulso de la casilla ~mov", 0.2f, 0.05f);
            Flash(p, "@FrameFlash marco luminoso ~flash", Color.white, Hot, 0.26f, 0.5f);
            Fade(p, "@Preview transición de la imagen", 0.3f, 1f, 0.32f);
            Slide(p, "@Preview desplazamiento de la imagen ~mov", new Vector3(50f, 0f, 0f), 0.36f);
            Slide(p, "@Title aparición del título ~mov", new Vector3(150f, 0f, 0f), 0.32f);
            Fade(p, "@Title fundido del título", 0f, 1f, 0.2f);
            Slide(p, "@Desc deslizamiento de la descripción ~mov", new Vector3(80f, 0f, 0f), 0.3f, 0.07f);
            Fade(p, "@Desc fundido de la descripción", 0f, 1f, 0.24f, 0.07f);
            Sweep(p, "@Sweep barrido de luz ~flash", new Vector3(-1900f, 0f, 0f), 0.55f, 0.05f);
        }

        static void MusicFocus(MMF_Player p)
        {
            Punch(p, "@MusicFrame pulso de la tarjeta ~mov", 0.2f, 0.07f);
            Fade(p, "@Viz cambio de visualizador", 0.2f, 1f, 0.3f);
            Sound(p, "Barrido de disco", UiSound.Whoosh, 0.35f, 1.5f);
        }

        static void StageConfirm(MMF_Player p)
        {
            Punch(p, "@Confirm animación del botón ~mov", 0.3f, 0.12f);
            Flash(p, "@Flash destello dorado ~flash", Gold, Gold, 0.45f, 0.22f);
            Fade(p, "@Dim oscurecimiento cinematográfico", 0f, 0.7f, 0.55f, 0.12f);
            Shake(p, "@Confirm vibración breve ~mov", 0.2f, 6f, 0.02f);
            Sound(p, "Impacto de confirmación", UiSound.Slam, 0.85f, 1f, 0.04f);
        }


        // Portada abanico (2026-11-29). El menú ya suena al mover y al confirmar: aquí solo el golpe metálico de JUGAR.
        static void PlateFocus(MMF_Player p)
        {
            Punch(p, "@Plate pulso de la placa elegida ~mov", 0.22f, 0.05f);
            Flash(p, "@PlateFlash destello del borde ~flash", Color.white, Hot, 0.3f, 0.95f);
        }

        static void PlayConfirm(MMF_Player p)
        {
            Punch(p, "@Play golpe del botón JUGAR ~mov", 0.28f, 0.07f);
            Flash(p, "@PlayFlash destello del marco cromado ~flash", Color.white, Hot, 0.42f, 0.9f);
            Shake(p, "@Play vibración metálica ~mov", 0.2f, 5f, 0.03f);
            Punch(p, "@Plate pulso de la placa elegida ~mov", 0.3f, 0.07f);
            Flash(p, "@PlateFlash destello de la placa ~flash", Color.white, Hot, 0.36f, 1f);
            Sound(p, "Golpe metálico sutil", UiSound.Slam, 0.45f, 1.35f, 0.03f);
        }

        static void Denied(MMF_Player p)
        {
            Shake(p, "@Frame rechazo (escenario pendiente) ~mov", 0.32f, 14f);
        }
    }
}
