using UnityEngine;

/// <summary>
/// Ateşlenen mermi. Kendi yerel yukarı yönünde ileri gider,
/// menzili kadar uçtuktan sonra otomatik olarak yok olur.
/// </summary>
public class Bullet : MonoBehaviour
{
    public float      speed      = 8f;
    public float      damage     = 10f;
    public WeaponType weaponType = WeaponType.Kinetic;

    /// <summary>
    /// Ateşlendiği andaki boost modu — denge kaydı için. ANLIK moda bakılamaz:
    /// mermi yolda giderken oyuncu boost'u kapatabilir, oysa bu merminin boyutu
    /// ve hasarı ateşlendiği anda belirlendi. İsabet oranı boost'a göre
    /// ayrıştırılacaksa (mermi boyutu ×0.6 ile ×1.5 arasında değişiyor) etiketin
    /// mermiyle birlikte TAŞINMASI gerekir.
    /// </summary>
    public BoostMode boostAtFire = BoostMode.None;

    /// <summary>
    /// Ateşlendiği andaki kadraj genişliği (0 = dinlenme, 1 = tam zoom-out).
    /// <see cref="boostAtFire"/> ile aynı gerekçeyle mermiyle TAŞINIR: isabet
    /// anındaki zoom başka bir şeydir, oysa nişan ateş anındaki kadrajda
    /// alındı. İsabet oranını zoom'a göre ayırmanın tek doğru anahtarı bu.
    /// </summary>
    public float zoomAtFire;

    /// <summary>
    /// Ömür (sn). 0 ya da altı: menzilden türet (varsayılan). Kayıttan kurulan
    /// mermi buraya KALAN süreyi yazar.
    /// </summary>
    public float lifeTime;

    /// <summary>
    /// Ateşleyen silah tipinin sayaçları (ShipLoadout.WeaponStats). Kayda
    /// girmez: kayıttan kurulan mermi onu silah tipinden yeniden bulur.
    /// </summary>
    public ComponentStats stats;

    /// <summary>Ana silah mermisinin hâlesi — sıcak beyaz.</summary>
    public static readonly Color GlowColor = new Color(1f, 0.85f, 0.55f);

    float _bornAt;
    bool  _started;

    // Aynı karede hem trigger hem süpürme vurursa mermi iki kez hasar yazmasın.
    bool  _spent;

    /// <summary>Collider'ın yarı boyu (yerel yukarı) — süpürme bu kadar uzatılır.</summary>
    const float HalfLength = 0.15f;

    // Süpürme sonuçları paylaşılan tamponda; her mermi her karede dizi
    // ayırsaydı hızlı ateşte GC yükü olurdu (TurretBullet ile aynı desen).
    static readonly System.Collections.Generic.List<RaycastHit2D> _sweep = new();

    void Awake()
    {
        BoxCollider2D col = gameObject.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(0.1f, HalfLength * 2f);

        Rigidbody2D rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType    = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
    }

    void Start()
    {
        // Ömür MENZİLDEN türer, sabit değil. 3 saniye + 6 hız = 18 birimlik bir
        // menzil demekti; kadraj ise zoom-out'ta 32 birime açılıyor, yani mermi
        // ekranın ortasında buharlaşıyordu.
        if (lifeTime <= 0f)
            lifeTime = ViewBounds.MaxShotRange / Mathf.Max(speed, 0.01f);

        _bornAt  = Time.time;
        _started = true;
        Destroy(gameObject, lifeTime);
    }

