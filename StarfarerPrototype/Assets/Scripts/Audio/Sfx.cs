using UnityEngine;

/// <summary>
/// Ses efektlerinin TEK giriş noktası. Oyun kodu yalnızca bunu çağırır;
/// havuz, kopya sınırı ve ses düzeyi <see cref="SfxManager"/>'ın işidir.
///
/// <code>
/// Sfx.Play(SfxId.ExpSmall, transform.position);          // dünyada bir olay
/// Sfx.Play(SfxId.ExpLarge, pos, size: 1.4f);            // büyüklük ses + perde
/// Sfx.Ui(SfxId.UiInstall);                               // arayüz
/// var loop = Sfx.StartLoop(SfxId.GunLaserLoop, beamGo);  // host yok olunca susar
/// </code>
///
/// Çağırmak her koşulda güvenlidir: simülasyonda, batchmode'da ve ses
/// kapalıyken hiçbir şey yapmaz, sessizce döner.
/// </summary>
public static class Sfx
{
    const string VolumePref = "starfarer.sfx.volume";

    /// <summary>Ayar düğmesinin sırayla gezdiği düzeyler (0 = kapalı).</summary>
    public static readonly float[] Steps = { 1f, 0.75f, 0.5f, 0.25f, 0f };

    static float _volume = -1f;

    /// <summary>
    /// Seslerin KENDİ rastgele üreteci. UnityEngine.Random kullanılsaydı her
    /// çalınan ses oyunun rastgele dizisini kaydırırdı — kayıt Random.state'i
    /// geri yüklüyor ve dünya o diziyle sürüyor (bkz. "Tam Kayıt").
    /// </summary>
    internal static readonly System.Random Rng = new();

    /// <summary>Seyrek sesler için zar (ör. kaçış manevrası her seferinde değil).</summary>
    public static bool Chance(float p) => Rng.NextDouble() < p;

    /// <summary>Ana ses düzeyi 0–1. PlayerPrefs'te tutulur (kontrol tercihi, kayda girmez).</summary>
    public static float Volume
    {
        get
        {
            if (_volume < 0f) _volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePref, 0.75f));
            return _volume;
        }
        set
        {
            _volume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(VolumePref, _volume);
        }
    }

    public static bool Muted => Volume <= 0.001f;

    /// <summary>Düğme için: sıradaki düzeye geç (100 → 75 → 50 → 25 → kapalı → 100).</summary>
    public static void CycleVolume()
    {
        float v = Volume;
        int i = 0;
        // Bugünkü değere en yakın adımı bul, bir sonrakine geç
        float best = float.MaxValue;
        for (int k = 0; k < Steps.Length; k++)
        {
            float d = Mathf.Abs(Steps[k] - v);
            if (d < best) { best = d; i = k; }
        }
        Volume = Steps[(i + 1) % Steps.Length];
    }

    /// <summary>Dünyada bir olay. <paramref name="size"/> 1 = tablodaki ses; büyük
    /// olay biraz daha gür ve pes, küçük olay biraz daha cılız ve tiz.
    /// <paramref name="volume"/> yalnızca ses düzeyini çarpar, perdeye dokunmaz
    /// (örnek: lazerle ölen geminin patlaması yarı düzeyde).</summary>
    public static void Play(SfxId id, Vector2 pos, float size = 1f, float volume = 1f)
    {
        if (Muted) return;
        SfxManager.Get()?.Request(id, pos, size, ui: false, volume);
    }

    /// <summary>Arayüz sesi: konumsuz, duraklatmadan ve kameradan etkilenmez.</summary>
    public static void Ui(SfxId id)
    {
        if (Muted) return;
        SfxManager.Get()?.Request(id, Vector2.zero, 1f, ui: true, 1f);
    }

    static Camera _cam;

    /// <summary>Nokta kameranın kadrajında mı (kenardan küçük bir pay dahil).</summary>
    public static bool InView(Vector2 pos)
    {
        if (Application.isBatchMode) return false;   // simülasyon: ses yok, sormaya gerek yok
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return false;
        Vector3 vp = _cam.WorldToViewportPoint(pos);
        return vp.x > -0.02f && vp.x < 1.02f && vp.y > -0.02f && vp.y < 1.02f;
    }

    /// <summary>
    /// Sürekli ses. <paramref name="host"/> yok olunca kendiliğinden kısa bir
    /// solmayla susar — çağıranın durdurmayı hatırlaması gerekmez.
    /// Ses kapalıyken de bir tutamaç döner (düzey 0); sonradan açılırsa duyulur.
    /// </summary>
    public static SfxLoop StartLoop(SfxId id, GameObject host)
        => host == null ? null : SfxManager.Get()?.StartLoop(id, host);
}

/// <summary>Çalan bir döngünün tutamacı. Değerler her kare okunur.</summary>
public class SfxLoop
{
    /// <summary>Tablodaki düzeyin çarpanı.</summary>
    public float Volume = 1f;
    /// <summary>Perde — plazma şarjı bunu yükseltir.</summary>
    public float Pitch  = 1f;

    internal SfxId       Id;
    internal GameObject  Host;
    internal AudioSource Source;
    internal float       Fade;      // 0 → 1 giriş, host gidince 1 → 0
    internal float       PosGain = 1f; // host'un ekrandaki yerinden gelen kısma
    internal bool        Released;

    /// <summary>Host'u yok etmeden susturmak için.</summary>
    public void Stop() => Host = null;
}
