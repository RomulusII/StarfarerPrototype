using UnityEngine;

/// <summary>
/// Enkaz (Debris) toplamak için hangardan üretilen küçük gemi.
/// Durum makinesi: Idle → GoToDebris → Collecting → Returning → Idle.
///
/// Kurallar:
///   - Enkaz hangardan MaxDebrisRange'den uzaksa hedef almaz / bırakır.
///     Solda bu mesafe LeftRangeFactor katıdır (bkz. DebrisTooFar).
///   - Tip ayrımı yapmaz: ne bulursa toplar. Kargo tipe göre ayrı sayılır ama
///     kapasite toplam üzerinden işler; hangara varınca hepsi birden boşaltılır.
///   - TEK istisna: deposu DOLU olan kaynağı hedef almaz. Bir kaynağın dolması
///     diğerinin toplanmasını durdurmamalı.
///   - Kargo dolunca Returning'e geçer.
///   - Kapasite dolmamışsa aynı seferde birden fazla enkaz toplayabilir.
///   - Toplanacak enkaz kalmadıysa ve kargoda bir şey varsa boşta beklemez —
///     ana gemiye dönüp kargoyu boşaltır.
///
/// ALARM: hasar alan toplayıcı kendisini ve AlarmRadius içindekileri
/// AlarmDuration boyunca alarma geçirir; yeni hasar süreyi tazeler ve yine
/// yayar. Alarmdaki toplayıcı:
///   - üstüne gelen gövde mermilerinden yana kaçar (bkz. ScanThreats),
///   - zikzaklı uçar,
///   - hangarın ÖNÜNDEKİ enkazı bırakır, yalnızca arkadakini hedef alır,
///   - burnunda kırmızı bir ışık yakıp söndürür.
/// </summary>
public class CollectorShip : MonoBehaviour
{
    // Sıra kayda (int) yazılır — yeni değer SONA eklenir.
    enum Phase { Idle, GoToDebris, Collecting, Returning, Repairing }

    public float maxHP       = 50f;
    public float currentHP   = 50f;
    public float salvageRate = 5f;
    public float maxCargo    = 30f;

    Phase        _phase = Phase.Idle;
    Debris       _target;

    // Diğer toplayıcıların çakışma kontrolü için
    public Debris ClaimedDebris =>
        (_phase == Phase.GoToDebris || _phase == Phase.Collecting) ? _target : null;
    Transform    _hangar;
    ShipMovement _movement;
    float        _hoverPhase;

    // Kargo tip başına ayrı tutulur; kapasite toplam üzerinden kontrol edilir.
    //
    // Miktarlar KESİRLİDİR. Eskiden kargo tam birime yuvarlanıyor, artan kesir
    // ayrı bir birikeçte bekliyor ve boşaltmada SIFIRLANIYORDU. Level 1'de bir
    // asteroit parçası 0.5 kaynak düşürür — yani kristalin tamamı, metalin de
    // her seferin artığı yuvarlamada yanıyordu.
    static readonly int TypeCount = System.Enum.GetValues(typeof(ResourceType)).Length;
    float[] _cargo;         // tip başına kargo
    float   _cargoTotal;    // tüm tiplerin toplamı — kapasite bunun üzerinden

    const float Mass          = 1.5f;
    const float MaxDebrisRange = 12f;   // hangardan max enkaz takip mesafesi

    // Solda menzil bu kat uzun. Enkaz hep sola kayar; toplayıcı ona yanaşıp
    // birlikte sürüklenirken 12 birimlik daire kısa geliyordu ve enkazı
    // yarım bırakıp dönüyordu.
    const float LeftRangeFactor = 2f;

