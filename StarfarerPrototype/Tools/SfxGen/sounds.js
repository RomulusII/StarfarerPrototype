// Ses tarifleri. Her tarif (r) => Float32Array; r tohumlu rastgele (0..1).
// Dosya adı = ad + "_" + varyant (Assets/Resources/Sfx/<ad>_<n>.wav).
// Oyundaki karşılığı SfxId (Assets/Scripts/Audio/SfxId.cs) — ad ikisinde AYNI.
//
// Varyant sayısı sık çalanlarda 4, nadirlerde 3. Varyantlar perde, süre ve
// filtreyi ±%8–20 oynatır: ses tanınır kalır ama aynı dosya üst üste gelmez.

const S = require("./synth");
const { N, sweep, osc, noise, crackle, modal, env, trem, lp, hp, bp, drive,
        crush, gain, mix, ring, echo, makeLoop } = S;

/** x'i ±p oranında oynat. */
const J = (r, x, p) => x * (1 + (r() * 2 - 1) * p);

// ── Ortak gövdeler ─────────────────────────────────────────────────────────

/** Patlama çekirdeği: düşük geçirgenli gürültü süpürmesi + gümleme + çatırtı. */
function blast(r, { dur, f0 = 3500, f1 = 250, thump = 110, thumpEnd = 38, crack = 60,
                    rumble = 0, dirt = 1.6, att = 0.003 }) {
  const n = N(dur);
  const body = env(lp(noise(n, r, "white"), sweep(J(r, f0, 0.15), J(r, f1, 0.15), dur * 0.8), 0.9),
                   { att, dec: dur, curve: 2.4 });
  const th = env(osc(N(dur * 0.6), "sine", sweep(J(r, thump, 0.1), thumpEnd, dur * 0.5)),
                 { att: 0.002, dec: dur * 0.6, curve: 1.8 });
  const cr = env(hp(crackle(n, r, t => crack * Math.exp(-t * 4 / dur), { tail: 30 }), 900),
                 { att: 0.001, dec: dur, curve: 1.5 });
  const layers = [[body, 0.9], [th, 0.85], [cr, 0.35]];
  if (rumble > 0) {
    const ru = env(lp(noise(n, r, "brown"), 180), { att: 0.02, dec: dur, curve: 1.4 });
    layers.push([ru, rumble]);
  }
  return drive(mix(n, ...layers), dirt);
}

/** Kısa "pew": frekansı düşen osilatör. */
function pew(r, { wave = "square", f0, f1, dur, cut = 6000, duty = 0.5 }) {
  const n = N(dur);
  return env(lp(osc(n, wave, sweep(J(r, f0, 0.08), J(r, f1, 0.1), dur), { duty }), cut),
             { att: 0.001, dec: dur, curve: 2.2 });
}

/** Fırlatma tıslaması: bant geçiren gürültü süpürmesi. */
function whoosh(r, { dur, f0, f1, q = 1.2, att = 0.03, curve = 1.6, color = "white" }) {
  const n = N(dur);
  return env(bp(noise(n, r, color), sweep(J(r, f0, 0.12), J(r, f1, 0.12), dur), q),
             { att, dec: dur - att, curve });
}

/** Metal çınlaması — uyumsuz frekanslar. */
function clank(r, base, dur, n = 4) {
  const ratios = [1, 1.59, 2.14, 2.83, 3.51, 4.17].slice(0, n);
  const fs = ratios.map(k => J(r, base * k, 0.04));
  const ds = ratios.map((_, i) => dur * (0.5 - i * 0.07));
  return modal(N(dur), fs, ds);
}

/**
 * Lazer ışını: üç hafif akortsuz testere (koro) + yarım frekansta uğultu +
 * ışının üstünde dalgalanan cızırtı. Saf sinüs YOK (tencere gibi çınlıyordu);
 * kare dalga, 50 Hz'lik derin titreme ve sert doyum da YOK — o "bzzz"
 * oyuncuya fazla arcade geldi (Build 41). Titreme sığ ve yavaş: ışın
 * vızıldamaz, yanar.
 */
function beam(r, n, f, { grit = 0 } = {}) {
  const a = osc(n, "saw", f), b = osc(n, "saw", f * 1.006), c = osc(n, "saw", f * 0.994);
  const body = lp(mix(n, [a, 0.4], [b, 0.35], [c, 0.35]), J(r, 1500, 0.1), 0.8);
  const hum  = osc(n, "sine", f * 0.5);
  const fizz = trem(bp(noise(n, r), J(r, 3800, 0.1), 1.4), 13, 0.4);
  const sp   = hp(crackle(n, r, 14, { tail: 16 }), 3000);
  let out = mix(n, [drive(body, 1.3), 0.7], [hum, 0.3], [fizz, 0.16], [sp, 0.1]);
  out = trem(out, 6, 0.12);
  return grit > 0 ? crush(drive(out, 1 + grit), 10) : out;
}

