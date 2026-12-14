using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Retratos de la pantalla VS tomados del 3D de la selección: al confirmar los luchadores se fotografía a cada uno con su guardia
    /// provocadora (fondo transparente) y la pantalla VS los usa si el luchador no tiene imagen propia. Solo valen para la carga que
    /// sigue (caducan a los <see cref="ValidSeconds"/> s) para no colarse en otras partidas.
    /// </summary>
    public static class VsSnapshots
    {
        public const float ValidSeconds = 20f;

        static readonly Sprite[] _shots = new Sprite[2];
        static readonly string[] _ids = new string[2];
        static readonly float[] _at = { -999f, -999f };

        public static void Set(int player, string fighterId, Texture2D texture)
        {
            if (player < 0 || player > 1 || texture == null) return;
            Release(player);
            _shots[player] = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            _shots[player].name = "VsShot" + player;
            _ids[player] = fighterId;
            _at[player] = Time.realtimeSinceStartup;
        }

        /// <summary>Retrato tomado para ese jugador y luchador, o null si no hay o ya caducó.</summary>
        public static Sprite For(int player, string fighterId)
        {
            if (player < 0 || player > 1 || _shots[player] == null) return null;
            if (_ids[player] != fighterId || Time.realtimeSinceStartup - _at[player] > ValidSeconds) return null;
            return _shots[player];
        }

        public static void Clear() { Release(0); Release(1); }

        static void Release(int p)
        {
            if (_shots[p] == null) return;
            var tex = _shots[p].texture;
            Object.Destroy(_shots[p]);
            if (tex != null) Object.Destroy(tex);
            _shots[p] = null;
            _ids[p] = null;
            _at[p] = -999f;
        }
    }
}