    // ── Alarm ─────────────────────────────────────────────────────────────────
    const float AlarmDuration   = 10f;   // hasardan sonra kaçamak süresi
    const float AlarmRadius     = 4f;    // yakındaki toplayıcıları uyarma yarıçapı
    const float ThreatScanRange = 3f;    // bu mesafedeki mermiler taranır
    const float ThreatMissDist  = 0.6f;  // bundan yakın geçecek mermi tehdittir
    const float ThreatHorizon   = 1.2f;  // bu kadar saniye içinde varacak mermi
    const float ScanInterval    = 0.15f;
    // Tek bir yana kaçış hamlesi. Roket modelinde gemi önce burnunu çevirmeli
    // (dururken ~144°/sn) — 90°'lik dönüş tek başına ~0.6 sn sürüyor.
    const float DodgeDuration   = 0.6f;
    const float AlarmWander     = 22f;   // alarmda burun salınımı (derece)
    const float BlinkPeriod     = 0.8f;
    const float BlinkOn         = 0.18f; // periyotta ışığın yandığı süre (sn)

    float   _alarmTimer;   // > 0 → alarmda
    float   _scanTimer;
    float   _dodgeTimer;   // > 0 → yana kaçıyor
    Vector2 _dodgeDir;
    SpriteRenderer _alarmLight;

    public bool IsAlarmed => _alarmTimer > 0f;

    // ── Tamir ─────────────────────────────────────────────────────────────────
    const float RepairRange      = 1.5f;   // hangara bu kadar yakınken tamir olur
    const float RepairPerSecond  = 0.10f;  // maks. HP'nin oranı — sıfırdan 10 sn
    const float WoundedThreshold = 0.5f;   // bunun altında işi bırakıp hangara döner

    HealthBar _healthBar;

    bool IsWounded => currentHP < maxHP * WoundedThreshold;

    void Awake()
    {
        _hoverPhase  = Random.Range(0f, Mathf.PI * 2f);
        _cargo       = new float[TypeCount];
        BuildVisual();

        // HP tamken görünmez (HealthBar'ın kendi kuralı); minik gövde için ince
        _healthBar            = gameObject.AddComponent<HealthBar>();
        _healthBar.barWidth   = 0.3f;
        _healthBar.barHeight  = 0.04f;
        _healthBar.barOffsetY = 0.2f;

        var col       = gameObject.AddComponent<CircleCollider2D>();
        col.radius    = 0.2f;
        col.isTrigger = true;

        var rb          = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType     = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        _movement         = gameObject.AddComponent<ShipMovement>();
        _movement.mass    = Mass;
        _movement.agility = 1.6f;   // iş gemisi: enkaza hassas yanaşabilmeli
        _movement.grip    = 0.97f;
        _movement.wanderAngle = 0f;  // kaçamak manevra yok — düz ve verimli gider
    }

    public void Init(Transform hangar, float speed, float maxHP, float salvageRate)
    {
        _hangar               = hangar;
        this.maxHP            = maxHP;
        this.currentHP        = maxHP;
        this.salvageRate      = salvageRate;
        SyncHealthBar();
        _movement.enginePower = speed * Mass;
        _movement.Initialize(0f);
    }

