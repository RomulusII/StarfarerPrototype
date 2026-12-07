using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Bir simülasyon koşusunun BÜTÜN girdileri. Komut satırından okunur, çünkü
/// koşu başına değişen her şey burada olmalı: aynı build binlerce farklı koşu
/// yapacak ve her koşu için yeniden derlemek duyarlılık analizini imkânsız
/// kılardı (bkz. CLAUDE.md "GÖREV — Headless denge simülasyonu").
///
/// Örnek:
///   Starfarer-sim.exe -batchmode -nographics ^
///       --sim --seed 7 --profil ucuz --level 1-10 ^
///       --cikti runs/s7.jsonl --set statStep=1.5
///
/// TÜRKÇE BAYRAKLAR: oyunun geri kalanı (log alan adları, komponent adları)
/// Türkçe; koşucu scripti de bu adları basıyor. Tek dil, tek sözlük.
/// </summary>
public class SimConfig
{
    /// <summary>Rastgeleliğin tek tohumu. Aynı tohum aynı koşuyu vermeli.</summary>
    public int seed = 1;

    /// <summary>Sahte oyuncunun satın alma politikası — bkz. SimShopper.</summary>
    public string profile = "ucuz";

    public int startLevel = 1;
    public int endLevel   = 10;

    /// <summary>
    /// Kaç OYUN saniyesi sonra koşu zorla kesilir. Emniyet kemeri: dengesi
    /// bozuk bir parametre setinde oyuncu ne ölür ne kazanır, koşu sonsuza
    /// kadar sürerdi.
    /// </summary>
    public float maxSimSeconds = 5400f;

    /// <summary>Duvar saati sınırı — asıl kilitlenme emniyeti.</summary>
    public float maxWallSeconds = 900f;

    /// <summary>Koşunun JSONL çıktısı. Boşsa normal kayıt yolu kullanılır.</summary>
    public string outPath;

    /// <summary>
    /// Sabit kare adımı. <c>Time.captureDeltaTime</c>'a yazılır: kare süresi
    /// duvar saatinden KOPARILIR, yani oyun CPU ne kadar hızlıysa o kadar hızlı
    /// koşar ve deltaTime her karede tam olarak bu değerdir.
    ///
    /// Determinizmin yarısı budur (öbür yarısı tohum): değişken deltaTime ile
    /// aynı tohum aynı sonucu VERMEZ.
    /// </summary>
    public float frameStep = 1f / 60f;

    /// <summary>
    /// Nişan hatasının sabit bileşeni (derece, standart sapma). Işınlar hariç
    /// her atışta yeniden çekilir.
    ///
    /// DEĞER ÖLÇÜLDÜ, tahmin edilmedi (2026-09-02, level 1–5, 8 koşu):
    ///
    ///   nişan  0.0° → ana silah isabeti %58.8   ← yapısal tavan
    ///   nişan  0.4° → %50.3                     ← insandan ölçülen %52
    ///   nişan  1.2° → %42.3
    ///   nişan  3.0° → %37.4
    ///
    /// Sıfır gürültüde bile %41 ıskalanıyor: mermi uçarken hedef ölüyor,
    /// kaçamak manevra yapıyor ya da öngörü hedefin dönüşünü kaçırıyor.
    /// Yani insanın %52'si neredeyse tamamen YAPISAL; nişan hatası küçük bir
    /// düzeltmedir. Bu, gürültüyü büyük seçseydik göremeyeceğimiz bir sonuç.
    /// </summary>
    public float aimError = 0.4f;

    /// <summary>
    /// Hedefin hızına bağlı bileşen (derece / (birim/sn)). Hızlı ve kaçamak
    /// hedef daha çok ıskalanır — ölçülen %52'lik isabet oranının tek bir sabite
    /// sıkıştırılması, hangi TİPİN ıskalandığı bilgisini yok ederdi.
    /// </summary>
    public float aimErrorPerSpeed = 0.5f;

