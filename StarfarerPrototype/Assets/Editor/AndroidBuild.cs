using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Editör kapalıyken komut satırından Android paketi üretir:
///   Unity.exe -batchmode -projectPath . -buildTarget Android -executeMethod AndroidBuild.Aab
///
/// İKİ ÇIKTI VARDIR VE İKİSİ AYNI ŞEY DEĞİLDİR:
///   Aab    — Google Play'e yüklenen paket. Play yeni uygulamalarda APK kabul
///            etmiyor, yani dağıtım paketi budur.
///   Apk    — telefona doğrudan kurulan paket. Play'e yüklenemez ama
///            "adb install" ile saniyeler içinde denenir; yerel test için bu.
///
/// Varsayılan RELEASE üretir. Sebep: denge kaydı artık Development Build'e bağlı
/// değil (bkz. BalanceLog.Enabled) ve bu iddia ancak development OLMAYAN bir
/// build'de sınanırsa doğrulanmış sayılır. Logcat'te yığın izi gerekiyorsa
/// AndroidBuild.ApkDev kullan.
///
/// SÜRÜM NUMARASI: versionCode = build numarası (-sfBuild). Android daha
/// KÜÇÜK bir versionCode'u güncelleme olarak kabul etmez, Play aynısını iki kez
/// almaz; ProjectSettings'te sabit duran 1 ikisine de takılırdı. -sfVersionCode
/// geçilirse o kazanır. Değer build sonrası geri alınır (BuildStamp ile aynı
/// gerekçe: ProjectSettings.asset git'te izleniyor).
///
/// İMZA: her paket kalıcı anahtarla imzalanır, debug anahtarıyla DEĞİL. Debug
/// anahtarı makineye özgüdür; başka bir makinede alınan APK telefondakinin
/// üstüne kurulamaz ("paket çakışıyor"), yani kendi kendine güncelleme de
/// kırılır. Anahtar REPOYA GİRMEZ (bkz. <see cref="Signing"/>); yoksa build
/// durur — sessizce debug anahtarına dönmek, güncellenemeyen bir APK'yı
/// yayına sokmak demekti.
///
/// Çıktı Builds/Android/ altında, gitignore kapsamında. APK'nın yanına
/// <c>Starfarer.apk.json</c> yazılır: build numarasını taşır ve web
/// dağıtımında <c>apk.json</c> olarak oyunun yanına konur; uygulama açılışta
/// onu okuyup yeni sürüm olup olmadığına bakar (bkz. ApkUpdateCheck).
/// </summary>
public static class AndroidBuild
{
    public static void Aab()    => Build(development: false, bundle: true);
    public static void Apk()    => Build(development: false, bundle: false);
    public static void ApkDev() => Build(development: true,  bundle: false);

