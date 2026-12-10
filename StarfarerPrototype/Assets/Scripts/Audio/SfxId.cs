/// <summary>
/// Oyundaki her ses olayı. Dosya adı tablodadır (<see cref="SfxTable"/>) ve
/// <c>Tools/SfxGen/sounds.js</c>'teki tarifin adıyla AYNI olmalı.
/// Sıra hiçbir yere yazılmaz (kayıt yok), sona eklemek gerekmez.
/// </summary>
public enum SfxId
{
    // Oyuncunun ana silahı
    GunRail, GunLaserLoop, GunPlasmaChargeLoop, GunPlasmaFire,
    // Turretler ve hangar savaşçısı
    TurKinetic, TurGatling, TurPd, TurFlak, TurEnergy, TurLaser, TurPlasma,
    TurMissile, TurNukeLaunch, FighterFire,
    // Düşman silahları
    EnKinetic, EnCannon, EnRocket, EnLaser, EnComponent, EnBombDrop, BossFire,
    // Çarpmalar — yüzeye göre (ImpactSurface)
    HitHull, HitShield, HitRock, HitComponent,
    // Oyuncunun kendi gemisi
    PlayerHullHit, PlayerShieldHit, PlayerShieldDown, PlayerShieldUp,
    // Patlamalar
    ExpSmall, ExpMedium, ExpLarge, ExpBossPiece, ExpBossFinal, ExpFlak,
    ExpRocket, ExpNuke, ExpAsteroid, ExpBomb, ExpPlayer,
    // Hareket (seyrek)
    MoveEvade, MoveLaunch, MoveWave, MoveBossArrive,
    // Uyarı
    CollectorAlarm,
    // Arayüz
    UiComponent, UiSlotEmpty, UiInstall, UiUpgrade, UiMenu, UiDeny,
}

/// <summary>
/// Ses grubu. Şimdilik yalnızca kalabalık kısmasının kimi kapsadığını ve
/// arayüz seslerinin ayrıcalığını belirler; ileride grup başına ses ayarı
/// istenirse buradan açılır.
/// </summary>
public enum SfxBus { Weapon, Enemy, Impact, Explosion, Movement, Alert, Ui }

/// <summary>Bir sesin oyun içi kuralları.</summary>
public readonly struct SfxDef
{
    public readonly string File;        // Resources/Sfx/<File>_<n>
    public readonly SfxBus Bus;
    public readonly float  Volume;      // olayın ÖNEMİ — dosyalar zaten eşit gürlükte üretilir
    public readonly int    Priority;    // 0–100; ses kaynağı yetmezse düşük olan susar
    public readonly int    MaxVoices;   // bu sesten aynı anda en fazla
    public readonly float  MinInterval; // iki çalış arası en az, GERÇEK saniye
    public readonly float  PitchJitter; // ± oran
    public readonly bool   Anywhere;    // ekran dışındayken de çalar
    public readonly float  OffscreenGain; // Anywhere sesin ekran dışındaki düzeyi (1 = kısılmaz)

    public SfxDef(string file, SfxBus bus, float volume, int priority, int maxVoices,
                  float minInterval, float pitchJitter = 0.06f, bool anywhere = false,
                  float offscreenGain = 1f)
    {
        File = file; Bus = bus; Volume = volume; Priority = priority;
        MaxVoices = maxVoices; MinInterval = minInterval;
        PitchJitter = pitchJitter; Anywhere = anywhere; OffscreenGain = offscreenGain;
    }
}

/// <summary>
/// Bütün seslerin kuralları tek tabloda. Sayılar KULAKLA ayarlanacak; buradaki
/// ilk değerler öneme göre sıralı bir tahmin: oyuncunun kendi silahı ve
/// gemisine gelen isabet en önde, sürünün tek tek atışları en arkada.
/// </summary>
public static class SfxTable
{
    static readonly SfxDef[] _defs = Build();

    public static SfxDef Get(SfxId id) => _defs[(int)id];
    public static int Count => _defs.Length;

