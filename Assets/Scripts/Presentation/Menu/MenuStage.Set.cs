using System.Collections.Generic;
using FightManiacs.Runtime;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace FightManiacs.Presentation
{
    /// <summary>Coreografía de los luchadores del menú (pura): quién reacciona, cómo y cuándo.</summary>
    public static class MenuShowcase
    {
        /// <summary>Fracción del golpe en la que el rival empieza a reaccionar (antes del impacto, como un bloqueo leído).</summary>
        public const float ReactAt = 0.22f;
        /// <summary>Duración máxima de la reacción (s): los clips de bloqueo de Mixamo son largos.</summary>
        public const float MaxReaction = 0.9f;

        public enum Reaction { Block, Hit }

        /// <summary>Dos de cada tres golpes se bloquean; el tercero entra (reacción de golpe).</summary>
        public static Reaction ReactionFor(int cycle) => cycle % 3 == 2 ? Reaction.Hit : Reaction.Block;

        /// <summary>
        /// Golpes que no se enseñan en los escaparates: los dos clips de patada con el torso en bloque pendientes de rehacer
        /// (registro de personajes, C3 / J.1). Vuelven en cuanto se sustituyan.
        /// </summary>
        public static bool ShowcaseSafe(string clip)
        {
            string n = clip.ToLowerInvariant();
            return !(n.Contains("roundhouse") || n.Contains("mmakick"));
        }
    }

    /// <summary>
    /// Escenario de exhibición del menú principal y la galería (2026-11-15): suelo de acero con rejilla y aro carmesí, panel de
    /// fondo de carbono, columnas de luz, conos de foco sobre cada luchador y brasas que suben. Todo procedural y transparente en
    /// los bordes (la imagen se compone sobre el fondo de la interfaz sin recortes rectos). No se construye en el modo panorámico
    /// (selección, pausa, victoria), que tiene su propia composición.
    /// </summary>
    public sealed partial class MenuStage
    {
        /// <summary>Construir el escenario (antes de <see cref="Build"/>). Las pruebas pueden apagarlo.</summary>
        public bool Dressed = true;
        readonly List<Object> _setOwned = new List<Object>();
        GameObject _set;
        Material _ringMat, _pillarMat, _coneMat;
        ParticleSystem _embers;
        float _setClock;

        public GameObject SetRoot => _set;
        public ParticleSystem Embers => _embers;

        void BuildSet()
        {
            if (Wide && Casting && Dressed) { BuildCastingSet(); return; }
            if (Arena && Dressed) { BuildArena(); if (Showcase) SetupShowcase(); return; }
            if (Wide || !Dressed) return;
            _set = new GameObject("ShowroomSet");
            _set.transform.SetParent(transform, false);
            _set.transform.position = Origin;

            // Suelo: acero oscuro con rejilla fina que se desvanece hacia fuera.
            var floorTex = Tex("FloorTex", 256, (u, v) =>
            {
                float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
                float fade = Mathf.Clamp01((0.7f - r) / 0.35f); // a cero antes del borde de la imagen
                float gx = Mathf.Abs(Mathf.Repeat(u * 16f, 1f) - 0.5f), gy = Mathf.Abs(Mathf.Repeat(v * 16f, 1f) - 0.5f);
                float line = Mathf.Clamp01((Mathf.Max(gx, gy) - 0.46f) / 0.04f);
                float c = 0.07f + 0.05f * line + 0.04f * (1f - r);
                return new Color(c, c * 1.02f, c * 1.12f, fade * 0.92f);
            });
            Quad("Floor", floorTex, Color.white, false, new Vector3(0f, 0.002f, 0.2f), Quaternion.Euler(90f, 0f, 0f), new Vector3(5.2f, 5.2f, 1f));

            // Aro carmesí del suelo (aditivo) con un segundo aro fino.
            var ringTex = Tex("RingTex", 256, (u, v) =>
            {
                float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
                float a = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.035f, 2f)) + 0.45f * Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.012f, 2f));
                a += 0.25f * Mathf.Exp(-Mathf.Pow(r / 0.55f, 2f)); // charco de luz bajo los luchadores
                return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            });
            _ringMat = Quad("Ring", ringTex, new Color(1f, 0.12f, 0.06f, 0.9f), true, new Vector3(0f, 0.004f, 0.1f), Quaternion.Euler(90f, 0f, 0f), new Vector3(3.1f, 3.1f, 1f)).sharedMaterial;

            // Panel de fondo: fibra de carbono con un tajo diagonal carmesí; se apaga hacia los bordes.
            var backTex = Tex("BackTex", 256, (u, v) =>
            {
                float edge = Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.28f) * Mathf.Clamp01((1f - v) / 0.35f) * Mathf.Clamp01(v / 0.08f);
                bool weave = (Mathf.FloorToInt(u * 64f) + Mathf.FloorToInt(v * 64f)) % 2 == 0;
                float c = weave ? 0.10f : 0.072f;
                float slash = Mathf.Exp(-Mathf.Pow((v - (0.18f + u * 0.55f)) / 0.018f, 2f)) * Mathf.Clamp01((u - 0.12f) / 0.2f) * Mathf.Clamp01((0.92f - u) / 0.2f);
                return new Color(c + slash * 0.85f, c + slash * 0.05f, c * 1.15f + slash * 0.04f, edge * 0.95f);
            });
            Quad("BackPanel", backTex, Color.white, false, new Vector3(0f, 1.55f, 3.4f), Quaternion.identity, new Vector3(5.0f, 3.6f, 1f));

            // Columnas de luz verticales (aditivas), en los laterales para no tapar a los luchadores.
            var pillarTex = Tex("PillarTex", 64, (u, v) =>
            {
                float core = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.12f, 2f));
                return new Color(1f, 1f, 1f, core * Mathf.Clamp01(v / 0.15f) * Mathf.Clamp01((1f - v) / 0.4f));
            });
            foreach (float x in new[] { -1.9f, -1.55f, 1.55f, 1.9f })
            {
                var r = Quad("Pillar", pillarTex, new Color(1f, 0.10f, 0.06f, 0.75f), true, new Vector3(x, 1.5f, 3.1f), Quaternion.identity, new Vector3(0.2f, 3.4f, 1f));
                if (_pillarMat == null) _pillarMat = r.sharedMaterial; else r.sharedMaterial = _pillarMat;
            }

            // Conos de foco sobre cada luchador (luz cenital suave detrás de ellos).
            var coneTex = Tex("ConeTex", 128, (u, v) =>
            {
                float width = Mathf.Lerp(0.42f, 0.12f, v);
                float a = Mathf.Exp(-Mathf.Pow((u - 0.5f) / width, 2f)) * Mathf.Clamp01(v / 0.25f) * Mathf.Clamp01((1f - v) / 0.1f);
                return new Color(1f, 1f, 1f, a);
            });
            foreach (float x in new[] { -0.78f, 0.78f })
            {
                var r = Quad("Cone", coneTex, new Color(1f, 0.85f, 0.8f, 0.16f), true, new Vector3(x, 1.7f, 0.9f), Quaternion.identity, new Vector3(1.6f, 3.4f, 1f));
                if (_coneMat == null) _coneMat = r.sharedMaterial; else r.sharedMaterial = _coneMat;
            }

            BuildEmbers();
        }

        readonly Material[] _poolMat = new Material[2], _beamMat = new Material[2];

        /// <summary>
        /// Portada (2026-11-18): monta una arena igual que la de combate y la viste con el escenario real (<see cref="ArenaProfile"/>,
        /// la Arena Clandestina: pilones de luz roja, público, humo) mediante <see cref="StageDresser"/>. Cámara de héroe en plano
        /// medio, ligeramente contrapicada, con los dos luchadores juntos en el centro. La niebla global se apaga después (el resto
        /// del menú no la usa); la luz ambiente queda la del escenario.
        /// </summary>
        void BuildArena()
        {
            _set = new GameObject("ArenaSet");
            _set.transform.SetParent(transform, false);
            _set.transform.position = Origin;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Renderer Prim(PrimitiveType t, string name, Vector3 pos, Vector3 scale)
            {
                var go = GameObject.CreatePrimitive(t);
                go.name = name;
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(_set.transform, false);
                go.transform.position = Origin + pos;
                go.transform.localScale = scale;
                var r = go.GetComponent<Renderer>();
                var m = new Material(lit) { hideFlags = HideFlags.DontSave };
                _setOwned.Add(m);
                r.sharedMaterial = m;
                return r;
            }
            var ring = Prim(PrimitiveType.Cylinder, "Ring", new Vector3(0f, -0.03f, 0f), new Vector3(10.8f, 0.03f, 10.8f));
            var floor = Prim(PrimitiveType.Cylinder, "Floor", new Vector3(0f, -0.02f, 0f), new Vector3(10f, 0.03f, 10f));
            var dgo = new GameObject("ArenaDresser");
            dgo.transform.SetParent(_set.transform, false);
            var dresser = dgo.AddComponent<StageDresser>();
            dresser.Dress(ArenaProfile, floor, ring, null, _key, _cam, Origin);
            RenderSettings.fog = false;
            if (_cam != null)
            {
                _cam.farClipPlane = 140f;
                // Plano de presentación (2026-11-18): los dos luchadores grandes, de muslo a cabeza, como protagonistas.
                // Cámara baja que mira un poco hacia arriba (luchadores imponentes; se ven las gradas y la bandera detrás).
                _cam.fieldOfView = 31f;
                _cam.transform.position = Origin + new Vector3(0f, 1.1f, -2.85f);
                _cam.transform.LookAt(Origin + new Vector3(0f, 1.47f, 0.1f));
            }
            if (_rim != null) { _rim.intensity = 14f; _rim.range = 6f; _rim.transform.position = Origin + new Vector3(0f, 2.3f, 1.3f); }
            BuildHall();
        }

        /// <summary>
        /// Plató del «Corte final» (selección): suelo negro brillante con anillos finos que se apagan hacia fuera, un charco de luz
        /// del color del jugador bajo cada luchador, un haz cenital de foco sobre cada uno y polvo flotando en la luz. Fondo
        /// transparente: la interfaz pone detrás la tipografía gigante.
        /// </summary>
        void BuildCastingSet()
        {
            _set = new GameObject("CastingSet");
            _set.transform.SetParent(transform, false);
            _set.transform.position = Origin;

            var floorTex = Tex("CastFloor", 256, (u, v) =>
            {
                float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f;
                float r = Mathf.Sqrt(x * x * 0.35f + y * y);
                float fade = Mathf.Clamp01((0.95f - r) / 0.5f);
                float rings = Mathf.Clamp01((Mathf.Abs(Mathf.Repeat(r * 9f, 1f) - 0.5f) - 0.46f) / 0.04f);
                float c = 0.035f + 0.05f * rings * fade;
                return new Color(c, c, c * 1.15f, fade * 0.95f);
            });
            Quad("Floor", floorTex, Color.white, false, new Vector3(0f, 0.002f, 0.4f), Quaternion.Euler(90f, 0f, 0f), new Vector3(9f, 5f, 1f));

            var poolTex = Tex("CastPool", 128, (u, v) =>
            {
                float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
                float a = Mathf.Exp(-d * d * 3.2f) + 0.6f * Mathf.Exp(-Mathf.Pow((d - 0.72f) / 0.03f, 2f));
                return new Color(1f, 1f, 1f, Mathf.Clamp01(a) * Mathf.Clamp01((1f - d) / 0.1f));
            });
            var beamTex = Tex("CastBeam", 128, (u, v) =>
            {
                float width = Mathf.Lerp(0.46f, 0.1f, v);
                float a = Mathf.Exp(-Mathf.Pow((u - 0.5f) / width, 2f)) * Mathf.Clamp01(v / 0.3f) * Mathf.Clamp01((1f - v) / 0.08f);
                return new Color(1f, 1f, 1f, a);
            });
            for (int p = 0; p < 2; p++)
            {
                float x = (p == 0 ? -1f : 1f) * Separation;
                var col = p == 0 ? new Color(0.25f, 0.55f, 1f, 0.8f) : new Color(1f, 0.22f, 0.12f, 0.8f);
                _poolMat[p] = Quad("Pool" + p, poolTex, col, true, new Vector3(x, 0.006f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(2.2f, 2.2f, 1f)).sharedMaterial;
                _beamMat[p] = Quad("Beam" + p, beamTex, new Color(1f, 0.92f, 0.82f, 0.13f), true, new Vector3(x, 2.1f, 0.35f), Quaternion.identity, new Vector3(2.0f, 4.4f, 1f)).sharedMaterial;
            }
            BuildEmbers();
            // Polvo en la luz en vez de brasas: motas cálidas y lentas.
            var main = _embers.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.8f, 0.55f), new Color(1f, 0.75f, 0.55f, 0.35f));
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.1f);
            var shape = _embers.shape;
            shape.scale = new Vector3(5.5f, 2.5f, 0.1f);
        }

        /// <summary>Selección: el luchador fijado se ilumina más (charco y haz); el que aún se elige, a media luz.</summary>
        public void SetSpot(int slot, float level, float flash)
        {
            if (_poolMat[slot] == null) return;
            var c = slot == 0 ? new Color(0.25f, 0.55f, 1f) : new Color(1f, 0.22f, 0.12f);
            _poolMat[slot].SetColor("_BaseColor", new Color(c.r, c.g, c.b, Mathf.Clamp01(0.45f + 0.45f * level + flash)));
            _beamMat[slot].SetColor("_BaseColor", new Color(1f, 0.92f, 0.82f, Mathf.Clamp01(0.08f + 0.1f * level + 0.25f * flash)));
        }

        void BuildEmbers()
        {
            var go = new GameObject("Embers", typeof(ParticleSystem));
            go.transform.SetParent(_set.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0.8f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // emite hacia arriba
            _embers = go.GetComponent<ParticleSystem>();
            _embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _embers.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.35f, 0.12f, 0.9f), new Color(1f, 0.12f, 0.05f, 0.7f));
            main.maxParticles = 120;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var em = _embers.emission;
            em.rateOverTime = 16f;
            var shape = _embers.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4.2f, 2.2f, 0.1f);
            var vel = _embers.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var col = _embers.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.55f, 0.2f), 0f), new GradientColorKey(new Color(1f, 0.1f, 0.05f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var dot = Tex("EmberDot", 32, (u, v) =>
            {
                float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
                return new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d));
            });
            var mat = Additive(FeedbackEffects.MakeMaterial(dot, Color.white));
            _setOwned.Add(mat);
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            if (HudPreferences.Motion != HudMotionLevel.Off) _embers.Play();
        }

        /// <summary>Pulso suave del aro, parpadeo leve de las columnas y brasas según la preferencia de movimiento.</summary>
        void TickSet(float dt, bool animate)
        {
            if (_set == null) return;
            _setClock += animate ? dt : 0f;
            if (_ringMat != null) _ringMat.SetColor("_BaseColor", new Color(1f, 0.12f, 0.06f, 0.55f + 0.15f * Mathf.Sin(_setClock * 1.7f)));
            if (_pillarMat != null) _pillarMat.SetColor("_BaseColor", new Color(1f, 0.10f, 0.06f, 0.6f + 0.12f * Mathf.Sin(_setClock * 0.9f) + 0.05f * Mathf.Sin(_setClock * 7.3f)));
            if (_embers != null)
            {
                if (animate && !_embers.isPlaying) _embers.Play();
                else if (!animate && _embers.isPlaying) _embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        Renderer Quad(string name, Texture2D tex, Color tint, bool additive, Vector3 localPos, Quaternion rot, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(_set.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var m = FeedbackEffects.MakeMaterial(tex, tint);
            if (additive) Additive(m);
            m.hideFlags = HideFlags.DontSave;
            _setOwned.Add(m);
            r.sharedMaterial = m;
            return r;
        }

        static Material Additive(Material m)
        {
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            return m;
        }

        Texture2D Tex(string name, int size, System.Func<float, float, Color> f)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
            t.SetPixels(px);
            t.Apply(true, true);
            _setOwned.Add(t);
            return t;
        }

        void DisposeSet()
        {
            foreach (var o in _setOwned) if (o != null) Destroy(o);
            _setOwned.Clear();
        }

        // ---------- Reacciones del rival ----------

        readonly float[] _reactIn = { -1f, -1f };
        readonly MenuShowcase.Reaction[] _reactKind = new MenuShowcase.Reaction[2];
        int _showCycle;

        /// <summary>Solo pruebas y capturas: última reacción lanzada por hueco (o null).</summary>
        public string LastReactionClip(int slot) => _lastReaction[slot];
        readonly string[] _lastReaction = new string[2];

        /// <summary>Tras un golpe de demostración del hueco <paramref name="attacker"/>, el otro reacciona (bloquea o encaja).</summary>
        void ScheduleReaction(int attacker)
        {
            if (_single) return;
            int d = 1 - attacker;
            var s = _slots[attacker];
            if (_slots[d].Fighter < 0 || !_slots[d].Root.activeSelf) return;
            _reactIn[d] = s.MoveLen * MenuShowcase.ReactAt;
            _reactKind[d] = MenuShowcase.ReactionFor(_showCycle++);
        }

        void TickReactions(float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                if (_reactIn[i] < 0f) continue;
                _reactIn[i] -= dt;
                if (_reactIn[i] > 0f) continue;
                _reactIn[i] = -1f;
                PlayReaction(i, _reactKind[i]);
            }
        }

        bool PlayReaction(int slot, MenuShowcase.Reaction kind)
        {
            var s = _slots[slot];
            if (!s.HasGraph || s.Moving || s.Fighter < 0) return false;
            var def = _roster.Get(s.Fighter);
            if (def == null || def.clipSet == null) return false;
            var set = def.clipSet;
            var clip = kind == MenuShowcase.Reaction.Hit ? (set.hitHead != null ? set.hitHead : set.hitReaction) : set.block;
            if (clip == null) clip = set.block != null ? set.block : set.hitReaction;
            if (clip == null) return false;
            s.MoveSpeed = 1f;
            s.MoveLen = Mathf.Min(clip.length, MenuShowcase.MaxReaction);
            s.Graph.DestroyPlayable(s.Move);
            s.Move = UnityEngine.Animations.AnimationClipPlayable.Create(s.Graph, clip);
            s.Move.SetApplyFootIK(false);
            s.Mixer.DisconnectInput(1);
            s.Mixer.ConnectInput(1, s.Move, 0, 0f);
            s.MoveT = 0f;
            s.Moving = true;
            _lastReaction[slot] = clip.name;
            return true;
        }
    }
}
