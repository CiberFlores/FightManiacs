using FightManiacs.Runtime;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Marcos de combate (2026-12-04): el marco que rodea el icono del luchador en el HUD. Es un elemento del perfil, separado
    /// del avatar y del icono del luchador: el icono nunca lleva el marco pintado, así que se puede cambiar sin rehacer imágenes.
    /// Solo aspecto: no toca nada de la simulación.
    /// </summary>
    public static class CombatFrames
    {
        /// <summary>Icono de combate de un luchador (o su retrato general si no tiene); con su transparencia, sin marco.</summary>
        public static Sprite IconOf(FighterDefinitionAsset def) => def != null ? def.HudSprite : null;

        /// <summary>
        /// Marco de cada lado al empezar el combate: el jugador 1 usa el de su perfil; el jugador 2 humano (Versus local), el
        /// marco de invitado elegido en el perfil; la CPU y el muñeco, siempre el clásico.
        /// </summary>
        public static CosmeticItem For(int player, bool human)
        {
            if (!human) return CosmeticCatalog.Default(CosmeticKind.CombatFrame);
            return player == 0 ? PlayerProfile.Equipped(CosmeticKind.CombatFrame) : PlayerProfile.GuestCombatFrame;
        }

        /// <summary>Tinte que se multiplica sobre la pieza metálica del marco del HUD (el clásico la deja como es).</summary>
        public static Color Tint(CosmeticItem item)
        {
            if (item == null || item == CosmeticCatalog.Default(CosmeticKind.CombatFrame)) return Color.white;
            // El arte del marco es grafito oscuro: se aclara hacia el color para que el tinte se vea sin quemar los brillos.
            var c = item.Main;
            float k = 1f / Mathf.Max(0.35f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
            return new Color(Mathf.Min(1f, c.r * k), Mathf.Min(1f, c.g * k), Mathf.Min(1f, c.b * k), 1f);
        }

        /// <summary>Intensidad del resplandor del marco (0 = ninguno).</summary>
        public static float Glow(CosmeticItem item) => item != null && item.Style == 3 ? 0.55f : item != null && item.Style == 1 ? 0.25f : 0f;
    }
}
