#!/usr/bin/env node
/**
 * denge-modeli.js — denge referans sayfasını C# kaynaklarından ÜRETİR.
 *
 * Neden parse ediyor: bu sayfanın bir önceki sürümü elle yazılmıştı ve
 * `budgetGrowth` bir kez değiştiğinde sessizce yanlış oldu. Aynı oturumda
 * CLAUDE.md'de de iki eskimiş sayı bulundu (kampanya geliri ≈45.800 yazıyordu,
 * gerçek 66.080). Sabitlerin ikinci bir kopyasını BURADA tutmak o hatayı
 * üçüncü kez yapmak olurdu — bu yüzden betik tek bir sayı bile içermez,
 * hepsini kaynak dosyalardan okur.
 *
 * Bulunamayan alan SESSİZCE GEÇİLMEZ: eksik olanların tamamı listelenir ve
 * betik hata koduyla çıkar. Biri `statStep`'i yeniden adlandırırsa sayfa
 * üretilmez, eski değerle üretilmez.
 *
 * Kullanım:
 *   node denge-modeli.js            → denge-modeli.html yazar
 *   node denge-modeli.js --kontrol  → yazmaz, mevcut HTML güncel mi diye bakar
 *                                     (eskimişse çıkış kodu 1)
 */

'use strict';

const fs   = require('fs');
const path = require('path');

const HERE = __dirname;
const ROOT = path.resolve(HERE, '..', '..');            // StarfarerPrototype/
const OUT  = path.join(HERE, 'denge-modeli.html');
const CHECK = process.argv.includes('--kontrol');

// ── Kaynak dosyalar ─────────────────────────────────────────────────────────

const FILES = {
  balance:  'Assets/Scripts/Balance/BalanceConfig.cs',
  curve:    'Assets/Scripts/Balance/LevelCurve.cs',
  catalog:  'Assets/Scripts/Upgrade/ComponentCatalog.cs',
  compBase: 'Assets/Scripts/Ship/ShipComponentBase.cs',
  computer: 'Assets/Scripts/Ship/ComputerComponent.cs',
  chapter:  'Assets/Scripts/Enemy/ChapterManager.cs',
};

const _cache = {};
function src(key) {
  if (_cache[key]) return _cache[key];
  const p = path.join(ROOT, FILES[key]);
  if (!fs.existsSync(p)) die(`kaynak dosya yok: ${FILES[key]}`);
  return (_cache[key] = fs.readFileSync(p, 'utf8'));
}

const missing = [];
function die(msg) { console.error('HATA: ' + msg); process.exit(2); }
function lost(what, where) { missing.push(`${what}  (${FILES[where]})`); return null; }

// ── Çıkarıcılar ─────────────────────────────────────────────────────────────
// Her biri {raw, val} döner. raw kaynaktaki yazımdır — sayfada config
// sabitleri olduğu gibi gösterilir, yeniden biçimlendirilmez.

function field(where, name) {
  const re = new RegExp(`public\\s+(?:float|int)\\s+${name}\\s*=\\s*(-?[\\d.]+)f?\\s*;`);
  const m = src(where).match(re);
  if (!m) return lost(`alan ${name}`, where);
  return { raw: m[1], val: parseFloat(m[1]) };
}

function constant(where, name) {
  const re = new RegExp(`const\\s+(?:float|int)\\s+${name}\\s*=\\s*(-?[\\d.]+)f?\\s*;`);
  const m = src(where).match(re);
  if (!m) return lost(`sabit ${name}`, where);
  return { raw: m[1], val: parseFloat(m[1]) };
}

function floatArray(where, name) {
  const re = new RegExp(`${name}\\s*=\\s*\\{([^}]*)\\}`, 's');
  const m = src(where).match(re);
  if (!m) return lost(`dizi ${name}`, where);
  const vals = m[1].split(',').map(s => s.trim().replace(/f$/, ''))
                   .filter(s => s.length).map(parseFloat);
  if (!vals.length || vals.some(isNaN)) return lost(`dizi ${name} okunamadı`, where);
  return { raw: m[1].trim(), val: vals };
}

/** Katalogdaki `New("component.x", ... cost: N` kalıbı. */
function compCost(locKey) {
  const text = src('catalog');
  const at = text.indexOf(`"${locKey}"`);
  if (at < 0) return lost(`komponent ${locKey}`, 'catalog');
  const m = text.slice(at, at + 500).match(/cost:\s*(\d+)/);
  if (!m) return lost(`${locKey} için cost:`, 'catalog');
  return { raw: m[1], val: parseInt(m[1], 10) };
}

/** `WeaponType.Kinetic => 23,` kalıbı — silah stat tabanı. */
function weaponStatBase(type) {
  const re = new RegExp(`WeaponType\\.${type}\\s*=>\\s*(\\d+)\\s*,`);
  const m = src('catalog').match(re);
  if (!m) return lost(`WeaponStatBase ${type}`, 'catalog');
  return { raw: m[1], val: parseInt(m[1], 10) };
}

/** Gövde içinde geçen sayı: `BossHullHP(int n) => 500f * ...` */
function inlineNumber(where, pattern, label) {
  const m = src(where).match(pattern);
  if (!m) return lost(label, where);
  return { raw: m[1], val: parseFloat(m[1]) };
}

// ── Oyunun yuvarlaması ──────────────────────────────────────────────────────

/**
 * Mathf.RoundToInt — (int)Math.Round(f), yani .NET'in VARSAYILAN
 * MidpointRounding.ToEven'ı: tam yarı en yakın ÇİFT sayıya gider.
 * JS'in Math.round'u yarıyı yukarı atar ve bu fark gerçekten ısırıyor:
 * onarım biriminin stat tabanı 55 × 1.5 = 82,5 tam ortada ve oyun 82
 * üretirken Math.round 83 verir. Sayfa oyunun ürettiği sayıyı göstermeli.
 */
function roundToInt(x) {
  const fl = Math.floor(x);
  const diff = x - fl;
  if (diff > 0.5) return fl + 1;
  if (diff < 0.5) return fl;
  return fl % 2 === 0 ? fl : fl + 1;   // tam yarı → çift olan
}

// ── Sabitleri topla ─────────────────────────────────────────────────────────

const B = {
  baseThreatBudget:      field('balance', 'baseThreatBudget'),
  budgetGrowth:          field('balance', 'budgetGrowth'),
  baseDropPerThreat:     field('balance', 'baseDropPerThreat'),
  dropGrowth:            field('balance', 'dropGrowth'),
  asteroidBase:          field('balance', 'asteroidBase'),
  asteroidGrowth:        field('balance', 'asteroidGrowth'),
  waveBudgetGrowth:      field('balance', 'waveBudgetGrowth'),
  waveClearRatio:        field('balance', 'waveClearRatio'),
  compositionAlpha:      field('balance', 'compositionAlpha'),
  surgeLevelInChapter:   field('balance', 'surgeLevelInChapter'),
  surgeAlpha:            field('balance', 'surgeAlpha'),
  surgeBudgetShare:      field('balance', 'surgeBudgetShare'),
  bossThreatValue:       field('balance', 'bossThreatValue'),
  bossRewardMultiplier:  field('balance', 'bossRewardMultiplier'),
  statStep:              field('balance', 'statStep'),
  statCostGrowth:        field('balance', 'statCostGrowth'),
  capacitorStatStep:     field('balance', 'capacitorStatStep'),
  armorStatCostFactor:   field('balance', 'armorStatCostFactor'),
  platingStatCostFactor: field('balance', 'platingStatCostFactor'),
  capacitorStatCostFactor: field('balance', 'capacitorStatCostFactor'),
  hullBonusScale:        field('balance', 'hullBonusScale'),
  sellRefundRatio:       field('balance', 'sellRefundRatio'),
  turretRangeCap:        field('balance', 'turretRangeCap'),
  energyGrowth:          field('balance', 'energyGrowth'),
  armorMinDamageRatio:   field('balance', 'armorMinDamageRatio'),
  beamBites:             field('balance', 'beamArmorBitesPerSecond'),
  easyMult:              field('balance', 'easyEnemyMultiplier'),
  hardMult:              field('balance', 'hardEnemyMultiplier'),
  earlyDamageMult:       field('balance', 'earlyEnemyDamageMult'),
  lateHpMult:            field('balance', 'lateEnemyHpMult'),
  lateDamageMult:        field('balance', 'lateEnemyDamageMult'),
  inflation:             floatArray('balance', 'threatInflationByChapter'),
};