/**
 * Kırılma: taş çatırtısı + kahverengi gövde + kısa gümleme. Asteroit
 * parçalanması ve küçük gemi patlaması AYNI tarifi kullanır — oyuncu
 * küçük gemi patlamasını asteroidinki gibi istedi (Build 41); eski
 * `blast` küçük boyda tıslayan bir "pşşt" gibi duyuluyordu.
 */
function rubble(r, d) {
  const n = N(d);
  const g = env(lp(crackle(n, r, t => 700 * Math.exp(-t * 4), { tail: 60 }), 2200), { dec: d, curve: 1.4 });
  const b = env(lp(noise(n, r, "brown"), sweep(900, 200, d)), { att: 0.003, dec: d, curve: 1.8 });
  const t = env(osc(N(0.25), "sine", sweep(J(r, 120, 0.1), 45, 0.25)), { dec: 0.25 });
  return drive(mix(n, [g, 0.8], [b, 0.8], [t, 0.7]), 1.6);
}

/**
 * Küt: kapalı bir odadan gelen yankısız "dup". Hızla düşen alçak ton +
 * boğuk tokmak gürültüsü, hepsi 600 Hz'in altında; kuyruk, çınlama ve yankı
 * YOK. Kalkan isabetleri (Build 41 isteği). Perde düşüşü tonun telefon
 * hoparlöründe de duyulmasını sağlar — 70 Hz'lik saf gövde orada kaybolur.
 */
function thud(r, { f, dur }) {
  const n = N(dur);
  const tone = env(osc(n, "sine", sweep(J(r, f * 3, 0.1), J(r, f, 0.08), 0.03)), { att: 0.001, dec: dur, curve: 2.6 });
  const knock = env(lp(noise(N(0.035), r, "brown"), J(r, 420, 0.15), 0.9), { att: 0.0008, dec: 0.035, curve: 2 });
  const felt = env(lp(noise(N(0.01), r), 900), { att: 0.0005, dec: 0.01, curve: 1.5 });
  return lp(drive(mix(n, [tone, 1], [knock, 0.6], [felt, 0.25]), 1.3), 600, 0.7);
}

/**
 * Elektrik motoru: temel + 2. ve 3. harmonik, kollektör dalgalanması
 * (dönüş hızıyla orantılı genlik titremesi) ve fırça hışırtısı. freq t => Hz;
 * kollektörün fazı frekanstan İNTEGRE edilir, yoksa süpürmede titreme
 * hızı yanlış duyulur.
 */
function motor(r, n, freq) {
  const f1 = osc(n, "sine", freq), f2 = osc(n, "sine", t => freq(t) * 2), f3 = osc(n, "saw", t => freq(t) * 3);
  const ripple = osc(n, "sine", t => freq(t) / 6);
  const brush = bp(noise(n, r), t => 900 + freq(t) * 2.5, 1.2);
  const out = mix(n, [f1, 0.6], [f2, 0.3], [lp(f3, 2500), 0.15], [brush, 0.12]);
  for (let i = 0; i < n; i++) out[i] *= 1 - 0.28 * (0.5 + 0.5 * ripple[i]);
  return drive(out, 1.3);
}

/**
 * Geçen uçak / rüzgâr: yalnızca gürültü, ton yok. Bant geçiren filtre
 * merkezi lo'dan hi'ye çıkıp geri iner (yaklaşma–uzaklaşma), düşük Q ile
 * geniş bant kalır; dar bant ya da osilatör siren gibi duyuluyordu.
 */
function passby(r, { dur, lo, hi, peak = 0.55, q = 0.8, color = "pink", rumble = 0.4 }) {
  const n = N(dur), pk = J(r, peak, 0.1) * dur;
  const bell = t => t < pk ? Math.sin(Math.PI / 2 * t / pk) ** 2
                           : Math.cos(Math.PI / 2 * Math.min(1, (t - pk) / (dur - pk))) ** 2;
  const L = J(r, lo, 0.12), H = J(r, hi, 0.12);
  const air = bp(noise(n, r, color), t => L + (H - L) * bell(t), q);
  const ru = lp(noise(n, r, "brown"), t => 120 + 260 * bell(t));
  const out = mix(n, [air, 1], [ru, rumble]);
  for (let i = 0; i < n; i++) out[i] *= 0.08 + 0.92 * bell(i / S.SR);
  return env(out, { att: 0.01, dec: dur, curve: 0.6 });
}