    static SfxDef[] Build()
    {
        var d = new SfxDef[System.Enum.GetValues(typeof(SfxId)).Length];
        void Set(SfxId id, SfxDef def) => d[(int)id] = def;

        const SfxBus W = SfxBus.Weapon, E = SfxBus.Enemy, I = SfxBus.Impact,
                     X = SfxBus.Explosion, M = SfxBus.Movement, A = SfxBus.Alert, U = SfxBus.Ui;

        // Ana silah ekran dışındayken (kamera kaydırılmış) %80 düzeyde çalar.
        //                                         dosya              grup ses   önc  ses  aralık  perde  her yerde  dışarıda
        Set(SfxId.GunRail,             new SfxDef("gun_rail",               W, 0.55f, 90, 2, 0.05f, 0.05f, true, 0.8f));
        Set(SfxId.GunLaserLoop,        new SfxDef("gun_laser_loop",         W, 0.21f, 95, 1, 0f,    0f,    true, 0.8f));
        Set(SfxId.GunPlasmaChargeLoop, new SfxDef("gun_plasma_charge_loop", W, 0.28f, 95, 1, 0f,    0f,    true, 0.8f));
        Set(SfxId.GunPlasmaFire,       new SfxDef("gun_plasma_fire",        W, 0.70f, 92, 2, 0.05f, 0.05f, true, 0.8f));

        Set(SfxId.TurKinetic,    new SfxDef("tur_kinetic",     W, 0.35f, 60, 3, 0.05f));
        Set(SfxId.TurGatling,    new SfxDef("tur_gatling",     W, 0.28f, 55, 3, 0.045f));
        Set(SfxId.TurPd,         new SfxDef("tur_pd",          W, 0.22f, 55, 3, 0.04f));
        Set(SfxId.TurFlak,       new SfxDef("tur_flak",        W, 0.38f, 60, 2, 0.08f));
        Set(SfxId.TurEnergy,     new SfxDef("tur_energy",      W, 0.32f, 60, 3, 0.06f));
        // Kısa tek atış (Build 43 — ışın boyu süren döngü rahatsız ediyordu).
        // Ekran dışında susmaz ama çok kısık çalar.
        Set(SfxId.TurLaser,      new SfxDef("tur_laser",       W, 0.18f, 60, 2, 0.06f, 0.04f, true, 0.3f));
        Set(SfxId.TurPlasma,     new SfxDef("tur_plasma",      W, 0.38f, 60, 2, 0.10f));
        Set(SfxId.TurMissile,    new SfxDef("tur_missile",     W, 0.40f, 62, 2, 0.12f));
        Set(SfxId.TurNukeLaunch, new SfxDef("tur_nuke_launch", W, 0.60f, 75, 1, 0.30f));
        Set(SfxId.FighterFire,   new SfxDef("fighter_fire",    W, 0.22f, 45, 2, 0.06f));

        Set(SfxId.EnKinetic,   new SfxDef("en_kinetic",   E, 0.28f, 40, 3, 0.05f));
        Set(SfxId.EnCannon,    new SfxDef("en_cannon",    E, 0.42f, 45, 2, 0.10f));
        Set(SfxId.EnRocket,    new SfxDef("en_rocket",    E, 0.38f, 45, 2, 0.10f));
        Set(SfxId.EnLaser,     new SfxDef("en_laser",     E, 0.22f, 45, 2, 0.12f));
        Set(SfxId.EnComponent, new SfxDef("en_component", E, 0.38f, 50, 2, 0.10f));
        Set(SfxId.EnBombDrop,  new SfxDef("en_bomb_drop", E, 0.40f, 50, 2, 0.15f));
        Set(SfxId.BossFire,    new SfxDef("boss_fire",    E, 0.55f, 70, 2, 0.08f, 0.06f, true));

        Set(SfxId.HitHull,      new SfxDef("hit_hull",      I, 0.30f, 35, 4, 0.03f, 0.10f));
        Set(SfxId.HitShield,    new SfxDef("hit_shield",    I, 0.30f, 35, 4, 0.03f, 0.10f));
        Set(SfxId.HitRock,      new SfxDef("hit_rock",      I, 0.30f, 30, 3, 0.04f, 0.10f));
        Set(SfxId.HitComponent, new SfxDef("hit_component", I, 0.35f, 40, 3, 0.04f, 0.10f));

        Set(SfxId.PlayerHullHit,    new SfxDef("player_hull_hit",    A, 0.60f, 85, 1, 0.15f, 0.06f, true));
        Set(SfxId.PlayerShieldHit,  new SfxDef("player_shield_hit",  A, 0.42f, 80, 1, 0.12f, 0.06f, true));
        Set(SfxId.PlayerShieldDown, new SfxDef("player_shield_down", A, 0.75f, 98, 1, 1.00f, 0.02f, true));
        Set(SfxId.PlayerShieldUp,   new SfxDef("player_shield_up",   A, 0.60f, 90, 1, 1.00f, 0.02f, true));

        // Küçük gemi asteroidin DOSYASINI çalar: aynı tarifi ayrı üretmek bile
        // süre ve düzey farkıyla başka bir ses gibi duyuluyordu (Build 43)
        Set(SfxId.ExpSmall,     new SfxDef("exp_asteroid",   X, 0.50f, 50, 4, 0.05f, 0.08f));
        Set(SfxId.ExpMedium,    new SfxDef("exp_medium",     X, 0.55f, 60, 3, 0.07f, 0.07f));
        Set(SfxId.ExpLarge,     new SfxDef("exp_large",      X, 0.65f, 70, 2, 0.10f, 0.06f));
        Set(SfxId.ExpBossPiece, new SfxDef("exp_boss_piece", X, 0.70f, 85, 2, 0.20f, 0.06f, true));
        Set(SfxId.ExpBossFinal, new SfxDef("exp_boss_final", X, 0.95f, 100, 1, 1.00f, 0.03f, true));
        Set(SfxId.ExpFlak,      new SfxDef("exp_flak",       X, 0.35f, 45, 3, 0.06f, 0.08f));
        Set(SfxId.ExpRocket,    new SfxDef("exp_rocket",     X, 0.55f, 65, 3, 0.08f, 0.06f));
        Set(SfxId.ExpNuke,      new SfxDef("exp_nuke",       X, 0.90f, 90, 1, 0.50f, 0.04f, true));
        Set(SfxId.ExpAsteroid,  new SfxDef("exp_asteroid",   X, 0.50f, 50, 2, 0.08f, 0.08f));
        Set(SfxId.ExpBomb,      new SfxDef("exp_bomb",       X, 0.60f, 70, 2, 0.10f, 0.06f, true));
        Set(SfxId.ExpPlayer,    new SfxDef("exp_player",     X, 1.00f, 100, 1, 1.00f, 0.02f, true));

        // Hareket kasıtlı olarak SEYREK: kaçış sesi bütün gemiler için TEK
        // aralığı paylaşır (1.8 sn), dalga girişi 2.5 sn.
        Set(SfxId.MoveEvade,      new SfxDef("move_evade",       M, 0.30f, 20, 1, 1.8f, 0.10f));
        Set(SfxId.MoveLaunch,     new SfxDef("move_launch",      M, 0.40f, 40, 1, 0.5f, 0.06f, true));
        Set(SfxId.MoveWave,       new SfxDef("move_wave",        M, 0.50f, 65, 1, 2.5f, 0.05f, true));
        Set(SfxId.MoveBossArrive, new SfxDef("move_boss_arrive", M, 0.85f, 95, 1, 3.0f, 0.02f, true));

        Set(SfxId.CollectorAlarm, new SfxDef("collector_alarm", A, 0.40f, 75, 1, 2.0f, 0.02f, true));

        Set(SfxId.UiComponent, new SfxDef("ui_component",  U, 0.50f, 100, 2, 0.03f, 0.03f, true));
        Set(SfxId.UiSlotEmpty, new SfxDef("ui_slot_empty", U, 0.50f, 100, 2, 0.03f, 0.03f, true));
        Set(SfxId.UiInstall,   new SfxDef("ui_install",    U, 0.60f, 100, 2, 0.05f, 0.02f, true));
        Set(SfxId.UiUpgrade,   new SfxDef("ui_upgrade",    U, 0.55f, 100, 2, 0.05f, 0.02f, true));
        Set(SfxId.UiMenu,      new SfxDef("ui_menu",       U, 0.45f, 100, 2, 0.03f, 0.03f, true));
        Set(SfxId.UiDeny,      new SfxDef("ui_deny",       U, 0.45f, 100, 1, 0.10f, 0.02f, true));

        for (int i = 0; i < d.Length; i++)
            if (d[i].File == null)
                UnityEngine.Debug.LogError($"[Sfx] Tabloda eksik: {(SfxId)i}");
        return d;
    }
}
