using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Data-driven boss gemisi. BossShipData'dan kendini kurar.
/// Herhangi bir wave'de spawn edilebilir (boss bölümü, elite, yancı).
///
/// Faz sistemi: HP eşiklerine göre ateş hızı artar, drone spawn sıklaşır,
/// son fazda hedefe yaklaşmaya çalışır.
/// Hardpoint'ler yok edildikçe ilgili yetenek devre dışı kalır.
/// </summary>
public class BossShip : MonoBehaviour, ITurretTarget
{
    public BossShipData data;

    /// <summary>Kayıttan kurulurken Start'ın SONUNDA uygulanır (bkz. WorldSave).</summary>
    public BossState PendingRestore;

    /// <summary>
    /// Dikey şerit: 0 = tek boss, bütün <c>verticalRange</c>; +1 üst, −1 alt.
    /// İkiz boss (bölüm 9) aynı <c>preferredX</c>'i hedefliyor ve hedef
    /// yüksekliğini aynı aralıktan çekiyordu — üst üste binebiliyorlardı. Her
    /// biri kendi yarısında kalınca aralarında hep en az <see cref="LaneGap"/>
    /// × 2 boşluk olur (gövde 1.27 birim). Kayda girer.
    /// </summary>
    public int lane;

    const float LaneGap = 0.9f;   // şeridin merkez çizgisine en yakın noktası
    const float LaneReach = 0.6f; // şerit tek boss aralığının bu kadar dışına taşar

    /// <summary>
    /// Boss'un tek doğum yolu — kampanya ve serbest mod aynı yerden çağırır.
    /// <paramref name="total"/> &gt; 1 ise her boss kendi şeridini alır.
    /// </summary>
    public static BossShip Spawn(BossShipData data, int index, int total)
    {
        int lane = total == 1 ? 0 : (index == 0 ? 1 : -1);
        var go = new GameObject($"Boss_{data.displayName}");
        go.transform.position = new Vector3(ViewBounds.SpawnX + index * 2f, lane * 2f, 0f);
        var boss  = go.AddComponent<BossShip>();
        boss.data = data;
        boss.lane = lane;
        return boss;
    }

    // Bileşenler
    ShipMovement   _movement;
    PlayerShip     _playerShip;
    HealthBar      _healthBar;

    // Hull
    float _hullHP;
    float _maxHullHP;

    // Kalkan (ShieldGenerator hardpoint yaşıyorken aktif)
    float _shieldHP;
    float _maxShieldHP  = 300f;
    float _shieldRechargeTimer;
    const float ShieldRechargeDelay = 5f;
    const float ShieldRechargeRate  = 8f;
    GameObject  _shieldVisual;

    // Hardpoint'ler
    readonly List<BossHardpoint> _hardpoints = new();

    // Fazlar
    int         _currentPhaseIndex = -1;
    BossPhase   _currentPhase;

    // Ateş zamanlayıcıları (her Cannon/Laser hardpoint için ayrı)
    readonly Dictionary<BossHardpoint, float> _fireTimers = new();

    // Drone spawn
    float _droneSpawnTimer;
    bool  _dead;

    // Ölüm sekansı: parça parça enkaz. Eskiden bir coroutine'di; coroutine'in
    // ilerlemesi kaydedilemez, sayaç kaydedilir.
    int   _deathPiecesLeft;
    float _deathTimer;
    const int   DeathPieces        = 8;
    const float DeathPieceInterval = 0.18f;

    // Kalkan kapasitesinin kaçta kaçı kristal olarak düşer — EnemyBot ile aynı kural
    const float CrystalPerShieldPoint = 0.1f;

    // Turret puanlamasında boss'un temel tehdit değeri (EnemyTypeData.threatScore ölçeğinde)
    const float BossThreatValue = 25f;

    // Hareket
    float _targetY;
    float _yChangeTimer;

    // ── Kurulum ───────────────────────────────────────────────────────────────

    void Awake()
    {
        var rb         = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType    = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        _movement      = gameObject.AddComponent<ShipMovement>();
    }

