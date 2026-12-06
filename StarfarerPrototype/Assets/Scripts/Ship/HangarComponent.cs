using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gemi hangarı. Toplayıcı ve savaş gemilerini otomatik üretir.
/// Hayatta olan gemi sayısı maksimum sayının altına düşünce üretim sayacı başlar.
/// </summary>
public class HangarComponent : ShipComponentBase
{
    public int   baseMaxCollectors   = 1;
    public int   baseMaxFighters     = 0;
    public float baseProductionTime  = 15f;
    public float baseShipSpeed       = 3f;
    public float baseCollectorHP     = 50f;
    public float baseFighterHP       = 40f;
    public float baseSalvageRate     = 5f;
    public float baseFighterDamage   = 8f;
    public float baseFighterFireRate = 2f;

    // Efektif değerler — stat upgrade çarpanları uygulanmış
    public int   MaxCollectors      => baseMaxCollectors + GetStatLevel("maxCollectors");
    public int   MaxFighters        => baseMaxFighters   + GetStatLevel("maxFighters");
    public float EffProductionTime  => baseProductionTime / GetMultiplier("productionSpeed");
    public float EffShipSpeed       => baseShipSpeed      * GetMultiplier("speed");
    public float EffCollectorHP     => baseCollectorHP    * GetMultiplier("maxHP");
    public float EffFighterHP       => baseFighterHP      * GetMultiplier("maxHP");
    public float EffSalvageRate     => baseSalvageRate    * GetMultiplier("salvageRate");
    public float EffFighterFireRate => baseFighterFireRate / GetMultiplier("fireRate");
    public float EffFighterDamage   => baseFighterDamage  * GetMultiplier("fireRate");

    readonly List<CollectorShip> _collectors = new();
    readonly List<FighterShip>   _fighters   = new();
    float _collectorTimer = -1f;
    float _fighterTimer   = -1f;

    protected override void Awake()
    {
        _skipVisual = true; // Hangar meta-komponent, halka/HP barı gösterilmez
        base.Awake();
        componentName     = "Hangar";
        BuildVisual();
    }

    void Update()
    {
        if (!IsOperational) return;
        if (UpgradeUI.IsPaused) return;

        _collectors.RemoveAll(c => c == null);
        _fighters.RemoveAll(f => f == null);

        // Filonun dövüş süresi: HERHANGİ bir savaşçı dövüşürken geçen süre.
        // Savaşçı başına toplansaydı DPS filonun değil tek savaşçının DPS'i olurdu.
        foreach (var f in _fighters)
            if (f.IsEngaged) { Stats.engagedTime += Time.deltaTime; break; }

        // Toplayıcı üretimi
        if (_collectors.Count < MaxCollectors)
        {
            if (_collectorTimer < 0f) _collectorTimer = EffProductionTime;
            _collectorTimer -= Time.deltaTime;
            if (_collectorTimer <= 0f) { SpawnCollector(); _collectorTimer = -1f; }
        }
        else _collectorTimer = -1f;

        // Savaş gemisi üretimi
        if (_fighters.Count < MaxFighters)
        {
            if (_fighterTimer < 0f) _fighterTimer = EffProductionTime;
            _fighterTimer -= Time.deltaTime;
            if (_fighterTimer <= 0f) { SpawnFighter(); _fighterTimer = -1f; }
        }
        else _fighterTimer = -1f;
    }

    void SpawnCollector()
    {
        var go  = new GameObject("Collector");
        go.transform.position = transform.position;
        var col = go.AddComponent<CollectorShip>();
        col.Init(transform, EffShipSpeed, EffCollectorHP, EffSalvageRate);
        _collectors.Add(col);
        Sfx.Play(SfxId.MoveLaunch, transform.position, size: 0.85f);
    }

    void SpawnFighter()
    {
        var go  = new GameObject("Fighter");
        go.transform.position = transform.position;
        var fig = go.AddComponent<FighterShip>();
        fig.Init(transform, EffShipSpeed, EffFighterHP, EffFighterFireRate, EffFighterDamage);
        _fighters.Add(fig);
        Sfx.Play(SfxId.MoveLaunch, transform.position);
    }

    // ── Kayıt ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Kayıttan kurulan gemiyi hangarın listesine alır. Alınmasaydı hangar
    /// onları yok sayar ve üretim sayacı kurulu gemilerin ÜSTÜNE yenisini yapardı.
    /// </summary>
    public void AdoptCollector(CollectorShip c)
    {
        if (c != null && !_collectors.Contains(c)) _collectors.Add(c);
    }

    public void AdoptFighter(FighterShip f)
    {
        if (f != null && !_fighters.Contains(f)) _fighters.Add(f);
    }

    public override void CaptureRuntime(ComponentRuntimeState s)
    {
        base.CaptureRuntime(s);
        s.collectorTimer = _collectorTimer;
        s.fighterTimer   = _fighterTimer;
    }

    public override void RestoreRuntime(ComponentRuntimeState s)
    {
        base.RestoreRuntime(s);
        _collectorTimer = s.collectorTimer;
        _fighterTimer   = s.fighterTimer;
    }

    public override void OnStatUpgraded(string key)
    {
        if (key != "speed") return;
        float s = EffShipSpeed;
        foreach (var c in _collectors)
            if (c != null) c.SetSpeed(s);
        foreach (var f in _fighters)
            if (f != null) f.SetSpeed(s);
    }

    void BuildVisual()
    {
        var body = new GameObject("Body");
        body.transform.SetParent(transform, false);
        body.transform.localPosition = Vector3.zero;
        body.transform.localScale    = Vector3.one;
        var sr = body.AddComponent<SpriteRenderer>();
        sr.sprite       = SkinLibrary.Get(SkinId.Hangar, 36, 24,
                              new Color(0.30f, 0.45f, 0.60f));
        sr.sortingOrder = 3;
    }
}
