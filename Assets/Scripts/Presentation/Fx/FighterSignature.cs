using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Dibujo del aura en el shader <c>FightManiacs/FighterAura</c> (propiedad <c>_Style</c>).</summary>
    public enum AuraStyle
    {
        Flames = 0,    // llamas que suben
        Lightning = 1, // grietas eléctricas que parpadean
        Water = 2,     // ondas que fluyen
        Wind = 3,      // espiral que gira alrededor del cuerpo
        Magma = 4,     // vetas de roca fundida, lentas
        Sparks = 5,    // chispas que suben
        Serpent = 6,   // humo que se enrosca
        Petals = 7,    // manchas suaves que caen
        Cage = 8,      // rejilla de neón (jaula)
        Twin = 9,      // dos artes: llamas en un lado y vetas en el otro
    }

    /// <summary>
    /// Identidad visual de un luchador fuera de la simulación: aura (dibujo y colores), golpe de entrada, frase y título.
    /// Todo original de Fight Maniacs. Solo presentación: no afecta al combate.
    /// </summary>
    public readonly struct FighterSignature
    {
        public readonly AuraStyle Style;
        public readonly Color Aura, Aura2;
        /// <summary>Ranura del golpe que hace en la entrada (5–7 especiales, 1–4 normales); 0 = rugido.</summary>
        public readonly int EntranceSlot;
        public readonly string Taunt;

        public FighterSignature(AuraStyle style, Color aura, Color aura2, int entranceSlot, string taunt)
        {
            Style = style; Aura = aura; Aura2 = aura2; EntranceSlot = entranceSlot; Taunt = taunt;
        }
    }

    public static class FighterSignatures
    {
        /// <summary>Por id del luchador (nombre en minúsculas).</summary>
        public static readonly IReadOnlyDictionary<string, FighterSignature> Table = new Dictionary<string, FighterSignature>
        {
            { "kaito",  new FighterSignature(AuraStyle.Lightning, new Color(0.45f, 0.75f, 1f), new Color(1f, 1f, 1f),       6, "Un golpe, un punto.") },
            { "brutus", new FighterSignature(AuraStyle.Magma,     new Color(1f, 0.22f, 0.05f), new Color(1f, 0.6f, 0.1f),   0, "Te voy a doblar.") },
            { "mira",   new FighterSignature(AuraStyle.Wind,      new Color(0.75f, 0.45f, 1f), new Color(0.4f, 1f, 0.7f),   5, "Baila conmigo.") },
            { "dagan",  new FighterSignature(AuraStyle.Twin,      new Color(1f, 0.15f, 0.2f),  new Color(0.25f, 0.6f, 1f),  5, "De pie o en el suelo, gano yo.") },
            { "leng",   new FighterSignature(AuraStyle.Water,     new Color(0.2f, 0.95f, 0.85f), new Color(0.7f, 1f, 1f),   5, "La línea central es mía.") },
            { "rocco",  new FighterSignature(AuraStyle.Sparks,    new Color(1f, 0.85f, 0.35f), new Color(1f, 0.5f, 0.1f),   5, "Doce asaltos o uno: elige.") },
            { "tavo",   new FighterSignature(AuraStyle.Serpent,   new Color(0.35f, 0.9f, 0.4f), new Color(0.15f, 0.5f, 0.2f), 6, "Al suelo y se acabó.") },
            { "nadia",  new FighterSignature(AuraStyle.Cage,      new Color(0.5f, 1f, 1f),     new Color(1f, 0.3f, 0.6f),   5, "Puños, patadas, suelo. Todo vale.") },
            { "hana",   new FighterSignature(AuraStyle.Petals,    new Color(1f, 0.55f, 0.8f),  new Color(0.5f, 0.75f, 1f),  5, "No verás venir la patada.") },
            { "alison", new FighterSignature(AuraStyle.Flames,    new Color(1f, 0.25f, 0.2f),  new Color(1f, 0.85f, 0.4f),  5, "Puño, puño, patada.") },
            { "joel",   new FighterSignature(AuraStyle.Twin,      new Color(1f, 0.6f, 0.1f),   new Color(0.9f, 0.15f, 0.15f), 5, "Ocho armas.") },
            { "angel",  new FighterSignature(AuraStyle.Cage,      new Color(0.85f, 0.2f, 0.2f), new Color(0.8f, 0.8f, 0.85f), 5, "De pie o en el suelo.") },
        };

        /// <summary>Firma del luchador; uno sin entrada en la tabla usa llamas de su color principal.</summary>
        public static FighterSignature For(FighterDefinitionAsset def)
        {
            if (def != null && Table.TryGetValue(def.Id, out var s)) return s;
            var c = def != null ? def.primaryColor : new Color(1f, 0.5f, 0.15f);
            return new FighterSignature(AuraStyle.Flames, c, Color.Lerp(c, Color.white, 0.5f), 5, "");
        }

        /// <summary>«ZERO · KICKBOXING».</summary>
        public static string Title(FighterDefinitionAsset def)
        {
            if (def == null) return "";
            string art = string.IsNullOrEmpty(def.martialArts) ? def.styleName : def.martialArts;
            return (def.ShownName + " · " + art).ToUpperInvariant();
        }
    }

    /// <summary>
    /// «Tocado»: tras un combo de <see cref="MinComboHits"/> golpes o más (o si en el combo se le quebró una zona), el luchador queda
    /// tambaleándose al volver al neutral durante <see cref="Seconds"/> o hasta que actúe. Solo presentación (lógica pura, sin Unity).
    /// </summary>
    public sealed class DazeTracker
    {
        public const int MinComboHits = 3;
        public const float Seconds = 1.6f;

        int _hits;
        bool _broken;
        float _left;

        public bool Active => _left > 0f;
        public int Count { get; private set; }
        /// <summary>0..1, con subida y bajada suaves.</summary>
        public float Amount => _left <= 0f ? 0f : Mathf.Clamp01(_left / 0.35f) * Mathf.Clamp01((Seconds - _left) / 0.15f + 0.25f);

        public void OnHit(in HitEvent e)
        {
            if (e.Ko) { Reset(); return; }
            if (e.Result != HitResult.Hit) return;
            _left = 0f; // un golpe nuevo corta el tambaleo anterior
            if (e.ComboHits > _hits) _hits = e.ComboHits;
            if (e.ZoneBroken) _broken = true;
        }

        public void Tick(FighterStateId state, float dt)
        {
            bool neutral = Locomotion.CanLocomote(state);
            if (_left > 0f)
            {
                _left = neutral ? Mathf.Max(0f, _left - dt) : 0f; // actuar (atacar, bloquear…) lo corta
                return;
            }
            if (!neutral) return; // el combo sigue (golpeado, en el aire, en el suelo…)
            if (_hits >= MinComboHits || _broken) { _left = Seconds; Count++; }
            _hits = 0;
            _broken = false;
        }

        public void Reset() { _hits = 0; _broken = false; _left = 0f; }
    }
}