// ── Tarifler ───────────────────────────────────────────────────────────────

const sounds = {

  // ---- Oyuncunun ana silahı ----

  // Raylı Top: keskin çatlama + metal "zing" + gövde gümlemesi
  gun_rail: { variants: 4, gen: r => {
    const n = N(0.22);
    const crack = env(hp(noise(N(0.03), r), 2500), { att: 0.0005, dec: 0.03, curve: 2 });
    const zing = env(osc(N(0.12), "sine", sweep(J(r, 2600, 0.08), 1300, 0.12)), { dec: 0.12, curve: 2.5 });
    const body = env(lp(osc(N(0.14), "square", sweep(J(r, 700, 0.1), 110, 0.12)), 2500), { dec: 0.14, curve: 2.5 });
    const thump = env(osc(N(0.2), "sine", sweep(J(r, 130, 0.08), 45, 0.18)), { dec: 0.2, curve: 2 });
    return drive(mix(n, [crack, 0.7], [zing, 0.25], [body, 0.35], [thump, 0.9]), 1.4);
  }},

  // Ana lazer: sürekli yanan ışın (döngü, bkz. beam)
  gun_laser_loop: { variants: 1, loop: true, gen: r => makeLoop(n => beam(r, n, 130), 1.0) },

  // Plazma şarjı: titreşen tını + tıslama (döngü; perdeyi oyun yükseltir)
  gun_plasma_charge_loop: { variants: 1, loop: true, gen: r => makeLoop(n => {
    const a = osc(n, "sine", 300, { vib: { rate: 6, depth: 0.04 } });
    const b = osc(n, "tri", 601, { vib: { rate: 6, depth: 0.04 } });
    const h = lp(noise(n, r, "pink"), 2500);
    return mix(n, [a, 0.5], [b, 0.3], [trem(h, 12, 0.6), 0.25]);
  }, 1.0) },

  // Plazma atışı: ağır "vuumm"
  gun_plasma_fire: { variants: 4, gen: r => {
    const d = J(r, 0.55, 0.1), n = N(d);
    const tone = env(osc(n, "sine", sweep(J(r, 320, 0.1), 60, d * 0.8)), { att: 0.003, dec: d, curve: 2 });
    const sq = env(lp(osc(n, "square", sweep(J(r, 520, 0.1), 80, d * 0.7)), 1800), { dec: d * 0.7, curve: 2.5 });
    const ns = env(lp(noise(n, r), sweep(4500, 300, d)), { dec: d, curve: 2.2 });
    return drive(mix(n, [tone, 0.9], [sq, 0.3], [ns, 0.5]), 1.8);
  }},

  // ---- Turretler ----

  tur_kinetic: { variants: 4, gen: r => {
    const n = N(0.12);
    const c = env(hp(noise(N(0.02), r), 3000), { dec: 0.02 });
    const p = pew(r, { f0: 900, f1: 220, dur: 0.1, cut: 3500 });
    const t = env(osc(N(0.1), "sine", sweep(160, 60, 0.1)), { dec: 0.1 });
    return mix(n, [c, 0.6], [p, 0.4], [t, 0.7]);
  }},

  // Gatling: çok kısa, kuru tık-gümle — saniyede onlarca kez çalabilmeli
  tur_gatling: { variants: 4, gen: r => {
    const n = N(0.07);
    const c = env(bp(noise(n, r), J(r, 1700, 0.15), 1.2), { dec: 0.05, curve: 2 });
    const t = env(osc(n, "sine", sweep(J(r, 180, 0.1), 70, 0.06)), { dec: 0.07 });
    return drive(mix(n, [c, 0.8], [t, 0.6]), 1.5);
  }},

  // Point Defence: ince, yüksek tık
  tur_pd: { variants: 4, gen: r => {
    const n = N(0.06);
    const p = pew(r, { f0: 2200, f1: 1000, dur: 0.05, cut: 8000, duty: 0.3 });
    const c = env(hp(noise(N(0.015), r), 5000), { dec: 0.015 });
    return mix(n, [p, 0.6], [c, 0.5]);
  }},

  // Flak: boğuk "pom"
  tur_flak: { variants: 4, gen: r => {
    const n = N(0.2);
    const t = env(osc(n, "sine", sweep(J(r, 190, 0.1), 70, 0.15)), { dec: 0.2, curve: 1.8 });
    const ns = env(lp(noise(n, r), 1400), { dec: 0.12, curve: 2 });
    return drive(mix(n, [t, 0.9], [ns, 0.5]), 1.6);
  }},

  // Enerji turreti (mermi): klasik "pew"
  tur_energy: { variants: 4, gen: r => {
    const n = N(0.16);
    const a = pew(r, { wave: "saw", f0: 1500, f1: 280, dur: 0.15, cut: 5000 });
    const b = pew(r, { wave: "sine", f0: 3000, f1: 900, dur: 0.08 });
    return mix(n, [a, 0.6], [b, 0.3]);
  }},

  // Lazer turreti: ana lazerin ışını, daha ince. DÖNGÜ — ışın nesnesine
  // bağlı, ışın yandığı sürece çalar (yanma süresi ateş hızı statıyla kısalır)
  tur_laser_loop: { variants: 1, loop: true, gen: r => makeLoop(n => beam(r, n, 175), 1.0) },

  tur_plasma: { variants: 4, gen: r => {
    const d = 0.32, n = N(d);
    const a = env(osc(n, "sine", sweep(J(r, 520, 0.1), 140, d), { vib: { rate: 22, depth: 0.05 } }), { dec: d, curve: 2 });
    const ns = env(lp(noise(n, r), sweep(3000, 400, d)), { dec: d * 0.8, curve: 2 });
    return drive(mix(n, [a, 0.8], [ns, 0.4]), 1.5);
  }},

  // Füze / güdümlü roket fırlatma
  tur_missile: { variants: 4, gen: r => {
    const d = J(r, 0.5, 0.1), n = N(d);
    const w = whoosh(r, { dur: d, f0: 700, f1: 2600, q: 1.0, att: 0.02 });
    const pop = env(osc(N(0.08), "sine", sweep(220, 80, 0.08)), { dec: 0.08 });
    const hiss = env(hp(noise(n, r), 3500), { att: 0.01, dec: d, curve: 1.3 });
    return mix(n, [pop, 0.7], [w, 0.8], [hiss, 0.2]);
  }},

  // Nükleer başlık fırlatma: daha ağır ve uzun
  tur_nuke_launch: { variants: 3, gen: r => {
    const d = J(r, 0.9, 0.08), n = N(d);
    const w = whoosh(r, { dur: d, f0: 300, f1: 1500, q: 0.9, att: 0.05, curve: 1.3 });
    const t = env(osc(N(0.3), "sine", sweep(110, 40, 0.3)), { dec: 0.3, curve: 1.6 });
    const ru = env(lp(noise(n, r, "brown"), 300), { att: 0.04, dec: d, curve: 1.2 });
    return drive(mix(n, [t, 0.9], [w, 0.7], [ru, 0.6]), 1.6);
  }},

  // Hangar savaşçısının atışı: hafif "pi"
  fighter_fire: { variants: 4, gen: r => pew(r, { f0: 1900, f1: 950, dur: 0.08, cut: 7000, duty: 0.25 }) },

  // ---- Düşman silahları (oyuncununkinden kaba ve "yabancı") ----

  en_kinetic: { variants: 4, gen: r => {
    const n = N(0.12);
    const a = pew(r, { wave: "saw", f0: 520, f1: 150, dur: 0.11, cut: 2500 });
    const c = env(bp(noise(n, r), 1200, 1), { dec: 0.05 });
    return crush(drive(mix(n, [a, 0.7], [c, 0.5]), 1.6), 6, 2);
  }},

  en_cannon: { variants: 4, gen: r => {
    const d = J(r, 0.32, 0.1), n = N(d);
    const t = env(osc(n, "sine", sweep(J(r, 120, 0.1), 38, d * 0.8)), { dec: d, curve: 1.7 });
    const ns = env(lp(noise(n, r), sweep(1800, 250, d)), { dec: d * 0.7, curve: 2 });
    return drive(mix(n, [t, 1], [ns, 0.6]), 2.2);
  }},

  en_rocket: { variants: 4, gen: r => {
    const d = J(r, 0.45, 0.1), n = N(d);
    const w = whoosh(r, { dur: d, f0: 1800, f1: 600, q: 1.5, att: 0.01 });
    const g = env(lp(osc(n, "saw", J(r, 95, 0.1)), 900), { att: 0.01, dec: d, curve: 1.4 });
    return drive(mix(n, [w, 0.8], [g, 0.4]), 1.4);
  }},

  // Düşman lazer ışını: aynı ışın, alçak ve kirli. Işın SABİT 1.5 sn yanar
  // (EnemyBot), ses de o kadar sürer — döngü değil, çünkü düşman sayısı
  // yüzlere çıkıyor ve tek atışlar kalabalık kurallarından geçiyor.
  en_laser: { variants: 4, gen: r => {
    const d = 1.5, n = N(d);
    return env(beam(r, n, J(r, 95, 0.1), { grit: 0.8 }), { att: 0.03, hold: 1.22, dec: 0.25, curve: 1.4 });
  }},

  // Bomber'ın komponent burst'ü: elektronik arıza
  en_component: { variants: 4, gen: r => {
    const d = 0.3, n = N(d);
    let step = 0, f = 400;
    const freq = t => { const s = Math.floor(t * 40); if (s !== step) { step = s; f = 200 + r() * 900; } return f; };
    const a = env(osc(n, "square", freq, { duty: 0.3 }), { dec: d, curve: 1.6 });
    return crush(lp(a, 3500), 5, 3);
  }},

  // Bomba bırakma: boğuk "tunk" + kısa kayan ıslık
  en_bomb_drop: { variants: 3, gen: r => {
    const n = N(0.35);
    const t = env(osc(N(0.15), "sine", sweep(J(r, 220, 0.1), 90, 0.14)), { dec: 0.15 });
    const w = env(osc(n, "sine", sweep(J(r, 1400, 0.1), 700, 0.35)), { att: 0.03, dec: 0.32, curve: 1.3 });
    return mix(n, [t, 0.9], [w, 0.2]);
  }},

  // Boss hardpoint'i: ağır top + metal tını
  boss_fire: { variants: 4, gen: r => {
    const d = J(r, 0.42, 0.08), n = N(d);
    const t = env(osc(n, "sine", sweep(J(r, 95, 0.1), 32, d * 0.8)), { dec: d, curve: 1.6 });
    const ns = env(lp(noise(n, r), sweep(2200, 200, d)), { dec: d * 0.8, curve: 2 });
    const m = clank(r, J(r, 180, 0.1), d, 3);
    return drive(mix(n, [t, 1], [ns, 0.6], [m, 0.4]), 2.4);
  }},

  // ---- Çarpmalar (her mermi) — renk gibi ses de ÇARPILANI anlatır ----

  // Gövde: kuru "tak" — mermi taşa çarpar gibi. Metal çınlaması (modal) YOK:
  // kulakta müzik aleti gibi duyuluyordu. Kayadan farkı daha kısa ve parlak.
  hit_hull: { variants: 4, gen: r => {
    const d = J(r, 0.09, 0.12), n = N(d);
    const c = env(hp(noise(N(0.012), r), J(r, 2500, 0.15)), { dec: 0.012, curve: 1.5 });
    const g = env(bp(crackle(n, r, J(r, 1400, 0.15), { tail: 28 }), J(r, 2200, 0.15), 0.8), { dec: d, curve: 2 });
    const b = env(bp(noise(n, r, "pink"), J(r, 700, 0.15), 1.1), { dec: d * 0.55, curve: 1.8 });
    const t = env(lp(noise(N(0.04), r, "brown"), 260), { dec: 0.04 });
    return drive(mix(n, [c, 0.7], [g, 0.6], [b, 0.6], [t, 0.5]), 1.6);
  }},

  // Kalkan: kapalı odadan gelen yankısız "dup" (bkz. thud)
  hit_shield: { variants: 4, gen: r => thud(r, { f: 85, dur: J(r, 0.1, 0.1) }) },

  hit_rock: { variants: 4, gen: r => {
    const d = J(r, 0.13, 0.1), n = N(d);
    const g = env(lp(crackle(n, r, 900, { tail: 40 }), 1800), { dec: d, curve: 1.5 });
    const b = env(lp(noise(n, r, "brown"), 600), { dec: d * 0.7 });
    const t = env(osc(N(0.07), "sine", sweep(180, 70, 0.07)), { dec: 0.07 });
    return mix(n, [g, 0.7], [b, 0.6], [t, 0.4]);
  }},

  hit_component: { variants: 4, gen: r => {
    const d = J(r, 0.15, 0.1), n = N(d);
    const c = env(hp(crackle(n, r, 500, { tail: 12 }), 2000), { dec: d, curve: 1.3 });
    const buzz = env(lp(osc(n, "square", J(r, 120, 0.1)), 2500), { dec: d, curve: 2 });
    return mix(n, [c, 0.7], [buzz, 0.35]);
  }},

  // ---- Oyuncuya isabet (genel çarpmanın ÜSTÜNE, kendi geminde) ----

  player_hull_hit: { variants: 4, gen: r => {
    const d = J(r, 0.35, 0.1), n = N(d);
    const t = env(osc(n, "sine", sweep(J(r, 95, 0.1), 42, d * 0.7)), { dec: d, curve: 1.7 });
    // Metal çınlaması yok (bkz. hit_hull): gümlemenin üstünde taş kırılması.
    const g = env(lp(crackle(n, r, J(r, 700, 0.15), { tail: 40 }), 2400), { dec: d * 0.6, curve: 1.6 });
    const ns = env(lp(noise(n, r), 1500), { dec: d * 0.5 });
    return drive(mix(n, [t, 1], [g, 0.5], [ns, 0.4]), 2);
  }},

  // Kendi kalkanın: aynı "dup", daha derin ve dolgun
  player_shield_hit: { variants: 4, gen: r => thud(r, { f: 65, dur: J(r, 0.16, 0.1) }) },

  // Kalkan çöktü: enerjisi kesilen elektrik motoru durur — inceden kalına.
  // Serbest dönen motor gibi üstel yavaşlar: önce hızlı iner, sonra sürünür.
  player_shield_down: { variants: 3, gen: r => {
    const d = J(r, 1.5, 0.06), n = N(d), f0 = J(r, 720, 0.06), f1 = 38;
    const m = motor(r, n, t => f1 + (f0 - f1) * Math.exp(-t * 3.2));
    return env(m, { att: 0.004, dec: d, curve: 0.9 });
  }},

  // Kalkan devrede: motor hızla kalkar — kalından inceye, tepede kısa tutar
  player_shield_up: { variants: 3, gen: r => {
    const d = J(r, 0.8, 0.06), n = N(d), f0 = 45, f1 = J(r, 760, 0.06), up = 0.5;
    const m = motor(r, n, t => f0 + (f1 - f0) * (1 - Math.exp(-4 * Math.min(t, up) / up)) / (1 - Math.exp(-4)));
    return env(m, { att: 0.02, hold: up - 0.02, dec: d - up, curve: 1.3 });
  }},

  // ---- Patlamalar ----

  // Küçük gemi: asteroit kırılmasıyla aynı tarif, biraz kısa (bkz. rubble)
  exp_small:  { variants: 4, gen: r => rubble(r, J(r, 0.5, 0.1)) },
  exp_medium: { variants: 4, gen: r => blast(r, { dur: J(r, 0.85, 0.1), f0: 3500, f1: 250, thump: 110, crack: 70, rumble: 0.3 }) },
  exp_large:  { variants: 4, gen: r => blast(r, { dur: J(r, 1.3, 0.1), f0: 3000, f1: 160, thump: 90, thumpEnd: 30, crack: 60, rumble: 0.6, dirt: 2 }) },

  // Boss'un ölüm sekansında her parça: patlama + metal inleme
  exp_boss_piece: { variants: 4, gen: r => {
    const d = J(r, 0.9, 0.1), n = N(d);
    const b = blast(r, { dur: d, f0: 3000, f1: 220, thump: 100, crack: 70, rumble: 0.4 });
    const groan = env(lp(osc(n, "saw", sweep(J(r, 75, 0.1), 48, d), { vib: { rate: 5, depth: 0.03 } }), 500),
                      { att: 0.05, dec: d, curve: 1.3 });
    return mix(n, [b, 0.9], [groan, 0.35]);
  }},

  // Boss final: üç dalga patlama + uzun gümbürtü + yankı
  exp_boss_final: { variants: 3, gen: r => {
    const d = J(r, 3.0, 0.05), n = N(d);
    const a = blast(r, { dur: 1.4, f0: 3500, f1: 200, thump: 100, rumble: 0.6, dirt: 2 });
    const b = blast(r, { dur: 1.2, f0: 3000, f1: 180, thump: 85, rumble: 0.5 });
    const c = blast(r, { dur: 2.2, f0: 2600, f1: 120, thump: 70, thumpEnd: 25, rumble: 0.9, dirt: 2.2 });
    const ru = env(lp(noise(n, r, "brown"), sweep(400, 90, d)), { att: 0.1, dec: d - 0.1, curve: 1.3 });
    return echo(mix(n, [a, 0.8], [b, 0.7, J(r, 0.35, 0.15)], [c, 1, J(r, 0.8, 0.1)], [ru, 0.7]), 0.23, 0.35, 0.3);
  }},

  // Flak şarapneli: sert "pat" + saçılan kıymık çıtırtısı
  exp_flak: { variants: 4, gen: r => {
    const d = J(r, 0.4, 0.1), n = N(d);
    const pop = env(hp(noise(N(0.05), r), 700), { att: 0.0005, dec: 0.05, curve: 1.6 });
    const th = env(osc(N(0.12), "sine", sweep(J(r, 200, 0.1), 80, 0.1)), { dec: 0.12 });
    const kr = env(hp(crackle(n, r, t => 400 * Math.exp(-t * 6), { tail: 10 }), 3000), { att: 0.01, dec: d, curve: 1.2 });
    return drive(mix(n, [pop, 0.8], [th, 0.6], [kr, 0.4]), 1.5);
  }},

  // Güdümlü roket patlaması: kısa, vurucu
  exp_rocket: { variants: 4, gen: r => blast(r, { dur: J(r, 0.75, 0.1), f0: 5000, f1: 350, thump: 150, thumpEnd: 45, crack: 110, dirt: 2.2 }) },

  // Nükleer: derin alt gümleme + uzun gümbürtü + yükselen basınç + yankı
  exp_nuke: { variants: 3, gen: r => {
    const d = J(r, 3.2, 0.05), n = N(d);
    const flash = env(hp(noise(N(0.25), r), 1500), { att: 0.001, dec: 0.25, curve: 1.5 });
    const sub = env(osc(N(1.5), "sine", sweep(J(r, 62, 0.08), 22, 1.4)), { att: 0.01, dec: 1.5, curve: 1.4 });
    const body = env(lp(noise(n, r), sweep(2500, 120, d * 0.7)), { att: 0.02, dec: d, curve: 2 });
    const ru = env(lp(noise(n, r, "brown"), sweep(500, 80, d)), { att: 0.15, dec: d - 0.15, curve: 1.1 });
    const cr = env(hp(crackle(n, r, t => 120 * Math.exp(-t * 1.5), { tail: 40 }), 600), { att: 0.05, dec: d, curve: 1.3 });
    return echo(drive(mix(n, [flash, 0.5], [sub, 1], [body, 0.8], [ru, 0.9], [cr, 0.3]), 2.4), 0.31, 0.4, 0.35);
  }},

  // Asteroit parçalanması: taş çatırtısı, iri taneli (bkz. rubble)
  exp_asteroid: { variants: 4, gen: r => rubble(r, J(r, 0.6, 0.1)) },

  // Bomba: kirli, orta boy patlama
  exp_bomb: { variants: 4, gen: r => crush(blast(r, { dur: J(r, 0.7, 0.1), f0: 3200, f1: 300, thump: 120, crack: 90, rumble: 0.3, dirt: 2.6 }), 8) },

  // Ana gemi yok oldu (Game Over)
  exp_player: { variants: 3, gen: r => {
    const d = 2.6, n = N(d);
    const a = blast(r, { dur: 1.6, f0: 3500, f1: 150, thump: 90, rumble: 0.8, dirt: 2.2 });
    const b = blast(r, { dur: 2.0, f0: 2500, f1: 100, thump: 70, thumpEnd: 25, rumble: 1 });
    const fall = env(lp(osc(n, "saw", sweep(J(r, 420, 0.1), 40, d)), 1200), { att: 0.05, dec: d, curve: 1.2 });
    return echo(mix(n, [a, 0.9], [b, 0.9, 0.45], [fall, 0.3]), 0.27, 0.35, 0.3);
  }},

  // ---- Hareket (kasıtlı olarak SEYREK çalınır) ----

  // Kaçış manevrası: kısa hava hışırtısı
  move_evade: { variants: 4, gen: r => passby(r, { dur: J(r, 0.5, 0.1), lo: 500, hi: 1500, peak: 0.45, q: 0.9, rumble: 0.35 }) },

  // Hangardan kalkış: kısa jet geçişi — rüzgâr, ton yok
  move_launch: { variants: 3, gen: r => passby(r, { dur: J(r, 0.6, 0.08), lo: 350, hi: 1800, peak: 0.4, q: 0.75, rumble: 0.45 }) },

  // Dalga girişi: uzak uçak filosu geçer — derin rüzgâr + uğultu, ton yok
  move_wave: { variants: 3, gen: r => passby(r, { dur: J(r, 1.35, 0.08), lo: 180, hi: 1100, peak: 0.6, q: 0.6, color: "pink", rumble: 0.7 }) },

  // Boss gelişi: derin korna, yavaş kabarır
  move_boss_arrive: { variants: 3, gen: r => {
    const d = 2.6, n = N(d);
    const f = J(r, 55, 0.05);
    const h = mix(n, [osc(n, "saw", f), 0.4], [osc(n, "saw", f * 1.008), 0.4], [osc(n, "saw", f * 1.5), 0.25]);
    const s = env(lp(h, sweep(150, 1800, 1.8)), { att: 1.4, hold: 0.4, dec: 0.8, curve: 1.5 });
    const ru = env(lp(noise(n, r, "brown"), 200), { att: 1.0, dec: 1.6, curve: 1.2 });
    return drive(mix(n, [s, 0.8], [ru, 0.5]), 1.6);
  }},

  // Toplayıcı alarmı: iki tonlu bip, iki kez
  collector_alarm: { variants: 3, gen: r => {
    const n = N(0.6), hi = J(r, 880, 0.04), lo = hi * 0.75;
    const beep = f => env(lp(osc(N(0.12), "square", f), 3000), { att: 0.003, hold: 0.08, dec: 0.04, curve: 1 });
    return mix(n, [beep(hi), 0.5, 0], [beep(lo), 0.5, 0.15], [beep(hi), 0.5, 0.3], [beep(lo), 0.5, 0.45]);
  }},

  // ---- Arayüz ----

  // Komponent seçimi (dolu slot, katalog satırı, panel içi seçimler)
  ui_component: { variants: 3, gen: r => {
    const n = N(0.07), f = J(r, 1250, 0.04);
    return mix(n, [env(osc(n, "sine", f), { dec: 0.06, curve: 2 }), 0.6],
                  [env(osc(n, "sine", f * 2), { dec: 0.03, curve: 2 }), 0.25]);
  }},

  // Boş yuva: oyuk, alçak blip
  ui_slot_empty: { variants: 3, gen: r => {
    const n = N(0.14);
    return env(osc(n, "tri", sweep(J(r, 520, 0.04), 360, 0.12)), { att: 0.003, dec: 0.13, curve: 1.8 });
  }},

  // Yeni komponent kurulumu: mekanik "klank" + iki notalı çan
  ui_install: { variants: 3, gen: r => {
    const n = N(0.55);
    const k = env(lp(noise(N(0.08), r), 1200), { dec: 0.08 });
    const t = env(osc(N(0.12), "sine", sweep(200, 90, 0.1)), { dec: 0.12 });
    const b = J(r, 880, 0.02);
    const c1 = env(osc(N(0.35), "sine", b), { att: 0.004, dec: 0.33, curve: 2 });
    const c2 = env(osc(N(0.35), "sine", b * 1.5), { att: 0.004, dec: 0.33, curve: 2 });
    return mix(n, [k, 0.6], [t, 0.6], [c1, 0.35, 0.09], [c2, 0.35, 0.18]);
  }},

  // Yükseltme: yükselen üç nota
  ui_upgrade: { variants: 3, gen: r => {
    const n = N(0.42), b = J(r, 660, 0.02);
    const note = f => env(osc(N(0.2), "tri", f), { att: 0.003, dec: 0.19, curve: 2 });
    return mix(n, [note(b), 0.5, 0], [note(b * 1.25), 0.5, 0.07], [note(b * 1.5), 0.55, 0.14],
                  [env(osc(N(0.2), "sine", b * 3), { dec: 0.2, curve: 2 }), 0.12, 0.14]);
  }},

  // Oyun yönetimi (upgrade aç/kapat, ana menü, hız, duraklat, boost, nişan)
  ui_menu: { variants: 3, gen: r => {
    const n = N(0.1), f = J(r, 700, 0.03);
    const a = env(lp(osc(N(0.05), "square", f), 3000), { dec: 0.05 });
    const b = env(lp(osc(N(0.05), "square", f * 1.414), 3000), { dec: 0.05 });
    return mix(n, [a, 0.4, 0], [b, 0.4, 0.045]);
  }},

  // Olmadı: kaynak ya da enerji yetmiyor
  ui_deny: { variants: 3, gen: r => {
    const n = N(0.24), f = J(r, 150, 0.04);
    const p = () => env(lp(osc(N(0.09), "square", f), 1500), { att: 0.002, hold: 0.05, dec: 0.03, curve: 1 });
    return mix(n, [p(), 0.5, 0], [p(), 0.5, 0.12]);
  }},
};

module.exports = { sounds };
