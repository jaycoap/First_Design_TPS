using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 배경음악(<see cref="GameMusic"/>이 쓰는 곡)은 스트리밍으로 가져온다.
/// 기본값(불러올 때 전부 풀어 둠)이면 4~5MB짜리 mp3 한 곡이 메모리에서 수십 MB가 된다 —
/// 곡이 다섯 개라 다 합치면 수백 MB. 배경음악은 한 번에 한두 곡만 울리므로 읽어 가며 재생해도 충분하다.
/// 효과음은 짧고 즉시 울려야 하므로 건드리지 않는다.
/// </summary>
public class MusicImportSettings : AssetPostprocessor
{
    private void OnPreprocessAudio()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/Sounds/")) return;
        if (!IsMusic(Path.GetFileNameWithoutExtension(assetPath))) return;

        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.Streaming;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.7f;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = true;
    }

    private static bool IsMusic(string name)
    {
        foreach (GameMusic.Track t in System.Enum.GetValues(typeof(GameMusic.Track)))
            if (GameMusic.ResourceName(t) == name) return true;
        return false;
    }
}