const C = {
  totalLevels:      field('curve', 'totalLevels'),
  levelsPerChapter: field('curve', 'levelsPerChapter'),
  hpGrowth:         field('curve', 'hpGrowth'),
  maxArmor:         field('curve', 'maxArmor'),
  evasionFull:      field('curve', 'evasionFullLevel'),
  startMobility:    field('curve', 'startMobility'),
  bossHull:         inlineNumber('curve', /BossHullHP\(int n\)\s*=>\s*([\d.]+)f/, 'BossHullHP tabanı'),
  bossHardpoint:    inlineNumber('curve', /BossHardpointHP\(int n\)\s*=>\s*([\d.]+)f/, 'BossHardpointHP tabanı'),
};

const K = {
  statBaseFactor: constant('catalog', 'StatBaseFactor'),
  maxStatLevel:   constant('compBase', 'MaxStatLevel'),
  computerCap:    constant('computer', 'StatCap'),
  openingWaves:   floatArray('chapter', 'OpeningWaveBudgets'),
  waveSplit:      inlineNumber('chapter', /WaveCountFor\(int level\)\s*=>\s*level\s*<\s*(\d+)/, 'WaveCountFor eşiği'),
  cost: {
    shield:    compCost('component.shield'),
    generator: compCost('component.generator'),
    repair:    compCost('component.repairUnit'),
    storage:   compCost('component.storage'),
    computer:  compCost('component.computer'),
    hangar:    compCost('component.hangar'),
    turret:    compCost('component.turret.kinetic'),
  },
  weaponBase: {
    kinetic: weaponStatBase('Kinetic'),
    laser:   weaponStatBase('Laser'),
    plasma:  weaponStatBase('Plasma'),
  },
};

if (missing.length) {
  console.error('Şu sabitler kaynakta bulunamadı — sayfa ÜRETİLMEDİ:\n');
  for (const m of missing) console.error('  · ' + m);
  console.error('\nBir alan yeniden adlandırıldıysa bu betikteki çıkarıcıyı da güncelle.');
  process.exit(1);
}

const v = o => o.val;   // kısaltma

// ── Gelir eğrisi ────────────────────────────────────────────────────────────

const LEVELS   = v(C.totalLevels);
const PER_CH   = v(C.levelsPerChapter);
const CHAPTERS = Math.round(LEVELS / PER_CH);

function inflationAt(level) {
  const arr = v(B.inflation);
  const ch = Math.min(Math.max(0, Math.floor((Math.max(1, level) - 1) / PER_CH)), arr.length - 1);
  return arr[ch];
}

const rows = [];
let totEnemy = 0, totAst = 0, totBoss = 0;
for (let n = 1; n <= LEVELS; n++) {
  // Ham bütçe enflasyonla ÇARPILIR (sahaya daha sert gemi çıkar), drop aynı
  // oranla BÖLÜNÜR (gelir sabit kalır) — yani gelirde enflasyon sadeleşir.
  const raw   = v(B.baseThreatBudget) * Math.pow(v(B.budgetGrowth), n - 1);
  const drop  = v(B.baseDropPerThreat) * Math.pow(v(B.dropGrowth), n - 1);
  const enemy = raw * drop;
  const ast   = v(B.asteroidBase) * Math.pow(v(B.asteroidGrowth), n - 1);
  const boss  = (n % PER_CH === 0)
    ? v(B.bossThreatValue) * drop * v(B.bossRewardMultiplier) : 0;

  totEnemy += enemy; totAst += ast; totBoss += boss;
  rows.push({
    n, budget: raw * inflationAt(n), enemy, ast, boss,
    lvl: enemy + ast + boss, cum: totEnemy + totAst + totBoss,
  });
}
const income = totEnemy + totAst + totBoss;
const at = n => rows[n - 1];

// ── Yükseltme izleri ────────────────────────────────────────────────────────

const statBase = cost => roundToInt(cost * v(K.statBaseFactor));

const BASE = {
  shield:    statBase(v(K.cost.shield)),
  generator: statBase(v(K.cost.generator)),
  repair:    statBase(v(K.cost.repair)),
  storage:   statBase(v(K.cost.storage)),
  computer:  statBase(v(K.cost.computer)) * 2,   // _computer.statCostBase = StatBase(40) * 2
  hangar:    statBase(v(K.cost.hangar)),
  turret:    statBase(v(K.cost.turret)),
  weapon:    v(K.weaponBase.kinetic),            // raylı top = başlangıç silahı
};

const statCost = (base, level, factor = 1) =>
  roundToInt(Math.max(5, base) * factor * Math.pow(v(B.statCostGrowth), level));

const statTotal = (base, cap, factor = 1) => {
  let t = 0;
  for (let L = 0; L < cap; L++) t += statCost(base, L, factor);
  return t;
};

const MAX = v(K.maxStatLevel);
const CAP_COMPUTER = v(K.computerCap);
const CAP_RANGE    = v(B.turretRangeCap);

// Yapı burada yazılı, SAYI yazılı değil: hangi komponentin hangi izi var
// sorusu ComponentCatalog.StatTracks + UpgradeUI.BuildHangarStatSection'da
// yaşıyor, fiyatların tamamı yukarıdaki sabitlerden türüyor.
const TRACKS = [
  { label: 'Onarım · Kaplama',       base: 'repair',    factor: 'platingStatCostFactor' },
  { label: 'Onarım · Gövde',         base: 'repair',    factor: 'armorStatCostFactor' },
  { label: 'Jeneratör · Üretim',     base: 'generator' },
  { label: 'Onarım · Hız',           base: 'repair' },
  { label: 'Depo · Kapasite',        base: 'storage' },
  { label: 'Kalkan · Şarj',          base: 'shield',    tag: 'kristal' },
  { label: 'Kalkan · Kapasite',      base: 'shield',    tag: 'kristal' },
  { label: 'Jeneratör · Kapasitör',  base: 'generator', factor: 'capacitorStatCostFactor' },
  { label: 'Turret · Hasar',         base: 'turret' },
  { label: 'Turret · Ateş hızı',     base: 'turret' },
  { label: 'Turret · Menzil',        base: 'turret',    cap: CAP_RANGE,
                                     tag: `tavan Sv${CAP_RANGE}`, tagClass: 'w2' },
  { label: 'Hangar · 7 iz',          base: 'hangar',    count: 7, tag: 'her biri', tagClass: 'w2' },
  { label: 'Ana silah · Hasar',      base: 'weapon',    tag: 'r18 yarı fiyat' },
  { label: 'Ana silah · Ateş hızı',  base: 'weapon' },
  { label: 'Bilgisayar · 3 iz',      base: 'computer',  count: 3, cap: CAP_COMPUTER,
                                     tag: `tavan Sv${CAP_COMPUTER}`, tagClass: 'w2' },
];