    void Start()
    {
        if (data == null) data = BossShipData.CreateCarrierCommand();

        _playerShip = FindFirstObjectByType<PlayerShip>();

        _movement.mass        = data.mass;
        _movement.enginePower = data.enginePower;
        _movement.omniThrust  = true;   // taşıyıcı: manevra iticileriyle mevki tutar, kavis çizmez
        _movement.Initialize(180f);

        _maxHullHP = data.maxHP;
        _hullHP    = data.maxHP;

        BuildBody();
        BuildHardpoints();
        CheckShieldState();

        _targetY       = transform.position.y;
        _yChangeTimer  = Random.Range(2f, 5f);

        ApplyPhase(0);

        if (PendingRestore != null)
        {
            var s = PendingRestore;
            PendingRestore = null;
            ApplyRestore(s);
        }
        else
        {
            // Geliş sesi yalnızca gerçek gelişte — kayıttan dönen boss zaten sahnede
            Sfx.Play(SfxId.MoveBossArrive, transform.position);
        }
    }

    void BuildBody()
    {
        // Collider — yedek kutu. Gövde sprite'ı kurulunca onun siluetiyle
        // değiştirilir (bkz. FitColliderToBody).
        var col    = gameObject.AddComponent<BoxCollider2D>();
        col.size   = new Vector2(data.bodyWidth / 100f, data.bodyHeight / 100f);

        // HP barı
        _healthBar               = gameObject.AddComponent<HealthBar>();
        _healthBar.maxHealth     = _maxHullHP;
        _healthBar.currentHealth = _hullHP;
        _healthBar.barWidth      = data.bodyWidth / 100f * 1.4f;
        _healthBar.barOffsetY    = data.bodyHeight / 100f * 0.9f;

        // Görsel gövde.
        //
        // 10 boss TEK gövde sprite'ını (boss.body) paylaşır ve rengini koddan
        // alır — sprite gri tonlamalıdır. Her bölüme ayrı kapital gemi çizmek
        // yerine tek siluet + renk; bir boss gerçekten farklı görünmeliyse
        // "boss.<ad>" eklemek onu bu yoldan çıkarır.
        //
        // Yedek renk BEYAZ verilir: prosedürel dikdörtgen de beyaz doğar ve
        // rengi yine sr.color'dan alır, yani iki yol aynı sonucu üretir.
        // Yedeğe renk gömülseydi skinli yolda renk iki kez çarpılır, boss
        // kararırdı.
        var body = new GameObject("Body");
        body.transform.SetParent(transform, false);
        var sr = body.AddComponent<SpriteRenderer>();
        sr.sprite       = SkinLibrary.Get(SkinId.ForBoss(data.name), SkinId.BossBody,
                              data.bodyWidth, data.bodyHeight, Color.white);
        sr.color        = data.bodyColor;
        sr.sortingOrder = 0;

        // Paylaşılan sprite tek boyutta üretilir, boss gövdesi ise bölümle
        // büyür (200 + bölüm×6). En-boy oranı her bölümde tam 2:1 olduğu için
        // bu ölçekleme UNIFORM kalır.
        SkinLibrary.FitToSize(body.transform, sr.sprite, data.bodyWidth, data.bodyHeight);

        FitColliderToBody(col, sr.sprite, body.transform.localScale);
    }

    /// <summary>
    /// Hitbox GÖRÜNEN gövdeye eşittir: sprite'ın fizik şekli (siluet),
    /// gövdeye uygulanan aynı ölçekle. Eskiden hitbox gövdenin sınırlayıcı
    /// kutusuydu (bodyWidth × bodyHeight) ve paylaşılan gövde sprite'ı o
    /// tuvalin yalnızca %88 × %64'ünü dolduruyor — kanat uçlarının ve gövdenin
    /// üstü/altındaki boşluk da vuruluyordu. Ölçülen (bölüm 1): kutu 2.06 × 1.03,
    /// siluet 2.04 × 0.70 (iki parça).
    ///
    /// Collider kökte kalır (hasar, alan taraması, bilgi kutusu onu kökte
    /// arıyor); şekil gövde çocuğunun ölçeğiyle köke taşınır. Sprite'ın fizik
    /// şekli yoksa (prosedürel yedek dikdörtgen) kutu zaten görselin aynısı.
    /// </summary>
    void FitColliderToBody(BoxCollider2D box, Sprite sprite, Vector3 scale)
    {
        if (sprite == null) return;
        int shapes = sprite.GetPhysicsShapeCount();
        if (shapes == 0) return;

        var poly = gameObject.AddComponent<PolygonCollider2D>();
        poly.isTrigger = box.isTrigger;
        poly.pathCount = shapes;
        var pts = new System.Collections.Generic.List<Vector2>();
        for (int i = 0; i < shapes; i++)
        {
            pts.Clear();
            sprite.GetPhysicsShape(i, pts);
            for (int k = 0; k < pts.Count; k++)
                pts[k] = new Vector2(pts[k].x * scale.x, pts[k].y * scale.y);
            poly.SetPath(i, pts.ToArray());
        }
        // Önce kapat (Destroy kare sonunu bekler, o arada iki collider vurulmasın),
        // sonra yok et: kapalı kutu kalsaydı GetComponent<Collider2D>() onu
        // döndürür ve boyutu sıfır okunurdu (nişangâh, TargetMarker.SizeOf).
        box.enabled = false;
        Destroy(box);
    }