    /// <summary>
    /// Sahte oyuncu boost kullanır mı (bkz. SimBooster). Varsayılan açık;
    /// <c>--boost yok</c> eski davranışı verir — boost'un etkisini ölçmek için
    /// iki tarafı yan yana koşmak gerekir.
    /// </summary>
    public bool useBoost = true;

    /// <summary>
    /// Turret uzmanlaşma planı (bkz. SimShopper): sıradaki her giriş, tabanı
    /// o uzmanlaşmaya uyan sıradaki turrete atanır. null = profilin
    /// varsayılanı; boş liste = hiç uzmanlaşma (eski davranış, <c>--uzman yok</c>).
    /// </summary>
    public List<TurretSpecType> specPlan;

    /// <summary>Profilin varsayılan planı — açıkça verilmemişse.</summary>
    public List<TurretSpecType> SpecPlan => specPlan ?? (profile == "odak"
        ? new List<TurretSpecType> { TurretSpecType.Gatling, TurretSpecType.PointDefence }
        : new List<TurretSpecType> { TurretSpecType.PointDefence, TurretSpecType.Flak });

    /// <summary>Nişan hatasının yeniden çekilme sıklığı (sn).</summary>
    public float aimJitterPeriod = 0.2f;

    public Difficulty difficulty = Difficulty.Normal;

    /// <summary>
    /// Kaydet/yükle testi: "kampanya" ya da "serbest"; boşsa kapalı
    /// (bkz. SaveRoundTrip). Açıkken koşu testin sonucuyla biter.
    /// </summary>
    public string saveTest;

    /// <summary>Testin dünyayı yakaladığı an — sahne yüklenişinden oyun saniyesi.</summary>
    public float saveTestAt = 60f;

    /// <summary>
    /// <c>BalanceConfig</c> alanlarının koşuya özgü ezmeleri (--set ad=değer).
    /// Duyarlılık analizi bunun üstünde yürür: her parametreyi ±%20 oynat,
    /// hedef metrikteki değişimi ölç.
    /// </summary>
    public readonly Dictionary<string, float> overrides = new Dictionary<string, float>();

    /// <summary>Komut satırında --sim var mı? Yoksa oyun normal açılır.</summary>
    public static bool RequestedIn(string[] args)
    {
        foreach (var a in args) if (a == "--sim") return true;
        return false;
    }

    public static SimConfig Parse(string[] args)
    {
        var c = new SimConfig();

        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string Next() => i + 1 < args.Length ? args[++i] : null;

            switch (a)
            {
                case "--seed":     c.seed          = ParseInt(Next(), c.seed);            break;
                case "--profil":
                case "--profile":  c.profile       = Next() ?? c.profile;                 break;
                case "--cikti":
                case "--out":      c.outPath       = Next();                              break;
                case "--adim":
                case "--step":     c.frameStep     = ParseFloat(Next(), c.frameStep);     break;
                case "--nisan":
                case "--aim":      c.aimError      = ParseFloat(Next(), c.aimError);      break;
                case "--nisan-hiz":
                case "--aim-speed": c.aimErrorPerSpeed = ParseFloat(Next(), c.aimErrorPerSpeed); break;
                case "--sure":
                case "--max-seconds": c.maxSimSeconds = ParseFloat(Next(), c.maxSimSeconds); break;
                case "--duvar":
                case "--max-wall": c.maxWallSeconds = ParseFloat(Next(), c.maxWallSeconds); break;
                case "--zorluk":
                case "--difficulty": c.difficulty = ParseDifficulty(Next(), c.difficulty); break;
                case "--kayit-testi":
                case "--save-test":  c.saveTest   = Next() ?? "kampanya";               break;
                case "--uzman":
                case "--spec":       c.specPlan   = ParseSpecPlan(Next());              break;
                case "--boost":      c.useBoost   = ParseOnOff(Next(), c.useBoost);    break;
                case "--kayit-ani":
                case "--save-at":    c.saveTestAt = ParseFloat(Next(), c.saveTestAt);   break;

                case "--level":
                case "--levels":
                {
                    var v = Next();
                    if (v != null)
                    {
                        int dash = v.IndexOf('-');
                        if (dash > 0)
                        {
                            c.startLevel = ParseInt(v.Substring(0, dash), c.startLevel);
                            c.endLevel   = ParseInt(v.Substring(dash + 1), c.endLevel);
                        }
                        else
                        {
                            c.startLevel = c.endLevel = ParseInt(v, c.startLevel);
                        }
                    }
                    break;
                }

                case "--set":
                {
                    var v = Next();
                    int eq = v != null ? v.IndexOf('=') : -1;
                    if (eq > 0)
                        c.overrides[v.Substring(0, eq)] = ParseFloat(v.Substring(eq + 1), 0f);
                    break;
                }
            }
        }

