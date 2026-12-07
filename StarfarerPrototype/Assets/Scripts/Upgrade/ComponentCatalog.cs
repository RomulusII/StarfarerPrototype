using UnityEngine;

/// <summary>
/// Oyundaki tüm komponent tanımlarının TEK sahibi. "Ne var ve kaça" sorusunun
/// cevabı buradadır.
///
/// Katman ayrımı:
///   ComponentCatalog — ne var, kaça
///   ShipLoadout      — oyuncuda ne kurulu (14 slot, kur/sat)
///   UpgradeUI        — bunlar nasıl gösteriliyor
///
/// TIER ZİNCİRLERİ KALDIRILDI. Her komponentin tek sürümü vardır; ilerleme
/// yalnızca stat seviyelerinden gelir (0–10). Değerler eski zincirin ORTA
/// halkasından (Mk2) alınmıştır — böylece tavan neredeyse aynı yerde kalır:
///
///   eski: Mk3 statı × 1.25^8  =  Mk3 × 5.96
///   yeni: Mk2 statı × 1.25^10 =  Mk2 × 9.31
///
/// Kalkanda 1013 → 931, jeneratörde 167 → 168. Tier'ların taşıdığı güç stat
/// eğrisine devredildi, kaybolmadı.
///
/// Silah TİPLERİ ve turret uzmanlaşmaları tier değildir — duruyorlar, çünkü
/// güç değil KARAKTER seçtiriyorlar.
/// </summary>
public static class ComponentCatalog
{
    // ── Satın alınabilirler ───────────────────────────────────────────────────

    static ComponentDefinition[] _purchasable;

    /// <summary>Upgrade ekranında satılan komponentler.</summary>
    public static ComponentDefinition[] Purchasable
    {
        get
        {
            if (_purchasable != null) return _purchasable;
            _purchasable = new[]
            {
                Shield,
                Generator,
                Repair,
                Storage,
                Computer,
                TurretKinetic,
                TurretEnergy,
                TurretMissile,
            };
            return _purchasable;
        }
    }

    // ── Başlangıç donanımı ────────────────────────────────────────────────────

    /// <summary>
    /// Oyun başında bedava kurulu gelenler. Slot indeksiyle eşleşir.
    /// Bunlar mağazadakilerin ta kendisidir — ayrı bir "başlangıç sürümü" yoktur.
    /// Satılabilirler ve normal sellValue'larıyla iade verirler; oyuncu bedava
    /// geleni satıp yerine başka bir şey kurabilsin diye bilinçli bırakıldı.
    /// </summary>
    public static (ComponentDefinition def, int slot)[] StartingLoadout => new[]
    {
        (Hangar,    6),
        (Generator, 0),
        (Shield,    3),
    };

    /// <summary>
    /// Stat maliyet tabanı komponentin kendi fiyatından türer. Tier'lar varken
    /// taban zincirin SON halkasına sabitlenmişti (yoksa "Mk1'de statları maxla,
    /// sonra tier atla" 4× ucuza geliyordu). Zincir kalkınca o istismar da
    /// kalktı; taban artık tek bir orandır.
    /// </summary>
    const float StatBaseFactor = 1.5f;

    static int StatBase(int cost) => Mathf.RoundToInt(cost * StatBaseFactor);

    // ── Stat izleri ve stat fiyatı ────────────────────────────────────────────