    void BuildHardpoints()
    {
        float hw = data.bodyWidth  / 100f * 0.5f;
        float hh = data.bodyHeight / 100f * 0.5f;

        foreach (var def in data.hardpoints)
        {
            var go = new GameObject($"HP_{def.label}");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(
                def.localOffset.x * hw,
                def.localOffset.y * hh,
                0f);

            var hp = go.AddComponent<BossHardpoint>();
            hp.Init(def);
            hp.OnDestroyed += OnHardpointDestroyed;
            _hardpoints.Add(hp);

            if (def.type == HardpointType.Cannon || def.type == HardpointType.Laser)
                _fireTimers[hp] = Random.Range(0f, def.fireRate);
        }
    }

    // ── Update ────────────────────────────────────────────────────────────────

    void Update()
    {
        if (UpgradeUI.IsPaused) return;
        if (_dead) { UpdateDeath(Time.deltaTime); return; }

        UpdateMovement();
        UpdatePhase();
        UpdateWeapons();
        UpdateDrones();
        UpdateShield();
    }

    void UpdateMovement()
    {
        _yChangeTimer -= Time.deltaTime;
        if (_yChangeTimer <= 0f)
        {
            _yChangeTimer = Random.Range(3f, 6f);
            _targetY      = lane == 0
                ? Random.Range(-data.verticalRange, data.verticalRange)
                : lane * Random.Range(LaneGap, data.verticalRange + LaneReach);
        }

        float targetX = _currentPhase.rushPlayer && _playerShip != null
            ? _playerShip.transform.position.x + 4f
            : data.preferredX;

        var target = new Vector2(targetX, _targetY);
        _movement.MoveToward(target);
    }

    void UpdatePhase()
    {
        float hpRatio = _hullHP / _maxHullHP;

        // Fazlar hpThreshold'a göre küçükten büyüğe kontrol edilir
        for (int i = data.phases.Length - 1; i >= 0; i--)
        {
            if (hpRatio <= data.phases[i].hpThreshold && _currentPhaseIndex != i)
            {
                ApplyPhase(i);
                break;
            }
        }
    }

    void ApplyPhase(int index)
    {
        if (index < 0 || index >= data.phases.Length) return;
        _currentPhaseIndex = index;
        _currentPhase      = data.phases[index];
        _droneSpawnTimer   = _currentPhase.spawnInterval;
    }

    void UpdateWeapons()
    {
        if (_playerShip == null) return;

        var keys = new List<BossHardpoint>(_fireTimers.Keys);
        foreach (var hp in keys)
        {
            if (!hp.IsAlive) continue;

            float baseRate = hp.def.fireRate;
            float rate     = baseRate / _currentPhase.fireRateMultiplier;

            _fireTimers[hp] -= Time.deltaTime;
            if (_fireTimers[hp] <= 0f)
            {
                _fireTimers[hp] = rate;
                FireHardpoint(hp);
            }
        }
    }

    void FireHardpoint(BossHardpoint hp)
    {
        if (_playerShip == null) return;

        var dir = ((Vector2)_playerShip.transform.position - (Vector2)hp.transform.position).normalized;

        var go = new GameObject("BossBullet");
        go.transform.position = hp.transform.position;
        var eb    = go.AddComponent<EnemyBullet>();
        eb.damage = hp.def.fireDamage;
        eb.speed  = hp.def.bulletSpeed;
        eb.originTip = EnemyDamageSource.BossTip(data);
        eb.SetDirection(dir);
        Sfx.Play(SfxId.BossFire, hp.transform.position);
    }

