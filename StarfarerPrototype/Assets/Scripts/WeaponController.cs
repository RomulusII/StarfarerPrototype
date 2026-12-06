using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Kinetik  — basılı tutunca otomatik ateş, enerji yok.
/// Lazer    — basılı tut → anlık ışın, burnDuration boyunca sürekli DPS + enerji tüketimi.
///            Her beam bitince fireRate kadar beklenir, sonra yeni beam atılabilir.
/// Plazma   — basılı tut → namlu ucunda küre büyür, bırak → büyüklüğe göre geniş bolt fırlar.
///            Minimum şarj süresi (chargeTime * 0.25) dolmadan bırakılırsa iptal.
/// </summary>
public class WeaponController : MonoBehaviour
{
    /// <summary>
    /// Kinetik merminin hızı. SpawnBullet çağrısının içinde sabit duruyordu;
    /// simülasyonun pilotu öngörü (lead) hesabı için okumak zorunda ve iki
    /// yerde ayrı yazılsaydı sahte oyuncu var olmayan bir mermiye nişan alırdı.
    /// </summary>
    public const float KineticBulletSpeed = 6f;

    /// <summary>Tam şarjlı plazma bolt'unun hızı — otomatik nişanın öngörüsü için.</summary>
    const float PlasmaMaxSpeed = 28f;

    /// <summary>
    /// Aktif silahın mermi hızı — otomatik nişanın öngörü hesabı okur. Lazer
    /// anlıktır; otomatik nişan plazmayı hep TAM şarjla bırakır.
    /// </summary>
    public float ProjectileSpeed => weaponType switch
    {
        WeaponType.Plasma => PlasmaMaxSpeed,
        WeaponType.Laser  => 1000f,
        _                 => KineticBulletSpeed,
    };

    MainGunAim _aim;

    /// <summary>
    /// Tetik: elle modda oyuncunun, otomatik modlarda <see cref="MainGunAim"/>'in.
    /// Ateş yollarının (kinetik / lazer / plazma) hiçbiri kimin bastığını bilmez.
    /// </summary>
    bool TriggerHeld => _aim != null && _aim.Automated ? _aim.TriggerHeld : PointerInput.FireHeld;

    bool Automated => _aim != null && _aim.Automated;

    public WeaponType weaponType   = WeaponType.Kinetic;
    public float damage            = 10f;
    public float fireRate          = 1.00f;   // Kinetik: atışlar arası, Plazma: atış sonrası bekleme
    public float energyCostPerShot = 3f;      // Lazer: enerji/saniye (beam aktifken)
    public float chargeTime        = 2.0f;    // Plazma: tam şarja ulaşma süresi

    private float      _nextFireTime;
    private float      _chargeStart = -1f;
    private GameObject _chargeSphere;
    private SfxLoop    _chargeLoop;   // küreye bağlı; küre yok olunca kendiliğinden susar
    private LaserBeam  _activeLaserBeam;  // aktif beam varsa yeni ateş edilmez

    private Sprite _kineticSprite;
    private Sprite _plasmaCircle;  // şarj küresi ve bolt için

    void Start()
    {
        // Nişan çizgisi silahın KENDİ nesnesine kurulur: namlu yönü bu
        // transform'un +y'si, çizgi de merminin çıktığı yerden aynı ekseni
        // kullanıyor (bkz. AimLine). Ayrı bir nesneye kurulsaydı iki dönüş
        // birbirini kovalardı.
        gameObject.AddComponent<AimLine>();

        // Otomatik nişan silahla AYNI nesnede: namluyu (bu transform) döndürür.
        _aim = gameObject.AddComponent<MainGunAim>();

        _kineticSprite = SkinLibrary.Get(SkinId.PlayerBulletKinetic, 10, 30, Color.white);

        // Plazma küresi yumuşak kenarlıdır; skin yoksa prosedürel daire kullanılır
        _plasmaCircle  = SkinLibrary.Has(SkinId.PlayerBulletPlasma)
                       ? SkinLibrary.Get(SkinId.PlayerBulletPlasma, 32, 32, Color.white)
                       : MakeCircleSprite(32, Color.white); // renk runtime'da set edilir
    }

    void OnDestroy()
    {
        CancelCharge();
        CancelLaserBeam();
    }

    // ── Sayaçlar ──────────────────────────────────────────────────────────────

    ShipLoadout _loadout;

    /// <summary>Aktif silah tipinin sayaçları (bkz. ShipLoadout.WeaponStats).</summary>
    ComponentStats Stats
    {
        get
        {
            if (_loadout == null) _loadout = GetComponentInParent<ShipLoadout>();
            return _loadout != null ? _loadout.WeaponStats(weaponType) : null;
        }
    }

