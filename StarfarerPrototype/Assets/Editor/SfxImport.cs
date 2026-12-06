using UnityEditor;
using UnityEngine;

/// <summary>
/// <c>Assets/Resources/Sfx</c> altındaki seslerin import ayarları — üreteç
/// (<c>Tools/SfxGen</c>) yalnızca WAV yazar, ayar burada verilir; .meta elle
/// düzenlenmez.
///
/// | Ses | Biçim | Yükleme | Neden |
/// |---|---|---|---|
/// | kısa (&lt; 1 sn) | ADPCM | Compressed In Memory | Sık çalar; ADPCM'i açmak neredeyse bedava, bellekte 3.5× küçük |
/// | uzun / döngü | Vorbis %50 | Decompress On Load | Vorbis'i her çalışta açmak telefonda pahalı; uzunlar seyrek, açık tutmak ucuz |
/// | WebGL | (tarayıcı AAC'ye çevirir) | Decompress On Load | Unity'nin efekt önerisi: gecikme düşük |
///
/// Hepsi mono (oyun 2D, pan elle verilir). Android'de örnek hızı 22050'ye
/// iner — telefon hoparlöründe fark duyulmaz, bellek ve build küçülür.
/// Kısa/uzun ayrımı dosya ADINDAN yapılır (import anında süre bilinmiyor).
/// </summary>
public class SfxImport : AssetPostprocessor
{
    const string Folder = "Assets/Resources/Sfx/";

    static bool IsLong(string path)
    {
        string f = System.IO.Path.GetFileNameWithoutExtension(path);
        return f.Contains("_loop") || f.StartsWith("exp_boss") || f.StartsWith("exp_nuke") ||
               f.StartsWith("exp_player") || f.StartsWith("exp_large") || f.StartsWith("move_") ||
               f.StartsWith("player_shield_down");
    }

    void OnPreprocessAudio()
    {
        if (!assetPath.Replace('\\', '/').StartsWith(Folder)) return;
        var imp = (AudioImporter)assetImporter;

        imp.forceToMono      = true;
        imp.loadInBackground = false;   // ilk çalışta hazır olsun
        imp.ambisonic        = false;

        bool isLong = IsLong(assetPath);

        var def = imp.defaultSampleSettings;
        def.loadType          = isLong ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
        def.compressionFormat = isLong ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
        def.quality           = 0.5f;
        def.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        imp.defaultSampleSettings = def;

        var android = def;
        android.sampleRateSetting  = AudioSampleRateSetting.OverrideSampleRate;
        android.sampleRateOverride = 22050;
        imp.SetOverrideSampleSettings("Android", android);

        var web = def;
        web.loadType = AudioClipLoadType.DecompressOnLoad;
        imp.SetOverrideSampleSettings("WebGL", web);
    }
}