    void UpdateDrones()
    {
        if (!HasAliveDroneBay()) return;
        if (_currentPhase.spawnPool == null || _currentPhase.spawnPool.Length == 0) return;

        _droneSpawnTimer -= Time.deltaTime;
        if (_droneSpawnTimer > 0f) return;

        _droneSpawnTimer = _currentPhase.spawnInterval;
        SpawnDrone();
    }

    bool HasAliveDroneBay()
    {
        foreach (var hp in _hardpoints)
            if (hp.IsAlive && hp.Type == HardpointType.DroneBay)
                return true;
        return false;
    }

    void SpawnDrone()
    {
        var pool = _currentPhase.spawnPool;
        var type = pool[Random.Range(0, pool.Length)];

        // Boss'un alt veya üst kenarından çıkar
        float side  = Random.value > 0.5f ? 1f : -1f;
        var   pos   = (Vector2)transform.position
                    + new Vector2(Random.Range(-1f, 0f), side * (data.bodyHeight / 100f * 0.6f));

        // Kurulum EnemySpawner'ın işi — drone'lar da bölümün çarpanlarını alır
        var drone = EnemySpawner.Spawn(type, pos);
        if (drone != null) drone.gameObject.name = $"Drone_{type.displayName}";
    }

    void UpdateShield()
    {
        bool genAlive = false;
        foreach (var hp in _hardpoints)
            if (hp.IsAlive && hp.Type == HardpointType.ShieldGenerator)
                { genAlive = true; break; }

        if (!genAlive)
        {
            if (_shieldVisual != null) _shieldVisual.SetActive(false);
            return;
        }

        if (_shieldHP < _maxShieldHP)
        {
            _shieldRechargeTimer -= Time.deltaTime;
            if (_shieldRechargeTimer <= 0f)
            {
                _shieldHP = Mathf.Min(_shieldHP + ShieldRechargeRate * Time.deltaTime, _maxShieldHP);
                SyncShieldBar();
            }
        }

        RefreshShieldVisual();
    }

    void CheckShieldState()
    {
        bool hasShieldGen = false;
        foreach (var def in data.hardpoints)
            if (def.type == HardpointType.ShieldGenerator)
                { hasShieldGen = true; break; }

        if (!hasShieldGen) return;

        _shieldHP    = _maxShieldHP;
        BuildShieldVisual();

        if (_healthBar != null)
        {
            _healthBar.maxShield     = _maxShieldHP;
            _healthBar.currentShield = _shieldHP;
        }
    }

    // ── Hasar alma ────────────────────────────────────────────────────────────

    // ── ITurretTarget ─────────────────────────────────────────────────────────

    // ── Teşhis / HUD erişimi ──────────────────────────────────────────────────

    public BossShipData Data          => data;
    public float        CurrentHP     => _hullHP;
    public float        MaxHP         => _maxHullHP;
    public float        CurrentShield => _shieldHP;
    public float        MaxShield     => _maxShieldHP;

    public Transform TargetTransform => transform;
    public Vector2   TargetVelocity  => _movement != null ? _movement.Velocity : Vector2.zero;
    public bool      IsValidTarget   => this != null && !_dead && isActiveAndEnabled;

    /// <summary>Komuta gemisi sahnedeki en değerli hedeftir.</summary>
    public float ThreatValue => BossThreatValue;

    /// <summary>Boss devasa ve yavaş — PD'nin işi değil.</summary>
    public PointDefenceClass PdClass => PointDefenceClass.None;

    /// <summary>
    /// Boss zırhı. Geç bölüm boss'ları düşük seviye silahları eler: zırh her
    /// atıştan sabit miktar düşürdüğü için zayıf atışlı bir build gövdeyi
    /// makul sürede indiremez.
    /// </summary>
    public float ArmorValue => data != null ? data.armor : 0f;

    public float RawDamageToKill(WeaponType weaponType)
    {
        float raw = 0f;

        if (ShieldGenAlive() && _shieldHP > 0f)
            raw += _shieldHP / Mathf.Max(ShieldMultiplierFor(weaponType), 0.01f);

        raw += _hullHP;   // gövde nötr — boss hull direnci tanımlamıyor
        return raw;
    }