    // "Menzilde düşman var mı" taraması 0.25 sn'de bir yapılır — sahneyi gezen
    // bir sorgu. Kayda girmez: bir sonraki taramada yeniden hesaplanan önbellek.
    float _engageScanTimer;
    bool  _enemyInRange;

    /// <summary>
    /// Ana silahın dövüş süresi: menzilinde (bütün kadraj, ViewBounds.MaxShotRange)
    /// düşman varken geçen süre. Nişanı oyuncu alıyor; "hedefe kilitli" diye bir
    /// durum yok, ölçülebilecek olan düşmanın ulaşılabilir olduğu süre.
    /// </summary>
    void TrackEngagement()
    {
        if (UpgradeUI.IsPaused) return;

        _engageScanTimer -= Time.deltaTime;
        if (_engageScanTimer <= 0f)
        {
            _engageScanTimer = 0.25f;
            _enemyInRange    = AnyEnemyInRange();
        }

        if (_enemyInRange && Stats != null) Stats.engagedTime += Time.deltaTime;
    }

    bool AnyEnemyInRange()
    {
        float range = ViewBounds.MaxShotRange;
        Vector2 at  = transform.position;
        foreach (var e in FindObjectsByType<EnemyBot>(FindObjectsSortMode.None))
            if (e.IsValidTarget && Vector2.Distance(at, e.transform.position) <= range) return true;
        foreach (var b in FindObjectsByType<BossShip>(FindObjectsSortMode.None))
            if (b.IsValidTarget && Vector2.Distance(at, b.transform.position) <= range) return true;
        return false;
    }

    void Update()
    {
        TrackEngagement();

        if (PointerInput.Locked)
        {
            CancelCharge();
            CancelLaserBeam();
            return;
        }

        switch (weaponType)
        {
            case WeaponType.Kinetic: UpdateKinetic(); break;
            case WeaponType.Laser:   UpdateLaser();   break;
            case WeaponType.Plasma:  UpdatePlasma();  break;
        }
    }

    // -------------------------------------------------------------------------
    // Mod: Kinetik
    // -------------------------------------------------------------------------

    void UpdateKinetic()
    {
        if (TriggerHeld && Time.time >= _nextFireTime)
        {
            _nextFireTime = Time.time + fireRate;
            SpawnBullet(_kineticSprite, WeaponType.Kinetic, speed: KineticBulletSpeed);
            Sfx.Play(SfxId.GunRail, transform.position);
            _aim?.OnShot();
        }
    }

    // -------------------------------------------------------------------------
    // Mod: Lazer — sürekli ışın, basılı tut = açık, bırak = kapalı
    // -------------------------------------------------------------------------

    void UpdateLaser()
    {
        bool held = TriggerHeld;

        if (held && _activeLaserBeam == null)
        {
            // Child olarak spawn — parent (WeaponMount) döndükçe beam yönü otomatik güncellenir
            var go = new GameObject("LaserBeam");
            go.transform.SetParent(transform, false);
            // Namlu ucundan başlasın — kökten çıkarsa ışın namlunun içinde görünür
            go.transform.localPosition = new Vector3(0f, WeaponMount.BarrelLength, 0f);
            go.transform.localRotation = Quaternion.identity;

            float energyMulti    = BoostController.Mode == BoostMode.Shield ? 1f / 3f :
                                   BoostController.Mode == BoostMode.Weapon  ? 3f      : 1f;

            var beam             = go.AddComponent<LaserBeam>();
            beam.damage          = damage;
            beam.weaponType      = WeaponType.Laser;
            beam.continuous      = true;
            beam.energyPerSecond = energyCostPerShot * energyMulti;
            // Sabit 22 birim kadrajın yarısına bile ulaşmıyordu (bkz. ViewBounds)
            beam.maxRange        = ViewBounds.MaxShotRange;
            beam.stats           = Stats;   // ışın atış saymaz — ıskalamaz
            beam.damageLevel     = _loadout != null ? _loadout.GetWeaponStatLevel(WeaponType.Laser, "damage") : 0;
            beam.Init();
            _activeLaserBeam = beam;
            // Işın nesnesi yok olunca (bırakma, kilit) ses kendiliğinden söner
            Sfx.StartLoop(SfxId.GunLaserLoop, go);
        }
        else if (!held)
        {
            CancelLaserBeam();
        }
    }

    void CancelLaserBeam()
    {
        if (_activeLaserBeam == null) return;
        Destroy(_activeLaserBeam.gameObject);
        _activeLaserBeam = null;
    }

    // -------------------------------------------------------------------------
    // Mod: Plazma — Another World tarzı şarj + bırak
    // -------------------------------------------------------------------------

