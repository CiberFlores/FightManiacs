using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Nave de la arena clandestina detrás de la jaula de la portada (2026-11-18): modelo de Blender
    /// (<c>Fight Maniacs_Blender/01_scripts/escenario/menu_arena.py</c> → <c>Resources/Menu/MenuArena.fbx</c>) con pilares en H,
    /// celosías, dos pisos de gradas con público, bandera con el logo del juego, neones rojos y lámparas. Materiales PBR por nombre de
    /// objeto, focos blancos sobre los luchadores, luz roja de los neones, humo y chispas 3D y resplandor (bloom) solo en esta cámara.
    /// </summary>
    public sealed partial class MenuStage
    {
        public const string HallResource = "Menu/MenuArena";
        Light[] _hallSpots;
        Light[] _hallReds;
        Material _hallNeon, _hallBulb, _hallLogo;
        ParticleSystem _hallSmoke, _hallSparks;
        public bool HallBuilt { get; private set; }

        void BuildHall()
        {
            var prefab = Resources.Load<GameObject>(HallResource);
            if (prefab == null) return;
            var hall = Instantiate(prefab, _set.transform, false);
            hall.name = "Nave";
            hall.transform.position = Origin + new Vector3(0f, 0f, 0.6f);
            hall.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // Blender +Y (fondo) llega como −Z: se gira hacia el fondo
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material M(Color c, float metal, float smooth, bool twoSided = false)
            {
                var m = new Material(lit) { hideFlags = HideFlags.DontSave, enableInstancing = true };
                m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
                if (twoSided) m.SetFloat("_Cull", 0f);
                _setOwned.Add(m);
                return m;
            }
            var steel = M(new Color(0.11f, 0.1f, 0.105f), 0.85f, 0.42f);
            var rail = M(new Color(0.3f, 0.29f, 0.3f), 0.9f, 0.62f);
            var crowd = M(new Color(0.012f, 0.01f, 0.012f), 0f, 0.25f);
            var wall = M(new Color(0.045f, 0.03f, 0.03f), 0.3f, 0.3f);
            var cloth = M(new Color(0.2f, 0.015f, 0.02f), 0f, 0.22f, true);
            var shade = M(new Color(0.06f, 0.06f, 0.065f), 0.75f, 0.5f, true);
            _hallNeon = M(Color.black, 0f, 0.6f);
            _hallNeon.EnableKeyword("_EMISSION");
            _hallNeon.SetColor("_EmissionColor", new Color(1f, 0.06f, 0.03f) * 6f);
            _hallBulb = M(Color.black, 0f, 0.6f);
            _hallBulb.EnableKeyword("_EMISSION");
            _hallBulb.SetColor("_EmissionColor", new Color(1f, 0.9f, 0.75f) * 7f);
            _hallLogo = M(Color.white, 0.2f, 0.45f, true);
            var logo = GameLogo.Sprite != null ? GameLogo.Sprite.texture : null;
            if (logo != null)
            {
                _hallLogo.SetTexture("_BaseMap", logo);
                _hallLogo.SetTexture("_EmissionMap", logo);
                _hallLogo.EnableKeyword("_EMISSION");
                _hallLogo.SetColor("_EmissionColor", Color.white * 0.12f);
                _hallLogo.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.55f, 1f));
            }
            _hallLogo.SetFloat("_AlphaClip", 1f); _hallLogo.SetFloat("_Cutoff", 0.35f); _hallLogo.EnableKeyword("_ALPHATEST_ON");
            _hallLogo.renderQueue = (int)RenderQueue.AlphaTest;
            foreach (var r in hall.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.name;
                Material m = n.StartsWith("Neon") ? _hallNeon : n.StartsWith("Bulb") ? _hallBulb : n.StartsWith("Rail") ? rail
                    : n.StartsWith("Crowd") ? crowd : n == "Steel_Wall" ? wall : n == "BannerLogo" ? _hallLogo : n.StartsWith("Banner") ? cloth
                    : n.StartsWith("Lamp") ? shade : steel;
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
                r.shadowCastingMode = n.StartsWith("Neon") || n.StartsWith("Bulb") ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }

            // Luces: focos blancos de las lámparas hacia los luchadores y rojo de los neones en las gradas.
            _hallSpots = new Light[3];
            var spotAt = new[] { new Vector3(-1.9f, 6.4f, -1.2f), new Vector3(1.9f, 6.4f, -1.2f), new Vector3(0f, 6.6f, 1.6f) };
            for (int i = 0; i < _hallSpots.Length; i++)
            {
                var go = new GameObject("FocoNave" + i);
                go.transform.SetParent(_set.transform, false);
                go.transform.position = Origin + spotAt[i];
                go.transform.LookAt(Origin + new Vector3(spotAt[i].x * 0.3f, 1.1f, 0.1f));
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot; l.spotAngle = 44f; l.innerSpotAngle = 20f; l.range = 14f;
                l.color = i < 2 ? new Color(1f, 0.95f, 0.9f) : new Color(1f, 0.25f, 0.15f);
                l.intensity = i < 2 ? 42f : 30f;
                l.shadows = i < 2 ? LightShadows.Soft : LightShadows.None;
                _hallSpots[i] = l;
            }
            _hallReds = new Light[4];
            var redAt = new[] { new Vector3(-5f, 2.3f, 7.5f), new Vector3(5f, 2.3f, 7.5f), new Vector3(0f, 5.2f, 8.4f), new Vector3(0f, 1.2f, 5f) };
            for (int i = 0; i < _hallReds.Length; i++)
            {
                var go = new GameObject("RojoNave" + i);
                go.transform.SetParent(_set.transform, false);
                go.transform.position = Origin + redAt[i];
                var l = go.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.08f, 0.04f); l.range = 6f; l.intensity = i == 3 ? 3f : 6f;
                _hallReds[i] = l;
            }
            // El sol direccional del plató lavaba la nave entera: mucho más tenue, los focos hacen el trabajo.
            if (_key != null) _key.intensity = 0.35f;
            if (_fill != null) _fill.intensity = 0.18f;

            _hallSmoke = HallParticles("HumoNave", new Vector3(0f, 1.2f, 5.5f), false, 90);
            {
                var m = _hallSmoke.main; m.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f); m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(3f, 6f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                m.startColor = new Color(0.4f, 0.14f, 0.13f, 0.035f); m.prewarm = true;
                var sh = _hallSmoke.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(16f, 2.5f, 5f);
                var v = _hallSmoke.velocityOverLifetime; v.enabled = true; v.x = new ParticleSystem.MinMaxCurve(0.05f, 0.25f); v.y = new ParticleSystem.MinMaxCurve(0.02f, 0.08f); v.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                var col = _hallSmoke.colorOverLifetime; col.enabled = true; col.color = HallFade();
                var em = _hallSmoke.emission; em.rateOverTime = 6f;
            }
            _hallSparks = HallParticles("ChispasNave", new Vector3(0f, 7.5f, 3f), true, 120);
            {
                var m = _hallSparks.main; m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.5f); m.startSpeed = 0f; m.gravityModifier = 0.25f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f); m.startColor = new Color(1f, 0.55f, 0.2f, 1f); m.prewarm = true;
                var sh = _hallSparks.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(10f, 0.2f, 5f);
                var v = _hallSparks.velocityOverLifetime; v.enabled = true; v.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f); v.y = new ParticleSystem.MinMaxCurve(-0.4f, 0f); v.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                var col = _hallSparks.colorOverLifetime; col.enabled = true; col.color = HallFade();
                var em = _hallSparks.emission; em.rateOverTime = 14f;
                var r = _hallSparks.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.08f; r.lengthScale = 1.5f;
            }
            _hallSmoke.Play(); _hallSparks.Play();

            // Resplandor de los neones y luces (solo esta cámara tiene posproceso).
            if (_cam != null)
            {
                var data = _cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                _cam.allowHDR = true;
                var vgo = new GameObject("ResplandorNave");
                vgo.transform.SetParent(_set.transform, false);
                vgo.transform.position = Origin;
                var vol = vgo.AddComponent<Volume>();
                vol.isGlobal = false;
                vol.blendDistance = 0f;
                var box = vgo.AddComponent<BoxCollider>();
                box.isTrigger = true; box.size = new Vector3(60f, 30f, 60f);
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.hideFlags = HideFlags.DontSave;
                _setOwned.Add(profile);
                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1.1f); bloom.intensity.Override(0.75f); bloom.scatter.Override(0.72f);
                var vig = profile.Add<Vignette>(true);
                vig.intensity.Override(0.32f); vig.color.Override(new Color(0.12f, 0f, 0f));
                vol.sharedProfile = profile;
                data.volumeTrigger = _cam.transform;
            }
            // Fuera el decorado genérico del escenario (cielo rojo y pilares sueltos): la nave es el fondo.
            foreach (var t in _set.GetComponentsInChildren<Transform>(true))
                if (t.parent != null && t.parent.name == "StageDressing" && (t.name == "Sky" || t.name == "Cube" || t.name == "Light" || t.name == "Particles")) t.gameObject.SetActive(false);
            // Ambiente oscuro: la nave se lee por sus luces (neón rojo, focos blancos), no por un baño rojo general.
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.07f, 0.06f, 0.065f);
            if (_cam != null) { _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.025f, 0.006f, 0.006f, 1f); }
            DemoEnabled = false; // la portada presenta a los luchadores en guardia viva, sin golpes que crucen la interfaz
            HallBuilt = true;
        }

        void TickHall(float t)
        {
            if (!HallBuilt) return;
            float n = 0.85f + 0.15f * Mathf.PerlinNoise(t * 3f, 0.7f);
            _hallNeon.SetColor("_EmissionColor", new Color(1f, 0.06f, 0.03f) * (6f * n));
            for (int i = 0; i < _hallReds.Length; i++) _hallReds[i].intensity = (i == 3 ? 3f : 6f) * (0.8f + 0.2f * Mathf.PerlinNoise(t * 2.2f, i * 1.9f));
        }

        ParticleSystem HallParticles(string name, Vector3 local, bool additive, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_set.transform, false);
            go.transform.position = Origin + local;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World; m.playOnAwake = false;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.DontSave };
            mat.SetTexture("_BaseMap", CineFilm.Soft().texture);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            _setOwned.Add(mat);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        static ParticleSystem.MinMaxGradient HallFade()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }
    }
}