    /// <summary>
    /// Bir komponent tipinin yükseltilebilir izleri.
    ///
    /// Liste UpgradeUI'ın içindeydi; "yükseltmeyi satın alan tek yer upgrade
    /// ekranıdır" doğru olduğu sürece orası da doğru yerdi. Artık simülasyonun
    /// sahte oyuncusu da aynı listeyi okuyor (bkz. SimShopper): iki yerde
    /// yazılsaydı biri diğerinden sapar ve simülasyon oyunda OLMAYAN bir izi
    /// satın alırdı. Etiketler de burada, çünkü komponent adı ve açıklaması da
    /// burada.
    /// </summary>
    public static (string key, string label)[] StatTracks(ComponentType type) => type switch
    {
        ComponentType.Generator  => new[] { (GeneratorComponent.ProductionKey, Loc.T("stat.production")),
                                            (GeneratorComponent.CapacitorKey,  Loc.T("stat.capacitor")) },
        ComponentType.Shield     => new[] { ("rechargeRate", Loc.T("stat.rechargeRate")),
                                            ("maxShield",    Loc.T("stat.maxShield")) },
        ComponentType.RepairUnit => new[] { ("repairRate",                    Loc.T("stat.repairRate")),
                                            (RepairUnitComponent.PlatingKey, Loc.T("stat.plating")),
                                            (RepairUnitComponent.ArmorKey,   Loc.T("stat.armor")) },
        ComponentType.Storage    => new[] { (StorageComponent.CapacityKey, Loc.T("stat.capacity")) },
        ComponentType.Turret     => new[] { ("damage",   Loc.T("stat.damage")),
                                            ("fireRate", Loc.T("stat.fireRate")),
                                            (TurretController.RangeKey, Loc.T("stat.range")) },
        ComponentType.Computer   => new[] { (ComputerComponent.LeadKey,      Loc.T("stat.lead")),
                                            (ComputerComponent.PrecisionKey, Loc.T("stat.precision")),
                                            (ComputerComponent.GuidanceKey,  Loc.T("stat.guidance")) },
        _                        => null,
    };

    /// <summary>
    /// KURULU bir komponentin şu an satın alınabilir izleri. Tipin izlerinden
    /// farkı: bazı izler komponentin durumuna bağlıdır — zırh yalnızca tek bir
    /// onarım biriminde olabilir (bkz. RepairUnitComponent.CanTakePlating).
    /// Upgrade ekranı ve simülasyon bunu sorar; izin var olup olmadığını
    /// soranlar (kayıt, iade) tipin tam listesini kullanır.
    /// </summary>
    public static (string key, string label)[] StatTracksFor(ComponentType type, ShipComponentBase comp)
    {
        var tracks = StatTracks(type);
        if (tracks == null) return null;
        if (comp is TurretController tc && !tc.HasRangeTrack)
            return System.Array.FindAll(tracks, t => t.key != TurretController.RangeKey);
        if (!(comp is RepairUnitComponent ru) || ru.CanTakePlating) return tracks;
        return System.Array.FindAll(tracks, t => t.key != RepairUnitComponent.PlatingKey);
    }

    /// <summary>
    /// Kaldırılmış izler. Kayıttan geri kurulurken DÜŞÜRÜLÜR — iade yok.
    /// "energyEfficiency": onarım biriminin eski izi, yerini Zırh aldı.
    /// </summary>
    public static bool IsRetiredStat(string key) => key == "energyEfficiency";

    /// <summary>
    /// Bu silah tipinde satın alınmaya DEĞER statlar.
    ///
    /// Lazerde "Ateş Hızı" YOKTUR: <c>WeaponController.UpdateLaser</c> fireRate'i
    /// hiç okumaz, yani listelenseydi oyuncu hiçbir şey yapmayan bir yükseltmeye
    /// ödeme yapardı.
    /// </summary>
    public static (string key, string label)[] WeaponStatTracks(WeaponType type)
        => type == WeaponType.Laser
            ? new[] { ("damage", Loc.T("stat.damage")) }
            : new[] { ("damage", Loc.T("stat.damage")), ("fireRate", Loc.T("stat.fireRate")) };

    /// <summary>
    /// Bir stat seviyesinin fiyatı. Taban komponentin kendi fiyatından türer;
    /// anahtarın geçilmesi ŞART, çünkü zırh gibi ayrıcalıklı izler aynı
    /// komponentin diğer statlarıyla aynı fiyata satılmaz.
    /// </summary>
    public static int StatUpgradeCost(ComponentDefinition def, int currentLevel, string key = null)
    {
        int baseCost = def.statCostBase > 0 ? def.statCostBase : def.cost;
        return BalanceConfig.Instance.StatUpgradeCost(baseCost, currentLevel, key);
    }

    // ── Kalkan ────────────────────────────────────────────────────────────────
    // Enerji sistemi olduğu için kristalle alınır.

    static ComponentDefinition _shield;

