// Kullanım: node Tools/SfxGen/gen.js [ad...]
// Çıktı: Assets/Resources/Sfx/<ad>_<n>.wav (16 bit, mono, 32 kHz)
//
// Bütün sesler bu klasördeki tariflerden üretilir; lisans bizim (üçüncü taraf
// yok). Aynı tarif aynı tohumla hep aynı dosyayı verir, yani dosya ancak tarif
// değişince değişir. Dışarıdan alınan bir ses bir dosyanın YERİNE konabilir:
// oyun klibi adıyla yükler. O durumda Tools/SfxGen/LICENSES.md'ye yazılır
// ve aşağıdaki "keep" listesine eklenir ki üreteç üzerine yazmasın.
//
// Import ayarlarını (mono, sıkıştırma, platform) Unity tarafı verir:
// Assets/Editor/SfxImport.cs.

const fs   = require("fs");
const path = require("path");
const S    = require("./synth");
const { sounds } = require("./sounds");

const outDir = path.join(__dirname, "..", "..", "Assets", "Resources", "Sfx");
fs.mkdirSync(outDir, { recursive: true });

const TargetRms = 0.22;

// Elle değiştirilmiş (dış kaynaklı) dosyalar — üreteç bunlara dokunmaz.
const keep = new Set([]);

function encodeWav(samples) {
  const n = samples.length, buf = Buffer.alloc(44 + n * 2);
  buf.write("RIFF", 0); buf.writeUInt32LE(36 + n * 2, 4); buf.write("WAVE", 8);
  buf.write("fmt ", 12); buf.writeUInt32LE(16, 16); buf.writeUInt16LE(1, 20);
  buf.writeUInt16LE(1, 22); buf.writeUInt32LE(S.SR, 24); buf.writeUInt32LE(S.SR * 2, 28);
  buf.writeUInt16LE(2, 32); buf.writeUInt16LE(16, 34);
  buf.write("data", 36); buf.writeUInt32LE(n * 2, 40);
  for (let i = 0; i < n; i++) {
    const v = Math.max(-1, Math.min(1, samples[i]));
    buf.writeInt16LE(Math.round(v * 32767), 44 + i * 2);
  }
  return buf;
}

function stats(a) {
  let peak = 0, sum = 0, bad = 0;
  for (const v of a) { if (!Number.isFinite(v)) bad++; peak = Math.max(peak, Math.abs(v)); sum += v * v; }
  return { peak, rms: Math.sqrt(sum / a.length), bad };
}

const only = new Set(process.argv.slice(2));
let files = 0, bytes = 0, problems = 0;

for (const [name, def] of Object.entries(sounds)) {
  if (only.size && !only.has(name)) continue;

  // Varyant sayısı düştüyse eski fazlalıklar silinir — oyun varyantları
  // dosya var oldukça yükler, artık bir dosya eski bir sesi geri getirirdi.
  for (let v = def.variants; v < 16; v++) {
    const stale = path.join(outDir, `${name}_${v}.wav`);
    if (fs.existsSync(stale) && !keep.has(`${name}_${v}`)) {
      fs.unlinkSync(stale);
      if (fs.existsSync(stale + ".meta")) fs.unlinkSync(stale + ".meta");
    }
  }

  const line = [];
  for (let v = 0; v < def.variants; v++) {
    const file = `${name}_${v}`;
    if (keep.has(file)) { line.push(`${v}:dış`); continue; }

    const r = S.rng(S.hash(name) + v * 7919);
    let a = def.gen(r);
    if (!def.loop) S.fade(a, 0.001, 0.012);   // döngü dikişsiz; kenarına dokunulmaz
    S.normalize(a, 0.89);
    // Algılanan ses düzeyi tepe değerinden değil ortalamadan (RMS) gelir: tepeye
    // göre eşitlenmiş bir bip, bir patlamadan yüksek duyulur. Ortalaması
    // TargetRms'i aşan ses kısılır; düzeyin geri kalanı oyunda (SfxTable)
    // olayın ÖNEMİNE göre verilir, dosyanın gürlüğüne göre değil.
    const st0 = stats(a);
    if (st0.rms > TargetRms) S.gain(a, TargetRms / st0.rms);

    const st = stats(a);
    if (st.bad || st.rms < 0.01) { problems++; console.log(`  !! ${file}: bozuk=${st.bad} rms=${st.rms.toFixed(4)}`); }

    const wav = encodeWav(a);
    fs.writeFileSync(path.join(outDir, file + ".wav"), wav);
    files++; bytes += wav.length;
    line.push(`${v}:${(a.length / S.SR).toFixed(2)}s rms ${(st.rms * 100).toFixed(0)}%`);
  }
  console.log(`${name.padEnd(24)} ${line.join("  ")}`);
}

console.log(`\n${files} dosya, ${(bytes / 1024).toFixed(0)} KB${problems ? `, ${problems} SORUNLU` : ""}`);
process.exitCode = problems ? 1 : 0;
