// Duyarlılık taraması — bir ya da birkaç denge parametresini sırayla
// oynatır, her değer için run.js ile bir koşu kümesi alır ve metrikleri
// TEK tabloda yan yana basar.
//
//   node Tools/Sim/tara.js --param statStep --oran 0.8,1,1.2
//   node Tools/Sim/tara.js --param statStep --degerler 1.15,1.25,1.35 --kosu 6
//   node Tools/Sim/tara.js --param statStep,budgetGrowth --oran 0.9,1.1 --level 1-20
//
// Tanımadığı her argüman run.js'e aynen geçer (--level, --profil, --kosu,
// --boost, --uzman, --set …). Ezme asset'e yazılmaz (bkz. README).
//
// TEK SEFERDE BİR PARAMETRE (one-at-a-time). Birden çok parametre verilirse
// taban (oran 1) BİR kez koşulur ve her parametre ondan ayrı ayrı sapar —
// iki kadranı aynı anda oynatmak hangisinin işe yaradığını okumayı imkânsız
// kılardı (denge r1'in kuralı). Etkileşim bu aracın sorusu değil.
//
// ESNEKLİK sütunu: metrikteki % değişim ÷ parametredeki % değişim, tabana
// göre. 1'e yakın = metrik parametreyle orantılı, 0 = duyarsız. İşaret
// (↑↓≈) analyze.js --karsilastir ile AYNI kapıdır: fark iki standart hatayı
// aşmıyorsa ≈ — yani "duyarsız" demek, ölçülen aralıkta oynamadı demektir.
//
// Çıktı: konsol tablosu + Tools/Balance/logs/sim/<damga>-tara-<param>/ozet.csv

const fs    = require("fs");
const path  = require("path");
const { spawnSync } = require("child_process");

const ROOT    = path.resolve(__dirname, "..", "..");
const SIMLOGS = path.join(ROOT, "Tools", "Balance", "logs", "sim");
const RUN     = path.join(__dirname, "run.js");
const A       = require(path.join(ROOT, "Tools", "Balance", "analyze.js"));

// ── Argümanlar ───────────────────────────────────────────────────────────────

function parseArgs(argv) {
  const a = { params: [], degerler: null, oran: null, gecir: [], kosu: 4 };
  for (let i = 2; i < argv.length; i++) {
    const k = argv[i], v = () => argv[++i];
    switch (k) {
      case "--param":    a.params   = v().split(",").map(s => s.trim()).filter(Boolean); break;
      case "--degerler": a.degerler = v().split(",").map(Number); break;
      case "--oran":     a.oran     = v().split(",").map(Number); break;
      case "--kosu":     a.kosu     = parseInt(v(), 10); break;
      case "--etiket":
        console.error("--etiket tara.js'te verilmez: her küme kendi etiketini alır");
        process.exit(2);
      default:
        // run.js'in argümanı — değeriyle birlikte geçir.
        a.gecir.push(k);
        if (i + 1 < argv.length && !argv[i + 1].startsWith("--")) a.gecir.push(v());
    }
  }
  if (!a.params.length || (!a.degerler && !a.oran)) {
    console.error("Kullanım: node Tools/Sim/tara.js --param <ad[,ad]> (--oran 0.8,1,1.2 | --degerler x,y,z) [run.js argümanları]");
    process.exit(2);
  }
  if (a.degerler && a.params.length > 1) {
    console.error("--degerler tek parametreyle kullanılır; birden çok parametre için --oran ver");
    process.exit(2);
  }
  if (a.degerler && a.degerler.some(x => !isFinite(x))) { console.error("--degerler sayı değil"); process.exit(2); }
  if (a.oran && a.oran.some(x => !isFinite(x) || x <= 0)) { console.error("--oran pozitif sayı olmalı"); process.exit(2); }
  if (a.kosu < 4)
    console.log("\x1b[33m⚠ küme başına 4'ten az koşu: yayılım ölçülemez, tablo çoğunlukla '?' basar\x1b[0m");
  return a;
}