    void Update()
    {
        if (UpgradeUI.IsPaused) return;

        UpdateAlarm(Time.deltaTime);
        UpdateRepair(Time.deltaTime);
        if (_dodgeTimer > 0f)
        {
            _movement.MoveInDirection(_dodgeDir);
            return;
        }

        switch (_phase)
        {
            case Phase.Idle:
                if (_cargoTotal >= maxCargo) { _phase = Phase.Returning; break; }
                if (IsWounded)               { _phase = _cargoTotal > 0f ? Phase.Returning : Phase.Repairing; break; }
                var d = FindClosestDebris();
                if (d != null) { _target = d; _phase = Phase.GoToDebris; }
                else if (_cargoTotal > 0f) _phase = Phase.Returning; // toplanacak yok → boşalt
                else HoverNearHangar();
                break;

            case Phase.GoToDebris:
                if (_target == null || _target.IsEmpty) { _target = null; _phase = Phase.Idle; break; }
                if (DebrisTooFar(_target))               { _target = null; _phase = Phase.Idle; break; }
                if (!Collectable(_target))               { _target = null; _phase = Phase.Idle; break; }
                if (IsAlarmed && InFront(_target))       { _target = null; _phase = Phase.Idle; break; }
                _movement.MoveToward(_target.transform.position, evasive: IsAlarmed);
                if (Vector2.Distance(transform.position, _target.transform.position) < 0.3f)
                    _phase = Phase.Collecting;
                break;

            case Phase.Collecting:
                if (_target == null || _target.IsEmpty) { _target = null; _phase = Phase.Idle; break; }
                // Enkaz sola kayarken toplayıcıyı menzil dışına sürüklemesin
                if (DebrisTooFar(_target))              { _target = null; _phase = Phase.Idle; break; }
                // Depo toplama SIRASINDA dolabilir — kalanı almanın anlamı yok
                if (!Collectable(_target))              { _target = null; _phase = Phase.Idle; break; }
                if (IsAlarmed && InFront(_target))      { _target = null; _phase = Phase.Idle; break; }
                if (_cargoTotal >= maxCargo)            { _phase = Phase.Returning; break; }
                // Enkaz ile birlikte sürüklen — motor kapalı, kalan hız sıfırlanır
                _movement.Halt();
                transform.position += (Vector3)(_target.Velocity * Time.deltaTime);

                int   ti   = (int)_target.resourceType;
                float take = Mathf.Min(salvageRate * Time.deltaTime, maxCargo - _cargoTotal);
                float got  = _target.Collect(take);
                _cargo[ti]  += got;
                _cargoTotal += got;

                if (_cargoTotal >= maxCargo) _phase = Phase.Returning;
                break;

            case Phase.Returning:
                if (_hangar == null) { _phase = Phase.Idle; break; }
                _movement.MoveToward(_hangar.position, evasive: IsAlarmed);
                if (Vector2.Distance(transform.position, _hangar.position) < 0.6f)
                {
                    UnloadCargo();
                    _phase = currentHP < maxHP ? (IsWounded ? Phase.Repairing : Phase.Idle) : Phase.Idle;
                }
                break;

            case Phase.Repairing:
                // Tam dolana kadar hangarın yanında bekler (tamiri UpdateRepair yapar)
                if (_hangar == null || currentHP >= maxHP) { _phase = Phase.Idle; break; }
                HoverNearHangar();
                break;
        }
    }

    /// <summary>Her kaynak tipini kendi envanterine boşaltır.</summary>
    void UnloadCargo()
    {
        for (int i = 0; i < _cargo.Length; i++)
        {
            var inv = ResourceInventory.Instance;
            if (_cargo[i] > 0f && inv != null)
            {
                float gained = inv.Add((ResourceType)i, _cargo[i]);
                inv.CountCollected((ResourceType)i, gained);
                inv.CountBurned((ResourceType)i, _cargo[i] - gained);
            }
            _cargo[i] = 0f;
        }
        _cargoTotal = 0f;
    }

    /// <summary>
    /// Bu enkazın kaynağı depoya SIĞIYOR mu? Dolu bir tipi toplamak kaynağı
    /// yakmakla kalmıyordu: toplayıcı kargosunu o tiple doldurup boşaltmaya
    /// dönüyor, dönüşte yine aynı tipi alıyordu — yani metal dolduğu anda
    /// kristal toplama pratikte duruyordu. Tip ayrımı yalnızca burada,
    /// DEPO DOLUYKEN yapılır; boş depoda toplayıcı hâlâ ne bulursa alır.
    /// </summary>
    static bool Collectable(Debris d)
    {
        if (d == null) return false;
        var inv = ResourceInventory.Instance;
        return inv == null || !inv.IsFull(d.resourceType);
    }

    /// <summary>
    /// Menzil bir DAİRE değil, sola doğru uzatılmış bir ELİPS: hangarın
    /// solundaki enkazda yatay mesafe <see cref="LeftRangeFactor"/>'a bölünür.
    ///
    /// Menzilin tamamı büyütülmedi. Sağ taraf dövüş alanıdır — oraya daha
    /// derin dalan toplayıcı düşmanın içine uçar; yukarı-aşağı uzatmak da
    /// hiçbir enkazı kurtarmaz, çünkü enkaz dikeyde değil yatayda kaçıyor.
    /// </summary>
    bool DebrisTooFar(Debris d)
    {
        if (_hangar == null) return false;

        Vector2 offset = d.transform.position - _hangar.position;
        if (offset.x < 0f) offset.x /= LeftRangeFactor;
        return offset.magnitude > MaxDebrisRange;
    }

