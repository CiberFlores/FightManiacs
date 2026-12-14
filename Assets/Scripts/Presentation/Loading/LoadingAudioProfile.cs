using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Clips opcionales de la pantalla VS (no hay recursos de audio todavía: M14). Sin perfil o sin clip, el evento se emite pero no suena nada.</summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Loading Audio Profile", fileName = "LoadingAudio")]
    public sealed class LoadingAudioProfile : ScriptableObject
    {
        public AudioClip portraitsIn, vsHit, light, toArena, ready;
        [Range(0f, 1f)] public float volume = 1f;

        public AudioClip Clip(LoadingCue cue)
        {
            switch (cue)
            {
                case LoadingCue.PortraitsIn: return portraitsIn;
                case LoadingCue.VsHit: return vsHit;
                case LoadingCue.Light: return light;
                case LoadingCue.ToArena: return toArena;
                default: return ready;
            }
        }
    }

}