        c.startLevel = Mathf.Clamp(c.startLevel, 1, GameProgress.TotalLevels);
        c.endLevel   = Mathf.Clamp(c.endLevel, c.startLevel, GameProgress.TotalLevels);
        return c;
    }

    // Sayılar NOKTALI okunur. Türkçe locale'de "1.25" virgül bekleyen bir
    // parse'ta 125 olurdu; BalanceLog'un aynı gerekçeyle InvariantCulture
    // kullanması gibi.
    static int ParseInt(string s, int fallback)
        => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    static float ParseFloat(string s, float fallback)
        => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    /// <summary>
    /// "PointDefence,Flak" ya da "yok". Bilinmeyen bir ad koşuyu DURDURUR —
    /// sessizce atlansaydı plan hiç uygulanmadan "uzmanlaşma etkisiz" sonucu
    /// çıkardı (--set'in bilinmeyen alan kuralıyla aynı gerekçe).
    /// </summary>
    static List<TurretSpecType> ParseSpecPlan(string s)
    {
        var plan = new List<TurretSpecType>();
        if (string.IsNullOrEmpty(s) || s == "yok" || s == "none") return plan;
        foreach (var part in s.Split(','))
        {
            if (System.Enum.TryParse<TurretSpecType>(part.Trim(), true, out var spec) &&
                spec != TurretSpecType.None)
                plan.Add(spec);
            else
                throw new System.ArgumentException("bilinmeyen uzmanlaşma: " + part);
        }
        return plan;
    }

    static bool ParseOnOff(string s, bool fallback)
    {
        if (string.IsNullOrEmpty(s)) return fallback;
        switch (s.ToLowerInvariant())
        {
            case "yok": case "kapali": case "off": case "0": return false;
            case "kural": case "acik": case "on": case "1":  return true;
            default:                                         return fallback;
        }
    }

    static Difficulty ParseDifficulty(string s, Difficulty fallback)
    {
        if (string.IsNullOrEmpty(s)) return fallback;
        switch (s.ToLowerInvariant())
        {
            case "kolay": case "easy":   return Difficulty.Easy;
            case "normal":               return Difficulty.Normal;
            case "zor": case "hard":     return Difficulty.Hard;
            default:                     return fallback;
        }
    }

    /// <summary>Koşunun kimliği — log satırına ve dosya adına yazılır.</summary>
    public string Describe()
        => $"seed={seed} profil={profile} level={startLevel}-{endLevel} " +
           $"nisan={aimError.ToString(CultureInfo.InvariantCulture)}+" +
           $"{aimErrorPerSpeed.ToString(CultureInfo.InvariantCulture)}/hiz " +
           $"zorluk={difficulty} boost={(useBoost ? "kural" : "yok")} " +
           $"uzman={(SpecPlan.Count == 0 ? "yok" : string.Join(",", SpecPlan))} ezme={overrides.Count}";
}
