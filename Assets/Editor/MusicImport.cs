using UnityEditor;
using UnityEngine;

// The final game's music (Resources/Music) is read sample by sample by MouseTrapMusic, so it imports
// decompressed on load (only then can AudioClip.GetData read it), loads in the background when the
// game begins rather than with the scene, keeps the clips' own 48 kHz (the cue sheet's times are in
// their samples) and is Vorbis in the build.
//
// The rest of the game's music (Resources/GameMusic, GameMusic) is only played, never read, so it
// streams from disk (a minute or so of each loop never sits decompressed in memory), Vorbis, loaded
// in the background.
public class MusicImport : AssetPostprocessor
{
    public const string Folder = "Assets/Resources/Music/";
    public const string GameFolder = "Assets/Resources/GameMusic/";

    // Bump when the settings below change, so the clips import again.
    public override uint GetVersion() => 2u;

    private void OnPreprocessAudio()
    {
        if (assetPath.StartsWith(GameFolder))
        {
            var streamed = (AudioImporter)assetImporter;
            streamed.forceToMono = false;
            streamed.loadInBackground = true;
            AudioImporterSampleSettings stream = streamed.defaultSampleSettings;
            stream.loadType = AudioClipLoadType.Streaming;
            stream.compressionFormat = AudioCompressionFormat.Vorbis;
            stream.quality = 0.7f;
            stream.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            stream.preloadAudioData = false;
            streamed.defaultSampleSettings = stream;
            return;
        }
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (AudioImporter)assetImporter;
        importer.forceToMono = false;
        importer.loadInBackground = true;
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.8f;
        settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        settings.preloadAudioData = false;
        importer.defaultSampleSettings = settings;
    }
}