    void UpdatePlasma()
    {
        bool held, released;
        if (Automated)
        {
            // Otomatik nişan plazmayı TAM şarjla ve bekleme bitmişken bırakır;
            // hedef kaybolursa şarjı tutar, yeni hedefte hemen bırakır.
            held     = _aim.TriggerHeld;
            released = held && ChargeRatio() >= 1f && Time.time >= _nextFireTime;
        }
        else
        {
            held     = PointerInput.FireHeld;
            released = PointerInput.FireReleased;
        }

        if (held)
        {
            if (_chargeStart < 0f)
            {
                _chargeStart  = Time.time;
                _chargeSphere = CreateChargeSphere();
                _chargeLoop   = Sfx.StartLoop(SfxId.GunPlasmaChargeLoop, _chargeSphere);
            }
            float ratio = ChargeRatio();
            UpdateChargeSphere(ratio);
        }

        if (released)
        {
            float heldSeconds = _chargeStart >= 0f ? Time.time - _chargeStart : 0f;
            float ratio       = Mathf.Clamp01(heldSeconds / chargeTime);
            CancelCharge();

            float minCharge = chargeTime * 0.25f;
            if (heldSeconds >= minCharge && Time.time >= _nextFireTime)
            {
                _nextFireTime = Time.time + fireRate;
                FirePlasmaBolt(ratio);
                _aim?.OnShot();
            }
        }
    }

    float ChargeRatio() =>
        _chargeStart >= 0f ? Mathf.Clamp01((Time.time - _chargeStart) / chargeTime) : 0f;

    void CancelCharge()
    {
        _chargeStart = -1f;
        if (_chargeSphere != null) { Destroy(_chargeSphere); _chargeSphere = null; }
    }

