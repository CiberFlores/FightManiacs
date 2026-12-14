using System.Collections.Generic;
using FightManiacs.Runtime;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Una apariencia de un luchador: su modelo propio (o uno especial) con un acabado de color.</summary>
    public sealed class Appearance
    {
        public string Id;
        public string Name;
        public string Description;
        /// <summary>Modelo especial (null: el del propio luchador).</summary>
        public GameObject Model;
        public Sprite Portrait;
        public Color Tint = Color.white;
        public float TintStrength;
        public Color Emission = Color.black;
        public bool Special;
        public bool GhostOnly;

        public bool IsBase => Id == Wardrobe.BaseId;
    }

    /// <summary>
    /// Armario de apariencias: el aspecto original de cada luchador más acabados desbloqueables (Sombra, Sangre, Oro) y
    /// apariencias especiales que puede vestir cualquiera (Lucha Libre). Se desbloquean en el modo Fantasma y se equipan en
    /// la Galería; la apariencia equipada es la que se ve en la selección, el combate y los menús. Se guarda en PlayerPrefs.
    /// </summary>
    public static class Wardrobe
    {
        public const string BaseId = "base";
        public const string GhostId = "fantasma";
        const string P = "fm.wardrobe.";

        static readonly Appearance[] Finishes =
        {
            new Appearance { Id = BaseId, Name = "ORIGINAL", Description = "Su equipo de siempre." },
            new Appearance { Id = "sombra", Name = "SOMBRA", Description = "Teñido de noche, con un brillo violeta que no es de este mundo.",
                Tint = new Color(0.34f, 0.30f, 0.52f), TintStrength = 0.72f, Emission = new Color(0.16f, 0.05f, 0.32f) },
            new Appearance { Id = "sangre", Name = "SANGRE", Description = "Bañado en rojo después de mil combates.",
                Tint = new Color(0.95f, 0.16f, 0.12f), TintStrength = 0.6f, Emission = new Color(0.32f, 0.01f, 0.01f) },
            new Appearance { Id = "oro", Name = "ORO", Description = "Solo para campeones: brillo dorado de pies a cabeza.",
                Tint = new Color(1f, 0.78f, 0.32f), TintStrength = 0.62f, Emission = new Color(0.22f, 0.13f, 0.02f) },
        };

        /// <summary>Aspecto de los rivales del modo Fantasma (no se puede equipar).</summary>
        public static readonly Appearance Ghost = new Appearance
        {
            Id = GhostId, Name = "FANTASMA", Description = "Un eco del luchador: frío, azul y sin piedad.", GhostOnly = true,
            Tint = new Color(0.45f, 0.85f, 1f), TintStrength = 0.8f, Emission = new Color(0.05f, 0.35f, 0.55f),
        };

        static List<Appearance> _specials;

        /// <summary>Apariencias especiales (modelos propios que puede vestir cualquier luchador), desde Resources/Skins.</summary>
        public static List<Appearance> Specials
        {
            get
            {
                if (_specials != null) return _specials;
                _specials = new List<Appearance>();
                var lib = Resources.Load<AppearanceLibraryAsset>("Skins/AppearanceLibrary");
                if (lib != null)
                    foreach (var e in lib.entries)
                        if (e != null && e.model != null)
                            _specials.Add(new Appearance { Id = e.id, Name = e.displayName.ToUpperInvariant(), Description = e.description, Model = e.model, Portrait = e.portrait, Special = true });
                return _specials;
            }
        }

        /// <summary>Todas las apariencias que puede vestir un luchador, en orden.</summary>
        public static List<Appearance> For(FighterDefinitionAsset def)
        {
            var list = new List<Appearance>(Finishes);
            if (def == null || def.model == null) list.RemoveRange(1, list.Count - 1); // con el maniquí no hay acabados
            list.AddRange(Specials);
            return list;
        }

        public static Appearance Find(FighterDefinitionAsset def, string id)
        {
            foreach (var a in For(def)) if (a.Id == id) return a;
            return Finishes[0];
        }

        static string Key(FighterDefinitionAsset def, Appearance a) => a.Special ? "*:" + a.Id : (def != null ? def.Id : "?") + ":" + a.Id;

        static HashSet<string> _unlocked;
        static readonly Dictionary<string, string> _equipped = new Dictionary<string, string>();
        public static bool Persist = true;

        static HashSet<string> Unlocked
        {
            get
            {
                if (_unlocked != null) return _unlocked;
                _unlocked = new HashSet<string>();
                if (Persist)
                    foreach (var k in PlayerPrefs.GetString(P + "unlocked", "").Split('|'))
                        if (k.Length > 0 && !RetiredFighters.OwnsKey(k)) _unlocked.Add(k);
                if (Persist && RetiredFighters.Migrate()) { PlayerPrefs.SetString(P + "unlocked", string.Join("|", _unlocked)); PlayerPrefs.Save(); }
                return _unlocked;
            }
        }

        public static bool IsUnlocked(FighterDefinitionAsset def, Appearance a) => a.IsBase || Unlocked.Contains(Key(def, a));

        /// <summary>Desbloquea una apariencia (clave «luchador:acabado» o «*:especial»). Devuelve false si ya lo estaba.</summary>
        public static bool Unlock(string key)
        {
            if (!Unlocked.Add(key)) return false;
            if (Persist) { PlayerPrefs.SetString(P + "unlocked", string.Join("|", _unlocked)); PlayerPrefs.Save(); }
            Changed?.Invoke();
            return true;
        }

        public static string EquippedId(FighterDefinitionAsset def)
        {
            if (def == null) return BaseId;
            if (!_equipped.TryGetValue(def.Id, out var id))
            {
                id = Persist ? PlayerPrefs.GetString(P + "eq." + def.Id, BaseId) : BaseId;
                _equipped[def.Id] = id;
            }
            return id;
        }

        /// <summary>Apariencia equipada (si ya no existe o está bloqueada, la original).</summary>
        public static Appearance Equipped(FighterDefinitionAsset def)
        {
            var a = Find(def, EquippedId(def));
            return IsUnlocked(def, a) ? a : Finishes[0];
        }

        public static bool Equip(FighterDefinitionAsset def, Appearance a)
        {
            if (def == null || a == null || a.GhostOnly || !IsUnlocked(def, a)) return false;
            _equipped[def.Id] = a.Id;
            if (Persist) { PlayerPrefs.SetString(P + "eq." + def.Id, a.Id); PlayerPrefs.Save(); }
            Changed?.Invoke();
            return true;
        }

        public static event System.Action Changed;

        /// <summary>Modelo que se ve con esa apariencia (el especial, o el del luchador).</summary>
        public static GameObject ModelFor(FighterDefinitionAsset def, Appearance a) => a != null && a.Model != null ? a.Model : def != null ? def.model : null;

        public static Sprite PortraitFor(FighterDefinitionAsset def, Appearance a) => a != null && a.Portrait != null ? a.Portrait : def != null ? def.SelectionSprite : null;

        /// <summary>Color base con el que se dibuja una apariencia (blanco = su textura tal cual).</summary>
        public static Color BaseColor(Appearance a) => a == null ? Color.white : Color.Lerp(Color.white, a.Tint, a.TintStrength);

        /// <summary>Aplica el acabado (color y brillo propio) a los materiales de un modelo instanciado en tiempo de ejecución.</summary>
        public static void ApplyFinish(GameObject instance, Appearance a)
        {
            if (instance == null) return;
            var col = BaseColor(a);
            var em = a != null ? a.Emission : Color.black;
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.materials) // instancias propias del modelo creado en tiempo de ejecución
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                    if (m.HasProperty("_EmissionColor"))
                    {
                        bool on = em.maxColorComponent > 0.001f;
                        if (on) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", em);
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    }
                }
            }
        }

        /// <summary>Solo pruebas: armario vacío en memoria.</summary>
        public static void ResetForTests()
        {
            Persist = false;
            _unlocked = new HashSet<string>();
            _equipped.Clear();
            _specials = null;
        }

        /// <summary>Pruebas y capturas: vuelve a leer el armario guardado.</summary>
        public static void ReloadForTests() { Persist = true; _unlocked = null; _equipped.Clear(); _specials = null; Changed?.Invoke(); }

        public static string KeyOf(FighterDefinitionAsset def, Appearance a) => Key(def, a);
    }
}