    /// <summary>
    /// Hangarın yakınındaki toplayıcı tamir olur — hangar etrafında dönerken,
    /// boşaltırken ya da yaralı beklerken. Enerji harcamaz: toplayıcı ucuz bir
    /// iş gemisi, tamiri jeneratör hesabına bir kalem daha eklemezdi.
    /// </summary>
    void UpdateRepair(float dt)
    {
        if (_hangar == null || currentHP >= maxHP) return;
        if (Vector2.Distance(transform.position, _hangar.position) > RepairRange) return;
        currentHP = Mathf.Min(maxHP, currentHP + maxHP * RepairPerSecond * dt);
        SyncHealthBar();
    }

    void SyncHealthBar()
    {
        if (_healthBar == null) return;
        _healthBar.maxHealth     = maxHP;
        _healthBar.currentHealth = currentHP;
    }

    void HoverNearHangar()
    {
        if (_hangar == null) return;
        float t      = Time.time * 0.7f + _hoverPhase;
        var   offset = new Vector3(Mathf.Cos(t) * 0.9f, Mathf.Sin(t) * 0.5f, 0f);
        _movement.MoveToward(_hangar.position + offset);
    }

    Debris FindClosestDebris()
    {
        // Başka toplayıcıların zaten hedeflediği enkazları dışla
        var claimed = new System.Collections.Generic.HashSet<Debris>();
        foreach (var c in FindObjectsByType<CollectorShip>(FindObjectsSortMode.None))
            if (c != this && c.ClaimedDebris != null)
                claimed.Add(c.ClaimedDebris);

        var    all   = FindObjectsByType<Debris>(FindObjectsSortMode.None);
        Debris best  = null;
        float  bestD = float.MaxValue;
        foreach (var d in all)
        {
            if (claimed.Contains(d)) continue;
            if (DebrisTooFar(d)) continue;
            if (!Collectable(d)) continue;
            if (IsAlarmed && InFront(d)) continue;
            float dist = Vector2.Distance(transform.position, d.transform.position);
            if (dist < bestD) { bestD = dist; best = d; }
        }
        return best;
    }

    // ── Alarm ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Hasar aldı: kendisi ve çevresi alarma geçer. Yalnızca hasar ALAN
    /// yayar — uyarılan toplayıcı uyarıyı zincirleme taşımaz, yoksa tek bir
    /// isabet bütün filoyu alarma geçirirdi.
    /// </summary>
    void SoundAlarm()
    {
        Vector2 here = transform.position;
        // Sesli uyarı: alarmı yalnızca hasar ALAN verir; 2 sn aralığı bütün
        // toplayıcılar paylaşır (SfxTable), yani sürekli dövülen filo bip bip ötmez.
        Sfx.Play(SfxId.CollectorAlarm, here);
        foreach (var c in FindObjectsByType<CollectorShip>(FindObjectsSortMode.None))
            if (c == this || Vector2.Distance(here, c.transform.position) <= AlarmRadius)
                c.RaiseAlarm();
    }

    void RaiseAlarm()
    {
        _alarmTimer = AlarmDuration;
        _scanTimer  = 0f;                       // ilk tarama hemen
        _movement.wanderAngle = AlarmWander;
        // Öndeki hedef bırakılır; Idle bir sonraki karede arkadan yenisini seçer
        if ((_phase == Phase.GoToDebris || _phase == Phase.Collecting) && InFront(_target))
        {
            _target = null;
            _phase  = Phase.Idle;
        }
    }

    void UpdateAlarm(float dt)
    {
        if (_dodgeTimer > 0f) _dodgeTimer -= dt;

        if (_alarmTimer > 0f)
        {
            _alarmTimer -= dt;
            if (_alarmTimer <= 0f) EndAlarm();
            else
            {
                _scanTimer -= dt;
                if (_scanTimer <= 0f) { _scanTimer = ScanInterval; ScanThreats(); }
            }
        }
        UpdateAlarmLight();
    }

