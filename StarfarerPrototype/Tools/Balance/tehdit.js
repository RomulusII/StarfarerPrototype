// Tehdit regresyonu — tehdit puanını ölçülen davranışa oturtur.
//
//   node Tools/Balance/tehdit.js <klasör|dosya.jsonl> [daha fazlası] [--min 5]
//
// BalanceLog.cs'in başında yazılı ölçüm sorusu:
//
//     gözlenen_tehdit ≈ α · (o gemiye harcanan oyuncu-saniyesi)
//                     + β · (o geminin oyuncuya verdiği hasar)
//
// Her (tip, tier) bir nokta. x₁ = ölen gemilerin ortalama DÖVÜŞ süresi
// (ilk isabetten ölüme; analyze.js ile aynı ölçü), x₂ = doğan gemi başına
// oyuncuya verilen hasar (player_damage.gelen + component_damage.hasar,
// kaynak alanından). y = tipin tehdit puanı. Sabit terim YOK: hiç
// dayanmayan ve hiç vurmayan bir geminin tehdidi sıfırdır.
//
// En küçük kareler, ölüm sayısıyla ağırlıklı — 3 ölümlük bir nokta 300
// ölümlük kadar söz sahibi olmasın.
//
// OKUMA: R² yüksekse (≳0.8) tehdit puanları tek bir α/β ile açıklanıyor,
// yani formül tutarlı. Artık sütunu hangi tipin puanının yanlış olduğunu
// söyler: + → puan, gemiye harcanan emek ve aldığı hasara göre YÜKSEK
// (gemi pahalı); − → DÜŞÜK (gemi ucuz). Yetenek puanı (bkz. CLAUDE.md
// "Tehdit Puanı — Formül") burada kendi başına bir terim değil: kalkan
// bypass'ı ya da enerji kısması zaten x₂'ye ve x₁'e yansıyorsa artık küçük
// kalır, yansımıyorsa artık o yeteneğin ölçülmeyen payıdır.
//
// SINIRLAR: dövüş süresi oyuncunun gücüne bağlıdır — tek tip bir build ile
// koşulmuş kümeler kıyaslanmalı. Ölmeden kaybolan gemiler x₁'e girmez. Boss
// ve asteroitten gelen hasar ayrı satırda gösterilir, regresyona girmez.
// Savaşçı ve toplayıcıya gelen hasar sayılmaz (olayı yok).

const path = require("path");
const A    = require(path.join(__dirname, "analyze.js"));

const argv = process.argv.slice(2);
let min = 5;
const hedefler = [];
for (let i = 0; i < argv.length; i++) {
  if (argv[i] === "--min") min = parseInt(argv[++i], 10);
  else hedefler.push(argv[i]);
}
if (!hedefler.length) {
  console.error("Kullanım: node Tools/Balance/tehdit.js <klasör|dosya.jsonl> [...] [--min 5]");
  process.exit(2);
}

const files = hedefler.flatMap(A.jsonlFiles);
if (!files.length) { console.error("jsonl bulunamadı"); process.exit(2); }

// ── Topla ────────────────────────────────────────────────────────────────────

const anahtar = (tip, tier) => `${tip}#${tier || 1}`;
const noktalar = {};   // anahtar → { tip, tier, tehdit, dogan, olen, dovus, dovusN, hasar }
const nokta = (tip, tier) =>
  noktalar[anahtar(tip, tier)] ||
  (noktalar[anahtar(tip, tier)] = { tip, tier: tier || 1, tehdit: NaN, dogan: 0, olen: 0, dovus: 0, dovusN: 0, hasar: 0 });

const digerHasar = {};   // regresyona girmeyen kaynaklar (boss, asteroit, atıfsız)
let hasarOlayi = 0, atifli = 0;

for (const f of files) {
  for (const r of A.parseRows(f)) {
    switch (r.ev) {
      case "enemy_spawn": {
        const p = nokta(r.tip, r.tier);
        p.dogan++;
        p.tehdit = r.tehdit;
        break;
      }
      case "enemy_death": {
        const p = nokta(r.tip, r.tier);
        p.olen++;
        if (isNaN(p.tehdit)) p.tehdit = r.tehdit;
        if (r.dovus >= 0) { p.dovus += r.dovus; p.dovusN++; }
        break;
      }
      case "player_damage":
      case "component_damage": {
        hasarOlayi++;
        const miktar = r.ev === "player_damage" ? (r.gelen || 0) : (r.hasar || 0);
        if (r.kaynak === undefined) break;   // atıf öncesi log
        atifli++;
        const k = r.kaynak;
        if (k === "?" || k === "asteroit" || k.startsWith("boss")) {
          digerHasar[k] = (digerHasar[k] || 0) + miktar;
        } else {
          nokta(k, r.kaynakTier).hasar += miktar;
        }
        break;
      }
    }
  }
}

if (hasarOlayi && !atifli) {
  console.error("\x1b[31mBu loglarda hasar atfı yok (player_damage.kaynak) — " +
                "atıf eklenmeden önce alınmışlar. β ölçülemez; sim player'ı yeniden alıp koş.\x1b[0m");
  process.exit(1);
}

// ── Regresyon: y = α·x₁ + β·x₂, ağırlık w = ölüm sayısı ─────────────────────