    public static ComponentDefinition Shield
    {
        get
        {
            if (_shield != null) return _shield;
            _shield = New("component.shield", ComponentType.Shield,
                          ResourceType.EnergyCrystal, cost: 45, sell: 18);
            _shield.maxShield      = 100f;
            _shield.rechargeRate   = 1.8f;
            _shield.baseEnergyCost = 3.5f;
            return _shield;
        }
    }

    // ── Jeneratör ─────────────────────────────────────────────────────────────

    static ComponentDefinition _generator;

    public static ComponentDefinition Generator
    {
        get
        {
            if (_generator != null) return _generator;
            _generator = New("component.generator", ComponentType.Generator,
                             ResourceType.RawMaterial, cost: 65, sell: 28);
            _generator.productionAmount = 18f;
            _generator.baseEnergyCost   = 0f;   // üreticidir, tüketmez
            return _generator;
        }
    }

    // ── Onarım birimi ─────────────────────────────────────────────────────────

    static ComponentDefinition _repair;

    public static ComponentDefinition Repair
    {
        get
        {
            if (_repair != null) return _repair;
            _repair = New("component.repairUnit", ComponentType.RepairUnit,
                          ResourceType.RawMaterial, cost: 55, sell: 22);
            _repair.repairRate     = 4f;
            _repair.baseEnergyCost = 2.5f;
            return _repair;
        }
    }

    // ── Depo ──────────────────────────────────────────────────────────────────
    // Kaynak tavanını yükseltir. "Kapasite" statı ZORUNLU bir eksendir: geç
    // seviyelerde tek bir stat yükseltmesi binlerce kaynak tutuyor ve taban
    // tavan (150 metal / 100 kristal) o parayı tutamaz. Tier'lar kalkınca
    // kapasite ilerlemesinin tek yolu bu stat oldu.
    //
    // Fiyat kasten DÜŞÜK (50 metal): depo bir güç yükseltmesi değil, başka
    // yükseltmelerin ön koşulu. Pahalı olsaydı oyuncu ilerlemesini açan şeyi
    // satın alabilmek için ilerlemesi gereken bir kısır döngüye girerdi.
    //
    // Taban kapasiteler zincirin ORTA halkasından DEĞİL, üstünden alındı:
    // tavan en pahalı yükseltmeyi tutabilmek ZORUNDA. Sv10 kalkan yükseltmesi
    // 6.164 kristal; 200 tabanlı bir depo maxlansa bile 1.912 tutuyordu, yani
    // sistem kilitleniyordu — para birikiyor ama tavana çarpıp yanıyordu.
    // 350 tabanla maxlanmış tek depo 3.259, iki depo 6.568 tutar.
    //
    // Depo statı kasten UCUZ: altyapıdır, güç değil. Onu yükseltmek başka bir
    // şeyi satın alabilmenin ön koşulu, kendi başına bir ödül değil.

    static ComponentDefinition _storage;

    public static ComponentDefinition Storage
    {
        get
        {
            if (_storage != null) return _storage;
            _storage = New("component.storage", ComponentType.Storage,
                           ResourceType.RawMaterial, cost: 50, sell: 20);
            _storage.storageMetal   = 900f;
            _storage.storageCrystal = 350f;
            _storage.baseEnergyCost = 0.8f;
            return _storage;
        }
    }

    // ── Bilgisayar ────────────────────────────────────────────────────────────
    // Atış kontrolü — turretlerin ve otomatik ana silahın isabeti (FireControl).
    // Gemide yalnızca BİR tane olabilir.
    //
    // KRİSTALLE alınır: bir enerji/elektronik sistemi, ve kristal talebi arzın
    // altında kalıyordu (bkz. "Kristal talebi şimdilik arzın altında") — o
    // fazlalığın eriyeceği yer olarak bekleniyordu.

    static ComponentDefinition _computer;