    void EndAlarm()
    {
        _alarmTimer = 0f;
        _dodgeTimer = 0f;
        _movement.wanderAngle = 0f;
    }

    /// <summary>
    /// Üstüne gelen gövde mermisini arar. En yakın geçiş noktası
    /// ThreatMissDist'ten yakın ve ThreatHorizon içinde varacaksa tehdittir.
    /// En erken varan tehdidin yoluna DİK, mermi hattından UZAK tarafa kaçar.
    /// Toplama yarıda kalırsa enkaza yeniden yanaşır.
    /// </summary>
    void ScanThreats()
    {
        Vector2 here     = transform.position;
        float   bestT    = float.MaxValue;
        Vector2 bestAway = Vector2.zero;

        foreach (var b in EnemyBullet.Active)
        {
            if (b == null || !b.IsHullBullet) continue;
            Vector2 v  = b.Velocity;
            float   v2 = v.sqrMagnitude;
            if (v2 < 0.0001f) continue;

            Vector2 rel = here - (Vector2)b.transform.position;
            if (rel.sqrMagnitude > ThreatScanRange * ThreatScanRange) continue;

            float t = Vector2.Dot(rel, v) / v2;          // en yakın geçişe kalan süre
            if (t < 0f || t > ThreatHorizon) continue;   // uzaklaşıyor ya da çok uzakta
            if (t >= bestT) continue;

            Vector2 miss = rel - v * t;                  // mermi hattından bana dik ofset
            if (miss.magnitude > ThreatMissDist) continue;

            bestT = t;
            // Tam hattın üstündeyse taraf seçilemez — sola kır
            bestAway = miss.sqrMagnitude > 0.0001f
                ? miss.normalized
                : new Vector2(-v.y, v.x).normalized;
        }

        if (bestT == float.MaxValue) return;
        _dodgeDir   = bestAway;
        _dodgeTimer = DodgeDuration;
        if (_phase == Phase.Collecting) _phase = Phase.GoToDebris;   // dönünce yeniden yanaş
    }

    /// <summary>Enkaz hangarın önünde (sağında, dövüş tarafında) mı.</summary>
    bool InFront(Debris d)
        => d != null && _hangar != null && d.transform.position.x > _hangar.position.x;

    void UpdateAlarmLight()
    {
        if (_alarmLight == null) return;
        _alarmLight.enabled = IsAlarmed
            && Mathf.Repeat(_alarmTimer, BlinkPeriod) > BlinkPeriod - BlinkOn;
    }

    /// <summary>
    /// Burnun hemen önündeki kırmızı ışık. Çocuk nesne, gemiyle döner.
    /// Konum sprite'ın kendisinden ölçülür — skin değişince ışık burunda kalsın.
    /// </summary>
    void BuildAlarmLight(SpriteRenderer body)
    {
        var go = new GameObject("AlarmLight");
        go.transform.SetParent(transform, false);
        float nose = body.sprite != null ? body.sprite.bounds.max.x : 0.12f;
        go.transform.localPosition = new Vector3(nose + 0.03f, 0f, 0f);

        _alarmLight              = go.AddComponent<SpriteRenderer>();
        _alarmLight.sprite       = AlarmDot();
        _alarmLight.color        = new Color(1f, 0.15f, 0.1f, 1f);
        _alarmLight.sortingOrder = 6;
        _alarmLight.enabled      = false;
    }

    static Sprite s_alarmDot;