    bool ShieldGenAlive()
    {
        foreach (var hp in _hardpoints)
            if (hp.IsAlive && hp.Type == HardpointType.ShieldGenerator) return true;
        return false;
    }

    public void TakeDamage(float amount, WeaponType wt = WeaponType.Kinetic,
                           bool armorPreApplied = false)
    {
        if (_dead) return;

        // Kaybedilen FARK hasarı verenin sayacına yazılır (bkz. DamageSource).
        float before = Mathf.Max(0f, _shieldHP) + _hullHP;
        ApplyHit(amount, wt, armorPreApplied);
        DamageSource.Dealt(before - Mathf.Max(0f, _shieldHP) - _hullHP, _dead);
    }

    void ApplyHit(float amount, WeaponType wt, bool armorPreApplied)
    {
        // Zırh eşiği atış başına, kalkandan önce uygulanır. Işınlar zırhı
        // kendileri ORAN olarak uygulamıştır (BeamArmorEfficiency), tekrar kesilmez.
        if (!armorPreApplied)
            amount = BalanceConfig.Instance.ApplyArmor(amount, ArmorValue);

        bool shieldGenAlive = false;
        foreach (var hp in _hardpoints)
            if (hp.IsAlive && hp.Type == HardpointType.ShieldGenerator)
                { shieldGenAlive = true; break; }

        if (shieldGenAlive && _shieldHP > 0f)
        {
            amount = AbsorbShield(amount, wt);
            if (amount <= 0f) return;
        }

        _hullHP = Mathf.Max(0f, _hullHP - amount);
        if (_healthBar != null) _healthBar.TakeDamage(amount);

        if (_hullHP <= 0f) Die();
    }

    /// <summary>Boss kalkanı: kinetik kırar, lazer neredeyse işlemez.</summary>
    static float ShieldMultiplierFor(WeaponType wt)
        => wt == WeaponType.Kinetic ? 1.5f :
           wt == WeaponType.Laser   ? 0.25f : 1f;

    float AbsorbShield(float amount, WeaponType wt)
    {
        float eff = amount * ShieldMultiplierFor(wt);
        _shieldRechargeTimer = ShieldRechargeDelay;

        if (_shieldHP >= eff)
        {
            _shieldHP -= eff;
            SyncShieldBar();
            return 0f;
        }

        float overflow = eff - _shieldHP;
        _shieldHP = 0f;
        SyncShieldBar();
        return overflow;
    }

    void SyncShieldBar()
    {
        if (_healthBar != null) _healthBar.currentShield = _shieldHP;
    }

    void OnHardpointDestroyed(BossHardpoint hp)
    {
        if (!_dead) Sfx.Play(SfxId.ExpMedium, hp.transform.position, size: 1.2f);

        // Kalkan jeni yok olunca kalkan da düşsün
        if (hp.Type == HardpointType.ShieldGenerator)
        {
            _shieldHP = 0f;
            SyncShieldBar();
        }
    }

    void Die()
    {
        if (_dead) return;
        _dead = true;

        // Tüm hardpoint'leri de yok et. Kapsam boşaltılır: son darbeyi vuran
        // silah hardpoint'lerin kalan HP'sini de "vurmuş" sayılmasın.
        using (DamageSource.From(null))
            foreach (var hp in _hardpoints)
                if (hp.IsAlive) hp.TakeDamage(99999f);

        _deathPiecesLeft = DeathPieces;
        _deathTimer      = 0f;
        UpdateDeath(0f);   // ilk parça ölüm anında düşer
    }