    public static ComponentDefinition Computer
    {
        get
        {
            if (_computer != null) return _computer;
            _computer = New("component.computer", ComponentType.Computer,
                            ResourceType.EnergyCrystal, cost: 40, sell: 16);
            _computer.baseEnergyCost = 1.5f;
            // Tavan 3'e inince (ComputerComponent.StatCap) stat fiyatı İKİ KATINA
            // çıktı: 120 / 198 / 327. Yoksa bilgisayarı maxlamak 322 kristale
            // iniyor ve "kur ve unut" bir yükseltme oluyordu.
            _computer.statCostBase   = StatBase(40) * 2;
            return _computer;
        }
    }

    // ── Hangar ────────────────────────────────────────────────────────────────

    static ComponentDefinition _hangar;

    public static ComponentDefinition Hangar
    {
        get
        {
            if (_hangar != null) return _hangar;
            _hangar = New("component.hangar", ComponentType.Hangar, ResourceType.RawMaterial,
                          cost: 20, sell: 8);
            _hangar.baseEnergyCost = 1.5f;
            return _hangar;
        }
    }

    // ── Turretler ─────────────────────────────────────────────────────────────
    // 3 temel tip — uzmanlaşma upgrade ekranından yapılır.
    // Hedef: TEMEL_DPS = 6 (damage/fireRate)

    // MERMİ HIZI KURALI: kinetik ve enerji turretlerin mermisi ana silahla AYNI
    // hızda uçar (6 birim/sn, bkz. WeaponController.UpdateKinetic). Turret
    // mermisi ana silahtan hızlı olunca oyuncunun kendi atışı sahnedeki en yavaş
    // mermi oluyor ve nişan alırken öğrendiği önde tutma hissi turretlerinkiyle
    // çelişiyordu. Füzeler kasten DAHA YAVAŞ: ağır ve gecikmeli silahlar.
    //
    // ÖMÜRLER HIZLA BİRLİKTE AYARLANIR. Menzil bulletLifeTime × bulletSpeed'tir
    // (EffectiveRange); yalnızca hızı düşürmek turretlerin menzilini sessizce
    // kırpardı — enerji turretinde 56'dan 24'e. Buradaki her ömür, menzil ESKİSİ
    // GİBİ KALSIN diye yeniden hesaplandı. Değişen tek şey uçuş SÜRESİ.
    // İstisnalar: Point Defence (bombayı kalkana varmadan karşılamak zorunda,
    // 20'de kalır), Lazer (ışın, mermi hızı kavramı yok), Plazma (zaten 5,
    // yani ana silahtan yavaş — yükseltmek "düşsün" isteğine ters olurdu).

    static ComponentDefinition _tKinetic, _tEnergy, _tMissile;

    public static ComponentDefinition TurretKinetic => _tKinetic ??= TurretBase(
        "component.turret.kinetic", TurretBaseType.Kinetic, cost: 22,
        fireRate: 2f, damage: 12f, speed: 6f, life: 4.5f, energy: 0.5f);   // menzil 27 sabit

    public static ComponentDefinition TurretEnergy => _tEnergy ??= TurretBase(
        "component.turret.energy", TurretBaseType.Energy, cost: 22,
        fireRate: 3f, damage: 18f, speed: 6f, life: 9.33f, energy: 3f);    // menzil 56 sabit

    public static ComponentDefinition TurretMissile => _tMissile ??= TurretBase(
        "component.turret.missile", TurretBaseType.Missile, cost: 28,
        fireRate: 10f, damage: 60f, speed: 5f, life: 7f, energy: 0.5f);    // menzil 35 sabit

    static ComponentDefinition TurretBase(string name, TurretBaseType bt, int cost,
        float fireRate, float damage, float speed, float life, float energy,
        int mag = 0, float reload = 0f)
    {
        var d = New(name, ComponentType.Turret, ResourceType.RawMaterial, cost, cost / 2);
        d.baseEnergyCost       = EnergyTurret;
        d.turretBaseType       = bt;
        d.turretSpecType       = TurretSpecType.None;
        d.turretFireRate       = fireRate;
        d.turretDamage         = damage;
        d.turretBulletSpeed    = speed;
        d.turretBulletLifeTime = life;
        d.turretEnergyPerShot  = energy;
        d.turretMagazineSize   = mag;
        d.turretReloadTime     = reload;
        return d;
    }

