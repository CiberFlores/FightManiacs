using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Plató de presentación de la selección de personajes (2026-11-25, referencia del usuario): la Arena Clandestina real
    /// (<see cref="StageDresser"/>) con la nave de Blender detrás (gradas con público, banderas con el logo, focos, humo y chispas),
    /// uno o dos luchadores en el centro y una cámara propia que encuadra el CUERPO ENTERO de cada uno a partir de sus huesos
    /// (cabeza y pies), sin cortar ni la cabeza ni los pies, con el mismo tamaño en pantalla sea cual sea su estatura. Luz principal
    /// cálida, contraluces rojo y azul, sombra de contacto y suelo mojado. Dibuja en la RenderTexture 16:9 de <see cref="MenuStage"/>.
    /// </summary>
    public sealed partial class MenuStage
    {
        /// <summary>Activar antes de <see cref="Build"/> (con <see cref="ArenaProfile"/> y <see cref="Wide"/>).</summary>
        public bool Showcase;

        /// <summary>Encuadre vertical del cuerpo en la imagen (0 abajo, 1 arriba): pies y coronilla, como la referencia.</summary>
        public float ShowcaseFeetV = 0.355f, ShowcaseHeadV = 0.945f;
        /// <summary>Campo de visión vertical de la cámara de presentación (grados). 34° = poca deformación de perspectiva.</summary>
        public float ShowcaseFov = 34f;
        /// <summary>Distancia (m) de cada luchador al centro cuando hay dos (versus).</summary>
        public float ShowcaseSeparation = 0.78f;
        /// <summary>Giro de un luchador solo (180 = de frente a la cámara).</summary>
        public float ShowcaseYaw = 168f;
        /// <summary>Giro de cada uno en versus (tres cuartos hacia el rival y la cámara).</summary>
        public float ShowcaseDuelYaw = 142f;
        /// <summary>Centro horizontal del luchador solo en la imagen (0..1). La referencia lo pone un poco a la derecha del centro.</summary>
        public float ShowcaseCenterU = 0.505f;

        static readonly HumanBodyBones[] FeetBones = { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes };
        Light _showKey, _showRimL, _showRimR, _showBackL, _showBackR;
        readonly Renderer[] _contact = new Renderer[2];
        Vector3 _showCam, _showLook, _showWant;
        /// <summary>La cámara ya está en su encuadre (pruebas y capturas).</summary>
        public bool ShowcaseSettled => _showCamReady && (_showCam - _showWant).sqrMagnitude < 0.0009f;
        bool _showCamReady;
        float _showClock;

        /// <summary>Altura en pantalla (0..1) de los pies y la coronilla del luchador del hueco, medidas con sus huesos (pruebas).</summary>
        public bool ShowcaseScreenSpan(int slot, out float feetV, out float headV, out float centerU)
        {
            feetV = headV = centerU = 0f;
            if (_cam == null || !BodySpan(_slots[slot], out float bottom, out float top, out float x, out float z)) return false;
            var f = _cam.WorldToViewportPoint(new Vector3(x, bottom, z));
            var h = _cam.WorldToViewportPoint(new Vector3(x, top, z));
            feetV = f.y; headV = h.y; centerU = (f.x + h.x) * 0.5f;
            return true;
        }

        /// <summary>Luces y detalles del plató; la cámara la coloca <see cref="TickShowcase"/> en cada fotograma.</summary>
        void SetupShowcase()
        {
            if (_set == null) return;
            DemoEnabled = false; // presentación: guardia viva y su ritual, sin golpes sueltos que crucen la interfaz
            Light Make(string name, LightType type, Color c, float intensity, float range, Vector3 local)
            {
                var go = new GameObject(name);
                go.transform.SetParent(_set.transform, false);
                go.transform.position = Origin + local;
                var l = go.AddComponent<Light>();
                l.type = type; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
                return l;
            }
            // Principal: foco cálido desde delante a la izquierda, con sombra suave (contacto con el suelo).
            _showKey = Make("ShowKey", LightType.Spot, new Color(1f, 0.92f, 0.84f), 36f, 14f, new Vector3(-2.1f, 4.2f, -3.4f));
            _showKey.spotAngle = 38f; _showKey.innerSpotAngle = 18f; _showKey.shadows = LightShadows.Soft;
            _showKey.transform.LookAt(Origin + new Vector3(0f, 1.1f, 0f));
            // Contraluces: rojo a la izquierda y azul a la derecha, detrás (recortan la silueta como en la referencia).
            _showRimL = Make("ShowRimRed", LightType.Point, new Color(1f, 0.12f, 0.08f), 10f, 4.2f, new Vector3(-1.5f, 2.1f, 1.3f));
            _showRimR = Make("ShowRimBlue", LightType.Point, new Color(0.22f, 0.42f, 1f), 9f, 4.2f, new Vector3(1.5f, 2.1f, 1.3f));
            // Fondo: lavado azul-violeta sobre las gradas (la nave por sí sola es toda roja).
            _showBackL = Make("ShowBackBlue", LightType.Point, new Color(0.35f, 0.3f, 1f), 16f, 16f, new Vector3(-5f, 4f, 8f));
            _showBackR = Make("ShowBackViolet", LightType.Point, new Color(0.62f, 0.24f, 1f), 14f, 16f, new Vector3(5f, 4f, 8f));

            // Sombra de contacto bajo cada luchador (mancha oscura suave: nunca parecen flotar).
            var shadowTex = Tex("ContactShadow", 128, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                return new Color(0f, 0f, 0f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 0.85f);
            });
            for (int i = 0; i < 2; i++)
                _contact[i] = Quad("Contact" + i, shadowTex, new Color(0f, 0f, 0f, 0.75f), false, new Vector3(0f, 0.008f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1.5f, 1.1f, 1f));

            // Focos superiores visibles detrás del luchador (haz y cabeza brillante que el Bloom de esta cámara hace resplandecer):
            // blanco en el centro, azul a la izquierda y rojo a la derecha, como los de la referencia.
            var beamTex = Tex("ShowBeam", 128, (u, v) =>
            {
                float width = Mathf.Lerp(0.5f, 0.05f, v);
                float a = Mathf.Exp(-Mathf.Pow((u - 0.5f) / width, 2f)) * Mathf.Clamp01(v / 0.4f) * Mathf.Clamp01((1f - v) / 0.05f);
                return new Color(1f, 1f, 1f, a);
            });
            var headTex = Tex("ShowHead", 64, (u, v) =>
            {
                float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
                return new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d));
            });
            float[] bx = { -2.9f, -1.1f, 1.1f, 2.9f };
            Color[] bc = { new Color(0.55f, 0.7f, 1f, 0.09f), new Color(1f, 0.96f, 0.9f, 0.1f), new Color(1f, 0.96f, 0.9f, 0.1f), new Color(1f, 0.22f, 0.18f, 0.09f) };
            for (int i = 0; i < bx.Length; i++)
            {
                Quad("ShowBeam" + i, beamTex, bc[i], true, new Vector3(bx[i], 1.45f, 3.6f), Quaternion.Euler(0f, 0f, bx[i] * 5f), new Vector3(2.2f, 3.2f, 1f));
                var hc = new Color(bc[i].r, bc[i].g, bc[i].b, 1f) * 3.2f; hc.a = 1f;
                Quad("ShowLamp" + i, headTex, hc, true, new Vector3(bx[i] - bx[i] * 0.12f, 2.98f, 3.6f), Quaternion.identity, new Vector3(0.7f, 0.42f, 1f));
            }

            // Pancartas rojas con el logo a los lados y una pantalla con el logo al fondo (como la referencia).
            var logoTex = GameLogo.Sprite != null ? GameLogo.Sprite.texture : null;
            var clothTex = Tex("ShowCloth", 64, (u, v) =>
            {
                float edge = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 20f);
                float point = v < 0.2f ? Mathf.Clamp01((v / 0.2f) * 1.2f - Mathf.Abs(u - 0.5f) * 1.6f + 0.25f) : 1f;
                float g = 0.7f + 0.3f * v + 0.04f * Mathf.Sin(u * 40f);
                return new Color(g, g, g, edge * Mathf.Clamp01(point * 5f));
            });
            foreach (float x in new[] { -1.65f, 1.65f })
            {
                Quad("ShowBanner", clothTex, new Color(0.6f, 0.035f, 0.05f, 1f), false, new Vector3(x, 1.95f, 4.3f), Quaternion.identity, new Vector3(0.9f, 2.1f, 1f));
                if (logoTex != null) Quad("ShowBannerLogo", logoTex, new Color(1f, 1f, 1f, 0.92f), false, new Vector3(x, 2.25f, 4.28f), Quaternion.Euler(0f, 0f, 70f), new Vector3(1.35f, 0.6f, 1f));
            }
            var screenTex = Tex("ShowScreen", 64, (u, v) =>
            {
                float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 40f);
                float g = 0.5f + 0.5f * v;
                return new Color(g, g, g, edge);
            });
            Quad("ShowScreen", screenTex, new Color(0.06f, 0.02f, 0.12f, 1f), false, new Vector3(1.75f, 3.0f, 9f), Quaternion.identity, new Vector3(3.0f, 1.4f, 1f));
            if (logoTex != null) Quad("ShowScreenLogo", logoTex, new Color(0.9f, 0.45f, 1f, 1f) * 1.6f, true, new Vector3(1.75f, 3.0f, 8.98f), Quaternion.identity, new Vector3(2.6f, 1.15f, 1f));

            // Suelo mojado: el del escenario, más liso (los focos y neones se reflejan en él).
            foreach (var r in _set.GetComponentsInChildren<Renderer>(true))
                if (r.name == "Floor" || r.name == "Ring")
                    foreach (var m in r.materials) if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Max(m.GetFloat("_Smoothness"), 0.78f));

            if (_cam != null)
            {
                _cam.fieldOfView = ShowcaseFov;
                _cam.nearClipPlane = 0.3f;
                _cam.farClipPlane = 140f;
            }
            _showCamReady = false;
        }

        /// <summary>Uno (centrado) o dos luchadores (versus, frente a frente en tres cuartos).</summary>
        void LayoutShowcase(bool single)
        {
            if (single)
            {
                _slots[0].Root.transform.position = Origin;
                _slots[0].Root.transform.rotation = Quaternion.Euler(0f, ShowcaseYaw, 0f);
                _slots[1].Root.SetActive(false);
            }
            else
            {
                _slots[0].Root.transform.position = Origin + new Vector3(-ShowcaseSeparation, 0f, 0f);
                _slots[0].Root.transform.rotation = Quaternion.Euler(0f, ShowcaseDuelYaw, 0f);
                _slots[1].Root.transform.position = Origin + new Vector3(ShowcaseSeparation, 0f, 0f);
                _slots[1].Root.transform.rotation = Quaternion.Euler(0f, -ShowcaseDuelYaw, 0f);
                if (_slots[1].Fighter >= 0) _slots[1].Root.SetActive(true);
            }
            _showCamReady = false; // el encuadre salta al nuevo plano (sin barrido de cámara)
        }

        /// <summary>Pies, coronilla y centro del cuerpo del hueco medidos con sus huesos (o con sus mallas si no es humanoide).</summary>
        bool BodySpan(Slot s, out float bottom, out float top, out float x, out float z)
        {
            bottom = top = x = z = 0f;
            if (s.Root == null || !s.Root.activeInHierarchy || s.Fighter < 0) return false;
            var a = s.Animator;
            if (a != null && a.isHuman && a.avatar != null)
            {
                var head = a.GetBoneTransform(HumanBodyBones.Head);
                var hips = a.GetBoneTransform(HumanBodyBones.Hips);
                if (head != null && hips != null)
                {
                    float feet = float.MaxValue;
                    foreach (var b in FeetBones)
                    {
                        var t = a.GetBoneTransform(b);
                        if (t != null) feet = Mathf.Min(feet, t.position.y);
                    }
                    if (feet == float.MaxValue) feet = s.Root.transform.position.y;
                    float neck = Mathf.Max(0.08f, head.position.y - hips.position.y);
                    // Coronilla: la cabeza mide ~1/3 de la distancia cadera-cabeza (margen para crestas, pelo y máscaras).
                    top = head.position.y + neck * 0.56f;
                    bottom = Mathf.Min(feet - 0.05f, s.Root.transform.position.y);
                    x = hips.position.x;
                    z = hips.position.z;
                    return top > bottom + 0.3f;
                }
            }
            if (s.Renderers == null || s.Renderers.Length == 0) return false;
            var bb = s.Renderers[0].bounds;
            foreach (var r in s.Renderers) if (r != null) bb.Encapsulate(r.bounds);
            bottom = bb.min.y; top = bb.max.y; x = bb.center.x; z = bb.center.z;
            return top > bottom + 0.3f;
        }

        /// <summary>Encuadre de cuerpo entero (cámara horizontal, sin picados que deformen) y deriva lenta.</summary>
        void TickShowcase(float dt, bool animate)
        {
            if (animate) _showClock += dt;
            float bottom = float.MaxValue, top = float.MinValue, minX = float.MaxValue, maxX = float.MinValue, zc = Origin.z;
            int n = 0;
            for (int i = 0; i < 2; i++)
            {
                if (_contact[i] != null)
                {
                    bool on = _slots[i].Root != null && _slots[i].Root.activeInHierarchy && _slots[i].Fighter >= 0;
                    if (_contact[i].enabled != on) _contact[i].enabled = on;
                    if (on) { var p = _slots[i].Root.transform.position; _contact[i].transform.position = new Vector3(p.x, Origin.y + 0.008f, p.z + 0.05f); }
                }
                if (!BodySpan(_slots[i], out float b, out float t, out float x, out float z)) continue;
                bottom = Mathf.Min(bottom, b); top = Mathf.Max(top, t); minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); zc = z;
                n++;
            }
            if (n == 0) { bottom = Origin.y; top = Origin.y + 1.9f; minX = maxX = Origin.x; }
            float tan = Mathf.Tan(ShowcaseFov * 0.5f * Mathf.Deg2Rad);
            float span = Mathf.Max(1.0f, top - bottom);
            float k = Mathf.Max(0.1f, ShowcaseHeadV - ShowcaseFeetV);
            float dist = span / (k * 2f * tan);
            dist *= 1f - 0.06f * (animate ? FocusLevel : 0f); // empuje suave en la presentación y al confirmar
            float camY = bottom + (0.5f - ShowcaseFeetV) * 2f * dist * tan;
            float cx = (minX + maxX) * 0.5f;
            if (n <= 1) cx -= (ShowcaseCenterU - 0.5f) * 2f * dist * tan * _cam.aspect;
            float drift = animate ? Mathf.Sin(_showClock * 0.19f) * 0.07f : 0f;
            var wantCam = new Vector3(cx + drift, camY + (animate ? Mathf.Sin(_showClock * 0.27f) * 0.02f : 0f), zc - dist);
            var wantLook = new Vector3(cx + drift * 0.4f, camY, zc);
            _showWant = wantCam;
            if (!_showCamReady) { _showCam = wantCam; _showLook = wantLook; _showCamReady = true; }
            else
            {
                // Alejarse deprisa (que nunca se corte la cabeza ni los pies) y acercarse despacio (sin mareo).
                bool backOff = wantCam.z < _showCam.z - 0.002f;
                float a = 1f - Mathf.Exp(-(backOff ? 16f : 5f) * dt);
                _showCam = Vector3.Lerp(_showCam, wantCam, a);
                _showLook = Vector3.Lerp(_showLook, wantLook, a);
            }
            _cam.fieldOfView = ShowcaseFov;
            _cam.transform.position = _showCam;
            _cam.transform.LookAt(_showLook);
            // Luz principal siguiendo al centro del encuadre (cada luchador bien iluminado aunque cambie de sitio).
            if (_showKey != null) _showKey.transform.LookAt(new Vector3(cx, bottom + span * 0.62f, zc));
            if (_showRimL != null) _showRimL.intensity = 10f * (0.9f + 0.1f * Mathf.Sin(_showClock * 1.7f));
            if (_showRimR != null) _showRimR.intensity = 9f * (0.9f + 0.1f * Mathf.Sin(_showClock * 1.3f + 1f));
        }
    }
}
