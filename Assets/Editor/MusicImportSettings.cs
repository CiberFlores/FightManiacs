using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Ajustes de importación de la música de combate (<c>Assets/Resources/Music</c>, 2026-11-22): Vorbis comprimido en memoria
    /// (unos 3 MB por pista en lugar de ~25 MB descomprimida), carga en segundo plano y sin precargar; estéreo.
    /// </summary>
    public sealed class MusicImportSettings : AssetPostprocessor
    {
        public const string Folder = "Assets/Resources/Music/";

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var imp = (AudioImporter)assetImporter;
            imp.forceToMono = false;
            imp.loadInBackground = true;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            s.preloadAudioData = false;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
        }
    }
}
