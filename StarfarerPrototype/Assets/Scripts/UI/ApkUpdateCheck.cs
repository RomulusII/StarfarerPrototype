using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Telefondaki APK'nın yeni sürümü var mı? Açılış menüsü sorar; varsa
/// "GÜNCELLE" düğmesi çıkar ve APK tarayıcıda açılır.
///
/// NEDEN TARAYICI: Android sessiz kurulum yapmaz, son "Yükle" dokunuşu her
/// zaman kullanıcınındır. Uygulamanın APK'yı kendisinin indirip kurulum
/// ekranını açması REQUEST_INSTALL_PACKAGES izni, bir FileProvider ve Java
/// tarafında kod ister; ayrıca kullanıcıdan "bu uygulama uygulama kurabilir"
/// iznini bir kez daha almak gerekir. Tarayıcı bu izne zaten sahip (ilk APK
/// oradan kuruldu), yani aynı sonuç sıfır yerel kodla alınıyor.
///
/// KAYNAK: sunucudaki <c>apk.json</c> — Android build'i APK'nın yanına yazar,
/// build-web.cmd oyunun klasörüne kopyalar. İçindeki numara WEB build'inin
/// değil APK'nın numarasıdır (APK'sız bir web dağıtımında APK eski kalır).
///
/// KENDİ NUMARASI <c>Application.version</c>'dan ("1.0.0+b33"). Numarasız
/// (elle alınmış) bir paket hiçbir zaman "güncelle" demez: geliştiricinin
/// telefonundaki deneme paketi her açılışta dırdır etmesin.
///
/// Sessiz başarısızlık bilinçli: ağ yoksa, sunucu yanıt vermiyorsa ya da
/// dosya bozuksa düğme çıkmaz, oyun her zamanki gibi açılır. Güncelleme bir
/// kolaylık; oyunu engelleyen bir kapı olmamalı.
/// </summary>
public static class ApkUpdateCheck
{
    const string BaseUrl     = "https://akinayan.de/starfarer/game/";
    const string InfoFile    = "apk.json";
    const string DefaultApk  = "Starfarer.apk";
    const int    TimeoutSec  = 6;

    [Serializable]
    class Info { public int build; public string version; public string file; }

    /// <summary>Bu platformda kontrol yapılır mı? Yalnızca Android paketi.</summary>
    public static bool Supported => Application.platform == RuntimePlatform.Android;

    /// <summary>Kontrol bitti mi (başarılı ya da değil)? Oturumda bir kez yapılır.</summary>
    public static bool Done { get; private set; }

    /// <summary>Sunucudaki APK'nın build numarası; bilinmiyorsa 0.</summary>
    public static int RemoteBuild { get; private set; }

    static string _apkFile = DefaultApk;

    /// <summary>Bu paketin build numarası ("1.0.0+b33" → 33); numarasızsa 0.</summary>
    public static int OwnBuild => ParseBuild(Application.version);

    public static bool Available => OwnBuild > 0 && RemoteBuild > OwnBuild;

    public static int ParseBuild(string version)
    {
        if (string.IsNullOrEmpty(version)) return 0;
        int i = version.LastIndexOf("+b", StringComparison.Ordinal);
        if (i < 0) return 0;
        return int.TryParse(version.Substring(i + 2), out int n) && n > 0 ? n : 0;
    }

    /// <summary>
    /// Sunucuya bir kez sorar; bitince <paramref name="onDone"/> çağrılır.
    /// Menü dil değişince yeniden kurulur — ikinci çağrı ağa gitmez.
    /// </summary>
    public static IEnumerator Run(Action onDone)
    {
        if (!Supported) yield break;
        if (Done) { onDone?.Invoke(); yield break; }
        // "Sürüyor" kilidi YOK, bilerek: coroutine menünün üstünde koşar ve
        // menü istek sürerken kapanırsa coroutine yarıda ölür — kilit takılı
        // kalır ve oturumun geri kalanında kontrol bir daha hiç yapılmazdı.
        // Çakışan iki istek (istek sürerken dil değişti) zararsız.

        // Önbellek kırıcı: oyunun web.config'i zaten "sor" diyor ama aradaki
        // bir proxy (şirket ağı) eski yanıtı verirse kontrol yalan söylerdi.
        var url = BaseUrl + InfoFile + "?n=" + DateTime.UtcNow.Ticks;
        using (var req = UnityWebRequest.Get(url))
        {
            req.timeout = TimeoutSec;
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var info = JsonUtility.FromJson<Info>(req.downloadHandler.text);
                    if (info != null && info.build > 0)
                    {
                        RemoteBuild = info.build;
                        // Dosya adı sunucudan gelir; yalnızca düz bir .apk adı kabul
                        // edilir — başka bir yere yönlendiren bir değer adrese girmesin.
                        if (IsPlainApkName(info.file)) _apkFile = info.file;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[ApkUpdateCheck] apk.json okunamadi: " + e.Message);
                }
            }
            else
            {
                Debug.Log("[ApkUpdateCheck] kontrol yapilamadi: " + req.error);
            }
        }

        Done = true;
        Debug.Log($"[ApkUpdateCheck] bu paket b{OwnBuild}, sunucu b{RemoteBuild}, guncelleme={(Available ? "var" : "yok")}");
        onDone?.Invoke();
    }

    /// <summary>APK'yı tarayıcıda açar; indirme ve kurulum oradan yürür.</summary>
    public static void Open() => Application.OpenURL(BaseUrl + _apkFile);

    static bool IsPlainApkName(string f) =>
        !string.IsNullOrEmpty(f) && f.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)
        && f.IndexOfAny(new[] { '/', '\\', ':', '?', '#', '%' }) < 0 && !f.StartsWith(".");
}