    static void Build(bool development, bool bundle)
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Fail("Build listesinde etkin sahne yok.");
            return;
        }

        var name    = bundle      ? "Starfarer.aab"
                    : development ? "Starfarer-dev.apk"
                                  : "Starfarer.apk";
        // İmza anahtarı proje ayarlarına DOKUNMADAN ÖNCE okunur: hata durumunda
        // buildAppBundle ve versionCode değişmiş hâlde kalmasın. Play de
        // (Play App Signing) yükleme anahtarını bizden bekler.
        var signing = Signing.Load(out string signingError);
        if (signing == null)
        {
            Fail(signingError);
            return;
        }

        var outPath = Path.GetFullPath("Builds/Android/" + name);
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));

        EditorUserBuildSettings.buildAppBundle = bundle;

        // Geri alınacak proje ayarları: versionCode ve keystore yolu
        // ProjectSettings.asset'e yazılır (şifreler yazılmaz).
        int  prevVersionCode = PlayerSettings.Android.bundleVersionCode;
        bool prevCustomKs    = PlayerSettings.Android.useCustomKeystore;
        string prevKsRaw     = RawKeystoreName();
        string prevAlias     = PlayerSettings.Android.keyaliasName;

        int buildNo = ApplyVersionCode();
        signing.Apply();

        // Mağaza sürümü koddaki tek doğruluk kaynağından yazılır; -sfBuild
        // geçilmişse paket numarası da eklenir. Elle iki yerde tutulduğu
        // sürece biri unutulur; log'daki sürüm ile paketin sürümü ayrıldığı
        // anda kaydın kimliği yalan söyler. Bkz. BuildStamp.
        var version = BuildStamp.Apply();

        var opts = new BuildPlayerOptions
        {
            scenes            = scenes,
            locationPathName  = outPath,
            target            = BuildTarget.Android,
            targetGroup       = BuildTargetGroup.Android,
            options           = development ? BuildOptions.Development : BuildOptions.None
        };

        var summary = BuildPipeline.BuildPlayer(opts).summary;
        int usedVersionCode = PlayerSettings.Android.bundleVersionCode;

        // Damga ve imza ayarlari geri alinir: paket onlari aldi,
        // ProjectSettings.asset ise temiz kalsin (bkz. BuildStamp.Restore).
        // Basarisiz build de dahil. Sifreler zaten diske yazilmaz; bellekten de
        // silinir ki ayni oturumda baska bir build onlari tasimasin.
        PlayerSettings.Android.bundleVersionCode = prevVersionCode;
        PlayerSettings.Android.useCustomKeystore = prevCustomKs;
        RestoreRawKeystoreName(prevKsRaw);
        PlayerSettings.Android.keyaliasName      = prevAlias;
        PlayerSettings.Android.keystorePass      = "";
        PlayerSettings.Android.keyaliasPass      = "";
        BuildStamp.Restore();   // SaveAssets burada: yukaridakiler de diske iner

        Debug.Log($"[AndroidBuild] sonuc={summary.result} paket={(bundle ? "aab" : "apk")} " +
                  $"development={development} versionCode={usedVersionCode} " +
                  $"imza={signing.Describe()} " +
                  $"targetSdk={PlayerSettings.Android.targetSdkVersion} " +
                  $"boyut={summary.totalSize} sure={summary.totalTime} yol={outPath}");

        if (summary.result != BuildResult.Succeeded)
        {
            Fail($"Build basarisiz: {summary.result}, {summary.totalErrors} hata");
            return;
        }

        // Guncelleme kontrolunun okudugu dosya. Yalnizca numarali (pipeline'dan
        // gelen) release APK icin: elle alinmis ya da dev paket, telefonlara
        // "yeni surum var" dedirtmemeli.
        var info = outPath + ".json";
        if (!bundle && !development && buildNo > 0)
        {
            File.WriteAllText(info,
                $"{{\"build\":{buildNo},\"version\":\"{version}\",\"file\":\"{name}\"}}\n");
            Debug.Log($"[AndroidBuild] surum bilgisi: {info}");
        }
        else if (File.Exists(info) && !bundle && !development)
        {
            // Numarasiz APK eski bilgi dosyasini tasimasin: build-web.cmd onu
            // APK'nin yanina kopyalar ve telefon yanlis numarayla karsilastirirdi.
            File.Delete(info);
        }

        EditorApplication.Exit(0);
    }

    /// <summary>
    /// Keystore yolunun ProjectSettings.asset'teki HAM değeri. Setter'dan geri
    /// yazmak yetmiyor: Unity boş değeri <c>'{inproject}: '</c> olarak
    /// normalleştiriyor ve her APK build'i dosyada bir satır kirli bırakıyordu
    /// (BuildStamp.Restore'un önlediği şeyin aynısı). Ham alan SerializedObject
    /// ile okunup birebir geri yazılır.
    /// </summary>
    static SerializedObject PlayerSettingsObject() =>
        new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));

    static string RawKeystoreName() =>
        PlayerSettingsObject().FindProperty("AndroidKeystoreName")?.stringValue ?? "";

    static void RestoreRawKeystoreName(string raw)
    {
        var so   = PlayerSettingsObject();
        var prop = so.FindProperty("AndroidKeystoreName");
        if (prop == null) { PlayerSettings.Android.keystoreName = raw; return; }
        prop.stringValue = raw;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// versionCode'u yazar ve build numarasını döndürür (yoksa 0).
    /// Öncelik: <c>-sfVersionCode N</c> &gt; <c>-sfBuild N</c> &gt; proje ayarı.
    /// Android daha küçük versionCode'u güncelleme saymaz; build numarası her
    /// dağıtımda arttığı için doğal bir versionCode'dur.
    /// </summary>
    static int ApplyVersionCode()
    {
        int buildNo = 0;
        var rawBuild = BuildStamp.Arg("-sfBuild");
        if (rawBuild != null && int.TryParse(rawBuild, out int b) && b > 0) buildNo = b;

        int code = buildNo;
        var raw = BuildStamp.Arg("-sfVersionCode");
        if (raw != null)
        {
            if (int.TryParse(raw, out int c) && c > 0) code = c;
            else Debug.LogWarning($"[AndroidBuild] -sfVersionCode okunamadi: '{raw}'.");
        }

        if (code > 0) PlayerSettings.Android.bundleVersionCode = code;
        return buildNo;
    }

    /// <summary>
    /// Kalıcı imza anahtarı. REPOYA GİRMEZ: anahtarı ve şifresini eline geçiren,
    /// Starfarer adıyla istediği kodu imzalar ve telefonlar onu meşru bir
    /// güncelleme sayar. Token'ın aksine iptal edilemez — tek çare herkesin
    /// uygulamayı kaldırıp yeniden kurması.
    ///
    /// Yer: <c>%USERPROFILE%\.starfarer\signing.json</c> (yanında keystore).
    /// <c>STARFARER_SIGNING</c> ortam değişkeni başka bir signing.json gösterebilir.
    /// Her build makinesine bu klasör elle kopyalanır. Kurulum: Tools/Build/README.md.
    /// </summary>
    sealed class Signing
    {
        [System.Serializable]
        class Data { public string keystore; public string alias; public string password; }

        string _keystore, _alias, _password;

        public static Signing Load(out string error)
        {
            error = null;
            var cfg = System.Environment.GetEnvironmentVariable("STARFARER_SIGNING");
            if (string.IsNullOrEmpty(cfg))
                cfg = Path.Combine(System.Environment.GetFolderPath(
                          System.Environment.SpecialFolder.UserProfile), ".starfarer", "signing.json");

            if (!File.Exists(cfg))
            {
                error = $"Imza anahtari yok: {cfg}. Debug anahtariyla imzalanan APK baska makinenin " +
                        "APK'siyla guncellenemez. Anahtar klasorunu (.starfarer) bu makineye kopyala; " +
                        "kurulum Tools/Build/README.md 'Imza anahtari' bolumunde.";
                return null;
            }

            Data d;
            try { d = JsonUtility.FromJson<Data>(File.ReadAllText(cfg)); }
            catch (System.Exception e) { error = $"signing.json okunamadi ({cfg}): {e.Message}"; return null; }

            if (d == null || string.IsNullOrEmpty(d.password) || string.IsNullOrEmpty(d.alias))
            {
                error = $"signing.json eksik: alias ve password gerekli ({cfg}).";
                return null;
            }

            var ks = string.IsNullOrEmpty(d.keystore) ? "starfarer.keystore" : d.keystore;
            if (!Path.IsPathRooted(ks)) ks = Path.Combine(Path.GetDirectoryName(cfg), ks);
            if (!File.Exists(ks))
            {
                error = $"Keystore yok: {ks} (signing.json'da gosteriliyor).";
                return null;
            }

            return new Signing { _keystore = Path.GetFullPath(ks), _alias = d.alias, _password = d.password };
        }

        public void Apply()
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName      = _keystore;
            PlayerSettings.Android.keystorePass      = _password;
            PlayerSettings.Android.keyaliasName      = _alias;
            PlayerSettings.Android.keyaliasPass      = _password;   // PKCS12: tek sifre
        }

        // Log'a yalnizca dosya adi ve alias — sifre asla.
        public string Describe() => $"{Path.GetFileName(_keystore)}/{_alias}";
    }

    static void Fail(string message)
    {
        Debug.LogError("[AndroidBuild] " + message);
        EditorApplication.Exit(1);
    }
}
