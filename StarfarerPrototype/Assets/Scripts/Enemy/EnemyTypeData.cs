using UnityEngine;

[System.Serializable]
public struct DamageModifier
{
    public WeaponType weaponType;
    public float      multiplier;
}

/// <summary>
/// Bir düşman tipini tamamen tanımlar.
/// Yeni tip eklemek = yeni asset oluşturmak; kod değişikliği gerekmez.
/// CreateAssetMenu ile Assets/Enemy Types/ altında asset oluşturulabilir.
/// Editörde asset yokken CreateXxx() factory metodları runtime'da varsayılan veri üretir.
/// </summary>
[CreateAssetMenu(fileName = "EnemyType_New", menuName = "Starfarer/Enemy Type Data")]
public class EnemyTypeData : ScriptableObject
{
    [Header("Kimlik")]
    [Tooltip("Metin tablosu anahtarı (enemy.type.*), ekrana yazılacak ad değil. " +
             "Tipler statik olarak bir kez kurulur; çevrilmiş ad yazılsaydı dil " +
             "değişince eski dilde donardı. Ekrana yazan yer Loc.T ile çözer.")]
    public string      displayName;
    public EnemyRole   role;
    public int         threatScore = 1;

    [Tooltip("1 = taban tip. 2–4 = güçlü sürüm (EnemyTier.Apply doldurur); " +
             "threatScore ve statlar zaten tier'lı değerlerdir.")]
    public int         tier = 1;

    [Header("Temel İstatistikler")]
    public float maxHP         = 30f;
    public float maxShield     = 0f;
    public float mass          = 1f;
    public float enginePower   = 3f;

    [Tooltip("Atış başına sabit hasar düşürür: efektif = max(hasar − zırh, hasar × 0.10). " +
             "Level zırhının ÜSTÜNE eklenen tip bonusudur. Bu eşik atış BAŞINA " +
             "hasarı ödüllendirir — gemi DPS'i toplamsal olduğu için zırh olmadan " +
             "çok sayıda zayıf silah az sayıda güçlü silahı hep yener.")]
    public float armor = 0f;

    [Header("Görsel")]
    public int   bodyWidth   = 60;
    public int   bodyHeight  = 40;
    public Color bodyColor   = Color.red;
    public Color barrelColor = new Color(0.5f, 0.1f, 0.1f);
    [Tooltip("Render sırası: küçük sayı = büyük nesne = arkada. Sprite gelince bu değeri güncelle.")]
    public int   sizeOrder   = 5;

    [Header("Hitbox (görselden bağımsız)")]
    [Tooltip("Çarpışma kutusu (piksel). 0 = gövde boyutu kullanılır. Skin'ler gelince " +
             "bodyWidth/bodyHeight değişecek; hitbox buna bağlı kalsaydı vurma zorluğu " +
             "kayar ve denge ayarları geçersizleşirdi. Shmup'larda hitbox genellikle " +
             "görselden kasten küçük tutulur.")]
    public int hitboxWidth  = 0;
    public int hitboxHeight = 0;

    public int EffectiveHitboxWidth  => hitboxWidth  > 0 ? hitboxWidth  : bodyWidth;
    public int EffectiveHitboxHeight => hitboxHeight > 0 ? hitboxHeight : bodyHeight;

    /// <summary>
    /// Skin anahtarı. Tip adından türer (Swarm -> "enemy.swarm"), böylece yeni
    /// düşman tipi eklemek skin tarafında kod değişikliği gerektirmez.
    /// Skin varken hitbox bu sayılardan değil, sprite siluetinden türer —
    /// bkz. SkinLibrary.TryApplyCollider.
    /// </summary>
    public string SkinId => global::SkinId.ForEnemy(name);

    [Header("Hareket")]
    public EnemyMovementKind movementKind    = EnemyMovementKind.Charge;
    public float             engageRange     = 6f;
    public float             fireRange       = 5.5f;
    public float             orbitRadius     = 4.5f;
    public float             engageDuration  = 5f;

    [Header("Uçuş Karakteri")]
    [Tooltip("Dönüş hızı çarpanı. Yüksek = kıvrak, dar kavis. Küçük gemiler 1.2–1.6, " +
             "ağır gemiler 0.5–0.8. Kavis yarıçapı ile ters orantılıdır.")]
    public float agility = 1f;

    [Tooltip("Hareket vektörünün burnu takip etme oranı. 1 = savrulma yok, " +
             "düşük değer = kavislerde dışa savrulan hantal gemi.")]
    [Range(0f, 1f)] public float grip = 0.9f;

    [Tooltip("LEVELDEN gelen manevra çarpanı — hem enginePower'a hem agility'ye " +
             "uygulanır (EnemySpawner.ApplyScaling doldurur, 1 = ölçeklenmemiş). " +
             "Ayrı bir alan olmasının sebebi: agility aynı zamanda tipin KİMLİĞİ " +
             "(PursuesFighters onu okur). Ölçek doğrudan agility'ye yazılsaydı " +
             "erken levellerde Swarm'ın çevikliği 1.0'ın altına düşer ve gemi " +
             "sessizce 'savaşçı kovalamaz' sınıfına geçerdi.")]
    public float maneuverScale = 1f;

    [Tooltip("Nişan almadığı anlarda salınımın tepe açısı (derece). Desen rastgele " +
             "değil, deterministiktir — bu değer genliği belirler. 0 = salınım yok.")]
    public float evasionAngle = 15f;

    [Tooltip("Kaçarken uzaklaşma vektöründen sapma açısı (derece). 0 = radyal " +
             "(tam ters) kaçış, yüksek = çapraz kaçış. ChapterData bölüme göre ölçekler.")]
    public float escapeAngle = 40f;

    [Tooltip("Salınım deseninin tekrar periyodu (saniye). Küçük = titrek ve hızlı, " +
             "büyük = yayvan. Tipin uçuş imzasını belirleyen değer — oyuncu bunu öğrenir.")]
    public float evasionPeriod = 2f;

    [Header("Silah")]
    public EnemyWeaponKind weaponKind   = EnemyWeaponKind.Laser;
    public float           fireDamage   = 8f;
    public float           fireRate     = 4f;
    public float           bulletSpeed  = 3f;