    /// <summary>
    /// Ölüm sekansı: her <see cref="DeathPieceInterval"/> saniyede bir enkaz
    /// parçası, sonuncusundan bir aralık sonra kristaller ve yok oluş. Kare
    /// başına en fazla bir adım — eski coroutine'le aynı ritim.
    /// </summary>
    void UpdateDeath(float dt)
    {
        if (_deathPiecesLeft < 0) return;

        _deathTimer -= dt;
        if (_deathTimer > 0f) return;

        if (_deathPiecesLeft > 0)
        {
            // Bölüm kapanış primi: boss'un tehdit puanı × levelin drop oranı ×
            // prim çarpanı. Sabit 8–20 birimlik enkaz geç bölümlerde komik
            // kalıyordu — 100. levelde bir boss'un getirisi bir wave'in altına düşerdi.
            var   cfg   = BalanceConfig.Instance;
            float total = cfg.bossThreatValue
                        * cfg.DropPerThreat(GameProgress.CurrentLevel)
                        * cfg.bossRewardMultiplier;

            var go = new GameObject("Debris");
            go.transform.position = transform.position
                + (Vector3)Random.insideUnitCircle * (data.bodyWidth / 100f * 0.6f);
            var d = go.AddComponent<Debris>();
            d.Init(Random.insideUnitCircle.normalized * Random.Range(0.4f, 1.2f),
                   total / DeathPieces);

            _deathPiecesLeft--;
            _deathTimer = DeathPieceInterval;
            Sfx.Play(SfxId.ExpBossPiece, go.transform.position);
            return;
        }

        _deathPiecesLeft = -1;
        Sfx.Play(SfxId.ExpBossFinal, transform.position);
        DropCrystals();
        Destroy(gameObject);
    }

    // ── Kayıt ─────────────────────────────────────────────────────────────────

    public BossState CaptureState()
    {
        var s = new BossState
        {
            id                  = WorldSave.IdOf(this),
            bossName            = data.name,
            pos                 = transform.position,
            maxHP               = _maxHullHP,
            hullHP              = _hullHP,
            shieldHP            = _shieldHP,
            shieldRechargeTimer = _shieldRechargeTimer,
            phaseIndex          = _currentPhaseIndex,
            droneSpawnTimer     = _droneSpawnTimer,
            targetY             = _targetY,
            lane                = lane,
            yChangeTimer        = _yChangeTimer,
            dead                = _dead,
            deathPiecesLeft     = _deathPiecesLeft,
            deathTimer          = _deathTimer,
            movement            = _movement.CaptureState(),
        };

        foreach (var hp in _hardpoints)
            s.hardpoints.Add(new HardpointState
            {
                hp         = hp.CurrentHP,
                maxHp      = hp.def.hp,
                fireDamage = hp.def.fireDamage,
                fireTimer  = _fireTimers.TryGetValue(hp, out var t) ? t : 0f,
                dead       = !hp.IsAlive,
            });
        return s;
    }

    /// <summary>
    /// Tanım addan kurulur, SAYILAR kayıttan: gövde ve hardpoint'ler boss'un
    /// doğduğu andaki zorluk çarpanını taşır, yükleme anındakini değil.
    /// </summary>
    public static BossShip Rebuild(BossState s)
    {
        var data = BossShipData.ForName(s.bossName);
        if (data == null) return null;

        data.maxHP = s.maxHP;
        if (data.hardpoints != null)
            for (int i = 0; i < data.hardpoints.Length && i < s.hardpoints.Count; i++)
            {
                data.hardpoints[i].hp         = s.hardpoints[i].maxHp;
                data.hardpoints[i].fireDamage = s.hardpoints[i].fireDamage;
            }

        var go = new GameObject($"Boss_{data.displayName}");
        go.transform.position = s.pos;

        var boss = go.AddComponent<BossShip>();
        boss.data           = data;
        boss.lane           = s.lane;
        boss.PendingRestore = s;
        return boss;
    }

    void ApplyRestore(BossState s)
    {
        _hullHP = s.hullHP;
        if (_healthBar != null) _healthBar.currentHealth = s.hullHP;

        if (s.phaseIndex >= 0) ApplyPhase(s.phaseIndex);
        _droneSpawnTimer = s.droneSpawnTimer;
        _targetY         = s.targetY;
        _yChangeTimer    = s.yChangeTimer;

        for (int i = 0; i < _hardpoints.Count && i < s.hardpoints.Count; i++)
        {
            var hp = _hardpoints[i];
            hp.RestoreState(s.hardpoints[i].hp, s.hardpoints[i].dead);
            if (_fireTimers.ContainsKey(hp)) _fireTimers[hp] = s.hardpoints[i].fireTimer;
        }

        // Kalkan hardpoint'lerden SONRA: yıkık jeneratörün geri yüklenmesi
        // kalkanı sıfırlamaz ama sıra kayıttaki değeri garanti eder.
        _shieldHP            = s.shieldHP;
        _shieldRechargeTimer = s.shieldRechargeTimer;
        SyncShieldBar();
        RefreshShieldVisual();

        _movement.RestoreState(s.movement);

        _dead            = s.dead;
        _deathPiecesLeft = s.deathPiecesLeft;
        _deathTimer      = s.deathTimer;
    }

