// Ses sentezinin yapı taşları. Hepsi Float32Array üzerinde çalışır, örnek
// hızı SR. Dış bağımlılık yok (SkinGen ile aynı ilke).
//
// Tasarım: her ses birkaç KATMANIN toplamıdır (ton, gürültü, çatırtı, modal
// çınlama); her katman kendi zarfını ve filtresini taşır. Varyantlar aynı
// tarifin farklı tohumla çalıştırılmasıdır: perde, süre ve filtre ±%10–20
// oynar, böylece aynı ses üst üste çaldığında makineli tüfek etkisi olmaz.

const SR = 32000;

/** mulberry32 — tohumlu, deterministik. Aynı tohum = aynı dosya. */
function rng(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** Dizgeden tohum (FNV-1a). */
function hash(s) {
  let h = 2166136261;
  for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); }
  return h >>> 0;
}

const N = sec => Math.max(1, Math.round(sec * SR));

/** Sabit ya da zamana bağlı değer: sayı ya da t => sayı. */
const val = (v, t) => (typeof v === "function" ? v(t) : v);

/** f0'dan f1'e dur saniyede kayan frekans (üstel ya da doğrusal). */
function sweep(f0, f1, dur, curve = "exp") {
  return t => {
    const k = Math.min(1, t / dur);
    return curve === "exp" ? f0 * Math.pow(f1 / f0, k) : f0 + (f1 - f0) * k;
  };
}

/**
 * Osilatör. wave: sine | square | saw | tri. freq: Hz ya da t => Hz.
 * duty yalnızca square için. vib: { rate, depth } — depth oran (0.05 = %5).
 */
function osc(len, wave, freq, opts = {}) {
  const out = new Float32Array(len);
  let ph = opts.phase || 0;
  const duty = opts.duty ?? 0.5;
  const vib = opts.vib;
  for (let i = 0; i < len; i++) {
    const t = i / SR;
    let f = val(freq, t);
    if (vib) f *= 1 + Math.sin(2 * Math.PI * vib.rate * t) * vib.depth;
    ph += f / SR;
    ph -= Math.floor(ph);
    let v;
    switch (wave) {
      case "square": v = ph < duty ? 1 : -1; break;
      case "saw":    v = 2 * ph - 1; break;
      case "tri":    v = 1 - 4 * Math.abs(ph - 0.5); break;
      default:       v = Math.sin(2 * Math.PI * ph);
    }
    out[i] = v;
  }
  return out;
}

/** Gürültü. white | pink | brown. */
function noise(len, r, color = "white") {
  const out = new Float32Array(len);
  let b0 = 0, b1 = 0, b2 = 0, br = 0;
  for (let i = 0; i < len; i++) {
    const w = r() * 2 - 1;
    if (color === "pink") {
      b0 = 0.99765 * b0 + w * 0.099046;
      b1 = 0.96300 * b1 + w * 0.2965164;
      b2 = 0.57000 * b2 + w * 1.0526913;
      out[i] = (b0 + b1 + b2 + w * 0.1848) * 0.25;
    } else if (color === "brown") {
      br = (br + w * 0.04) * 0.995;
      out[i] = br * 3.5;
    } else out[i] = w;
  }
  return out;
}

/**
 * Seyrek dürtüler — çatırtı, taş kırılması, kıvılcım. rate: saniyede ortalama
 * dürtü (sayı ya da t => sayı). Her dürtü birkaç örneklik sönen bir tık.
 */
function crackle(len, r, rate, opts = {}) {
  const out = new Float32Array(len);
  const tail = opts.tail ?? 24;
  for (let i = 0; i < len; i++) {
    const t = i / SR;
    if (r() < val(rate, t) / SR) {
      const amp = (0.4 + r() * 0.6) * (r() < 0.5 ? -1 : 1);
      for (let k = 0; k < tail && i + k < len; k++)
        out[i + k] += amp * Math.exp(-k / (tail * 0.25)) * (k % 2 ? -0.6 : 1);
    }
  }
  return out;
}

/**
 * Modal çınlama: metal bir yüzeyin rezonansları. Uyumsuz frekanslar
 * (tam katlar değil) metal hissini verir.
 */
function modal(len, freqs, decays, gains) {
  const out = new Float32Array(len);
  freqs.forEach((f, j) => {
    const d = decays[j] ?? decays[0];
    const g = gains ? gains[j] : 1 / freqs.length;
    for (let i = 0; i < len; i++) {
      const t = i / SR;
      out[i] += Math.sin(2 * Math.PI * f * t) * Math.exp(-t / d) * g;
    }
  });
  return out;
}

/**
 * Zarf: att saniyede yükselir, hold kadar tutar, dec saniyede sıfıra iner.
 * curve > 1 sönümü öne yığar (vurmalı), < 1 yuvarlak tutar.
 */
function env(a, { att = 0.002, hold = 0, dec = 0.1, curve = 2 } = {}) {
  for (let i = 0; i < a.length; i++) {
    const t = i / SR;
    let e;
    if (t < att) e = t / att;
    else if (t < att + hold) e = 1;
    else e = Math.pow(Math.max(0, 1 - (t - att - hold) / dec), curve);
    a[i] *= e;
  }
  return a;
}

