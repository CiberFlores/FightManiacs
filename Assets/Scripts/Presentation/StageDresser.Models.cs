using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Escenarios modelados en Blender (2026-11-20): si existe <c>Resources/Stages/&lt;stageId&gt;</c> (FBX generado por
    /// <c>Fight Maniacs_Blender/01_scripts/escenario/&lt;stageId&gt;.py</c>), se usa en lugar de las primitivas del estilo. Los
    /// materiales salen del prefijo del nombre de cada pieza; los empties «Light_*» ponen una luz cálida y «Fire_*» fuego con luz
    /// que parpadea. El suelo y el aro genéricos se ocultan (la plaza del modelo los sustituye) y se restauran al cambiar.
    /// </summary>
    public sealed partial class StageDresser
    {
        public const string ModelFolder = "Stages/";
        readonly List<Renderer> _hidden = new List<Renderer>();
        readonly List<Light> _fires = new List<Light>();
        public bool UsesModel { get; private set; }

        bool BuildModel(StageProfileAsset p, Vector3 c, params Renderer[] hide)
        {
            UsesModel = false;
            var prefab = Resources.Load<GameObject>(ModelFolder + p.stageId);
            if (prefab == null) return false;
            var go = Instantiate(prefab, _root.transform, false);
            go.name = "Modelo_" + p.stageId;
            go.transform.position = c;
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // Blender +Y (fondo) llega como −Z
            var mats = new Dictionary<string, Material>();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                string key = r.name.Split('_')[0];
                if (!mats.TryGetValue(key, out var m)) mats[key] = m = ModelMaterial(key, p);
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = m;
                r.sharedMaterials = arr;
                r.shadowCastingMode = key == "Glow" || key == "Water" || key == "Mountain" || key == "Snow" ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name.StartsWith("Light_")) PointLight(t.position, Color.Lerp(p.glow, new Color(1f, 0.7f, 0.4f), 0.5f), 2.6f, 6f);
                else if (t.name.StartsWith("Fire_")) Fire(t.position);
            }
            foreach (var r in hide)
                if (r != null && r.enabled) { r.enabled = false; _hidden.Add(r); }
            UsesModel = true;
            return true;
        }

        Material ModelMaterial(string key, StageProfileAsset p)
        {
            switch (key)
            {
                case "WoodRed": return Lit(new Color(0.6f, 0.07f, 0.05f), new Color(0.06f, 0f, 0f), 0.6f);
                case "WoodDark": return Lit(new Color(0.08f, 0.05f, 0.045f), Color.black, 0.35f);
                case "Stone": return Lit(new Color(0.45f, 0.42f, 0.4f), Color.black, 0.18f);
                case "StoneDark": return Lit(new Color(0.17f, 0.16f, 0.16f), Color.black, 0.2f);
                case "Plaza": return Lit(new Color(0.5f, 0.46f, 0.43f), Color.black, 0.32f);
                case "Gold": { var m = Lit(new Color(0.9f, 0.66f, 0.25f), new Color(0.25f, 0.15f, 0.03f), 0.75f); m.SetFloat("_Metallic", 0.9f); return m; }
                case "Glow": return Lit(new Color(1f, 0.8f, 0.5f), new Color(1f, 0.62f, 0.3f) * 3f, 0.4f);
                case "Leaves": return Lit(new Color(0.96f, 0.55f, 0.7f), new Color(0.16f, 0.04f, 0.07f), 0.12f);
                case "Bark": return Lit(new Color(0.17f, 0.1f, 0.07f), Color.black, 0.2f);
                case "Roof": { var m = Lit(new Color(0.12f, 0.1f, 0.11f), Color.black, 0.45f); m.SetFloat("_Metallic", 0.3f); return m; }
                case "Wall": return Lit(new Color(0.55f, 0.12f, 0.08f), Color.black, 0.3f);
                case "Rock": return Lit(new Color(0.24f, 0.19f, 0.21f), Color.black, 0.15f);
                case "Mountain": return Lit(Color.Lerp(p.silhouette, new Color(0.4f, 0.3f, 0.38f), 0.6f), Color.black, 0.1f);
                case "Snow": return Lit(new Color(0.95f, 0.9f, 0.95f), p.glow * 0.15f, 0.45f);
                case "Water": return Lit(new Color(0.75f, 0.88f, 1f), new Color(0.5f, 0.65f, 0.8f), 0.9f);
                case "Banner":
                {
                    var m = Lit(Color.white, Color.black, 0.2f);
                    m.SetTexture("_BaseMap", BannerTexture());
                    m.SetFloat("_Cull", 0f);
                    return m;
                }
                default: return Lit(p.props, p.propsEmission, 0.35f);
            }
        }

        /// <summary>Tela del estandarte: rojo lacado con doble filete dorado y un emblema circular blanco con el rombo del juego.</summary>
        Texture2D BannerTexture()
        {
            const int w = 128, h = 256;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w, v = y / (float)h;
                    Color c = new Color(0.5f, 0.04f, 0.04f) * Mathf.Lerp(0.75f, 1f, v);
                    float bx = Mathf.Min(u, 1f - u), by = Mathf.Min(v, 1f - v);
                    if ((bx > 0.05f && bx < 0.075f) || (by > 0.03f && by < 0.042f && bx > 0.05f)) c = new Color(0.85f, 0.62f, 0.25f);
                    float dx = (u - 0.5f) * w, dy = (v - 0.62f) * w;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 40f) c = new Color(0.93f, 0.9f, 0.86f);
                    if (d < 40f && Mathf.Abs(dx) + Mathf.Abs(dy) < 26f) c = new Color(0.6f, 0.05f, 0.05f);
                    if (d > 40f && d < 44f) c = new Color(0.85f, 0.62f, 0.25f);
                    px[y * w + x] = c;
                }
            t.SetPixels32(px); t.Apply(true);
            _owned.Add(t);
            return t;
        }

        void Fire(Vector3 pos)
        {
            var go = new GameObject("Fuego");
            go.transform.SetParent(_root.transform, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.55f); main.maxParticles = 80; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.35f, 0.08f));
            var em = ps.emission; em.rateOverTime = 45f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.32f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.3f, 0.1f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.DontSave };
            mat.SetTexture("_BaseMap", CineFilm.Soft().texture);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            _owned.Add(mat);
            r.sharedMaterial = mat;
            ps.Play();
            var lgo = new GameObject("LuzFuego");
            lgo.transform.SetParent(go.transform, false);
            lgo.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.2f); l.intensity = 4f; l.range = 7f; l.shadows = LightShadows.None;
            _fires.Add(l);
        }

        void RestoreHidden()
        {
            foreach (var r in _hidden) if (r != null) r.enabled = true;
            _hidden.Clear();
            _fires.Clear();
            UsesModel = false;
        }

        void Update()
        {
            float t = Time.time;
            for (int i = 0; i < _fires.Count; i++)
                if (_fires[i] != null) _fires[i].intensity = 3.2f + 1.6f * Mathf.PerlinNoise(t * 7f, i * 3.1f);
        }
    }
}
