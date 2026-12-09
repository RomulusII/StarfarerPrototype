using UnityEngine;

/// <summary>
/// Işın tabanlı lazer.  Üç kullanım senaryosu:
///
/// 1) Oyuncu ana silahı (continuous=true):
///    WeaponController'ın child'ı olarak spawn edilir; parent döndükçe aim yönü takip eder.
///    Sol tık basılı olduğu sürece aktif, bırakılınca WeaponController destroy eder.
///    Enerji biterse kendisi kapanır.
///
/// 2) Lazer turret (continuous=false, burnDuration>0):
///    TurretController'ın child'ı olarak spawn edilir; burnDuration saniye yanar, sonra yok olur.
///    Enerji ateş anında ödenir, beam.energyPerSecond = 0.
///
/// 3) Düşman lazeri (continuous=false, hitsPlayer=true):
///    Düşman barrelından top-level spawn; transform.up = ateş yönü şeklinde ayarlanır.
///    burnDuration saniye player'a DPS verir.
/// </summary>
public class LaserBeam : MonoBehaviour
{
    public float      damage          = 80f;   // hasar/saniye
    public float      burnDuration    = 0.1f;  // continuous=false ise geçerli
    public float      energyPerSecond = 20f;   // enerji tüketimi/saniye (0 = ücretsiz)
    public WeaponType weaponType      = WeaponType.Laser;
    public float      maxRange        = 22f;
    public bool       continuous      = false; // true → süre sınırı yok, dışarıdan kapatılır
    public bool       hitsPlayer      = false; // true → düşman lazeri, player'a hasar verir

    /// <summary>
    /// Silahın HASAR stat seviyesi (0–10). Oyuncu ışınının rengi ondan gelir:
    /// ışık tayfını izleyerek kırmızı → sarı → yeşil → mavi → mor
    /// (bkz. <see cref="SpectrumColor"/>). Düşman ışını bunu kullanmaz.
    /// </summary>
    public int        damageLevel     = 0;

    /// <summary>Hasarın yazılacağı sayaç (turret ya da ana silah). Düşman lazerinde null.</summary>
    public ComponentStats stats;

    float        _remaining;
    Collider2D   _target;
    PlayerShip   _targetPlayer;
    FighterShip  _targetFighter;
    CollectorShip _targetCollector;
    // Düşman ışınının sahibi — hasar atfı için. Işın gemiye ebeveynli
    // olduğundan (kayıttan kurulurken de) zincirden bulunur, kayda girmez.
    EnemyBot      _ownerBot;
    Vector3      _endPoint;
    LineRenderer _line;
    LineRenderer _halo;
    float        _haloSeed;
    Vector2      _hitNormal;
    float        _sparkTimer;

    // ── Başlatma ──────────────────────────────────────────────────────────────

    public void Init()
    {
        _remaining = burnDuration;
        UpdateRaycast();
        BuildVisual();
    }

    // ── Güncelleme ────────────────────────────────────────────────────────────

    void Update()
    {
        if (UpgradeUI.IsPaused) return;

        if (!continuous)
        {
            _remaining -= Time.deltaTime;
            if (_remaining <= 0f) { Destroy(gameObject); return; }
        }

        // Enerji tüketimi (0 ise EnergyBus'a dokunmaz)
        if (energyPerSecond > 0f && EnergyBus.Instance != null)
        {
            if (!EnergyBus.Instance.RequestEnergy(energyPerSecond * Time.deltaTime))
            {
                Destroy(gameObject);
                return;
            }
        }

        // Boost çarpanları — sadece oyuncu silahları için geçerli
        float dmgMulti = !hitsPlayer
            ? (BoostController.Mode == BoostMode.Weapon  ? 2f      :
               BoostController.Mode == BoostMode.Shield   ? 1f / 3f : 1f)
            : 1f;

        UpdateRaycast();
        UpdateVisual();
        ApplyDamage(damage * dmgMulti, Time.deltaTime);
        UpdateSparks();
    }