for (const t of TRACKS) {
  t.cap      = t.cap || MAX;
  t.count    = t.count || 1;
  t.factorV  = t.factor ? v(B[t.factor]) : 1;
  t.baseV    = BASE[t.base];
  if (t.baseV === undefined) die(`bilinmeyen taban: ${t.base}`);
  t.effBase  = roundToInt(t.baseV * t.factorV);
  t.sv1      = statCost(t.baseV, 0, t.factorV);
  t.sv5      = t.cap >= 5 ? statCost(t.baseV, 4, t.factorV) : null;
  t.last     = statCost(t.baseV, t.cap - 1, t.factorV);
  t.total    = statTotal(t.baseV, t.cap, t.factorV);
  if (t.factor) t.tag = t.tag || `×${v(B[t.factor])}`;
  if (t.factor && !t.tagClass && v(B[t.factor]) > 1) t.tagClass = 'c2';
}
TRACKS.sort((a, b) => b.total - a.total);

const maxEverything = TRACKS.reduce((s, t) => s + t.total * t.count, 0);
const trackCount    = TRACKS.reduce((s, t) => s + t.count, 0);
const saturation    = income / maxEverything;
// Tam boy (Sv10) bir turret izi — hasar ve ateş hızı aynı fiyatta
const turretTrack   = TRACKS.find(t => t.base === 'turret' && t.cap === MAX);
// 3 turret senaryosu: iki turret daha, her biri bütün turret izleriyle
const turretTotal   = TRACKS.filter(t => t.base === 'turret').reduce((s, t) => s + t.total, 0);
const extraTurrets  = 2 * turretTotal;
const satThree      = income / (maxEverything + extraTurrets);
const hangarTrack   = TRACKS.find(t => t.base === 'hangar');
const hangarHidden  = hangarTrack.total * hangarTrack.count;
const hullTrack     = TRACKS.find(t => t.factor === 'armorStatCostFactor');
const topTotal      = TRACKS[0].total;

// ── Biçimleme ───────────────────────────────────────────────────────────────

const tr  = (n, d = 0) => Number(n).toLocaleString('tr-TR',
  { minimumFractionDigits: d, maximumFractionDigits: d });
const pct = (a, b, d = 0) => tr(100 * a / b, d);

// ── Grafik ──────────────────────────────────────────────────────────────────

const W = 880, H = 320, L = 58, Rm = 14, T = 14, Bm = 30;
const LO = 20, HI = 100000;
const gx = n => L + (n - 1) / (LEVELS - 1) * (W - L - Rm);
const gy = val => T + (1 - (Math.log10(Math.max(val, LO)) - Math.log10(LO)) /
                           (Math.log10(HI) - Math.log10(LO))) * (H - T - Bm);
const polyline = pick => rows.map((r, i) =>
  (i ? 'L' : 'M') + gx(r.n).toFixed(1) + ' ' + gy(pick(r)).toFixed(1)).join(' ');

const cumLine = polyline(r => r.cum);
const cumArea = `${cumLine} L${gx(LEVELS).toFixed(1)} ${(H - Bm).toFixed(1)} ` +
                `L${gx(1).toFixed(1)} ${(H - Bm).toFixed(1)} Z`;
const lvlLine = polyline(r => r.lvl);

const yTicks = [100, 1000, 10000, 100000].map(val => ({ val, y: gy(val) }));
const xTicks = [1, 20, 40, 60, 80, 100].filter(n => n <= LEVELS)
                 .map(n => ({ n, x: gx(n) }));
const chGuides = [];
for (let n = PER_CH * 2 + 1; n <= LEVELS; n += PER_CH * 2) chGuides.push(gx(n - 1));

const half = Math.round(LEVELS / 2);
const markHalf = { x: gx(half), y: gy(at(half).cum) };
const markEnd  = { x: gx(LEVELS), y: gy(income) };
const lastQuarterShare = pct(income - at(Math.round(LEVELS * 0.75)).cum, income);

// ── Sayfa ───────────────────────────────────────────────────────────────────

const stamp = new Date().toISOString().slice(0, 10);

function trackRow(t) {
  const w = Math.max(2, Math.round(100 * t.total / topTotal));
  const fill = t.tagClass === 'c2' ? 'fill c2' : 'fill';
  const bar = `<div class="bar"><div class="track"><div class="${fill}" ` +
              `style="width:${w}%"></div></div><div class="lab">${pct(t.total, income)}%</div></div>`;
  const tag = t.tag
    ? ` <span class="tag${t.tagClass ? ' ' + t.tagClass : ''}">${t.tag}</span>` : '';
  return `        <tr><td>${t.label}${tag}</td><td class="n">${tr(t.effBase)}</td>
          <td class="n">${tr(t.sv1)}</td><td class="n">${t.sv5 === null ? '—' : tr(t.sv5)}</td>
          <td class="n">${tr(t.last)}</td><td class="n">${tr(t.total)}</td>
          <td>${bar}</td></tr>`;
}

const energyLevels = [0, 1, 3, 5, 8, 10].filter(l => l <= MAX);
const energyRow = (label, f, d) => `<tr><td>${label}</td>` +
  energyLevels.map(l => `<td class="n">${tr(f(l), d)}</td>`).join('') + '</tr>';