const args = parseArgs(process.argv);

// ── Taban değerler — C# kaynağından, run.js'in ezdiği yerlerden ─────────────
//
// --oran tabanın KATIDIR; taban elle yazılsaydı kod değişince tarama sessizce
// yanlış noktanın etrafında dönerdi. denge-modeli.js ile aynı çıkarım.

const SOURCES = [
  path.join(ROOT, "Assets", "Scripts", "Balance", "BalanceConfig.cs"),
  path.join(ROOT, "Assets", "Scripts", "Balance", "LevelCurve.cs"),
];

function baseValue(name) {
  const re = new RegExp(`public\\s+(?:float|int)\\s+${name}\\s*=\\s*(-?[\\d.]+)f?\\s*;`);
  for (const f of SOURCES) {
    const m = fs.readFileSync(f, "utf8").match(re);
    if (m) return parseFloat(m[1]);
  }
  return null;
}

const bases = {};
for (const p of args.params) {
  const b = baseValue(p);
  if (b === null) {
    console.error(`taban bulunamadı: ${p} (BalanceConfig / LevelCurve'de 'public float ${p} = …' yok)`);
    process.exit(2);
  }
  bases[p] = b;
}

// ── Plan ─────────────────────────────────────────────────────────────────────

const fmt = x => String(+x.toFixed(6));

// Her küme: { param, deger, oran, etiket }. Taban (oran 1) yalnızca bir kez.
const plan = [];
const stamp = (() => {
  const d = new Date(), p = n => String(n).padStart(2, "0");
  return `${d.getFullYear()}${p(d.getMonth() + 1)}${p(d.getDate())}-${p(d.getHours())}${p(d.getMinutes())}${p(d.getSeconds())}`;
})();
const tag = `tara${stamp.slice(9)}`;   // aynı taramanın kümeleri birbirini bulsun

plan.push({ param: null, deger: null, oran: 1, etiket: `${tag}-taban` });
for (const p of args.params) {
  const list = args.degerler
    ? args.degerler.map(d => ({ deger: d, oran: d / bases[p] }))
    : args.oran.map(r => ({ deger: bases[p] * r, oran: r }));
  for (const { deger, oran } of list) {
    if (Math.abs(oran - 1) < 1e-9) continue;   // taban zaten var
    plan.push({ param: p, deger, oran, etiket: `${tag}-${p}-${fmt(deger)}` });
  }
}

console.log(`\x1b[1mTarama\x1b[0m ${args.params.join(", ")}  ·  ${plan.length} küme × ${args.kosu} koşu` +
            (args.gecir.length ? `  ·  run.js: ${args.gecir.join(" ")}` : ""));
for (const p of args.params) console.log(`  taban ${p} = ${bases[p]}`);

// ── Koş ──────────────────────────────────────────────────────────────────────

function findDir(etiket) {
  const hits = fs.readdirSync(SIMLOGS).filter(d => d.endsWith("-" + etiket));
  if (!hits.length) return null;
  hits.sort();
  return path.join(SIMLOGS, hits[hits.length - 1]);
}

for (const k of plan) {
  const runArgs = [RUN, "--kosu", String(args.kosu), "--etiket", k.etiket, ...args.gecir];
  if (k.param) runArgs.push("--set", `${k.param}=${fmt(k.deger)}`);
  console.log(`\n\x1b[1m▶ ${k.param ? `${k.param} = ${fmt(k.deger)} (×${fmt(k.oran)})` : "taban"}\x1b[0m`);
  const r = spawnSync(process.execPath, runArgs, { stdio: "inherit", cwd: ROOT });
  if (r.status !== 0) {
    console.error(`run.js başarısız (çıkış ${r.status}) — tarama durdu`);
    process.exit(1);
  }
  k.dir = findDir(k.etiket);
  if (!k.dir) { console.error(`çıktı klasörü bulunamadı: ${k.etiket}`); process.exit(1); }
  k.kosular = A.jsonlFiles(k.dir).map(A.kosuMetrikleri);
}