    /// <summary>
    /// Bir temel turretin verilen uzmanlaşmadaki hâli.
    /// EFEKTİF_DPS = TEMEL_DPS × hedefleme_çarpanı ≈ 6 (hepsi)
    ///   Lazer:   TEMEL=4.33, çarpan=1.35 → 5.8 (damage × görev oranı = 8.67 × 0.5)
    ///   Gatling: sustained = 10×8/(10×1+3) = 80/13 ≈ 6.15
    ///   Roket:   TEMEL=4.0, çarpan=1.5 → 6.0  (60/15)
    ///   PD:      TEMEL=28.6 — YALNIZCA küçük hedef ve en kısa menzil (10.4u);
    ///            bu kadar dar bir rol yüksek ham DPS hak ediyor
    /// </summary>
    public static ComponentDefinition TurretSpec(ComponentDefinition baseDef, TurretSpecType spec)
    {
        return spec switch
        {
            TurretSpecType.Gatling      => Spec(baseDef, spec, specCost: 20,
                fireRate: 1f,  damage: 8f,  speed: 6f,   life: 4.5f, energy: 0.5f, mag: 10, reload: 3f),   // menzil 27 sabit
            // Menzil dar (10.4u) ve hedef listesi dar; karşılığı yüksek ham DPS:
            // 8 hasar / 0.28 sn = 28.6 DPS, diğer turretlerin ~5 katı.
            //
            // MERMİ HIZI 20: bomba 2.5 hızla geliyor ve kalkana varmadan
            // vurulmalı. 8 hızla menzilin ucundaki bir bombaya mermi 0.5 sn'de
            // gidiyordu; bomba o sürede 1.25 birim yol alıyor, yani kalkana
            // çarpmadan durdurmak kıl payına kalıyordu. 20'de uçuş 0.2 sn.
            //
            // Ömür 0.6 sn = 12 birim yol: hedefleme menzilinin (10.4) bir tık
            // ötesi, ıskalayan mermi hemen buharlaşmasın. Ömür menzille BİRLİKTE
            // büyümek ZORUNDA — mermi menzilin ucuna varamazsa menzili artırmak
            // sessizce işlevsiz kalır.
            TurretSpecType.PointDefence => Spec(baseDef, spec, specCost: 25,
                fireRate: 0.28f, damage: 8f, speed: 20f, life: 0.6f, energy: 0.5f),
            // Lazer 12 hasarla 2.0 EFEKTİF DPS veriyordu — diğerlerinin üçte
            // biri. Gerekçe "ışın hiç ıskalamaz, çarpanı 3.0" idi ama bu çarpan
            // hiçbir zaman ölçülmemişti; mermili turretler de çoğu hedefi
            // vuruyor. Isınma hiç ıskalamamanın gerçek değeri ~1.35; hedefi
            // 4.33 efektif DPS.
            //
            // IŞIN DÖNGÜNÜN YARISINDA YANAR (TurretController.LaserDutyCycle):
            // 3 sn'lik döngüde 1.5 sn ateş, 1.5 sn soğuma. Eskiden 0.5 sn
            // yanıyordu; yanma 3 katına çıkınca ışının saniyelik hasarı 26 ->
            // 8.67'ye indi, yani ORTALAMA DPS birebir aynı (4.33). Değişen tek
            // şey hasarın zamana yayılması.
            //
            // Bedeli zırhta: ışın zırhı saniyelik hasardan düşerek öder
            // (BalanceConfig.BeamArmorEfficiency), yani aynı ortalama DPS'i daha
            // düşük yoğunlukla veren ışın zırha karşı daha çok kaybeder.
            TurretSpecType.Laser        => Spec(baseDef, spec, specCost: 30,
                fireRate: 3f,  damage: 8.67f, speed: 14f,  life: 4f,   energy: 3f),
            TurretSpecType.Plasma       => Spec(baseDef, spec, specCost: 40,
                fireRate: 6f,  damage: 36f, speed: 5f,   life: 4f,   energy: 4f),
            // FLAK — kalabalığın cevabı. ŞARAPNEL atar (denge r11): mermi
            // nişan aldığı buluşma noktasında ya da ilk çarptığı hedefte
            // patlar ve 30 kıymık saçar. `damage` KIYMIK BAŞINA hasardır,
            // `blastRadius` kıymığın gidebildiği mesafedir (ana geminin boyu).
            //
            // Zırha KARŞI ZAYIF ve bu kasıtlı: zırh eşiği KIYMIK başına işler,
            // 3 hasarlı kıymık zırh 2'de 1'e, Muhafız aurasında (+6) %10'a
            // düşer. Kalabalık flak'i ister, flak zırhı davet eder.
            //
            // Doğrudan isabette kıymıkların %40'ı hedefe gider, kalanı merminin
            // geliş yönünde bir koni hâlinde hedefin ARKASINA saçılır. Havada
            // patlayan mermi 360° saçar. Ayrıntı: DamageUtil.Shrapnel.
            //
            // Hedefleme DPS'i (3 / 2 = 1.5) gerçek değerin çok altında — bir
            // kıymığın hasarını gösteriyor. Puanlama göreli olduğu için hedef
            // SIRASI bozulmuyor; zırhlı hedefi doğru biçimde cezalandırıyor.
            //
            // MENZİL 8 = ana geminin boyunun (4) iki katı. Flak bir yakın savunma
            // silahıdır; 27 birimde ekranın öbür ucundaki sürüye ateş ediyordu.
            // Ömür hızla birlikte türetildi (bkz. "Mermi Hızı"): 6 × 1.333 = 8.
            TurretSpecType.Flak         => Spec(baseDef, spec, specCost: 30,
                fireRate: 2f,  damage: 3f,  speed: 6f,   life: 8f / 6f, energy: 1f,
                blastRadius: 4f, shrapnel: 30),                                        // menzil 8
            // Roket artık ÇARPINCA PATLAR. Sayıları değişmedi, yani tek hedefe
            // karşı eskisiyle birebir aynı (birincil hedef patlamanın
            // merkezinde, mesafe ~0, tam hasar). Kazanç YALNIZCA kalabalıkta.
            //
            // Bu ayrımın hoş bir sonucu var: füze tabanı kalabalığın cevabı
            // olurken BOSS'un cevabı olmuyor — boss tek hedeftir, orada hiçbir
            // şey değişmez.
            TurretSpecType.HomingRocket => Spec(baseDef, spec, specCost: 35,
                fireRate: 15f, damage: 60f, speed: 3.5f, life: 7.71f, energy: 0.5f,
                blastRadius: 1.2f),                                                    // menzil 27 sabit
            // NÜKLEER BAŞLIK — güdümlü roketin takas kardeşi, üstü değil.
            // Ateş hızı yarıya iner (15 -> 30 sn), buna karşılık yarıçap 1.2 ->
            // 3.2 ve atış başına hasar 60 -> 110.
            //
            // TEK HEDEFE KARŞI DAHA KÖTÜDÜR ve bu bilinçli: 110/30 = 3.67 DPS,
            // güdümlünün 4.0'ına karşı. Yükseltme değil SEÇİM olması için tek
            // yol bu — biri her durumda daha iyi olsaydı ortada karar kalmazdı.
            // Nükleer, sahne kalabalıkken açık ara üstündür (3.2 yarıçap bir
            // formasyonun tamamını kapsar) ve boss'ta belirgin biçimde zayıftır.
            //
            // Menzil 27'de tutuldu (hız 1.25 × ömür 21.6) — diğer roketlerle
            // aynı. Yavaş mermi zaten yeterli bir bedel; menzili de kırpmak
            // aynı şeyi iki kez cezalandırmak olurdu.
            //
            // Hız 2.5 -> 1.25: ağır bir başlık ağır uçmalı; ekranda süzülüşü
            // görülebilmeli. Ömür hızla BİRLİKTE ikiye katlandı, yoksa menzil
            // sessizce 13.5'e düşerdi (bkz. "Mermi Hızı"). Bedeli: menzilin
            // ucundaki hedefe uçuş 21.6 sn, yani hızlı hedef güdümden kaçabilir.
            TurretSpecType.NuclearRocket => Spec(baseDef, spec, specCost: 55,
                fireRate: 30f, damage: 110f, speed: 1.25f, life: 21.6f, energy: 2f,
                blastRadius: 3.2f),
            _ => baseDef,
        };
    }