    /// <summary>Yumuşak kenarlı minik daire (6 px, ~0.06 birim).</summary>
    static Sprite AlarmDot()
    {
        if (s_alarmDot != null) return s_alarmDot;
        const int N = 6;
        var tex = new Texture2D(N, N) { filterMode = FilterMode.Bilinear };
        var px  = new Color[N * N];
        float c = (N - 1) * 0.5f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (N * 0.5f);
                px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(1.4f - d * 1.4f));
            }
        tex.SetPixels(px);
        tex.Apply();
        s_alarmDot = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        return s_alarmDot;
    }

    public void SetSpeed(float speed)
    {
        _movement.enginePower = speed * Mass;
    }

    // ── Kayıt ─────────────────────────────────────────────────────────────────

    public CollectorState CaptureState() => new CollectorState
    {
        id          = WorldSave.IdOf(this),
        pos         = transform.position,
        hangarSlot  = WorldSave.SlotOf(_hangar != null ? _hangar.GetComponent<HangarComponent>() : null),
        phase       = (int)_phase,
        target      = WorldSave.IdOf(_target),
        hp          = currentHP,
        maxHp       = maxHP,
        salvageRate = salvageRate,
        hoverPhase  = _hoverPhase,
        cargoTotal  = _cargoTotal,
        cargo       = (float[])_cargo.Clone(),
        movement    = _movement.CaptureState(),
        alarmTimer  = _alarmTimer,
        scanTimer   = _scanTimer,
        dodgeTimer  = _dodgeTimer,
        dodgeDir    = _dodgeDir,
    };

    /// <summary>
    /// Kayıttan kurar ve hangarına bağlar. Hız hangardan okunur — kayıttaki
    /// değil: hız, hangarın o anki stat seviyesinin sonucudur ve hangar zaten
    /// kayıttan kuruldu. Hangar yoksa (satılmış) varsayılan hızla uçar.
    /// </summary>
    public static CollectorShip Rebuild(CollectorState s)
    {
        var hangar = WorldSave.ResolveSlot(s.hangarSlot) as HangarComponent;

        var go = new GameObject("Collector");
        go.transform.position = s.pos;

        var c = go.AddComponent<CollectorShip>();
        c.Init(hangar != null ? hangar.transform : null,
               hangar != null ? hangar.EffShipSpeed : 3f, s.maxHp, s.salvageRate);
        if (hangar != null) hangar.AdoptCollector(c);
        return c;
    }

    /// <summary>Enkaz hedefi kimlikle çözülür — bütün nesneler kurulduktan sonra.</summary>
    public void RestoreState(CollectorState s)
    {
        currentHP   = s.hp;
        SyncHealthBar();
        _phase      = (Phase)s.phase;
        _target     = WorldSave.Resolve<Debris>(s.target);
        _hoverPhase = s.hoverPhase;
        _cargoTotal = s.cargoTotal;
        if (s.cargo != null)
            for (int i = 0; i < _cargo.Length && i < s.cargo.Length; i++) _cargo[i] = s.cargo[i];
        _movement.RestoreState(s.movement);
        _alarmTimer = s.alarmTimer;
        _scanTimer  = s.scanTimer;
        _dodgeTimer = s.dodgeTimer;
        _dodgeDir   = s.dodgeDir;
        _movement.wanderAngle = IsAlarmed ? AlarmWander : 0f;
    }

    public void TakeDamage(float amount)
    {
        // Ölmüş ama Destroy'u kare sonunu bekleyen toplayıcının kargosu iki kez sayılmasın
        if (currentHP <= 0f) return;
        currentHP -= amount;
        SoundAlarm();   // ölen toplayıcı da çevresini uyarır
        SyncHealthBar();
        if (currentHP > 0f)
        {
            // Yaralı: işi bırakır, kargosuyla hangara döner, orada tamir olur
            if (IsWounded && _phase != Phase.Returning && _phase != Phase.Repairing)
            {
                _target = null;
                _phase  = Phase.Returning;
            }
            return;
        }

        // Kargo gemiyle birlikte gider — depoya hiç ulaşmamış kaynak
        ResourceInventory.Instance?.CountCollectorLost(_cargo);
        Sfx.Play(SfxId.ExpSmall, transform.position, size: 0.8f);
        Destroy(gameObject);
    }

    void BuildVisual()
    {
        var sr        = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite       = SkinLibrary.Get(SkinId.Collector, 24, 12,
                              new Color(0.30f, 0.75f, 0.40f));
        sr.sortingOrder = 5;
        BuildAlarmLight(sr);
    }
}