    // ── Savaş uçaklarına karşı tutum ──────────────────────────────────────────
    //
    // İki AYRI soru, iki ayrı cevap. Eskiden ikisi de örtük olarak "evet"ti:
    // her düşman en yakın tehdide (oyuncu gemisi VEYA savaşçı) kilitlenip
    // peşine düşüyordu. Sonuç, bir avuç savaşçının bir Kaleci'yi sahnenin
    // dışına kadar çekebilmesiydi — ana gemi hiç ateş almıyordu.

    // Bu kütlenin ÜSTÜ savaşçı kovalamaz: ağır gemi, kıvrak bir avcının peşinde
    // dönerek zaman kaybeder ve ana gemiden uzaklaşır. Asıl hedefinde kalması
    // hem daha tehditkâr hem daha akıllıdır.
    public const float FighterChaseMaxMass = 2.5f;

    // Bu çevikliğin ALTI savaşçı kovalamaz — zaten yakalayamaz.
    public const float FighterChaseMinAgility = 1.0f;

    /// <summary>
    /// Savaşçıların peşine düşer mi? Hayır ise HAREKET hedefi ana gemide kalır;
    /// silahı uygunsa yine de menzile giren savaşçıya ateş eder
    /// (bkz. <see cref="CanEngageFighters"/>).
    /// </summary>
    public bool PursuesFighters =>
        mass <= FighterChaseMaxMass && agility >= FighterChaseMinAgility;

    /// <summary>
    /// Hafif gövde mü? Savaşçı kovalama ve Point Defence hedeflemesi AYNI eşiği
    /// kullanır — "küçük gemi" oyunda tek bir kavram olmalı, iki ayrı sayı
    /// zamanla birbirinden sapardı.
    ///
    /// Hafif: Swarm(1), Interceptor(0.8), Leech(1.2), Phantom(1.6), Bomber(2),
    ///        BombRunner(2)
    /// Ağır:  Shield(3), Splitter(3), Jammer(3.5), Barrier(4), Armored(5),
    ///        Regenerator(5), Artillery(6), Juggernaut(10)
    /// </summary>
    public bool IsLightHull => mass <= FighterChaseMaxMass;

    /// <summary>
    /// Silahı küçük ve hızlı bir hedefe uygun mu?
    /// Ağır top (Cannon) yavaş, iri bir mermi atar — savaşçıyı ıskalar ve o
    /// atış ana gemiye gitmemiş olur. Bomba ve komponent burst'ü ise zaten
    /// ana gemiye özgü silahlardır; bir avcıya harcanmaları saçmadır.
    /// </summary>
    public bool CanEngageFighters =>
        weaponKind == EnemyWeaponKind.Kinetic || weaponKind == EnemyWeaponKind.Laser;

    [Header("Enkaz Kaynağı")]
    [Tooltip("Ölünce bırakılan kaynak tipi. Miktar threatScore × " +
             "BalanceConfig.DropPerThreat(level) — sabit ×4 DEĞİL, levelle büyür.")]
    public ResourceType debrisResourceType = ResourceType.RawMaterial;

    [Header("Hull Dirençleri")]
    public DamageModifier[] hullResistances;

    [Header("Kalkan Dirençleri (maxShield > 0 ise geçerli)")]
    public DamageModifier[] shieldResistances;

    [Header("Kalkan Davranışı")]
    [Tooltip("Kalkanın şarj hızı (HP/sn).")]
    public float shieldRechargeRate = 5f;

    [Tooltip("Son hasardan sonra şarjın başlaması için beklenen süre (sn).")]
    public float shieldRechargeDelay = 4f;

    [Tooltip("0 = KÜRESEL kalkan (her yönden emer, gövdeyle aynı collider). " +
             ">0 = geminin ÖNÜNDE bu açıda bir YAY: yalnızca yaydan giren mermi " +
             "emilir, yandan/arkadan gelen doğrudan gövdeye ulaşır. Yönlü kalkan " +
             "oyuncuya 'ya del ya kenarından dolan' seçimi verir.")]
    public float shieldArcDegrees = 0f;

    [Tooltip("Yayın dış yarıçapı (dünya birimi). shieldArcDegrees > 0 ise geçerli.")]
    public float shieldArcRadius = 1.1f;

    /// <summary>Kalkan yönlü mü? Gövdeye isabet eden mermi kalkanı ATLAR.</summary>
    public bool HasDirectionalShield => shieldArcDegrees > 0f && maxShield > 0f;

    /// <summary>
    /// Bu tip hayattayken dalga "temizlendi" sayılabilir mi?
    ///
    /// Bariyer hiç hasar vermez; onun ölmesini beklemek leveli hiçbir şeyin
    /// olmadığı bir bekleyişte kilitler. Üstelik kalkanı boşalınca çekilip şarj
    /// oluyor, yani oyuncu onu köşeye sıkıştıramıyor bile. Dalga ilerlemesi
    /// TEHDİT üretenlere bakar.
    /// </summary>
    public bool BlocksWaveClear => role != EnemyRole.Barrier;

    /// <summary>
    /// Tek başına bir dalga oluşturabilir mi?
    ///
    /// Hayır: siper gemisinin bütün anlamı ARKASINDAKİLERE siper olmasıdır.
    /// Yalnız gelen bir bariyer, oyuncunun ateş hattını kapatan ama hiçbir
    /// baskı üretmeyen bir engelden ibaret kalır — bir olay değil, bir gecikme.
    /// </summary>
    public bool RequiresEscort => role == EnemyRole.Barrier;

    /// <summary>
    /// Destek gemisi mi (Muhafız, Besleyici)? Silahsızdır, kendi başına hiçbir
    /// baskı üretmez; bütün işi korunan gemiyi güçlendirmektir. Refakat gerektirir
    /// ve refakat SAYILMAZ — iki Muhafız birbirini koruyarak dalga oluşturamaz.
    /// </summary>
    public bool IsSupport => movementKind == EnemyMovementKind.Support;