    static ComponentDefinition Spec(ComponentDefinition baseDef, TurretSpecType spec, int specCost,
        float fireRate, float damage, float speed, float life, float energy,
        int mag = 0, float reload = 0f, float blastRadius = 0f, int shrapnel = 0)
    {
        // Ad taban tipin anahtarından gelir; uzmanlaşma eki DisplayName'de
        // turretSpecType'tan üretilir, yani burada birleşik bir metin doğmaz.
        var d = New(baseDef.componentName,
                    ComponentType.Turret, baseDef.costResource, baseDef.cost, baseDef.sellValue);
        d.statCostBase         = baseDef.statCostBase;
        d.baseEnergyCost       = baseDef.baseEnergyCost;
        d.turretBaseType       = baseDef.turretBaseType;
        d.turretSpecType       = spec;
        d.specCost             = specCost;
        d.specCostResource     = baseDef.costResource;
        d.turretFireRate       = fireRate;
        d.turretDamage         = damage;
        d.turretBulletSpeed    = speed;
        d.turretBulletLifeTime = life;
        d.turretEnergyPerShot  = energy;
        d.turretMagazineSize   = mag;
        d.turretReloadTime     = reload;
        d.turretBlastRadius    = blastRadius;
        d.turretShrapnel       = shrapnel;
        return d;
    }