    // ── Raycast ───────────────────────────────────────────────────────────────

    void UpdateRaycast()
    {
        Vector2 origin    = transform.position;
        Vector2 direction = transform.up;

        var hits = Physics2D.RaycastAll(origin, direction, maxRange);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        // Işın her karede yeniden atılır; hedefler de her karede SIFIRLANIR.
        // Düşman lazerinde _targetPlayer korunuyordu ve Init() zaten sahnedeki
        // gemiyi yazıyordu: ışın nereye bakarsa baksın, hatta hiçbir şeye
        // değmese bile, oyuncu hasar alıyordu.
        _target          = null;
        _targetPlayer    = null;
        _targetFighter   = null;
        _targetCollector = null;
        _endPoint        = transform.position + (Vector3)(direction * maxRange);

        foreach (var hit in hits)
        {
            var c = hit.collider;

            if (hitsPlayer)
            {
                // Düşman ışını oyuncu tarafında ne bulursa onu yakar —
                // savaşçılar ve toplayıcılar dahil.
                var ship      = c.GetComponent<PlayerShip>();
                var fighter   = c.GetComponent<FighterShip>();
                var collector = c.GetComponent<CollectorShip>();
                if (ship != null || fighter != null || collector != null)
                {
                    _targetPlayer    = ship;
                    _targetFighter   = fighter;
                    _targetCollector = collector;
                    _endPoint        = hit.point;
                    _hitNormal       = hit.normal;
                    break;
                }
            }
            else
            {
                if (c.GetComponent<EnemyBot>()       != null ||
                    c.GetComponent<BarrierShield>()  != null ||
                    c.GetComponent<BossHardpoint>()  != null ||
                    c.GetComponent<BossShip>()       != null)
                {
                    _target    = c;
                    _endPoint  = hit.point;
                    _hitNormal = hit.normal;
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Hasarı HER KAREDE uygular — oyuncu hedefin barının akıcı düştüğünü görür.
    ///
    /// Bunu yapabilmemizin sebebi zırhın burada ORAN olarak hesaplanması:
    /// <see cref="BalanceConfig.BeamArmorEfficiency"/> ışını "saniyede bir atış"
    /// sayıp 0..1 arası bir katsayı döner, hedefe de zırhın uygulandığı
    /// bildirilir. Böylece hasarın sıklığı ile zırhın ısırığı BİRBİRİNDEN
    /// BAĞIMSIZ olur.
    ///
    /// Eskiden ikisi bağlıydı ve iki kötü seçenek vardı: sık uygula (zırh 60 kez
    /// ısırır, ışın gücünün %90'ını kaybeder, üstelik hasar kare hızına bağlanır)
    /// ya da seyrek uygula (zırh doğru ısırır ama hedef yarım saniye hiç hasar
    /// almamış gibi durur — ışının vurduğu görünmez).
    /// </summary>
    void ApplyDamage(float dps, float dt)
    {
        if (dps <= 0f || dt <= 0f) return;

        if (hitsPlayer)
        {
            // Ana geminin gövde zırhı ışında ORAN olarak işler (dps geçilir);
            // savaşçı ve toplayıcının zırhı yok.
            float amount = dps * dt;
            if (_targetPlayer != null)
            {
                if (_ownerBot == null) _ownerBot = GetComponentInParent<EnemyBot>();
                var od = _ownerBot != null ? _ownerBot.Data : null;
                using (EnemyDamageSource.From(od != null ? od.name : null, od != null ? od.tier : 0))
                    _targetPlayer.TakeDamage(amount, beamDps: dps);
            }
            _targetFighter?.TakeDamage(amount);
            _targetCollector?.TakeDamage(amount);
            return;
        }

        if (_target == null) return;

        float efficiency = BalanceConfig.Instance.BeamArmorEfficiency(
            dps, DamageUtil.ArmorOf(_target));

        using (DamageSource.From(stats))
            DamageUtil.TryDamage(_target, dps * efficiency * dt, weaponType,
                                 armorPreApplied: true);
    }

    // ── Görsel ────────────────────────────────────────────────────────────────

    void BuildVisual()
    {
        _line = gameObject.AddComponent<LineRenderer>();
        _line.positionCount     = 2;
        _line.startWidth        = 0.05f;
        _line.endWidth          = 0.02f;
        _line.useWorldSpace     = true;
        _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _line.receiveShadows    = false;
        _line.sortingOrder      = 5;
        _line.material          = new Material(Shader.Find("Sprites/Default"));

        // Hale: ışının etrafında titreşen geniş, çok silik bir şerit. Ayrı
        // nesne — tek bir LineRenderer iki genişlik çizemez.
        var hgo = new GameObject("LaserHalo");
        hgo.transform.SetParent(transform, false);
        _halo = hgo.AddComponent<LineRenderer>();
        _halo.positionCount     = 2;
        _halo.useWorldSpace     = true;
        _halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _halo.receiveShadows    = false;
        _halo.sortingOrder      = 4;           // çekirdeğin altında
        _halo.textureMode       = LineTextureMode.Stretch;
        _halo.material          = new Material(Shader.Find("Sprites/Default"))
                                  { mainTexture = HaloTexture() };
        _haloSeed = Random.Range(0f, 100f);

        UpdateVisual();
    }

    // ── Renk ──────────────────────────────────────────────────────────────────

    /// <summary>Tayfın son noktası (renk tonu): 0 kırmızı … 0.78 mor.</summary>
    const float SpectrumEndHue = 0.78f;

    /// <summary>
    /// Hasar seviyesinin ışık tayfındaki rengi. Ton doğrusal ilerler:
    /// Sv0 kırmızı, ~Sv2 sarı, ~Sv4 yeşil, ~Sv8.5 mavi, Sv10 mor. Tam doygun
    /// değil (0.85): katıksız renkler koyu zeminde ışık değil boya gibi okunuyor.
    /// </summary>
    public static Color SpectrumColor(int level)
    {
        float t = Mathf.Clamp01(level / (float)ShipComponentBase.MaxStatLevel);
        return Color.HSVToRGB(t * SpectrumEndHue, 0.85f, 1f);
    }

    Color BeamColor => hitsPlayer
        ? new Color(1f, 0.35f, 0.1f)          // düşman lazeri: turuncu-kırmızı
        : SpectrumColor(damageLevel);

    // Hale ölçüleri — çekirdek 0.05 → 0.02
    const float HaloStartWidth = 0.22f;
    const float HaloEndWidth   = 0.10f;
    const float HaloAlpha      = 0.14f;
    const float HaloFlickerHz  = 9f;

    static Texture2D s_haloTex;

    /// <summary>
    /// Enine yumuşak kenarlı doku (v ekseni şeridin genişliği): ortada en
    /// parlak, kenarlarda sıfır. Düz renk sert kenarlı bir boru gibi okunurdu.
    /// </summary>
    static Texture2D HaloTexture()
    {
        if (s_haloTex != null) return s_haloTex;
        const int H = 32;
        s_haloTex = new Texture2D(2, H) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < H; y++)
        {
            float v = Mathf.Abs(y / (H - 1f) * 2f - 1f);     // 0 ortada, 1 kenarda
            float a = Mathf.Pow(1f - v, 2f);
            for (int x = 0; x < 2; x++) s_haloTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        s_haloTex.Apply();
        return s_haloTex;
    }

    void UpdateVisual()
    {
        if (_line == null) return;
        _line.SetPosition(0, transform.position);
        _line.SetPosition(1, _endPoint);

        // Burst modda fade out; sürekli modda tam parlak
        float alpha = continuous ? 1f : Mathf.Clamp01(_remaining / Mathf.Max(burnDuration, 0.001f));
        Color beamColor = BeamColor;

        _line.startColor = new Color(beamColor.r, beamColor.g, beamColor.b, alpha);
        _line.endColor   = new Color(beamColor.r, beamColor.g, beamColor.b, alpha * 0.3f);

        if (_halo == null) return;
        _halo.SetPosition(0, transform.position);
        _halo.SetPosition(1, _endPoint);
        // Titreşim: genişlik ve parlaklık aynı gürültüyle oynar. Perlin —
        // rastgele sıçrama değil, akıcı bir kıpırtı. Gerçek zamanla (duraklatma
        // dışında) — oyun hızı 10x'te titreme cızırtıya dönmesin.
        float n   = Mathf.PerlinNoise(_haloSeed, Time.unscaledTime * HaloFlickerHz);
        float w   = 0.75f + 0.5f * n;
        float ha  = HaloAlpha * alpha * (0.6f + 0.8f * n);
        _halo.startWidth = HaloStartWidth * w;
        _halo.endWidth   = HaloEndWidth   * w;
        _halo.startColor = new Color(beamColor.r, beamColor.g, beamColor.b, ha);
        _halo.endColor   = new Color(beamColor.r, beamColor.g, beamColor.b, ha * 0.4f);
    }

    void UpdateSparks()
    {
        bool hitting = hitsPlayer
            ? (_targetPlayer != null || _targetFighter != null || _targetCollector != null)
            : (_target != null);
        if (!hitting) return;

        _sparkTimer -= Time.deltaTime;
        if (_sparkTimer > 0f) return;
        _sparkTimer = 0.06f; // saniyede ~17 emit → 17-34 parçacık

        // Kıvılcım ışının renginde, biraz beyaza çekilmiş — sıcak çarpma noktası
        Color sparkColor = hitsPlayer
            ? new Color(1f,  0.45f, 0.1f)  // düşman lazeri: turuncu
            : Color.Lerp(BeamColor, Color.white, 0.25f);

        HitEffect.SpawnLaserSparks(_endPoint, transform.up, _hitNormal, sparkColor);
    }

    void OnDestroy()
    {
        if (_line != null && _line.material != null)
            Destroy(_line.material);
        if (_halo != null && _halo.material != null)
            Destroy(_halo.material);
    }

    // ── Kayıt ─────────────────────────────────────────────────────────────────

    public float Remaining => _remaining;

    /// <summary>Sahibi (turret slotu / düşman) WorldSave tarafından doldurulur.</summary>
    public LaserBeamState CaptureState() => new LaserBeamState
    {
        localPos        = transform.localPosition,
        localRot        = transform.localEulerAngles.z,
        damage          = damage,
        burnDuration    = burnDuration,
        remaining       = _remaining,
        maxRange        = maxRange,
        energyPerSecond = energyPerSecond,
        weaponType      = (int)weaponType,
        hitsPlayer      = hitsPlayer,
    };

    public static LaserBeam Rebuild(LaserBeamState s, Transform parent)
    {
        var go = new GameObject(s.hitsPlayer ? "EnemyLaserBeam" : "TurretLaserBeam");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = s.localPos;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, s.localRot);

        var beam             = go.AddComponent<LaserBeam>();
        beam.damage          = s.damage;
        beam.weaponType      = (WeaponType)s.weaponType;
        beam.continuous      = false;
        beam.burnDuration    = s.burnDuration;
        beam.energyPerSecond = s.energyPerSecond;
        beam.hitsPlayer      = s.hitsPlayer;
        beam.maxRange        = s.maxRange;
        // Sahibi ebeveyn zincirinden bulunur — ayrı bir kayıt alanı gerekmez
        if (!s.hitsPlayer)
        {
            var owner = parent != null ? parent.GetComponentInParent<ShipComponentBase>() : null;
            beam.stats       = owner?.Stats;
            // Renk sahibin hasar seviyesinden yeniden türer — ayrı kayıt alanı gerekmez
            beam.damageLevel = owner != null ? owner.GetStatLevel("damage") : 0;
            Sfx.StartLoop(SfxId.TurLaser, go);
        }
        beam.Init();
        beam._remaining      = s.remaining;   // Init tam süreyle başlatır
        return beam;
    }

}