    GameObject CreateChargeSphere()
    {
        var go = new GameObject("PlasmaCharge");
        go.transform.SetParent(transform, false);
        // Namlu ucu — uzunluk WeaponMount.BarrelLength'ten gelir.
        // transform.up = ateş yönü → local Y pozitifi = namlu ucu
        go.transform.localPosition = new Vector3(0f, WeaponMount.BarrelLength, 0f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite       = _plasmaCircle;
        sr.sortingOrder = 15;
        go.transform.localScale = Vector3.one * 0.04f;
        return go;
    }

    void UpdateChargeSphere(float ratio)
    {
        if (_chargeSphere == null) return;
        float scale = Mathf.Lerp(0.04f, 0.60f, ratio);
        _chargeSphere.transform.localScale = Vector3.one * scale;

        // Şarj sesi küreyle birlikte büyür: perde yükselir, ses açılır
        if (_chargeLoop != null)
        {
            _chargeLoop.Pitch  = Mathf.Lerp(0.7f, 1.6f, ratio);
            _chargeLoop.Volume = Mathf.Lerp(0.5f, 1f, ratio);
        }
        var sr = _chargeSphere.GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.color = Color.Lerp(
                new Color(0.3f, 1f, 0.2f, 0.75f),
                new Color(0.9f, 1f, 0.4f, 1.00f),
                ratio);
    }

    void FirePlasmaBolt(float chargeRatio)
    {
        float dmgMulti = BoostController.Mode == BoostMode.Weapon ? 2f   :
                         BoostController.Mode == BoostMode.Shield  ? 1f/3f : 1f;
        float sclMulti = BoostController.Mode == BoostMode.Weapon ? 1.5f :
                         BoostController.Mode == BoostMode.Shield  ? 0.6f  : 1f;

        // Beam genişliği = şarj anındaki küre çapı
        float beamWidth = Mathf.Lerp(0.10f, 0.65f, chargeRatio) * sclMulti;
        float maxLen    = 60f;                                       // sabit, ekranı her zaman aşar
        float spd       = Mathf.Lerp(14f, 28f, chargeRatio);       // ×2 hız (önceki değişiklikten)
        float totalDmg  = damage * Mathf.Lerp(0.5f, 2.5f, chargeRatio) * dmgMulti;

        var go = new GameObject("PlasmaBeam");
        // Namlu ucundan spawn — uzunluk WeaponMount'tan gelir
        go.transform.SetPositionAndRotation(
            transform.position + transform.up * WeaponMount.BarrelLength,
            transform.rotation);

        var beam = go.AddComponent<PlasmaBeam>();
        beam.beamWidth    = beamWidth;
        beam.maxLength    = maxLen;
        beam.headSpeed    = spd;
        beam.totalEnergy  = totalDmg;
        // Bir düşmanı 0.33 saniyede tüketir; kalabalık grupta daha hızlı
        beam.dps          = totalDmg * 3f;
        beam.weaponType   = WeaponType.Plasma;
        beam.emitDuration = 0.2f;   // namludan çıkış süresi — sonrası bolt olarak uçar
        beam.stats        = Stats;

        // Plazma bir ışın değil uçan bir bolttur — ıskalar, isabet oranına girer
        if (beam.stats != null) beam.stats.shotsFired++;

        Sfx.Play(SfxId.GunPlasmaFire, transform.position, size: Mathf.Lerp(0.7f, 1.4f, chargeRatio));
    }

    // -------------------------------------------------------------------------
    // Ortak yardımcılar
    // -------------------------------------------------------------------------

    void SpawnBullet(Sprite sprite, WeaponType type, float speed)
    {
        float damageMulti = BoostController.Mode == BoostMode.Weapon ? 2f   :
                            BoostController.Mode == BoostMode.Shield  ? 1f/3f : 1f;
        float scaleMulti  = BoostController.Mode == BoostMode.Weapon ? 1.5f :
                            BoostController.Mode == BoostMode.Shield  ? 0.6f  : 1f;

        var go = new GameObject("Bullet");
        // Namlu ucundan çıksın — mount noktası namlunun kökü
        go.transform.SetPositionAndRotation(
            transform.position + transform.up * WeaponMount.BarrelLength,
            transform.rotation);
        go.transform.localScale = Vector3.one * scaleMulti;

        // Boyut boost'suz hasardan: boost'un kendi boyut çarpanı zaten kökte
        ProjectileLook.Apply(go, sprite, Color.white, Bullet.GlowColor, 20, damage);

        var b = go.AddComponent<Bullet>();
        b.speed       = speed;
        b.damage      = damage * damageMulti;
        b.weaponType  = type;
        b.boostAtFire = BoostController.Mode;
        b.stats       = Stats;
        if (b.stats != null) b.stats.shotsFired++;
        // Kadraj ATEŞ ANINDA ne kadar genişti. İsabet anındaki değil: soru
        // "hangi kadrajda nişan alındı" — mermi uçarken imleç çoktan yer
        // değiştirmiş olur. boostAtFire ile aynı gerekçe.
        b.zoomAtFire  = CameraController.ZoomOrani;

        // İsabet oranının PAYDASI. Işınlar buraya girmez (ıskalamazlar), yani
        // oran yalnızca mermili silahlar için anlamlıdır.
        //
        // Boost etiketi şart: silah boost'u hasarı ×2, mermi boyutunu ×1.5
        // yapıyor; kalkan boost'u ise ×1/3 ve ×0.6. Yani boost, hem hasarı hem
        // İSABET OLASILIĞINI değiştiriyor. Etiketsiz toplanan bir isabet oranı
        // üç ayrı silahın karışımı olurdu.
        BalanceLog.Event("shot_fired")
                  .Str("kaynak", "ana")
                  .Str("silah",  type.ToString())
                  .Str("boost",  b.boostAtFire.ToString())
                  .Num("hasar",  b.damage)
                  .Num("boyut",  scaleMulti)
                  .Num("hiz",    speed)
                  .Num("zoom",   b.zoomAtFire)
                  .End();
    }

    // Dairesel (alpha kenar kesen) sprite — plazma küre ve bolt için
    static Sprite MakeCircleSprite(int res, Color color)
    {
        var tex     = new Texture2D(res, res);
        tex.filterMode = FilterMode.Bilinear;
        var pixels  = new Color[res * res];
        float center = (res - 1) / 2f;
        float radius = center;
        for (int i = 0; i < pixels.Length; i++)
        {
            float dx   = (i % res) - center;
            float dy   = (i / res) - center;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            // Yumuşak kenar (anti-alias benzeri)
            float alpha = Mathf.Clamp01(1f - (dist - radius + 1.5f));
            pixels[i] = new Color(color.r, color.g, color.b, alpha * color.a);
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), res);
    }

    // ── Kayıt ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Bir sonraki atışa KALAN süre. _nextFireTime mutlak bir Time.time değeri;
    /// uygulama yeniden açılınca Time.time sıfırdan başladığı için mutlak değer
    /// kaydedilseydi silah dakikalarca ateş edemezdi.
    /// </summary>
    public float CooldownRemaining => Mathf.Max(0f, _nextFireTime - Time.time);

    public void RestoreCooldown(float remaining) => _nextFireTime = Time.time + Mathf.Max(0f, remaining);

    /// <summary>ShipLoadout tarafından çağrılır.</summary>
    public void Configure(ComponentDefinition def)
    {
        CancelCharge(); // silah değişince şarjı iptal et
        weaponType        = def.weaponType;
        damage            = def.weaponDamage            > 0 ? def.weaponDamage            : 10f;
        fireRate          = def.weaponFireRate           > 0 ? def.weaponFireRate           : 0.15f;
        energyCostPerShot = def.weaponEnergyCostPerShot;   // kinetik enerji yemez — fallback yok
        chargeTime        = def.weaponChargeTime         > 0 ? def.weaponChargeTime         : 2.0f;
    }
}