    /// <summary>Bir turret taban tipinin uzmanlaşmasız tanımı.</summary>
    public static ComponentDefinition TurretBaseOf(TurretBaseType bt) => bt switch
    {
        TurretBaseType.Energy  => TurretEnergy,
        TurretBaseType.Missile => TurretMissile,
        _                      => TurretKinetic,
    };

    // ── Silahlar ──────────────────────────────────────────────────────────────
    // Ana silah slotu. Her TİP ayrı bir silahtır; tier zinciri yoktur, güç stat
    // seviyelerinden gelir. Kinetik oyun başında ücretsiz kurulu gelir; diğer
    // ikisi karakter satın alır — daha güçlü değil, FARKLI.

    static ComponentDefinition _laser, _kinetic, _plasma;

    public static ComponentDefinition Weapon(WeaponType type)
    {
        InitWeapons();
        return type switch
        {
            WeaponType.Laser   => _laser,
            WeaponType.Kinetic => _kinetic,
            WeaponType.Plasma  => _plasma,
            _                  => null,
        };
    }

    static void InitWeapons()
    {
        if (_laser != null) return;

        // Kinetik başlangıç silahı: bedava geldiği için kasten en zayıf taban.
        // dmg=10 @ 1.0s → 10 DPS. Hem hasar hem ateş hızı statı DPS'e çarpımsal
        // girdiği için stat yatırımını en çok ödüllendiren silah da budur.
        _kinetic = MakeWeapon("component.weapon.kinetic", WeaponType.Kinetic, ResourceType.RawMaterial,
                              cost: 12, sell: 5, dmg: 10f, rate: 1.00f);

        // Lazer — sürekli ışın: damage = DPS, fireRate KULLANILMAZ,
        // energy = enerji/saniye.
        _laser = MakeWeapon("component.weapon.laser", WeaponType.Laser, ResourceType.EnergyCrystal,
                            cost: 35, sell: 15, dmg: 46f, rate: 0f, energy: 20f);

        // Plazma — şarj + bırak: fireRate = atış sonrası bekleme,
        // charge = tam şarj süresi.
        _plasma = MakeWeapon("component.weapon.plasma", WeaponType.Plasma, ResourceType.RawMaterial,
                             cost: 38, sell: 15, dmg: 36f, rate: 1.2f, charge: 1.7f, burst: 0);
    }