    /// <summary>
    /// Başka gemileri koruyarak dalga kurabilir mi? Siper gemileri ve destek
    /// gemileri koruyamaz — ikisi de refakat İSTER.
    /// </summary>
    public bool CountsAsEscort => !RequiresEscort && !IsSupport;

    /// <summary>
    /// Bu destek gemisi şu gemiyi koruyabilir mi — hem arkasına hizalanma hem
    /// etki için aynı soru. Destek destek korumaz; Besleyici yalnızca kalkanı
    /// olanı korur, çünkü kalkansız gemiye dalgasının hiçbir etkisi yok.
    /// </summary>
    public bool CanSupport(EnemyTypeData other) =>
        other != null && !other.IsSupport && (shieldPulse <= 0f || other.maxShield > 0f);

    /// <summary>
    /// Dalga kurulurken seçilebilir mi? <paramref name="hasEscort"/> = dalgada
    /// refakat sayılan bir gemi var, <paramref name="hasShielded"/> = dalgada
    /// kalkanlı ve destek olmayan bir gemi var. Kural gemi tipinin kendisine ait,
    /// kampanyanın dalga dolumu ve serbest mod aynı soruyu buradan sorar.
    /// </summary>
    public bool EscortSatisfied(bool hasEscort, bool hasShielded)
    {
        if (shieldPulse > 0f)            return hasShielded;
        if (RequiresEscort || IsSupport) return hasEscort;
        return true;
    }

    // ── Özel davranışlar ──────────────────────────────────────────────────────
    // Her biri oyuncunun bir sistemine baskı yapar; süs değildir.

    [Header("Özel Davranışlar")]
    [Tooltip("Jammer: menzilindeyken oyuncunun jeneratör üretimini bu oranda düşürür " +
             "(0–1). Enerji bütçesini hedef alır — öncelik hedeflemeyi zorunlu kılar.")]
    [Range(0f, 1f)] public float energyDrain = 0f;
    [Tooltip("Jammer etkisinin menzili (birim).")]
    public float energyDrainRange = 7f;

    [Tooltip("Phantom: bu periyotta bir vurulamaz hale gelir (saniye). 0 = kapalı. " +
             "Sürekli DPS yerine burst ödüllendirir.")]
    public float phaseInterval = 0f;
    [Tooltip("Vurulamazlık süresi (saniye).")]
    public float phaseDuration = 2f;

    [Tooltip("Splitter: ölünce bu tipten iki tane çıkar. Alan hasarı talebi yaratır.")]
    public EnemyTypeData splitInto;
    [Tooltip("Bölünen parçaların HP oranı.")]
    public float splitHpRatio = 0.5f;

    [Tooltip("Regenerator: menzilindeki düşmanları saniyede bu kadar onarır. " +
             "DPS eşiği yaratır — yavaş build duvara çarpar.")]
    public float repairAura = 0f;
    public float repairAuraRange = 5f;

    [Tooltip("Muhafız: menzilindeki DİĞER düşmanlara bu kadar zırh ekler. " +
             "Üst üste binmez — birden fazla auranın içindeki gemi en yükseğini " +
             "alır. Kalabalığı Point Defence/flak yemi olmaktan çıkarıp öncelik " +
             "hedefleme sınavına çevirir.")]
    public float armorAura = 0f;
    public float armorAuraRange = 4.5f;

    [Tooltip("Besleyici: her dalgada ulaştığı kalkanlı gemiyi MAKSİMUM kalkanının " +
             "bu oranı kadar doldurur (0–1). Hedefin kendi şarj gecikmesini beklemez. " +
             "0 = kapalı.")]
    [Range(0f, 1f)] public float shieldPulse = 0f;
    [Tooltip("İki dalga arası süre (sn).")]
    public float shieldPulseInterval = 2f;
    [Tooltip("Dalganın ulaştığı en uzak mesafe (birim).")]
    public float shieldPulseRange = 4.5f;

    // ── Runtime factory metodları ─────────────────────────────────────────────

    /// <summary>
    /// Tipin fabrika tanımı, adından. Kayıttan geri kurulan düşmanın sayıları
    /// kayıttan gelir; buradan yalnızca kayda yazılamayan nesne referansları
    /// (<see cref="splitInto"/>) alınır. Bilinmeyen ad null döner.
    /// </summary>
    public static EnemyTypeData ByName(string typeName) => typeName switch
    {
        "Swarm"       => CreateSwarm(),
        "Armored"     => CreateArmored(),
        "Shield"      => CreateShield(),
        "Bomber"      => CreateBomber(),
        "Interceptor" => CreateInterceptor(),
        "Artillery"   => CreateArtillery(),
        "Jammer"      => CreateJammer(),
        "Phantom"     => CreatePhantom(),
        "Regenerator" => CreateRegenerator(),
        "Leech"       => CreateLeech(),
        "Barrier"     => CreateBarrier(),
        "Splitter"    => CreateSplitter(),
        "Juggernaut"  => CreateJuggernaut(),
        "BombRunner"  => CreateBombRunner(),
        "Bastion"     => CreateBastion(),
        "Warden"      => CreateWarden(),
        "Conduit"     => CreateConduit(),
        _             => null,
    };
    // Editor'da SO asset oluşturulmadan önce oyunun çalışmasını sağlar.

