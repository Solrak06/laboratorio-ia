// Ajustes de importacion de la musica (stems de Mis Juegos/Soundtrack en Assets/Resources/music):
// los bucles se quedan comprimidos en memoria (Vorbis) y no se cargan hasta que suenan; las fanfarrias se descomprimen.
using UnityEditor;
using UnityEngine;

namespace LaboratorioIA
{
    public class MusicImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("Assets/Resources/music/")) return;
            var imp = (AudioImporter)assetImporter;
            bool stinger = assetPath.Contains("lab_exito") || assetPath.Contains("lab_fallo");
            var s = imp.defaultSampleSettings;
            s.loadType = stinger ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            s.preloadAudioData = stinger;
            imp.defaultSampleSettings = s;
            imp.loadInBackground = !stinger;
        }
    }
}