    static ComponentDefinition MakeWeapon(string name, WeaponType wt, ResourceType res,
        int cost, int sell, float dmg, float rate,
        float energy = 0f, float charge = 0.8f, int burst = 3)
    {
        var d = New(name, ComponentType.Weapon, res, cost, sell);
        // Silah statı gemi DPS'inin ana ekseni; tabanı komponentin kendi
        // fiyatından DEĞİL sabit bir değerden alır — yoksa bedava kinetik
        // sonsuza dek en ucuz yükseltme olurdu.
        d.statCostBase            = WeaponStatBase(wt);
        d.baseEnergyCost          = 0f;   // ana silah atış başına enerji yer, pasif değil
        d.weaponType              = wt;
        d.weaponDamage            = dmg;
        d.weaponFireRate          = rate;
        d.weaponEnergyCostPerShot = energy;
        d.weaponChargeTime        = charge;
        d.weaponBurstCount        = burst;
        return d;
    }

    /// <summary>
    /// Ana silahın stat fiyat tabanı. Denge r18'de YARIYA indi (55/45/60 →
    /// 28/23/30): ana silah oyuncunun elle kullandığı silah ve aynı paraya
    /// turretlerden belirgin biçimde verimsiz kalıyordu.
    /// </summary>
    static int WeaponStatBase(WeaponType wt) => wt switch
    {
        WeaponType.Laser   => 28,
        WeaponType.Kinetic => 23,
        WeaponType.Plasma  => 30,
        _                  => 23,
    };

    const float EnergyTurret = 1f;

    // ── Kayıttan çözümleme ────────────────────────────────────────────────────

    /// <summary>
    /// Kaydedilmiş bir komponenti tanımına geri çevirir. Tanımlar runtime'da
    /// üretildiği için referansları kaydetmek mümkün değil; tip + (turret ise)
    /// uzmanlaşma + (silah ise) silah tipi üzerinden yeniden bulunur.
    /// </summary>
    public static ComponentDefinition Resolve(ComponentType type,
                                              TurretBaseType turretBase, TurretSpecType spec,
                                              WeaponType weapon)
    {
        switch (type)
        {
            case ComponentType.Shield:     return Shield;
            case ComponentType.Generator:  return Generator;
            case ComponentType.RepairUnit: return Repair;
            case ComponentType.Storage:    return Storage;
            case ComponentType.Hangar:     return Hangar;
            case ComponentType.Computer:   return Computer;
            case ComponentType.Weapon:     return Weapon(weapon);

            case ComponentType.Turret:
            {
                var baseDef = TurretBaseOf(turretBase);
                return spec == TurretSpecType.None ? baseDef : TurretSpec(baseDef, spec);
            }
        }
        return null;
    }

    // ── Ad ────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Bir tanımın ekranda görünen adı. <c>componentName</c> metin tablosu
    /// anahtarıdır (bkz. <see cref="New"/>); uzmanlaşmış turretlerde adın
    /// arkasına uzmanlaşma adı eklenir. Uzmanlaşma adları (Gatling, Railgun …)
    /// her dilde aynı kalır — özel adlar.
    /// </summary>
    public static string DisplayName(ComponentDefinition def)
    {
        if (def == null) return "";

        string baseName = Loc.T(def.componentName);
        return def.turretSpecType != TurretSpecType.None
             ? $"{baseName} — {TurretSpecHelper.GetSpecName(def.turretSpecType)}"
             : baseName;
    }

    // ── Ortak kurucu ──────────────────────────────────────────────────────────

    /// <summary>
    /// <paramref name="nameKey"/> ekranda görünen ad DEĞİL, metin tablosundaki
    /// anahtardır. Katalog statiktir ve bir kez kurulur; içine çevrilmiş metin
    /// yazılsaydı dil değiştiğinde eski dilde donup kalırdı. Ekrana yazan yer
    /// <see cref="DisplayName"/>'i çağırır; telemetri ve nesne adları ise
    /// anahtarı kullanarak dilden bağımsız kalır.
    /// </summary>
    static ComponentDefinition New(string nameKey, ComponentType type,
                                   ResourceType res, int cost, int sell)
    {
        var d = ScriptableObject.CreateInstance<ComponentDefinition>();
        d.componentName = nameKey;
        d.componentType = type;
        d.costResource  = res;
        d.cost          = cost;
        d.sellValue     = sell;
        d.statCostBase  = StatBase(cost);
        return d;
    }
}