    void Update()
    {
        if (UpgradeUI.IsPaused) return;
        if (_spent) return;

        float step = speed * Time.deltaTime;

        // Yol SÜPÜRÜLEREK gidilir (TurretBullet.Sweep ile aynı gerekçe). Mermi
        // Update'te ilerliyor, trigger tespiti ise fizik adımında; oyun hızı
        // 10x'teyken kare 0.33 sn'ye çıkıyor ve 6 birim/sn'lik mermi karede
        // 2 birim atlıyordu — 0.2 yarıçaplı bir gövdenin içinden hiç
        // değmeden geçebiliyordu. Işın yolun tamamını görür; OnTriggerEnter2D
        // merminin ÜSTÜNE gelen hedefler için yerinde kalır.
        if (step > 0f)
        {
            Vector2 dir   = transform.up;
            int     count = Physics2D.Raycast(transform.position, dir,
                                              ContactFilter2D.noFilter, _sweep, step + HalfLength);
            if (count > 0)
            {
                _sweep.Sort((a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < _sweep.Count; i++)
                    if (TryHit(_sweep[i].collider, _sweep[i].point)) return;
            }
        }

        transform.Translate(Vector3.up * step, Space.Self);
    }

    void OnTriggerEnter2D(Collider2D other) => TryHit(other, transform.position);

    /// <summary>
    /// Bu collider'a vurulabiliyorsa hasarı uygular, efekti çarpma NOKTASINDA
    /// oynatır ve mermiyi yok eder. Hem süpürme hem trigger buradan geçer.
    /// </summary>
    bool TryHit(Collider2D other, Vector2 hitPos)
    {
        if (other == null || _spent) return false;

        // Yüzey hasardan ÖNCE okunur: bu vuruş kalkanı düşürecekse bile
        // çarpmanın kendisi kalkana olmuştur.
        var surface = DamageUtil.SurfaceOf(other);

        bool hit;
        using (DamageSource.From(stats)) hit = DamageUtil.TryDamage(other, damage, weaponType);
        if (!hit) return false;

        _spent = true;
        if (stats != null) stats.shotsHit++;
        bool lethal = other.GetComponent<HealthBar>()?.currentHealth <= 0f;

        // İsabet oranının payı. Payda shot_fired'dır: ıskalayan mermi ömrü
        // dolunca sessizce yok olur, yani "ateşlendi ama isabet yok" farkı
        // ıskalamayı verir. Işınlar bu sayıma GİRMEZ — ıskalamazlar.
        BalanceLog.Event("shot_hit")
                  .Str("kaynak", "ana")
                  .Str("silah",  weaponType.ToString())
                  .Str("boost",  boostAtFire.ToString())
                  .Str("yuzey",  surface.ToString())
                  .Str("hedef",  DamageUtil.TypeNameOf(other))
                  .Num("hasar",  damage)
                  .Num("zoom",   zoomAtFire)
                  .Bool("oldurdu", lethal)
                  .End();

        HitEffect.SpawnImpact(hitPos, transform.up, other.transform.position,
                              surface, damage, lethal);
        if (surface == ImpactSurface.Shield)
            DamageUtil.ShieldFlash(other, hitPos);
        Destroy(gameObject);
        return true;
    }

    // ── Kayıt ─────────────────────────────────────────────────────────────────

    /// <summary>Start'ı çalışmamış merminin ömrü henüz türetilmedi: 0 = türet.</summary>
    float LifeLeft => _started ? Mathf.Max(0.01f, lifeTime - (Time.time - _bornAt)) : lifeTime;

    public PlayerBulletState CaptureState() => new PlayerBulletState
    {
        pos        = transform.position,
        rotation   = transform.eulerAngles.z,
        scale      = transform.localScale.x,
        speed      = speed,
        damage     = damage,
        zoom       = zoomAtFire,
        life       = LifeLeft,
        weaponType = (int)weaponType,
        boost      = (int)boostAtFire,
    };

    /// <summary>
    /// Görsel WeaponController.SpawnBullet ile aynı çağrıdan gelir — ana silahın
    /// mermi tanesi yalnızca kinetik silahta var.
    /// </summary>
    public static Bullet Rebuild(PlayerBulletState s)
    {
        var go = new GameObject("Bullet");
        go.transform.SetPositionAndRotation(s.pos, Quaternion.Euler(0f, 0f, s.rotation));
        go.transform.localScale = Vector3.one * s.scale;

        // Boyut boost'suz hasardan türer — WeaponController.SpawnBullet ile aynı
        var boost = (BoostMode)s.boost;
        float rawDamage = s.damage / (boost == BoostMode.Weapon ? 2f :
                                      boost == BoostMode.Shield ? 1f / 3f : 1f);
        ProjectileLook.Apply(go, SkinLibrary.Get(SkinId.PlayerBulletKinetic, 10, 30, Color.white),
                             Color.white, GlowColor, 20, rawDamage);

        var b = go.AddComponent<Bullet>();
        b.speed       = s.speed;
        b.damage      = s.damage;
        b.weaponType  = (WeaponType)s.weaponType;
        b.boostAtFire = (BoostMode)s.boost;
        b.zoomAtFire  = s.zoom;
        b.lifeTime    = s.life;
        b.stats       = Object.FindFirstObjectByType<ShipLoadout>()?.WeaponStats(b.weaponType);
        return b;
    }
}