const html = `<!DOCTYPE html>
<html lang="tr">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Starfarer Denge Modeli</title>
<link rel="preconnect" href="https://fonts.googleapis.com">
<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
<link href="https://fonts.googleapis.com/css2?family=Archivo:wght@500;600;700&family=Source+Sans+3:ital,wght@0,400;0,600;1,400&family=JetBrains+Mono:wght@400;600&display=swap" rel="stylesheet">
<!-- ÜRETİLMİŞ DOSYA — elle düzenlemeyin.
     Kaynak: Tools/Balance/denge-modeli.js · yeniden üretmek için:
     node Tools/Balance/denge-modeli.js -->
<style>
/* Düzen: tek kolon okuma sütunu, veri blokları tam genişlik; sapma kartları sol şeritle işaretli */
:root{
  --bg:#eceff2; --surface:#ffffff; --surface-2:#f4f6f8;
  --ink:#1a2127; --ink-soft:#56636d; --ink-faint:#8a959e;
  --line:#ccd5db; --line-soft:#e0e7eb;
  --accent:#0d6b74; --accent-soft:#0d6b741a;
  --warn:#8d5400; --warn-soft:#8d540014;
  --crit:#99301f; --crit-soft:#99301f14;
  --font-display:'Archivo','Segoe UI',system-ui,sans-serif;
  --font-body:'Source Sans 3','Segoe UI',system-ui,sans-serif;
  --font-mono:'JetBrains Mono',ui-monospace,'Cascadia Mono',monospace;
  color-scheme:light;
}
@media (prefers-color-scheme:dark){
  :root:not([data-theme="light"]){
    --bg:#0f141a; --surface:#161d25; --surface-2:#1b232c;
    --ink:#e3eaf0; --ink-soft:#93a1ad; --ink-faint:#6b7883;
    --line:#2a343e; --line-soft:#212a33;
    --accent:#4ecdc4; --accent-soft:#4ecdc41f;
    --warn:#dfa64c; --warn-soft:#dfa64c1a;
    --crit:#e2715c; --crit-soft:#e2715c1a;
    color-scheme:dark;
  }
}
:root[data-theme="dark"]{
  --bg:#0f141a; --surface:#161d25; --surface-2:#1b232c;
  --ink:#e3eaf0; --ink-soft:#93a1ad; --ink-faint:#6b7883;
  --line:#2a343e; --line-soft:#212a33;
  --accent:#4ecdc4; --accent-soft:#4ecdc41f;
  --warn:#dfa64c; --warn-soft:#dfa64c1a;
  --crit:#e2715c; --crit-soft:#e2715c1a;
  color-scheme:dark;
}
*{box-sizing:border-box}
body{
  margin:0; background:var(--bg); color:var(--ink);
  font-family:var(--font-body); font-size:16px; line-height:1.6;
  -webkit-font-smoothing:antialiased;
}
.wrap{max-width:1060px; margin:0 auto; padding:40px 20px 72px}
h1,h2,h3{font-family:var(--font-display); text-wrap:balance; margin:0}
h1{font-size:clamp(28px,5vw,42px); font-weight:700; letter-spacing:-.02em; line-height:1.1}
h2{font-size:22px; font-weight:600; letter-spacing:-.01em}
h3{font-size:16px; font-weight:600; letter-spacing:0}
p{margin:0}
code,.num{font-family:var(--font-mono); font-variant-numeric:tabular-nums}
code{font-size:.9em; background:var(--surface-2); border:1px solid var(--line-soft);
  border-radius:4px; padding:1px 5px}
header{border-bottom:1px solid var(--line); padding-bottom:28px; margin-bottom:36px}
.eyebrow{font-family:var(--font-mono); font-size:12px; letter-spacing:.14em;
  text-transform:uppercase; color:var(--accent); margin-bottom:14px}
.sub{color:var(--ink-soft); margin-top:14px; max-width:62ch}
.chips{display:flex; flex-wrap:wrap; gap:8px; margin-top:20px}
.chip{font-family:var(--font-mono); font-size:12px; padding:4px 10px; border-radius:100px;
  border:1px solid var(--line); background:var(--surface); color:var(--ink-soft)}
.chip strong{color:var(--ink); font-weight:600}
section{margin-top:44px}
.shead{display:flex; align-items:baseline; gap:12px; margin-bottom:6px; flex-wrap:wrap}
.snum{font-family:var(--font-mono); font-size:13px; color:var(--ink-faint)}
.slead{color:var(--ink-soft); margin:10px 0 20px; max-width:66ch}
.note{background:var(--surface); border:1px solid var(--line);
  border-left:3px solid var(--accent); border-radius:0 8px 8px 0; padding:16px 18px}
.note.warn{border-left-color:var(--warn); background:var(--warn-soft)}
.note.crit{border-left-color:var(--crit); background:var(--crit-soft)}
.note h3{margin-bottom:6px}
.note p{color:var(--ink-soft); font-size:15px}
.note p + p{margin-top:8px}
.note strong{color:var(--ink)}
.tiles{display:grid; grid-template-columns:repeat(auto-fit,minmax(168px,1fr)); gap:14px; margin-top:24px}
.tile{background:var(--surface); border:1px solid var(--line); border-radius:8px; padding:16px}
.tile .k{font-size:12px; letter-spacing:.06em; text-transform:uppercase;
  color:var(--ink-faint); font-family:var(--font-mono)}
.tile .v{font-family:var(--font-display); font-size:30px; font-weight:700;
  font-variant-numeric:tabular-nums; margin-top:6px; line-height:1.05}
.tile .d{font-size:13px; color:var(--ink-soft); margin-top:6px}
.tile.hi .v{color:var(--accent)}
.tile.flag .v{color:var(--crit)}
.tscroll{overflow-x:auto; margin-top:20px; border:1px solid var(--line);
  border-radius:8px; background:var(--surface)}
table{border-collapse:collapse; width:100%; font-size:14.5px}
caption{caption-side:bottom; text-align:left; font-size:13px; color:var(--ink-faint);
  padding:10px 14px; border-top:1px solid var(--line-soft)}
th,td{padding:9px 14px; text-align:left; border-bottom:1px solid var(--line-soft);
  white-space:nowrap}
thead th{font-family:var(--font-mono); font-size:11.5px; letter-spacing:.07em;
  text-transform:uppercase; color:var(--ink-faint); font-weight:600;
  background:var(--surface-2); border-bottom:1px solid var(--line)}
tbody tr:last-child td{border-bottom:none}
td.n,th.n{text-align:right; font-family:var(--font-mono); font-variant-numeric:tabular-nums}
td.w{white-space:normal; min-width:200px; color:var(--ink-soft)}
tr.sep td{border-top:1px solid var(--line)}
.tag{font-family:var(--font-mono); font-size:11px; padding:2px 7px; border-radius:4px;
  background:var(--accent-soft); color:var(--accent)}
.tag.w2{background:var(--warn-soft); color:var(--warn)}
.tag.c2{background:var(--crit-soft); color:var(--crit)}
.bar{position:relative; display:flex; align-items:center; gap:8px; min-width:132px}
.bar .track{flex:1; height:6px; border-radius:3px; background:var(--line-soft); overflow:hidden}
.bar .fill{height:100%; background:var(--accent); border-radius:3px}
.bar .fill.c2{background:var(--crit)}
.bar .lab{font-family:var(--font-mono); font-size:12.5px; color:var(--ink-soft);
  font-variant-numeric:tabular-nums; min-width:44px; text-align:right}
figure{margin:24px 0 0; background:var(--surface); border:1px solid var(--line);
  border-radius:8px; padding:18px}
.chartscroll{overflow-x:auto}
svg{display:block; min-width:620px; width:100%; height:auto}
/* grafik renkleri CSS'ten gelir: var() sunum özniteliğinde güvenilir değil */
.gl{stroke:var(--line-soft); stroke-width:1}
.axis{stroke:var(--line); stroke-width:1}
.dash{stroke:var(--line-soft); stroke-width:1; stroke-dasharray:2 4}
.lbl{fill:var(--ink-faint); font-family:var(--font-mono); font-size:10.5px}
.ann{fill:var(--ink-soft); font-family:var(--font-mono); font-size:11px}
.area{fill:var(--accent); fill-opacity:.15; stroke:none}
.cum{fill:none; stroke:var(--accent); stroke-width:2; stroke-linejoin:round}
.per{fill:none; stroke:var(--warn); stroke-width:1.6; stroke-linejoin:round}
.dot{fill:var(--accent)}
.legend{display:flex; flex-wrap:wrap; gap:18px; margin-top:12px; font-size:13px; color:var(--ink-soft)}
.legend i{display:inline-block; width:18px; height:3px; border-radius:2px;
  vertical-align:middle; margin-right:7px}
figcaption{font-size:13px; color:var(--ink-faint); margin-top:12px;
  padding-top:12px; border-top:1px solid var(--line-soft)}
.grid2{display:grid; grid-template-columns:repeat(auto-fit,minmax(280px,1fr)); gap:16px; margin-top:20px}
ul{margin:12px 0 0; padding-left:20px; color:var(--ink-soft)}
li{margin-bottom:7px}
li strong{color:var(--ink)}
.formula{font-family:var(--font-mono); font-size:14px; background:var(--surface-2);
  border:1px solid var(--line-soft); border-radius:6px; padding:12px 14px; margin-top:14px;
  overflow-x:auto; white-space:nowrap; color:var(--ink)}
footer{margin-top:56px; padding-top:20px; border-top:1px solid var(--line);
  font-size:13.5px; color:var(--ink-faint)}
a{color:var(--accent)}
:focus-visible{outline:2px solid var(--accent); outline-offset:2px}
@media (prefers-reduced-motion:reduce){*{transition:none!important; animation:none!important}}
@media (max-width:520px){
  .wrap{padding:28px 16px 56px}
  th,td{padding:8px 11px}
}
</style>
</head>
<body>
<div class="wrap">

<header>
  <div class="eyebrow">${LEVELS} level · ${CHAPTERS} bölüm · ${stamp} itibarıyla üretildi</div>
  <h1>Starfarer Denge Modeli</h1>
  <p class="sub">Bu sayfa <strong>üretilmiş</strong> bir belgedir: her sayı
  <code>BalanceConfig.cs</code>, <code>LevelCurve.cs</code>,
  <code>ComponentCatalog.cs</code> ve <code>ChapterManager.cs</code> dosyalarından
  okunur. Elle düzenlenmez — denge sabitleri değiştiğinde
  <code>node Tools/Balance/denge-modeli.js</code> yeniden üretir.</p>
  <div class="chips">
    <span class="chip">statStep <strong>${B.statStep.raw}</strong></span>
    <span class="chip">statCostGrowth <strong>${B.statCostGrowth.raw}</strong></span>
    <span class="chip">tavan <strong>Sv${MAX}</strong></span>
    <span class="chip">budgetGrowth <strong>${B.budgetGrowth.raw}</strong></span>
    <span class="chip">drop <strong>${B.baseDropPerThreat.raw}</strong></span>
  </div>
</header>

<div class="note warn">
  <h3>Bu sayfadaki sayılar hesaplanmış, ölçülmemiş</h3>
  <p>Hepsi config sabitlerinden çıkan aritmetiktir: gelir toplamları, fiyat
  tabloları, enerji oranları. Aritmetik olduğu için kesin — ama oyunun gerçekte
  nasıl oynandığını <strong>söylemez</strong>. Level süresi, isabet oranı, gerçek
  TTK ve oyuncunun hangi izi satın aldığı yalnızca simülasyonla ölçülür.</p>
  <p><code>denge-olc</code> becerisinin Kural 0'ı geçerli: ölçülebilen bir
  soruya bu tablolardan cevap verme, önce koş.</p>
</div>

<section>
  <div class="shead"><span class="snum">01</span><h2>Kampanyanın tamamı</h2></div>
  <p class="slead">Oyuncunun ${LEVELS} levelde kazanabileceği her şey ve her şeyi
  sonuna kadar yükseltmenin fiyatı.</p>

  <div class="tiles">
    <div class="tile hi">
      <div class="k">Kampanya geliri</div>
      <div class="v">${tr(income)}</div>
      <div class="d">düşman ${pct(totEnemy, income, 1)}% · asteroit ${pct(totAst, income, 1)}% · boss ${pct(totBoss, income, 1)}%</div>
    </div>
    <div class="tile">
      <div class="k">Her şeyi maxlama</div>
      <div class="v">${tr(maxEverything)}</div>
      <div class="d">${trackCount} iz, tek turret · tek silah · tek onarım</div>
    </div>
    <div class="tile flag">
      <div class="k">Doygunluk</div>
      <div class="v">${tr(saturation, 2)}</div>
      <div class="d">gelir ÷ maliyet · 3 turretle ${tr(satThree, 2)}</div>
    </div>
    <div class="tile">
      <div class="k">Lv${half}'ye kadar gelir</div>
      <div class="v">${pct(at(half).cum, income)}%</div>
      <div class="d">kampanyanın yarısı, paranın onda biri</div>
    </div>
  </div>

  <div class="note" style="margin-top:20px">
    <h3>Doygunluk ${tr(saturation, 2)} — yani oyuncu her şeyin dörtte birini alabilir</h3>
    <p>Kıtlık hedefi tutuyor: "her şeyim var" noktası yapısal olarak
    ulaşılamaz. Ama <strong>doygunluk tek başına yanıltıcı bir metriktir</strong> —
    maliyet seviye başına ×${B.statCostGrowth.raw} büyüdüğü için paranın
    %${pct(income, maxEverything)}'ı bütün seviyelerin %${pct(income, maxEverything)}'ını
    almaz, çok daha fazlasını alır. Son seviyeler toplamın çoğunu yer. Gerçek soru
    "kaç iz sonuna kadar gidiyor" ve o yalnızca simülasyonla ölçülür.</p>
  </div>
</section>

<section>
  <div class="shead"><span class="snum">02</span><h2>Gelir eğrisi</h2></div>
  <p class="slead">Gelir iki eksene ayrıldı: dalga bütçesi kaç gemi geldiğini,
  tehdit başına drop bir geminin ne ettiğini söyler. <code>dropGrowth</code>
  ${B.dropGrowth.raw} olduğu için drop bir sabittir — bir Swarm 1. levelde ne
  düşürürse ${LEVELS}. levelde de onu düşürür.</p>

  <div class="tscroll">
    <table>
      <thead><tr>
        <th>Bileşen</th><th>Formül</th><th class="n">Lv1</th>
        <th class="n">Lv${half}</th><th class="n">Lv${LEVELS}</th><th class="n">Kampanya</th>
      </tr></thead>
      <tbody>
        <tr><td>Level tehdit bütçesi</td>
            <td><code>${B.baseThreatBudget.raw} × ${B.budgetGrowth.raw}^(n−1) × enflasyon</code></td>
            <td class="n">${tr(at(1).budget, 1)}</td><td class="n">${tr(at(half).budget)}</td>
            <td class="n">${tr(at(LEVELS).budget)}</td><td class="n">—</td></tr>
        <tr><td>Tehdit başına drop</td><td><code>${B.baseDropPerThreat.raw}</code> sabit</td>
            <td class="n">${B.baseDropPerThreat.raw}</td><td class="n">${B.baseDropPerThreat.raw}</td>
            <td class="n">${B.baseDropPerThreat.raw}</td><td class="n">—</td></tr>
        <tr><td>Düşman geliri</td><td><code>bütçe × drop ÷ enflasyon</code></td>
            <td class="n">${tr(at(1).enemy)}</td><td class="n">${tr(at(half).enemy)}</td>
            <td class="n">${tr(at(LEVELS).enemy)}</td><td class="n">${tr(totEnemy)}</td></tr>
        <tr><td>Asteroit bütçesi</td>
            <td><code>${B.asteroidBase.raw} × ${B.asteroidGrowth.raw}^(n−1)</code></td>
            <td class="n">${tr(at(1).ast)}</td><td class="n">${tr(at(half).ast)}</td>
            <td class="n">${tr(at(LEVELS).ast)}</td><td class="n">${tr(totAst)}</td></tr>
        <tr><td>Boss primi</td>
            <td><code>${B.bossThreatValue.raw} × ${B.baseDropPerThreat.raw} × ${B.bossRewardMultiplier.raw}</code></td>
            <td class="n">—</td><td class="n">${tr(at(half).boss)}</td>
            <td class="n">${tr(at(LEVELS).boss)}</td><td class="n">${tr(totBoss)}</td></tr>
        <tr class="sep"><td><strong>Levelin toplam geliri</strong></td><td></td>
            <td class="n"><strong>${tr(at(1).lvl)}</strong></td>
            <td class="n"><strong>${tr(at(half).lvl)}</strong></td>
            <td class="n"><strong>${tr(at(LEVELS).lvl)}</strong></td>
            <td class="n"><strong>${tr(income)}</strong></td></tr>
      </tbody>
      <caption>Lv${half} ve Lv${LEVELS} boss levelidir, prim dahil.
      Lv${half - PER_CH / 2} (boss yok) ${tr(at(half - PER_CH / 2).lvl)} kaynak eder.</caption>
    </table>
  </div>

  <figure>
    <div class="chartscroll">
    <svg viewBox="0 0 ${W} ${H}" role="img"
         aria-label="Level başına ve kümülatif kaynak geliri, level 1'den ${LEVELS}'e, logaritmik ölçek">
      <g class="gl">
${yTicks.map(t => `        <line x1="${L}" y1="${t.y.toFixed(1)}" x2="${W - Rm}" y2="${t.y.toFixed(1)}"/>`).join('\n')}
      </g>
      <g class="lbl" text-anchor="end">
${yTicks.map(t => `        <text x="${L - 8}" y="${(t.y + 3.5).toFixed(1)}">${tr(t.val)}</text>`).join('\n')}
      </g>
      <g class="dash">
${chGuides.map(x => `        <line x1="${x.toFixed(1)}" y1="${T}" x2="${x.toFixed(1)}" y2="${H - Bm}"/>`).join('\n')}
      </g>
      <line class="axis" x1="${L}" y1="${H - Bm}" x2="${W - Rm}" y2="${H - Bm}"/>
      <g class="lbl" text-anchor="middle">
${xTicks.map(t => `        <text x="${t.x.toFixed(1)}" y="${H - Bm + 16}">${t.n === 1 ? 'Lv1' : t.n}</text>`).join('\n')}
      </g>
      <path class="area" d="${cumArea}"/>
      <path class="cum" d="${cumLine}"/>
      <path class="per" d="${lvlLine}"/>
      <g>
        <circle class="dot" cx="${markHalf.x.toFixed(1)}" cy="${markHalf.y.toFixed(1)}" r="3.5"/>
        <text class="ann" x="${(markHalf.x + 6).toFixed(1)}" y="${(markHalf.y - 4).toFixed(1)}">Lv${half} · ${tr(at(half).cum)} (%${pct(at(half).cum, income)})</text>
        <circle class="dot" cx="${markEnd.x.toFixed(1)}" cy="${markEnd.y.toFixed(1)}" r="3.5"/>
        <text class="ann" x="${(markEnd.x - 8).toFixed(1)}" y="${(markEnd.y - 3.4).toFixed(1)}" text-anchor="end">Lv${LEVELS} · ${tr(income)}</text>
      </g>
    </svg>
    </div>
    <div class="legend">
      <span><i style="background:var(--accent)"></i>Kümülatif kazanç</span>
      <span><i style="background:var(--warn)"></i>O levelin geliri</span>
      <span style="color:var(--ink-faint)">kesikli çizgi = her ${PER_CH * 2} level</span>
    </div>
    <figcaption>Logaritmik ölçek — düz bir çizgi sabit yüzde büyüme demektir.
    Turuncu çizgideki her ${PER_CH}. dişli boss primi. Kümülatif eğrinin sonuna
    doğru dikleşmesi bileşik faizin sonucu: <strong>gelirin
    %${lastQuarterShare}'i son ${Math.round(LEVELS / 4)} levelde geliyor</strong>,
    ilk ${half} level ise toplamın %${pct(at(half).cum, income)}'unu veriyor.</figcaption>
  </figure>
</section>

<section>
  <div class="shead"><span class="snum">03</span><h2>Tehdit enflasyonu</h2>
    <span class="tag">r19</span></div>
  <p class="slead">r19'da normal düşmanlar güçlendi, tehdit puanları yeniden
  hesaplandı ve dalgadaki ortalama gemi maliyeti arttı. Bütçe bu oranla
  <em>çarpılır</em>, drop bu oranla <em>bölünür</em> — yani gemi sayısı ve gelir
  ikisi de eskisi gibi kalır, değişen tek şey gemilerin sertliği.</p>

  <div class="tscroll">
    <table>
      <thead><tr><th>Bölüm</th>${v(B.inflation).map((_, i) => `<th class="n">${i + 1}</th>`).join('')}</tr></thead>
      <tbody>
        <tr><td>Enflasyon</td>${v(B.inflation).map(x => `<td class="n">${tr(x, 2)}</td>`).join('')}</tr>
      </tbody>
      <caption>Aradaki düşüşler gerçek: o bölümün havuzuna giren tipler bir önceki
      bölümün ortalamasını aşağı çekiyor. Boss primi enflasyondan etkilenmez.</caption>
    </table>
  </div>

  <div class="grid2">
    <div class="note">
      <h3>Düşman gücü çarpanları</h3>
      <ul style="margin-top:8px">
        <li><strong>Bölüm 1–3 tipleri</strong> (Swarm, Armored, Shield, Bariyer):
          hasar ×${B.earlyDamageMult.raw}, HP değişmez</li>
        <li><strong>Bölüm 4+ tipleri</strong>: HP ×${B.lateHpMult.raw} (kalkan
          dahil), hasar ×${B.lateDamageMult.raw}</li>
        <li><strong>Gövde izi</strong> <code>hullBonusScale</code>
          ${B.hullBonusScale.raw}</li>
        <li><strong>Zırh izi fiyatı</strong> ×${B.armorStatCostFactor.raw},
          kaplama ×${B.platingStatCostFactor.raw}</li>
      </ul>
    </div>
    <div class="note">
      <h3>Zorluk modları</h3>
      <ul style="margin-top:8px">
        <li><strong>Kolay</strong> ×${B.easyMult.raw} — düşman HP ve hasarı</li>
        <li><strong>Normal</strong> ×1 — dengenin kalibre edildiği mod</li>
        <li><strong>Zor</strong> ×${B.hardMult.raw}</li>
        <li><strong>Gelir değişmez</strong>: drop tehditten gelir, HP'den değil.
          Kolay aynı kaynağı daha az emekle verir.</li>
      </ul>
    </div>
  </div>
</section>

<section>
  <div class="shead"><span class="snum">04</span><h2>Yükseltme izleri</h2></div>
  <p class="slead">Tek eksen: stat seviyeleri 0–${MAX}. Tier zincirleri
  kaldırıldı. Güç seviye başına sabit <code>×${B.statStep.raw}</code>, maliyet
  <code>×${B.statCostGrowth.raw}</code> — maliyet faydadan kalıcı olarak hızlı
  büyür.</p>

  <div class="formula">maliyet(sv) = taban × izÇarpanı × ${B.statCostGrowth.raw}^sv &nbsp;&nbsp;·&nbsp;&nbsp;
  güç(sv) = ${B.statStep.raw}^sv &nbsp;&nbsp;·&nbsp;&nbsp; taban = komponentFiyatı × ${K.statBaseFactor.raw}</div>

  <div class="tscroll">
    <table>
      <thead><tr>
        <th>İz</th><th class="n">Taban</th><th class="n">Sv1</th><th class="n">Sv5</th>
        <th class="n">Son sv</th><th class="n">Sonuna kadar</th><th>Kampanya gelirinin</th>
      </tr></thead>
      <tbody>
${TRACKS.map(trackRow).join('\n')}
      </tbody>
      <caption>Lazerde ateş hızı izi yok (<code>UpdateLaser</code> fireRate'i hiç
      okumaz). Ana silah tabanı raylı topun değeri. Barlar en pahalı ize göre
      ölçekli; yüzdeler kampanya gelirine oranla.</caption>
    </table>
  </div>

  <div class="grid2">
    <div class="note crit">
      <h3>Gövde ve kaplama kasten ulaşılamaz</h3>
      <p>Her biri sonuna kadar <strong>${tr(hullTrack.total)}</strong> — kampanya
      gelirinin %${pct(hullTrack.total, income)}'si. İkisini birden maxlamak
      paranın %${pct(2 * hullTrack.total, income)}'ini ister, yani imkânsız.
      Bu bir hata değil, anıt: oyuncunun asla bitiremeyeceği bir iz olmalı.</p>
    </div>
    <div class="note">
      <h3>Turret izi en verimli giriş</h3>
      <p>Sonuna kadar <strong>${tr(turretTrack.total)}</strong> — kampanya geliri
      bunun ${tr(income / turretTrack.total, 1)} katı. Odaklanmış bir build 2–4 izi
      sonuna götürebilir; hangi ikisinin seçildiği ölçülmedi, çünkü simülasyon
      "en ucuz statı al" davranışı kullanıyor.</p>
    </div>
  </div>
</section>

<section>
  <div class="shead"><span class="snum">05</span><h2>Enerji bütçesi</h2></div>
  <p class="slead">Tüketim seviye başına <code>×${B.energyGrowth.raw}</code>, güç
  <code>×${B.statStep.raw}</code>. Jeneratör bilerek geriden gelir — kaç
  komponenti besleyebildiğin ona ne kadar yatırdığına bağlı. Enerji, kaynaktan
  bağımsız ikinci bir kilit.</p>

  <div class="tscroll">
    <table>
      <thead><tr><th>Stat seviyesi</th>${energyLevels.map(l => `<th class="n">Sv${l}</th>`).join('')}</tr></thead>
      <tbody>
        ${energyRow(`Güç <code>${B.statStep.raw}^sv</code>`, l => Math.pow(v(B.statStep), l), 2)}
        ${energyRow(`Tüketim <code>${B.energyGrowth.raw}^sv</code>`, l => Math.pow(v(B.energyGrowth), l), 2)}
        <tr class="sep"><td><strong>Güç ÷ tüketim</strong></td>${
          energyLevels.map(l => `<td class="n">${tr(Math.pow(v(B.statStep), l) / Math.pow(v(B.energyGrowth), l), 3)}</td>`).join('')
        }</tr>
      </tbody>
      <caption>Sv${MAX}'da aynı enerjiye
      %${tr(100 * (1 - Math.pow(v(B.statStep), MAX) / Math.pow(v(B.energyGrowth), MAX)))}
      daha az güç alınıyor. Tüketim komponentin <em>en yüksek</em> iz seviyesine
      bağlı, izlerin toplamına değil — 7 izli Hangar aksi hâlde 2 izli turretten
      çok daha fazla yerdi.</caption>
    </table>
  </div>

  <div class="note" style="margin-top:20px">
    <h3>Kapasitör ayrık: ×${B.capacitorStatStep.raw} güç, ×${B.capacitorStatCostFactor.raw} fiyat</h3>
    <p>Kapasitör bir akış değil <strong>stok</strong>. Üretim/tüketim yarışına
    hiç girmez, yalnızca ne kadar süre burst yapabildiğini belirler.
    <code>statStep</code> ${B.statStep.raw} ile ilk seviye oyundaki en zayıf
    yükseltmeydi; r15'te seviye başına tamponu <strong>ikiye katlar</strong> oldu
    ve fiyatı yarıya indi.</p>
  </div>
</section>

<section>
  <div class="shead"><span class="snum">06</span><h2>Düşman modeli</h2></div>
  <p class="slead">Çöp gemilerin statı levelle büyümez. Bir Swarm 1. levelde
  neyse ${LEVELS}. levelde de odur. Levelin zorluğu yalnızca <em>kaç tane</em> ve
  <em>hangi tipler</em> geldiğinden gelir.</p>

  <div class="grid2">
    <div class="note">
      <h3>Levelle büyüyen</h3>
      <ul style="margin-top:8px">
        <li><strong>Boss gövdesi</strong>
          <code>${C.bossHull.raw} × ${C.hpGrowth.raw}^(n−1)</code> →
          Lv${LEVELS}'de ${tr(v(C.bossHull) * Math.pow(v(C.hpGrowth), LEVELS - 1))}</li>
        <li><strong>Boss hardpoint</strong> <code>${C.bossHardpoint.raw} ×</code>
          aynı eğri → ${tr(v(C.bossHardpoint) * Math.pow(v(C.hpGrowth), LEVELS - 1))}</li>
        <li><strong>Hardpoint adedi</strong> <code>2 + bölüm/2</code> → bölüm
          ${CHAPTERS}'da ${2 + Math.floor(CHAPTERS / 2)}</li>
        <li><strong>Kaçamak manevra</strong> Lv1'de 0 → Lv${v(C.evasionFull)}'te tam</li>
        <li><strong>Manevra kabiliyeti</strong> ×${C.startMobility.raw} → ×1
          (Lv${v(C.evasionFull)})</li>
      </ul>
    </div>
    <div class="note">
      <h3>Hiç büyümeyen</h3>
      <ul style="margin-top:8px">
        <li><strong>Çöp HP ve hasar</strong> — yalnızca zorluk çarpanı</li>
        <li><strong>Zırh</strong> — artık yalnızca tipin kendi özelliği
          (Kaleci +12, Obüs +3). <code>EnemyScaling</code>'de zırh alanı
          <em>hiç yok</em>, ki kimse yeniden beslemesin.</li>
        <li><strong>Tehdit puanı</strong> — tip başına sabit, dürüst bir para
          birimi oldu</li>
      </ul>
    </div>
  </div>

  <div class="note" style="margin-top:16px">
    <h3>Kampanya iki ayrı oyuna ayrışıyor</h3>
    <p>Çöp 20–200 HP'de kalırken boss Lv${LEVELS}'de
    ${tr(v(C.bossHull) * Math.pow(v(C.hpGrowth), LEVELS - 1))}'a çıkıyor. Sonuç
    bilinçli: <strong>çöp kalabalık kontrolü ister</strong> (turret, point
    defence, alan hasarı), <strong>boss odaklı manuel ateş ister</strong>.</p>
  </div>

  <div class="formula">zırh eşiği: efektif = max(hasar − zırh, hasar × ${B.armorMinDamageRatio.raw}) &nbsp;&nbsp;·&nbsp;&nbsp;
  ışın: zırh saniyede ${B.beamBites.raw} kez ısırır</div>
  <p class="slead" style="margin-top:12px">Eşik atış <em>başına</em> hasarı
  ödüllendirir: aynı zırh güçlü tek atışı biraz, zayıf çok atışı tamamen yer.
  Işının atışı olmadığı için <code>beamArmorBitesPerSecond</code> bir referans
  sıklık kurar — tamamen bir denge kolu, fiziksel bir gerçek değil.</p>
</section>

<section>
  <div class="shead"><span class="snum">07</span><h2>Dalga yapısı</h2></div>
  <p class="slead">Kompozisyon kuvvet yasasıyla seçilir: ağırlık
  <code>tehdit^(−α)</code>. α = ${B.compositionAlpha.raw} özel bir nokta — adet
  oranı ile bütçe oranı tam ayna olur.</p>

  <div class="tscroll">
    <table>
      <thead><tr><th>Ayar</th><th class="n">Değer</th><th class="w">Ne yapar</th></tr></thead>
      <tbody>
        <tr><td><code>compositionAlpha</code></td><td class="n">${B.compositionAlpha.raw}</td>
          <td class="w">Swarm, Kaleci'den 5.2 kat kalabalık gelir; Kaleci bütçenin
          5.2 katını yer. Ortalama gemi maliyeti 9.14 → 7.38.</td></tr>
        <tr><td><code>surgeAlpha</code></td><td class="n">${B.surgeAlpha.raw}</td>
          <td class="w">Cümbüş dalgası: Swarm 729 kat sık seçilir, ortalama maliyet
          ~2.1'e düşer — aynı bütçe ~3.4 kat gemi.</td></tr>
        <tr><td><code>surgeLevelInChapter</code></td><td class="n">${B.surgeLevelInChapter.raw}</td>
          <td class="w">Her bölümün ${B.surgeLevelInChapter.raw}. leveli.
          Deterministik: oyuncu kalıbı öğrenip hazırlanabilmeli.</td></tr>
        <tr><td><code>surgeBudgetShare</code></td><td class="n">${B.surgeBudgetShare.raw}</td>
          <td class="w">Cümbüş bütçe <em>eklemez</em>, yeniden dağıtır — gelir
          eğrisi etkilenmez, yalnızca levelin şekli değişir.</td></tr>
        <tr><td><code>waveBudgetGrowth</code></td><td class="n">${B.waveBudgetGrowth.raw}</td>
          <td class="w">Her dalga bir öncekinden büyük; level kendi zirvesiyle
          biter.</td></tr>
        <tr><td><code>waveClearRatio</code></td><td class="n">${B.waveClearRatio.raw}</td>
          <td class="w">Dalganın %${tr(100 * v(B.waveClearRatio))}'ı yok edilince
          sonraki gelir. Son dalgaya uygulanmaz — level sınırında kayıt
          alınıyor.</td></tr>
        <tr><td>Açılış dalgaları</td><td class="n">${v(K.openingWaves).join(' · ')}</td>
          <td class="w">Level 1 elle yazılı; formül
          ${v(K.openingWaves).length}. dalgadan devralır.</td></tr>
        <tr><td>Dalga sayısı</td><td class="n">3 / 4</td>
          <td class="w">Lv${v(K.waveSplit)}'den sonra 4 — yoksa tek dalga sahneye
          sığmaz.</td></tr>
      </tbody>
    </table>
  </div>
</section>

<section>
  <div class="shead"><span class="snum">08</span><h2>Ölçülmesi gerekenler</h2></div>
  <p class="slead">Bu sayfadaki her şey aritmetik. Aşağıdakiler aritmetikle
  cevaplanamaz ve hiçbiri henüz ölçülmedi.</p>

  <div class="note crit">
    <h3>Simülasyon Hangar'ın 7 izini hiç görmüyor</h3>
    <p><code>SimShopper</code> satın alınabilir izleri
    <code>ComponentCatalog.StatTracksFor</code>'dan okuyor; o metot
    <code>ComponentType.Hangar</code> için <strong>null</strong> dönüyor. Oysa
    oyun 7 Hangar izi satıyor (üretim hızı, gemi HP, ateş hızı, hurda, hız,
    toplayıcı, savaşçı) ve bunların listesi <code>UpgradeUI</code>'ın içinde elle
    yazılı.</p>
    <p>Etkisi küçük değil: <strong>${tr(hangarHidden)} kaynak</strong> değerinde
    yükseltme, yani her şeyi maxlama maliyetinin
    %${pct(hangarHidden, maxEverything)}'u, sahte oyuncunun görmediği bir yerde
    duruyor. Hangar üretim hızı ve savaşçı adedi doğrudan DPS satıyor, yani
    ölçülen oyuncu gücü sistematik olarak <em>düşük</em> çıkıyor olabilir.</p>
    <p><code>ComponentCatalog</code>'un kendi doküman notu bu listeyi neden orada
    tuttuğunu açıklıyor: "iki yerde yazılsaydı biri diğerinden sapar ve simülasyon
    oyunda OLMAYAN bir izi satın alırdı." Burada sapma ters yönde oldu.</p>
  </div>

  <div class="grid2" style="margin-top:16px">
    <div class="note warn">
      <h3>Hedef eğriler — "denge" ne demek</h3>
      <ul style="margin-top:8px">
        <li>Level süresi <strong>3–4 dk</strong> — asteroit geliri buna dayanıyor</li>
        <li>Oyuncu/düşman güç oranı <strong>4–5 arası düz</strong></li>
        <li>Kaynak yanması <strong>&lt;%15</strong></li>
        <li>Bir tipin hasar payı <strong>&lt;%30</strong></li>
        <li>Tehdit tahmin hatası <strong>R² &gt; 0.8</strong></li>
      </ul>
    </div>
    <div class="note">
      <h3>Simülasyonun hiç görmediği şeyler</h3>
      <ul style="margin-top:8px">
        <li>Boost hiç kullanılmıyor</li>
        <li>Turret uzmanlaşması hiç satın alınmıyor</li>
        <li>Hangar izleri görünmüyor (yukarı bkz.)</li>
        <li>Ölüm sonrası devam yok</li>
        <li>İsabet modeli insandan ölçülmüş <strong>tek bir orana (%52)</strong>
          kalibre edildi — dokunmatik için geçerli değil</li>
      </ul>
    </div>
  </div>

  <div class="note warn" style="margin-top:16px">
    <h3>Kristal hâlâ en dar kaynak</h3>
    <p>Kalkanın iki izi tek kristal harcayan yükseltmeler ve her biri
    <strong>${tr(TRACKS.find(t => t.base === 'shield').total)}</strong> tutuyor.
    Kristal geliri yalnızca kalkanlı düşmanlardan ve %12'lik asteroit şansından
    geliyor — yani kampanya gelirinin ${tr(income)}'i tek bir havuz değil.
    Kristal arzının kalkan talebini karşılayıp karşılamadığı ölçülmedi.</p>
  </div>
</section>

<footer>
  Starfarer · Unity 6.3 LTS · ${LEVELS} level, ${CHAPTERS} bölüm, ${CHAPTERS} boss.
  Üretilmiş dosya — kaynağı <code>Tools/Balance/denge-modeli.js</code>, sayıları
  <code>BalanceConfig.cs</code>, <code>LevelCurve.cs</code>,
  <code>ComponentCatalog.cs</code> ve <code>ChapterManager.cs</code>. Kararların
  gerekçeleri <code>CLAUDE.md</code>'de, ölçüm akışı <code>denge-olc</code>
  becerisinde.
</footer>

</div>
</body>
</html>
`;