// ── Tablo ────────────────────────────────────────────────────────────────────

const taban = plan[0];
const say   = (v, d) => (typeof v === "number" && isFinite(v)) ? v.toFixed(d) : "—";

function karsi(a, b) {
  if (a.n < 2 || b.n < 2 || !isFinite(a.ort) || !isFinite(b.ort)) return "?";
  const se = Math.sqrt(a.sd * a.sd / a.n + b.sd * b.sd / b.n);
  const f  = b.ort - a.ort;
  return Math.abs(f) > 2 * se ? (f > 0 ? "↑" : "↓") : "≈";
}

const csv = [["param", "deger", "oran", "metrik", "ort", "sd", "n", "esneklik", "isaret"].join(",")];

for (const p of args.params) {
  const rows = [taban, ...plan.filter(k => k.param === p)].sort((x, y) => x.oran - y.oran);
  console.log(`\n\x1b[1m── ${p} ${"─".repeat(Math.max(0, 58 - p.length))}\x1b[0m`);
  console.log("  " + "metrik".padEnd(26) +
              rows.map(r => (r === taban ? `${fmt(bases[p])}*` : fmt(r.deger)).padStart(16)).join("") +
              "   esneklik");

  for (const M of A.KARSI_METRIK) {
    const ozs = rows.map(r => A.ozet(r.kosular.map(k => k.m[M.k])));
    if (ozs.every(o => !o.n)) continue;
    const t = ozs[rows.indexOf(taban)];

    const cells = ozs.map((o, i) => {
      const s = `${say(o.ort, M.d)}±${say(o.sd, M.d)}`;
      return (rows[i] === taban ? s : `${s} ${karsi(t, o)}`).padStart(16);
    });

    // Esneklik: tabandan en uzak iki uç arasındaki eğim (log değil, yüzde).
    const es = [];
    rows.forEach((r, i) => {
      if (r === taban || !isFinite(ozs[i].ort) || !isFinite(t.ort) || !t.ort) return;
      es.push(((ozs[i].ort - t.ort) / Math.abs(t.ort)) / (r.oran - 1));
    });
    const esOrt = es.length ? es.reduce((a, b) => a + b, 0) / es.length : NaN;

    console.log("  " + M.ad.padEnd(26) + cells.join("") + `   ${isFinite(esOrt) ? esOrt.toFixed(2).padStart(6) : "     —"}`);

    rows.forEach((r, i) => csv.push([
      p, fmt(r === taban ? bases[p] : r.deger), fmt(r.oran), M.k,
      say(ozs[i].ort, 4), say(ozs[i].sd, 4), ozs[i].n,
      r === taban ? "" : say(((ozs[i].ort - t.ort) / Math.abs(t.ort)) / (r.oran - 1), 4),
      r === taban ? "" : karsi(t, ozs[i]),
    ].join(",")));
  }
}

console.log("\n  \x1b[90m* taban · ↑↓ fark tabana göre yayılımın dışında · ≈ gürültünün içinde · " +
            "esneklik = %Δmetrik ÷ %Δparametre\x1b[0m");

// Kesilen koşular ortalamayı aşağı çeker — analyze.js ile aynı uyarı.
for (const k of plan) {
  const n = k.kosular.filter(x => x.sebep === "sure" || x.sebep === "duvar").length;
  if (n) console.log(`\x1b[33m  ⚠ ${k.etiket}: ${n} koşu sınıra takılıp kesildi\x1b[0m`);
}

const ozetDir = path.join(SIMLOGS, `${stamp}-tara-${args.params.join("+")}`);
fs.mkdirSync(ozetDir, { recursive: true });
fs.writeFileSync(path.join(ozetDir, "ozet.csv"), csv.join("\n") + "\n");
fs.writeFileSync(path.join(ozetDir, "kumeler.json"),
  JSON.stringify(plan.map(k => ({ param: k.param, deger: k.deger, oran: k.oran, klasor: k.dir })), null, 2));
console.log(`\n  özet: ${path.relative(ROOT, ozetDir)}`);