/** Tremolo: genlik salınımı. */
function trem(a, rate, depth) {
  for (let i = 0; i < a.length; i++)
    a[i] *= 1 - depth * 0.5 * (1 + Math.sin(2 * Math.PI * val(rate, i / SR) * i / SR));
  return a;
}

/**
 * RBJ biquad. type: lp | hp | bp. freq sabit ya da t => Hz; katsayılar 16
 * örnekte bir yenilenir (süpürmeler için yeterince pürüzsüz).
 */
function filter(a, type, freq, q = 0.707) {
  let x1 = 0, x2 = 0, y1 = 0, y2 = 0;
  let b0 = 0, b1 = 0, b2 = 0, a1 = 0, a2 = 0;
  for (let i = 0; i < a.length; i++) {
    if ((i & 15) === 0) {
      const f = Math.min(SR * 0.45, Math.max(20, val(freq, i / SR)));
      const w = 2 * Math.PI * f / SR, cw = Math.cos(w), al = Math.sin(w) / (2 * q);
      const a0 = 1 + al;
      if (type === "lp")      { b0 = (1 - cw) / 2; b1 = 1 - cw; b2 = (1 - cw) / 2; }
      else if (type === "hp") { b0 = (1 + cw) / 2; b1 = -(1 + cw); b2 = (1 + cw) / 2; }
      else                    { b0 = al; b1 = 0; b2 = -al; }
      b0 /= a0; b1 /= a0; b2 /= a0; a1 = -2 * cw / a0; a2 = (1 - al) / a0;
    }
    const x = a[i];
    const y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
    x2 = x1; x1 = x; y2 = y1; y1 = y;
    a[i] = y;
  }
  return a;
}

const lp = (a, f, q) => filter(a, "lp", f, q);
const hp = (a, f, q) => filter(a, "hp", f, q);
const bp = (a, f, q) => filter(a, "bp", f, q ?? 1.5);

/** Yumuşak doyum — sese gövde ve "kirlilik" katar. */
function drive(a, k) {
  const n = Math.tanh(k);
  for (let i = 0; i < a.length; i++) a[i] = Math.tanh(a[i] * k) / n;
  return a;
}

/** Bit/örnek indirgeme — retro dokusu. */
function crush(a, bits, hold = 1) {
  const s = Math.pow(2, bits - 1);
  let last = 0;
  for (let i = 0; i < a.length; i++) {
    if (i % hold === 0) last = Math.round(a[i] * s) / s;
    a[i] = last;
  }
  return a;
}

const gain = (a, g) => { for (let i = 0; i < a.length; i++) a[i] *= g; return a; };

/** Katmanları topla: mix(len, [dizi, kazanç, gecikmeSn], ...). */
function mix(len, ...layers) {
  const out = new Float32Array(len);
  for (const [arr, g = 1, off = 0] of layers) {
    const o = Math.round(off * SR);
    for (let i = 0; i < arr.length && i + o < len; i++) out[i + o] += arr[i] * g;
  }
  return out;
}

/** Halka modülasyonu — elektrikli, metalik doku. */
function ring(a, freq) {
  for (let i = 0; i < a.length; i++) a[i] *= Math.sin(2 * Math.PI * freq * i / SR);
  return a;
}

/** Basit yankı — büyük patlamalarda mekân hissi. */
function echo(a, time, fb, wet) {
  const d = Math.round(time * SR);
  const out = Float32Array.from(a);
  for (let i = d; i < out.length; i++) out[i] += out[i - d] * fb;
  for (let i = 0; i < out.length; i++) out[i] = a[i] * (1 - wet) + out[i] * wet;
  return out;
}

/** Başta ve sonda kısa rampa — tık sesi kalmasın. */
function fade(a, inSec = 0.002, outSec = 0.01) {
  const ni = N(inSec), no = N(outSec);
  for (let i = 0; i < ni && i < a.length; i++) a[i] *= i / ni;
  for (let i = 0; i < no && i < a.length; i++) a[a.length - 1 - i] *= i / no;
  return a;
}

/** Tepe değeri peak'e çeker. Ses düzeyi dengesi oyunda (SfxTable) yapılır. */
function normalize(a, peak = 0.89) {
  let m = 0;
  for (let i = 0; i < a.length; i++) m = Math.max(m, Math.abs(a[i]));
  if (m > 1e-6) gain(a, peak / m);
  return a;
}

/**
 * Dikişsiz döngü: len + xf kadar üretir, kuyruğu başa çapraz geçişle bindirir.
 * Filtre durumu ve faz döngü noktasında kopmaz.
 */
function makeLoop(gen, lenSec, xfSec = 0.08) {
  const len = N(lenSec), xf = N(xfSec);
  const src = gen(len + xf);
  const out = src.slice(0, len);
  for (let i = 0; i < xf; i++) {
    const k = i / xf;
    out[i] = src[i] * k + src[len + i] * (1 - k);
  }
  return out;
}

module.exports = {
  SR, N, rng, hash, sweep, osc, noise, crackle, modal, env, trem, filter,
  lp, hp, bp, drive, crush, gain, mix, ring, echo, fade, normalize, makeLoop,
};