// ── Yaz ya da kontrol et ────────────────────────────────────────────────────

// Üretim tarihi her koşuda değişir; kontrol modunda onu karşılaştırma dışı
// tutmalı, yoksa dosya her gün "eskimiş" görünür.
const withoutStamp = s => s.replace(/· \d{4}-\d{2}-\d{2} itibarıyla üretildi/,
                                    '· TARIH itibarıyla üretildi');

if (CHECK) {
  if (!fs.existsSync(OUT)) {
    console.error('denge-modeli.html yok — "node denge-modeli.js" ile üret.');
    process.exit(1);
  }
  const cur = fs.readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n');
  if (withoutStamp(cur) === withoutStamp(html)) {
    console.log('denge-modeli.html güncel.');
    process.exit(0);
  }
  console.error('denge-modeli.html ESKİMİŞ — denge sabitleri değişmiş.');
  console.error('Yeniden üret: node Tools/Balance/denge-modeli.js');
  process.exit(1);
}

fs.writeFileSync(OUT, html, 'utf8');

console.log(`denge-modeli.html yazıldı (${(html.length / 1024).toFixed(0)} KB)\n`);
console.log(`  kampanya geliri     ${tr(income)}`);
console.log(`    düşman            ${tr(totEnemy)}  (%${pct(totEnemy, income, 1)})`);
console.log(`    asteroit          ${tr(totAst)}  (%${pct(totAst, income, 1)})`);
console.log(`    boss              ${tr(totBoss)}  (%${pct(totBoss, income, 1)})`);
console.log(`  her şeyi maxlama    ${tr(maxEverything)}  (${trackCount} iz)`);
console.log(`  doygunluk           ${tr(saturation, 3)}`);
console.log(`  stat tabanları      ${Object.entries(BASE).map(([k, b]) => `${k}=${b}`).join('  ')}`);
