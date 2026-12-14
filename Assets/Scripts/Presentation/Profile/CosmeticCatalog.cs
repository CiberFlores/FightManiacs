using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    public enum CosmeticKind : int { AvatarFrame = 0, CombatFrame = 1, Plate = 2, CardBackground = 3, Badge = 4, IntroEffect = 5 }

    /// <summary>Qué hay que conseguir jugando para desbloquear un elemento. Nunca dinero real.</summary>
    public enum UnlockRule : int { Free = 0, Fights, Wins, Kos, BestStreak, Level, ArcadeClears, GhostsDefeated, FightersUsed, Reward }

    /// <summary>Un elemento cosmético. Solo aspecto: ninguno cambia nada del combate.</summary>
    public sealed class CosmeticItem
    {
        public readonly string Id, Name;
        public readonly CosmeticKind Kind;
        public readonly Color Main, Accent;
        public readonly UnlockRule Rule;
        public readonly int Goal;
        /// <summary>Variante de dibujo (0 liso, 1 doble filete, 2 con remaches, 3 con resplandor).</summary>
        public readonly int Style;

        public CosmeticItem(string id, CosmeticKind kind, string name, Color main, Color accent, int style, UnlockRule rule = UnlockRule.Free, int goal = 0)
        { Id = id; Kind = kind; Name = name; Main = main; Accent = accent; Style = style; Rule = rule; Goal = goal; }

        /// <summary>Texto del requisito («Gana 10 combates»); vacío si es gratis.</summary>
        public string Requirement
        {
            get
            {
                switch (Rule)
                {
                    case UnlockRule.Fights: return "Juega " + Goal + (Goal == 1 ? " combate" : " combates");
                    case UnlockRule.Wins: return "Gana " + Goal + (Goal == 1 ? " combate" : " combates");
                    case UnlockRule.Kos: return "Consigue " + Goal + " KO";
                    case UnlockRule.BestStreak: return "Encadena " + Goal + " victorias seguidas";
                    case UnlockRule.Level: return "Alcanza el nivel " + Goal;
                    case UnlockRule.ArcadeClears: return Goal <= 1 ? "Completa el modo Arcade" : "Completa el modo Arcade " + Goal + " veces";
                    case UnlockRule.GhostsDefeated: return Goal <= 1 ? "Vence a un fantasma" : "Vence a " + Goal + " fantasmas";
                    case UnlockRule.FightersUsed: return "Juega con " + Goal + " luchadores distintos";
                    case UnlockRule.Reward: return "Recompensa del modo Fantasma";
                    default: return "";
                }
            }
        }
    }

    /// <summary>
    /// Catálogo de personalización del perfil (2026-12-04). Los ids son estables: se guardan en el perfil. Para añadir un
    /// elemento basta una línea aquí; para retirarlo, quitarla (un id guardado que ya no existe vuelve al primero de su tipo).
    /// </summary>
    public static class CosmeticCatalog
    {
        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
        static readonly Color Red = C(0.90f, 0.15f, 0.10f), Steel = C(0.80f, 0.82f, 0.88f), Gold = C(1f, 0.80f, 0.25f), Neon = C(0.25f, 0.70f, 1f),
            Crimson = C(0.72f, 0.05f, 0.10f), Ghost = C(0.55f, 0.85f, 1f), Graphite = C(0.16f, 0.16f, 0.19f), Dark = C(0.07f, 0.05f, 0.07f),
            Ember = C(1f, 0.45f, 0.12f), White = C(1f, 1f, 1f), Purple = C(0.65f, 0.30f, 0.95f);

        public static readonly CosmeticItem[] All =
        {
            // Marcos de avatar (los cuatro primeros son los del editor de perfil clásico, en su orden).
            new CosmeticItem("marco.sangre", CosmeticKind.AvatarFrame, "Sangre", Red, Ember, 0),
            new CosmeticItem("marco.acero", CosmeticKind.AvatarFrame, "Acero", Steel, White, 0),
            new CosmeticItem("marco.oro", CosmeticKind.AvatarFrame, "Oro", Gold, White, 0),
            new CosmeticItem("marco.neon", CosmeticKind.AvatarFrame, "Neón azul", Neon, White, 0),
            new CosmeticItem("marco.fantasma", CosmeticKind.AvatarFrame, "Espectro", Ghost, White, 3, UnlockRule.GhostsDefeated, 3),
            new CosmeticItem("marco.campeon", CosmeticKind.AvatarFrame, "Campeón", Gold, Red, 1, UnlockRule.ArcadeClears, 1),
            new CosmeticItem("marco.leyenda", CosmeticKind.AvatarFrame, "Leyenda", Purple, Gold, 3, UnlockRule.Level, 20),

            // Marcos de combate (rodean el icono del luchador en el HUD).
            new CosmeticItem("combate.clasico", CosmeticKind.CombatFrame, "Clásico", Graphite, Steel, 0),
            new CosmeticItem("combate.acero", CosmeticKind.CombatFrame, "Acero", Steel, White, 2, UnlockRule.Fights, 10),
            new CosmeticItem("combate.carmesi", CosmeticKind.CombatFrame, "Carmesí", Crimson, Ember, 1, UnlockRule.Wins, 10),
            new CosmeticItem("combate.fantasma", CosmeticKind.CombatFrame, "Fantasma", Ghost, White, 3, UnlockRule.GhostsDefeated, 5),
            new CosmeticItem("combate.dorado", CosmeticKind.CombatFrame, "Dorado", Gold, White, 1, UnlockRule.Level, 10),
            new CosmeticItem("combate.legendario", CosmeticKind.CombatFrame, "Legendario", Purple, Gold, 3, UnlockRule.BestStreak, 10),

            // Placas del jugador (banda bajo el nombre).
            new CosmeticItem("placa.clasica", CosmeticKind.Plate, "Clásica", Dark, Red, 0),
            new CosmeticItem("placa.acero", CosmeticKind.Plate, "Acero", Graphite, Steel, 2, UnlockRule.Wins, 5),
            new CosmeticItem("placa.sangre", CosmeticKind.Plate, "Sangre", Crimson, Ember, 1, UnlockRule.Kos, 25),
            new CosmeticItem("placa.oro", CosmeticKind.Plate, "Oro", C(0.25f, 0.18f, 0.05f), Gold, 1, UnlockRule.ArcadeClears, 1),

            // Fondos de la tarjeta.
            new CosmeticItem("fondo.grafito", CosmeticKind.CardBackground, "Grafito", Dark, Red, 0),
            new CosmeticItem("fondo.carmesi", CosmeticKind.CardBackground, "Carmesí", C(0.22f, 0.03f, 0.05f), Ember, 0, UnlockRule.Level, 5),
            new CosmeticItem("fondo.acero", CosmeticKind.CardBackground, "Acero", C(0.14f, 0.15f, 0.18f), Steel, 2, UnlockRule.Fights, 20),
            new CosmeticItem("fondo.ring", CosmeticKind.CardBackground, "Ring", C(0.10f, 0.08f, 0.03f), Gold, 1, UnlockRule.Wins, 50),

            // Insignias (hasta tres a la vez).
            new CosmeticItem("insignia.primera", CosmeticKind.Badge, "Primera sangre", Red, White, 0, UnlockRule.Wins, 1),
            new CosmeticItem("insignia.racha", CosmeticKind.Badge, "En racha", Ember, White, 0, UnlockRule.BestStreak, 5),
            new CosmeticItem("insignia.ko", CosmeticKind.Badge, "Noqueador", Crimson, Gold, 0, UnlockRule.Kos, 50),
            new CosmeticItem("insignia.arcade", CosmeticKind.Badge, "Rey del Arcade", Gold, White, 0, UnlockRule.ArcadeClears, 1),
            new CosmeticItem("insignia.fantasma", CosmeticKind.Badge, "Cazafantasmas", Ghost, White, 0, UnlockRule.GhostsDefeated, 1),
            new CosmeticItem("insignia.veterano", CosmeticKind.Badge, "Veterano", Steel, White, 0, UnlockRule.Fights, 100),
            new CosmeticItem("insignia.plantel", CosmeticKind.Badge, "Todo el plantel", Purple, White, 0, UnlockRule.FightersUsed, 11),

            // Efectos de presentación de la tarjeta.
            new CosmeticItem("efecto.ninguno", CosmeticKind.IntroEffect, "Ninguno", Graphite, Steel, 0),
            new CosmeticItem("efecto.barrido", CosmeticKind.IntroEffect, "Barrido de luz", White, Steel, 1, UnlockRule.Wins, 10),
            new CosmeticItem("efecto.brasas", CosmeticKind.IntroEffect, "Pulso de brasa", Ember, Red, 2, UnlockRule.Level, 8),
            new CosmeticItem("efecto.espectro", CosmeticKind.IntroEffect, "Latido espectral", Ghost, White, 3, UnlockRule.GhostsDefeated, 5),
        };

        static Dictionary<string, CosmeticItem> _byId;
        static readonly Dictionary<CosmeticKind, List<CosmeticItem>> _byKind = new Dictionary<CosmeticKind, List<CosmeticItem>>();

        public static CosmeticItem Find(string id)
        {
            if (_byId == null) { _byId = new Dictionary<string, CosmeticItem>(); foreach (var i in All) _byId[i.Id] = i; }
            return id != null && _byId.TryGetValue(id, out var item) ? item : null;
        }

        public static IReadOnlyList<CosmeticItem> Of(CosmeticKind kind)
        {
            if (!_byKind.TryGetValue(kind, out var list))
            {
                list = new List<CosmeticItem>();
                foreach (var i in All) if (i.Kind == kind) list.Add(i);
                _byKind[kind] = list;
            }
            return list;
        }

        /// <summary>El elemento por defecto de un tipo: el primero, siempre gratis.</summary>
        public static CosmeticItem Default(CosmeticKind kind) => Of(kind)[0];

        public static string KindName(CosmeticKind kind)
        {
            switch (kind)
            {
                case CosmeticKind.AvatarFrame: return "Marco de avatar";
                case CosmeticKind.CombatFrame: return "Marco de combate";
                case CosmeticKind.Plate: return "Placa de jugador";
                case CosmeticKind.CardBackground: return "Fondo de tarjeta";
                case CosmeticKind.Badge: return "Insignias";
                default: return "Efecto de presentación";
            }
        }
    }
}