    /// <summary>
    /// Kalkanlı gemilerle aynı kural: kalkan kapasitesinin bir kısmı kristal olarak düşer.
    /// Miktar dengelenmedi — şimdilik kural tutarlı olsun diye aynı katsayı kullanılıyor.
    /// </summary>
    void DropCrystals()
    {
        float total = _maxShieldHP * CrystalPerShieldPoint;
        if (total < 1f) return;

        int pieces = Random.Range(2, 4);
        for (int i = 0; i < pieces; i++)
        {
            var go = new GameObject("Debris_Crystal");
            go.transform.position = transform.position
                + (Vector3)Random.insideUnitCircle * (data.bodyWidth / 100f * 0.4f);
            go.AddComponent<Debris>().Init(
                Random.insideUnitCircle.normalized * Random.Range(0.3f, 0.9f),
                total / pieces, ResourceType.EnergyCrystal);
        }
    }

    // ── Görsel yardımcılar ────────────────────────────────────────────────────

    /// <summary>
    /// Kalkan kabuğu — ELİPS. Boss gövdesinin en-boy oranı her bölümde 2:1;
    /// daire kabuk ya burnu ve kıçı açıkta bırakır ya da gövdenin kat kat
    /// üstüne taşar. Şekil sprite'ın kendisinden gelir, transform uniform kalır.
    ///
    /// Eskiden <c>SkinLibrary.Get(...)</c> çağrılıyordu: "fx.shield" hiçbir
    /// SkinSet'te olmadığı için prosedürel yedeğe düşüyordu — ve o yedek bir
    /// DİKDÖRTGEN. Yani her boss kalkanını mavi bir LEVHA olarak taşıyordu.
    /// Aynı hata küresel düşman kalkanında da vardı ve orada düzeltilmişti;
    /// yuvarlak yedek çağıranın kendi işidir (SkinLibrary'nin yedeği kutudur).
    /// </summary>
    void BuildShieldVisual()
    {
        // Yarı eksenler. 0.62 çarpanı küresel düşman kalkanıyla AYNI
        // (EnemyBot.BuildShieldVisual): gövdeye teğet geçen bir elipsin
        // köşeleri dışarıda kalır, kabuk gövdeyi ÇEVRELEMELİ.
        float rx = (data.bodyWidth  + 30) / 100f * 0.62f;
        float ry = (data.bodyHeight + 20) / 100f * 0.62f;

        _shieldVisual = new GameObject("ShieldVisual");
        _shieldVisual.transform.SetParent(transform, false);

        var sr = _shieldVisual.AddComponent<SpriteRenderer>();
        sr.sprite       = SkinLibrary.GetOrNull(SkinId.ShieldBubble)
                          ?? BubbleShield.Shell(ry / rx);
        sr.sortingOrder = 1;
        sr.color        = ShellColor(1f);

        // Sprite'ın yatay dış kenarı 1 birim (ppu = yatay yarıçap); dikey
        // eksen sprite'ın İÇİNDE ezildiği için ölçek uniform kalır.
        _shieldVisual.transform.localScale = Vector3.one * rx;
    }

    /// <summary>
    /// Kabuğun rengi. Boss kalkanı MAVİ kalır — düşmanların solgun turuncusundan
    /// ayrılır ve kalkan jeneratörü hardpoint'i hâlâ ayakta demektir.
    ///
    /// Alfa düşüktür çünkü kabuk sprite'ının kendi halkası zaten opak: kural
    /// küresel kalkandakiyle aynı — kalkan belli belirsiz, isabet parlaması
    /// belirgin. Eski 0.45 düz bir dikdörtgen dolgusuna aitti.
    /// </summary>
    static Color ShellColor(float ratio)
        => new Color(0.3f, 0.75f, 1f, Mathf.Lerp(0.06f, 0.20f, Mathf.Clamp01(ratio)));

    void RefreshShieldVisual()
    {
        if (_shieldVisual == null) return;
        _shieldVisual.SetActive(_shieldHP > 0f);
        var sr = _shieldVisual.GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.color = ShellColor(_maxShieldHP > 0f ? _shieldHP / _maxShieldHP : 0f);
    }
}