    public static EnemyTypeData CreateSwarm()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Swarm";
        d.displayName   = "enemy.type.swarm";
        d.role          = EnemyRole.Vanguard;
        d.threatScore   = 1;
        d.maxHP         = 20f;
        // Hız 3 -> 2.4 (%20) -> 2.76 (%15 geri). %20 fazla kaçmış: 3
        // birim/sn'de kadrajı 7 saniyede geçen Swarm 2.4'te 8.75 saniye
        // sürüyordu ve bir tehditten çok bir engel gibi duruyordu. Kalan %8
        // kesinti nişan almayı öğrenmeye yetiyor; fazlası kalabalıkta
        // okunmuyor, çünkü Swarm sahaya HER ZAMAN sürü hâlinde gelir.
        // mass 1 olduğu için enginePower doğrudan hızdır.
        d.mass          = 1f;   d.enginePower   = 2.76f;
        d.bodyWidth     = 60;   d.bodyHeight    = 20;   d.sizeOrder = 8;
        d.bodyColor     = new Color(0.9f, 0.20f, 0.20f);
        d.barrelColor   = new Color(0.7f, 0.15f, 0.15f);
        d.movementKind  = EnemyMovementKind.Strafe;
        d.engageRange   = 7f;   d.fireRange     = 6.5f;
        d.orbitRadius   = 3.5f; d.engageDuration = 4f;
        d.agility       = 1.5f; d.grip          = 0.95f;  // küçük ve kıvrak: dar kavis, savrulmaz
        d.evasionAngle  = 18f;  d.evasionPeriod = 1.4f;  // hızlı, titrek imza
        d.escapeAngle   = 40f;
        d.weaponKind    = EnemyWeaponKind.Kinetic;
        d.fireDamage    = 3f;   d.fireRate      = 5f;   d.bulletSpeed = 6f;
        d.hullResistances = new[]
        {
            new DamageModifier { weaponType = WeaponType.Laser, multiplier = 1.5f },
        };
        return d;
    }

    public static EnemyTypeData CreateArmored()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Armored";
        d.displayName   = "enemy.type.armored";
        d.role          = EnemyRole.Rear;
        // Tehdit 4 → 9 (bkz. CLAUDE.md "Tehdit Puanı — Formül"). Eski değer HAM
        // HP'ye bakılarak konmuştu (80 = 4× Swarm) ve geminin bütün kimliğini,
        // kinetik ×0.3 direncini yok sayıyordu: 5.6 dayanıklılık × 5.2 hasar.
        // Direnç primi +2 — bir silaha karşı neredeyse bağışık olmak, oyuncuyu
        // SİLAH DEĞİŞTİRMEYE zorlar; bu ayrı bir maliyettir.
        d.threatScore   = 14;   // denge r19
        d.maxHP         = 80f;
        d.mass          = 5f;   d.enginePower   = 7.5f;
        d.bodyWidth     = 80;   d.bodyHeight    = 55;   d.sizeOrder = 3;
        d.bodyColor     = new Color(0.42f, 0.45f, 0.50f);
        d.barrelColor   = new Color(0.40f, 0.40f, 0.45f);
        d.movementKind  = EnemyMovementKind.HoverFire;
        d.engageRange   = 5f;   d.fireRange     = 5f;
        d.orbitRadius   = 4f;   d.engageDuration = 8f;
        d.agility       = 0.55f; d.grip         = 0.72f;  // hantal: geniş kavis, belirgin savrulma
        d.evasionAngle  = 6f;   d.evasionPeriod = 3.4f;  // ağır gemi, yayvan ve az
        d.escapeAngle   = 30f;  // hantal — çaprazı da az
        d.weaponKind    = EnemyWeaponKind.Cannon;
        d.fireDamage    = 15f;  d.fireRate      = 6f;   d.bulletSpeed = 2f;
        d.hullResistances = new[]
        {
            new DamageModifier { weaponType = WeaponType.Kinetic, multiplier = 0.30f },
            new DamageModifier { weaponType = WeaponType.Plasma,  multiplier = 1.80f },
        };
        return d;
    }

    public static EnemyTypeData CreateShield()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Shield";
        d.displayName   = "enemy.type.shield";
        d.role          = EnemyRole.Center;
        d.threatScore   = 12;   // denge r19
        d.maxHP         = 50f;  d.maxShield     = 40f;
        d.mass          = 3f;   d.enginePower   = 6f;
        d.bodyWidth     = 70;   d.bodyHeight    = 50;   d.sizeOrder = 5;
        d.bodyColor     = new Color(0.25f, 0.35f, 0.85f);
        d.barrelColor   = new Color(0.15f, 0.20f, 0.70f);
        d.movementKind  = EnemyMovementKind.Charge;
        d.engageRange   = 5.5f; d.fireRange     = 4.5f;
        d.orbitRadius   = 3.5f; d.engageDuration = 5f;
        d.agility       = 0.85f; d.grip         = 0.85f;  // orta sınıf: dengeli kavis
        d.evasionAngle  = 12f;  d.evasionPeriod = 2.2f;
        d.escapeAngle   = 40f;
        d.weaponKind    = EnemyWeaponKind.Laser;
        d.fireDamage    = 6f;   d.fireRate      = 3f;   d.bulletSpeed = 3.5f;
        d.shieldResistances = new[]
        {
            new DamageModifier { weaponType = WeaponType.Kinetic, multiplier = 1.5f  },
            new DamageModifier { weaponType = WeaponType.Laser,   multiplier = 0.25f },
        };
        return d;
    }

    public static EnemyTypeData CreateBomber()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Bomber";
        d.displayName   = "enemy.type.bomber";
        d.role          = EnemyRole.Flank;
        d.threatScore   = 7;   // denge r19
        d.maxHP         = 10f;
        d.mass          = 2f;   d.enginePower   = 8f;
        d.bodyWidth     = 44;   d.bodyHeight    = 12;   d.sizeOrder = 6;
        d.bodyColor     = new Color(0.9f, 0.50f, 0.10f);
        d.movementKind  = EnemyMovementKind.AttackRun;
        d.engageRange   = 8f;   d.fireRange     = 2.5f;
        d.agility       = 1.15f; d.grip         = 0.93f;  // hızlı avcı: dalışta geniş, frende dar kavis
        d.evasionAngle  = 15f;  d.evasionPeriod = 1.7f;  // hızlı avcı
        d.escapeAngle   = 40f;
        d.weaponKind    = EnemyWeaponKind.ComponentBurst;
        d.fireDamage    = 2f;   d.fireRate      = 1.8f; d.bulletSpeed = 2.25f;
        return d;
    }

    // ── Bölüm 5+ tipleri ──────────────────────────────────────────────────────
    // Her yeni tip oyuncunun bir sistemine baskı yapar. Sırayla açılırlar;
    // hangi bölümde geldikleri ChapterData'da tanımlıdır.

    /// <summary>Avcı — çok hızlı, kırılgan, kaçamak. Turret hedeflemesini zorlar.</summary>
    public static EnemyTypeData CreateInterceptor()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Interceptor";
        d.displayName   = "enemy.type.interceptor";
        d.role          = EnemyRole.Vanguard;
        d.threatScore   = 6;   // denge r19
        d.maxHP         = 25f;
        d.mass          = 0.8f; d.enginePower   = 5.5f;
        d.bodyWidth     = 52;   d.bodyHeight    = 18;   d.sizeOrder = 8;
        d.hitboxWidth   = 40;   d.hitboxHeight  = 14;
        d.bodyColor     = new Color(0.95f, 0.75f, 0.20f);
        d.barrelColor   = new Color(0.75f, 0.55f, 0.10f);
        d.movementKind  = EnemyMovementKind.Strafe;
        d.engageRange   = 8f;   d.fireRange     = 7f;
        d.orbitRadius   = 4f;   d.engageDuration = 3.5f;
        d.agility       = 1.8f; d.grip          = 0.97f;
        d.evasionAngle  = 26f;  d.evasionPeriod = 1.1f;
        d.escapeAngle   = 55f;
        d.weaponKind    = EnemyWeaponKind.Kinetic;
        d.fireDamage    = 4f;   d.fireRate      = 3.5f; d.bulletSpeed = 7f;
        return d;
    }

    /// <summary>Obüs — uzaktan döver, yaklaşmayı zorunlu kılar.</summary>
    public static EnemyTypeData CreateArtillery()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Artillery";
        d.displayName   = "enemy.type.artillery";
        d.role          = EnemyRole.Rear;
        d.threatScore   = 26;   // denge r19
        d.maxHP         = 60f;
        d.armor         = 3f;
        d.mass          = 6f;   d.enginePower   = 6f;
        d.bodyWidth     = 86;   d.bodyHeight    = 46;   d.sizeOrder = 3;
        d.hitboxWidth   = 74;   d.hitboxHeight  = 38;
        d.bodyColor     = new Color(0.35f, 0.42f, 0.30f);
        d.barrelColor   = new Color(0.28f, 0.34f, 0.24f);
        d.movementKind  = EnemyMovementKind.HoverFire;
        d.engageRange   = 11f;  d.fireRange     = 10.5f;
        d.orbitRadius   = 8f;   d.engageDuration = 10f;
        d.agility       = 0.45f; d.grip         = 0.70f;
        d.evasionAngle  = 4f;   d.evasionPeriod = 4f;
        d.escapeAngle   = 20f;
        d.weaponKind    = EnemyWeaponKind.Cannon;
        d.fireDamage    = 26f;  d.fireRate      = 7f;   d.bulletSpeed = 1.8f;
        return d;
    }

    /// <summary>Karıştırıcı — enerji üretimini kısar. Enerji bütçesini hedef alır.</summary>
    public static EnemyTypeData CreateJammer()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Jammer";
        d.displayName   = "enemy.type.jammer";
        d.role          = EnemyRole.Center;
        d.threatScore   = 24;   // denge r19
        d.maxHP         = 55f;  d.maxShield     = 30f;
        d.mass          = 3.5f; d.enginePower   = 6f;
        d.bodyWidth     = 66;   d.bodyHeight    = 52;   d.sizeOrder = 5;
        d.bodyColor     = new Color(0.55f, 0.25f, 0.75f);
        d.barrelColor   = new Color(0.40f, 0.18f, 0.60f);
        d.movementKind  = EnemyMovementKind.HoverFire;
        d.engageRange   = 7f;   d.fireRange     = 6.5f;
        d.orbitRadius   = 5.5f; d.engageDuration = 9f;
        d.agility       = 0.8f; d.grip          = 0.85f;
        d.evasionAngle  = 10f;  d.evasionPeriod = 2.6f;
        d.escapeAngle   = 35f;
        d.weaponKind    = EnemyWeaponKind.Laser;
        d.fireDamage    = 7f;   d.fireRate      = 4f;   d.bulletSpeed = 4f;
        d.energyDrain      = 0.40f;
        d.energyDrainRange = 7f;
        d.shieldResistances = new[]
        {
            new DamageModifier { weaponType = WeaponType.Kinetic, multiplier = 1.5f  },
            new DamageModifier { weaponType = WeaponType.Laser,   multiplier = 0.25f },
        };
        return d;
    }

    /// <summary>Hayalet — periyodik vurulamazlık. Sürekli DPS yerine burst ister.</summary>
    public static EnemyTypeData CreatePhantom()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Phantom";
        d.displayName   = "enemy.type.phantom";
        d.role          = EnemyRole.Flank;
        d.threatScore   = 17;   // denge r19
        d.maxHP         = 45f;
        d.mass          = 1.6f; d.enginePower   = 5f;
        d.bodyWidth     = 58;   d.bodyHeight    = 30;   d.sizeOrder = 7;
        d.bodyColor     = new Color(0.45f, 0.80f, 0.78f);
        d.barrelColor   = new Color(0.30f, 0.60f, 0.58f);
        d.movementKind  = EnemyMovementKind.Strafe;
        d.engageRange   = 7f;   d.fireRange     = 6f;
        d.orbitRadius   = 4.5f; d.engageDuration = 5f;
        d.agility       = 1.3f; d.grip          = 0.92f;
        d.evasionAngle  = 20f;  d.evasionPeriod = 1.8f;
        d.escapeAngle   = 45f;
        d.weaponKind    = EnemyWeaponKind.Laser;
        d.fireDamage    = 9f;   d.fireRate      = 3f;   d.bulletSpeed = 4.5f;
        d.phaseInterval = 4.5f; d.phaseDuration = 2f;
        return d;
    }

    /// <summary>Onarıcı — çevresini tamir eder. DPS eşiği yaratır.</summary>
    public static EnemyTypeData CreateRegenerator()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Regenerator";
        d.displayName   = "enemy.type.regenerator";
        d.role          = EnemyRole.Rear;
        d.threatScore   = 22;   // denge r19
        d.maxHP         = 90f;
        d.armor         = 4f;
        d.mass          = 5f;   d.enginePower   = 6f;
        d.bodyWidth     = 78;   d.bodyHeight    = 58;   d.sizeOrder = 4;
        d.hitboxWidth   = 68;   d.hitboxHeight  = 50;
        d.bodyColor     = new Color(0.25f, 0.70f, 0.40f);
        d.barrelColor   = new Color(0.18f, 0.52f, 0.30f);
        d.movementKind  = EnemyMovementKind.HoverFire;
        d.engageRange   = 6f;   d.fireRange     = 5.5f;
        d.orbitRadius   = 5f;   d.engageDuration = 10f;
        d.agility       = 0.6f; d.grip          = 0.78f;
        d.evasionAngle  = 6f;   d.evasionPeriod = 3.2f;
        d.escapeAngle   = 25f;
        d.weaponKind    = EnemyWeaponKind.Laser;
        d.fireDamage    = 8f;   d.fireRate      = 5f;   d.bulletSpeed = 3.5f;
        d.repairAura      = 6f;
        d.repairAuraRange = 5f;
        return d;
    }

    /// <summary>Sülük — komponentlere yapışır. Point Defence talebi yaratır.</summary>
    public static EnemyTypeData CreateLeech()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Leech";
        d.displayName   = "enemy.type.leech";
        d.role          = EnemyRole.Flank;
        d.threatScore   = 11;   // denge r19
        d.maxHP         = 30f;
        d.mass          = 1.2f; d.enginePower   = 6.5f;
        d.bodyWidth     = 40;   d.bodyHeight    = 22;   d.sizeOrder = 7;
        d.hitboxWidth   = 32;   d.hitboxHeight  = 18;
        d.bodyColor     = new Color(0.60f, 0.85f, 0.25f);
        d.barrelColor   = new Color(0.45f, 0.65f, 0.18f);
        d.movementKind  = EnemyMovementKind.Approach;
        d.engageRange   = 8f;   d.fireRange     = 2.2f;
        d.agility       = 1.35f; d.grip         = 0.94f;
        d.evasionAngle  = 14f;  d.evasionPeriod = 1.5f;
        d.escapeAngle   = 45f;
        d.weaponKind    = EnemyWeaponKind.ComponentBurst;
        d.fireDamage    = 3f;   d.fireRate      = 1.4f; d.bulletSpeed = 2.5f;
        return d;
    }

    /// <summary>
    /// Bariyer — silahsız, yalnızca yön duyarlı bir yay kalkanı taşır.
    ///
    /// Ana geminin önüne park eder ve arkasındaki filoya siper olur. Hiç hasar
    /// vermez; tehdidi TAMAMEN dolaylıdır — oyuncunun ateş hattını kapatır.
    /// Oyuncunun üç cevabı var ve üçü de gerçek bir karar:
    ///   1. Kalkanı del (kinetik ×1.5, lazer ×0.25 — silah seçimi belirleyici)
    ///   2. Yayın kenarından dolan: gövdesi savunmasız, HP'si düşük
    ///   3. Yok say ve arkasındakileri vur — ama mermilerin yayda erir
    ///
    /// Kalkanı boşalınca kaçar, dolunca geri gelir: oyuncuya bir PENCERE açar.
    /// O pencereyi görmek ve kullanmak öğrenilebilir bir beceridir.
    /// </summary>
    public static EnemyTypeData CreateBarrier()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Barrier";
        d.displayName   = "enemy.type.barrier";
        d.role          = EnemyRole.Barrier;
        // Tehdit 8'di ve bir DALGANIN bütçesi 8'e ulaşana kadar hiç seçilemiyordu:
        // gerçek ilk çıkışı ~level 40'tı. 3'e indi — refakat kuralı yüzünden
        // dalgada önce başka bir gemi seçilmesi gerektiği için etkin eşik 1+3=4,
        // bunu bölüm 2'nin son dalgaları (level 12+) karşılıyor.
        d.threatScore   = 7;
        // Gövde kasten kırılgan: yayın kenarından dolanmak gerçekten ödüllendirmeli
        d.maxHP         = 40f;
        d.maxShield     = 170f;
        d.mass          = 4f;   d.enginePower   = 6f;
        d.bodyWidth     = 46;   d.bodyHeight    = 62;   d.sizeOrder = 4;
        d.hitboxWidth   = 40;   d.hitboxHeight  = 54;
        d.bodyColor     = new Color(0.40f, 0.62f, 0.78f);
        d.barrelColor   = new Color(0.30f, 0.48f, 0.62f);
        d.movementKind  = EnemyMovementKind.Screen;
        // engageRange = ana geminin önünde duracağı mesafe
        d.engageRange   = 5.5f; d.fireRange     = 0f;
        d.agility       = 0.7f; d.grip          = 0.8f;
        d.evasionAngle  = 5f;   d.evasionPeriod = 3f;
        d.escapeAngle   = 35f;
        d.weaponKind    = EnemyWeaponKind.None;
        d.fireDamage    = 0f;   d.fireRate      = 0f;   d.bulletSpeed = 0f;
        // Kalkan güçlü VE hızlı şarj olur — geri gelmesi kısa sürsün ki
        // "pencere" mekaniği yaşasın, oyuncu bir kez kırıp unutmasın.
        // İkisi de levelle ÖLÇEKLENİR (EnemySpawner.ApplyScaling): kalkan ve şarj
        // aynı çarpanı aldığı için dolma süresi kampanya boyunca sabit kalır,
        // yani pencerenin uzunluğu değişmez, yalnızca kırmak zorlaşır.
        d.shieldRechargeRate  = 24f;
        d.shieldRechargeDelay = 2.5f;
        // Yay: daha geniş yarıçaplı bir dairenin parçası (daha yatık) ve
        // toplam açıklığı biraz dar. Kiriş 2.17 -> 3.06 birim, yani %41 büyük.
        d.shieldArcDegrees    = 100f;
        d.shieldArcRadius     = 2.0f;
        d.shieldResistances = new[]
        {
            new DamageModifier { weaponType = WeaponType.Kinetic, multiplier = 1.5f  },
            new DamageModifier { weaponType = WeaponType.Laser,   multiplier = 0.25f },
        };
        return d;
    }

    /// <summary>Bölünen — ölünce ikiye ayrılır. Alan hasarı talebi yaratır.</summary>
    public static EnemyTypeData CreateSplitter()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Splitter";
        d.displayName   = "enemy.type.splitter";
        d.role          = EnemyRole.Center;
        d.threatScore   = 20;   // denge r19
        d.maxHP         = 70f;
        d.mass          = 3f;   d.enginePower   = 5f;
        d.bodyWidth     = 72;   d.bodyHeight    = 54;   d.sizeOrder = 5;
        d.bodyColor     = new Color(0.85f, 0.35f, 0.55f);
        d.barrelColor   = new Color(0.65f, 0.25f, 0.42f);
        d.movementKind  = EnemyMovementKind.Charge;
        d.engageRange   = 6f;   d.fireRange     = 5f;
        d.orbitRadius   = 4f;   d.engageDuration = 6f;
        d.agility       = 0.75f; d.grip         = 0.84f;
        d.evasionAngle  = 10f;  d.evasionPeriod = 2.4f;
        d.escapeAngle   = 35f;
        d.weaponKind    = EnemyWeaponKind.Kinetic;
        d.fireDamage    = 9f;   d.fireRate      = 4f;   d.bulletSpeed = 5f;
        d.splitInto     = CreateSwarm();
        d.splitHpRatio  = 0.5f;
        return d;
    }

    /// <summary>Kaleci — çok yüksek zırh. Zırh eşiğinin doruk testi; Sv9–10 şart.</summary>
    public static EnemyTypeData CreateJuggernaut()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Juggernaut";
        d.displayName   = "enemy.type.juggernaut";
        d.role          = EnemyRole.Center;
        d.threatScore   = 92;   // denge r19
        d.maxHP         = 200f;
        d.armor         = 12f;
        d.mass          = 10f;  d.enginePower   = 9f;
        d.bodyWidth     = 110;  d.bodyHeight    = 72;   d.sizeOrder = 2;
        d.hitboxWidth   = 98;   d.hitboxHeight  = 64;
        d.bodyColor     = new Color(0.30f, 0.32f, 0.36f);
        d.barrelColor   = new Color(0.24f, 0.26f, 0.30f);
        d.movementKind  = EnemyMovementKind.Charge;
        d.engageRange   = 5.5f; d.fireRange     = 5f;
        d.orbitRadius   = 4f;   d.engageDuration = 12f;
        d.agility       = 0.35f; d.grip         = 0.65f;
        d.evasionAngle  = 3f;   d.evasionPeriod = 4.5f;
        d.escapeAngle   = 15f;
        d.weaponKind    = EnemyWeaponKind.Cannon;
        d.fireDamage    = 22f;  d.fireRate      = 5f;   d.bulletSpeed = 2.2f;
        d.hullResistances = new[]
        {
            new DamageModifier { weaponType = WeaponType.Kinetic, multiplier = 0.60f },
            new DamageModifier { weaponType = WeaponType.Plasma,  multiplier = 1.40f },
        };
        return d;
    }

    /// <summary>
    /// Tabya — oyunun en ağır zırhı (20). Levelden gelen taban zırh
    /// kaldırıldıktan sonra zırh eşiğinin asıl sınavı: 10 hasarlı raylı top
    /// atış başına 1 geçirir, Sv10 raylı top (93) 73, nükleer başlık (110) 90.
    /// Flak'in (12) ve Point Defence'in (8) doğal cevabıdır.
    ///
    /// İKİNCİ İŞİ YAPISAL: kompozisyon alfasının AĞIR ucunu açar. Havuzun en
    /// pahalısı Kaleci (27) iken "seyrek ve ağır" bir dalga kurulamıyordu;
    /// 55 puanlık bir gemi bütçenin büyük bir dilimini tek başına yer.
    ///
    /// Direnç YOK — kimliği zırh. Kaleci'nin kinetik direnci ile üst üste
    /// binseydi raylı top hiç işlemezdi; zırh yeterince net bir mesaj.
    ///
    /// TEHDİT FORMÜLDEN (bkz. CLAUDE.md "Tehdit Puanı — Formül"):
    ///   dayanıklılık 400 / 17.47 = 22.9 · DPS 5.0 / 0.6 = 8.33
    ///   0.234 × 22.9 × 9.33 = 50.0, yetenek +5 (zırh 20; Kaleci'nin 12'si +3)
    /// </summary>
    public static EnemyTypeData CreateBastion()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Bastion";
        d.displayName   = "enemy.type.bastion";
        d.role          = EnemyRole.Center;
        d.threatScore   = 194;   // denge r19
        d.maxHP         = 400f;
        d.armor         = 20f;
        d.mass          = 14f;  d.enginePower   = 10f;
        d.bodyWidth     = 130;  d.bodyHeight    = 84;   d.sizeOrder = 1;
        d.hitboxWidth   = 118;  d.hitboxHeight  = 76;
        d.bodyColor     = new Color(0.36f, 0.33f, 0.28f);
        d.barrelColor   = new Color(0.28f, 0.26f, 0.22f);
        // Kaleci üstüne SÜRER (Charge); Tabya menzilde DURUR. Aynı rol iki kez
        // olmasın: biri ezerek gelen duvar, öteki mevzi tutan kale.
        d.movementKind  = EnemyMovementKind.HoverFire;
        d.engageRange   = 7f;   d.fireRange     = 6f;
        d.orbitRadius   = 5f;   d.engageDuration = 14f;
        d.agility       = 0.3f; d.grip          = 0.6f;
        d.evasionAngle  = 2f;   d.evasionPeriod = 5f;
        d.escapeAngle   = 10f;
        d.weaponKind    = EnemyWeaponKind.Cannon;
        d.fireDamage    = 30f;  d.fireRate      = 6f;   d.bulletSpeed = 2f;
        return d;
    }

    /// <summary>
    /// Muhafız — menzilindeki diğer gemilere +6 zırh verir. Onarıcı'nın zırh
    /// eşleniği: o HP'yi geri getirir, bu HP'nin gitmesini zorlaştırır.
    ///
    /// Kalabalık temasıyla çarpışır: tek başına PD ve flak yemi olan bir Swarm
    /// sürüsü, başında bir Muhafız varsa o silahları etkisiz kılar (PD 8 → 2,
    /// flak 12 → 6 hasar). Sürü bir "çok sayıda kolay hedef" olmaktan çıkıp
    /// ÖNCELİK HEDEFLEME sınavına döner — Karıştırıcı'nın enerjiye yaptığını
    /// zırha yapar.
    ///
    /// +6, +8 DEĞİL: +8 başlangıç raylı topunu (10) %80 kesiyor ve korunan
    /// sürüyü başlangıç donanımına karşı neredeyse ölümsüz yapıyordu.
    ///
    /// Kendisi korunmaz ve kırılgandır (70 HP) — öncelik hedefi olduğu açık
    /// olmalı. SİLAHSIZDIR (bkz. <see cref="EnemyMovementKind.Support"/>): en
    /// yakın gemiye bağlanıp onun arkasında durur, yalnız kalınca uzaklaşır.
    ///
    /// TEHDİT FORMÜLDEN: dayanıklılık 70 / 17.47 = 4.0 · DPS 0
    ///   0.234 × 4.0 × 1 = 0.9, yetenek +7 (Onarıcı'nın aurasıyla aynı) → 8
    /// </summary>
    public static EnemyTypeData CreateWarden()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Warden";
        d.displayName   = "enemy.type.warden";
        d.role          = EnemyRole.Rear;
        d.threatScore   = 9;   // denge r19
        d.maxHP         = 70f;
        d.armor         = 2f;
        SetSupportFlight(d);
        d.bodyWidth     = 70;   d.bodyHeight    = 52;   d.sizeOrder = 4;
        d.bodyColor     = new Color(0.80f, 0.66f, 0.24f);
        d.barrelColor   = new Color(0.62f, 0.50f, 0.18f);
        d.armorAura      = 6f;
        d.armorAuraRange = 4.5f;
        return d;
    }

    /// <summary>
    /// Besleyici — kalkan destek gemisi. Muhafız'ın kalkan eşleniği: 2 sn'de bir
    /// yaydığı dalga, ulaştığı her kalkanlı gemiyi maksimum kalkanının %20'si
    /// kadar doldurur. Kalkanı olmayan gemiye etkisi yoktur, onları takip de etmez.
    ///
    /// Dolum hedefin şarj gecikmesini BEKLEMEZ — bütün anlamı bu. Kalkanı delmek
    /// için dövülen bir gemi normalde ateş kesilene kadar şarj olmaz; Besleyici
    /// o sırada da doldurur, yani kalkan kırmak artık bir yarış.
    ///
    /// Aynı gemiyi birden fazla Besleyici art arda dolduramaz
    /// (bkz. EnemyBot.ReceiveShieldPulse): iki Besleyici bir Kalkan'ı
    /// ölümsüz yapmamalı.
    ///
    /// TEHDİT FORMÜLDEN: dayanıklılık 60 / 17.47 = 3.4 · DPS 0
    ///   0.234 × 3.4 × 1 = 0.8, yetenek +7 (Onarıcı ve Muhafız ile aynı) → 8
    /// </summary>
    public static EnemyTypeData CreateConduit()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "Conduit";
        d.displayName   = "enemy.type.conduit";
        d.role          = EnemyRole.Rear;
        d.threatScore   = 9;   // denge r19
        d.maxHP         = 60f;
        SetSupportFlight(d);
        d.bodyWidth     = 64;   d.bodyHeight    = 56;   d.sizeOrder = 4;
        d.bodyColor     = new Color(0.36f, 0.62f, 0.78f);
        d.barrelColor   = new Color(0.26f, 0.46f, 0.60f);
        d.shieldPulse         = 0.20f;
        d.shieldPulseInterval = 2f;
        d.shieldPulseRange    = 4.5f;
        return d;
    }

    /// <summary>
    /// İki destek gemisinin ORTAK uçuşu ve silahsızlığı. Hız 2.0: korunan gemiye
    /// yetişebilmeli — Kalkan (2.0) ile aynı, Karıştırıcı'dan (1.7) hızlı,
    /// Swarm'ın (2.76) gerisinde. Salınım kapalı değil ama küçük; destek gemisi kaçamak değil,
    /// SAKLANAN bir gemidir.
    /// </summary>
    static void SetSupportFlight(EnemyTypeData d)
    {
        d.mass          = 4f;   d.enginePower   = 8f;
        d.movementKind  = EnemyMovementKind.Support;
        d.engageRange   = 0f;   d.fireRange     = 0f;
        d.agility       = 0.7f; d.grip          = 0.8f;
        d.evasionAngle  = 8f;   d.evasionPeriod = 2.8f;
        d.escapeAngle   = 30f;
        d.weaponKind    = EnemyWeaponKind.None;
        d.fireDamage    = 0f;   d.fireRate      = 0f;   d.bulletSpeed = 0f;
    }

    public static EnemyTypeData CreateBombRunner()
    {
        var d = CreateInstance<EnemyTypeData>();
        d.name          = "BombRunner";
        d.displayName   = "enemy.type.bombRunner";
        d.role          = EnemyRole.Flank;
        d.threatScore   = 41;   // denge r19
        d.maxHP         = 35f;
        d.mass          = 2f;   d.enginePower   = 5f;
        d.bodyWidth     = 65;   d.bodyHeight    = 45;   d.sizeOrder = 6;
        d.bodyColor     = new Color(0.85f, 0.45f, 0.05f);
        d.barrelColor   = new Color(0.70f, 0.35f, 0.05f);
        d.movementKind  = EnemyMovementKind.BombRun;
        d.agility       = 0.6f; d.grip          = 0.8f;
        d.evasionAngle  = 0f;   // düz hat bomba koşusu — salınım ve kaçış yok
        d.escapeAngle   = 0f;
        d.weaponKind    = EnemyWeaponKind.None;
        d.fireDamage    = 30f;
        d.fireRate      = 2.5f;
        d.bulletSpeed   = 2.5f;
        return d;
    }
}