const pts = Object.values(noktalar)
  .filter(p => p.dovusN >= min && p.dogan > 0 && isFinite(p.tehdit))
  .map(p => ({ ...p, x1: p.dovus / p.dovusN, x2: p.hasar / p.dogan, w: p.dovusN }));

const disarida = Object.values(noktalar).filter(p => !pts.some(q => q.tip === p.tip && q.tier === p.tier));

console.log(`\x1b[1mTehdit regresyonu\x1b[0m  ·  ${files.length} log  ·  ${pts.length} nokta (≥${min} ölüm)`);

if (pts.length < 3) {
  console.log("\x1b[33m  3'ten az nokta — regresyon anlamsız. Daha uzun ya da daha geç levelli koşu gerek.\x1b[0m");
  process.exit(0);
}

let s11 = 0, s12 = 0, s22 = 0, s1y = 0, s2y = 0;
for (const p of pts) {
  s11 += p.w * p.x1 * p.x1; s12 += p.w * p.x1 * p.x2; s22 += p.w * p.x2 * p.x2;
  s1y += p.w * p.x1 * p.tehdit; s2y += p.w * p.x2 * p.tehdit;
}
const det = s11 * s22 - s12 * s12;
let alfa, beta;
if (Math.abs(det) < 1e-12) {
  // x₂ hep sıfır (kimse hasar vermemiş) — yalnızca α
  alfa = s1y / s11; beta = 0;
  console.log("\x1b[33m  hasar terimi tekil (hiç atıflı hasar yok?) — yalnızca α oturtuldu\x1b[0m");
} else {
  alfa = (s1y * s22 - s2y * s12) / det;
  beta = (s2y * s11 - s1y * s12) / det;
}

const tahmin = p => alfa * p.x1 + beta * p.x2;
const wSum   = pts.reduce((a, p) => a + p.w, 0);
const yOrt   = pts.reduce((a, p) => a + p.w * p.tehdit, 0) / wSum;
const ssRes  = pts.reduce((a, p) => a + p.w * (p.tehdit - tahmin(p)) ** 2, 0);
const ssTot  = pts.reduce((a, p) => a + p.w * (p.tehdit - yOrt) ** 2, 0);
const r2     = ssTot > 0 ? 1 - ssRes / ssTot : NaN;

// Terimlerin payı: ortalama bir noktada tehdidin ne kadarı dövüşten, ne kadarı hasardan.
const pay1 = pts.reduce((a, p) => a + p.w * alfa * p.x1, 0);
const pay2 = pts.reduce((a, p) => a + p.w * beta * p.x2, 0);

console.log(`\n  α = ${alfa.toFixed(4)} tehdit / dövüş-sn     β = ${beta.toFixed(4)} tehdit / hasar`);
console.log(`  R² = ${isFinite(r2) ? r2.toFixed(3) : "—"}` +
            (isFinite(r2) ? (r2 >= 0.8 ? "  \x1b[32m(tutarlı)\x1b[0m" : "  \x1b[33m(< 0.8 — puanlar tek bir α/β'ya oturmuyor)\x1b[0m") : ""));
console.log(`  pay: dövüş %${(100 * pay1 / (pay1 + pay2)).toFixed(0)}, hasar %${(100 * pay2 / (pay1 + pay2)).toFixed(0)}`);
if (alfa < 0 || beta < 0)
  console.log("\x1b[33m  ⚠ negatif katsayı: iki terim birbirini taklit ediyor (eşdoğrusal) ya da örnek az\x1b[0m");

const pad = (s, n) => String(s).padStart(n);
console.log("\n  " + "tip".padEnd(14) + pad("tier", 5) + pad("ölüm", 6) + pad("tehdit", 8) +
            pad("dövüş sn", 10) + pad("hasar/gemi", 12) + pad("tahmin", 8) + pad("artık", 8) + pad("%", 6));
for (const p of pts.sort((a, b) => b.tehdit - a.tehdit)) {
  const t = tahmin(p), art = p.tehdit - t, yuzde = p.tehdit ? 100 * art / p.tehdit : 0;
  const renk = Math.abs(yuzde) > 40 ? "\x1b[33m" : "";
  console.log(`  ${renk}${p.tip.padEnd(14)}${pad("T" + p.tier, 5)}${pad(p.dovusN, 6)}${pad(p.tehdit.toFixed(1), 8)}` +
              `${pad(p.x1.toFixed(2), 10)}${pad(p.x2.toFixed(1), 12)}${pad(t.toFixed(1), 8)}` +
              `${pad((art >= 0 ? "+" : "") + art.toFixed(1), 8)}${pad(yuzde.toFixed(0), 6)}\x1b[0m`);
}
console.log("\n  \x1b[90martık + → puan YÜKSEK (gemi pahalı) · − → puan DÜŞÜK (gemi ucuz) · sarı: |%| > 40\x1b[0m");

if (disarida.length)
  console.log(`  dışarıda (<${min} ölüm): ` +
              disarida.map(p => `${p.tip}${p.tier > 1 ? "T" + p.tier : ""}(${p.dovusN})`).join(", "));

const dk = Object.entries(digerHasar);
if (dk.length)
  console.log("  regresyon dışı hasar: " + dk.map(([k, v]) => `${k} ${v.toFixed(0)}`).join(" · "));
