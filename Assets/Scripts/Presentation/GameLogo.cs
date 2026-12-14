using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Logo oficial del juego (imagen del usuario, fondo transparente) en <c>Resources/Menu/GameLogo</c>. Null si falta.</summary>
    public static class GameLogo
    {
        static Sprite _sprite;
        static bool _tried;

        public static Sprite Sprite
        {
            get
            {
                if (_sprite == null && !_tried) { _tried = true; _sprite = Resources.Load<Sprite>("Menu/GameLogo"); }
                return _sprite;
            }
        }
    }
}
