# Headless denge simülasyonu

Oyunu görüntüsüz, gerçek zamandan **~40 kat hızlı** koşturur ve her koşudan
`BalanceLog` formatında bir JSONL üretir. Amaç denge parametrelerini elle
deneyerek değil ölçerek ayarlamak.

**Simülasyon ayrı bir model değil, oyunun kendisidir.** Sahte oyuncu gerçek
girdi yolundan nişan alıp ateş eder, gerçek mağazadan alışveriş yapar, gerçek
dalgalarla dövüşür. Ayrı bir model kurulsaydı ölçtüğümüz şey oyunun dengesi
değil modelin dengesi olurdu — bugüne kadarki bütün sayılar zaten öyle bir
kâğıt modelinden geliyor.

---

## Kurulum

Gereken tek şey Unity ve Node. Koşucu bir Windows player'ıdır; **bir kez** alınır:

```bash
"C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe" -batchmode -projectPath . -executeMethod SimBuild.Player
```

Çıktı: `Builds/Sim/Starfarer-sim.exe` (gitignore kapsamında).

Denge sayısını değiştirmek için **yeniden derlemek gerekmez** — parametreler
komut satırından ezilir (`--set`). Yalnızca C# değiştiğinde yeniden alınır.

---

## Koşu

```bash
node Tools/Sim/run.js --kosu 8 --profil ucuz --level 1-10
```

| Argüman | Anlamı | Varsayılan |
|---|---|---|
| `--kosu N` | kaç koşu (tohum `--tohum`'dan başlayarak artar) | 4 |
| `--is N` | aynı anda kaç süreç | çekirdek − 1 |
| `--profil ucuz\|odak` | sahte oyuncunun satın alma politikası | ucuz |
| `--level 1-10` | oynanacak level aralığı | 1-10 |
| `--zorluk kolay\|normal\|zor` | zorluk | normal |
| `--nisan D` | nişan hatasının sabit bileşeni (derece) | 3.0 |
| `--nisan-hiz D` | hedef hızına bağlı bileşen (derece / birim/sn) | 1.2 |
| `--boost kural\|yok` | sahte oyuncu boost kullanır mı (bkz. `SimBooster`) | kural |
| `--uzman A,B\|yok` | turret uzmanlaşma planı (`TurretSpecType` adları) | ucuz: `PointDefence,Flak` · odak: `Gatling,PointDefence` |
| `--set ad=değer` | `BalanceConfig` / `LevelCurve` alanını ez (tekrarlanabilir) | — |
| `--sure S` | oyun saniyesi sınırı | 5400 |
| `--duvar S` | duvar saati sınırı (koşu başına) | 900 |
| `--etiket ad` | çıktı klasörünün adı | profil-level |

Çıktı: `Tools/Balance/logs/sim/<tarih>-<etiket>/s<tohum>.jsonl`
(+ her sürecin kendi `s<tohum>.unity.log`'u).

Ayrıntılı metrikler için insan oturumlarıyla **aynı** analiz kullanılır:

```bash
node Tools/Balance/analyze.js Tools/Balance/logs/sim/<klasor>/s1.jsonl
```

### Duyarlılık analizi

```bash
node Tools/Sim/run.js --kosu 6 --etiket taban
node Tools/Sim/run.js --kosu 6 --set statStep=1.0 --etiket statStep-dusuk
node Tools/Sim/run.js --kosu 6 --set statStep=1.5 --etiket statStep-yuksek
```

Ezme asıl asset'e **yazılmaz**; `BalanceConfig.UseRuntimeCopy()` ile bellekteki
kopyada çalışılır. Bilinmeyen bir alan adı koşuyu hatayla durdurur — sessizce
yok sayılsaydı bütün bir tarama, hiç uygulanmamış bir parametre yüzünden
"duyarsız" damgası yerdi.

Kümeler tek tek değil **yan yana** okunur:

```bash
node Tools/Balance/analyze.js --karsilastir \
     Tools/Balance/logs/sim/<tarih>-taban \
     Tools/Balance/logs/sim/<tarih>-statStep-yuksek
```

Her metrik koşu başına hesaplanır ve `ortalama ±sapma` olarak basılır; fark
ancak koşular arası yayılımın dışına çıkarsa `↑`/`↓` ile işaretlenir, içinde
kalırsa `≈`. Sebebi şu: **gürültü bandı olmayan bir fark, fark değildir** —
aynı parametreyle koşulan iki koşu arasında bile tohumdan gelen fark çıkar.
Kapı kaba (n = 4–8), bir p-değeri değil; cevapladığı soru "bu farkı konuşmaya
değer mi" sorusudur.

İki tarafın **tohum kümesi aynı olmalı** (`--tohum` varsayılanı bunu zaten
sağlar). Farklıysa araç uyarır: o durumda farkın parametreden mi tohumdan mı
geldiği ayrılamaz. Sınıra takılıp kesilen koşular (`sebep=sure/duvar`) da
uyarı basar — ortalamaları aşağı çekerler.

Ölçülmüş örnek (nişan hatası 0° → 3°, 4'er koşu):

| metrik | taban | varyant | |
|---|---|---|---|
| isabet, ana silah % | 58.8 ±2.2 | 37.5 ±4.1 | ↓ |
| ort. dövüş süresi | 1.50 ±0.10 sn | 3.08 ±0.36 sn | ↑ |
| level süresi | 0.72 ±0.02 dk | 0.91 ±0.06 dk | ↑ |
| toplanan metal | 73 ±5 | 74 ±10 | ≈ |

Son satır kipin ne işe yaradığını gösteriyor: gelir iki koşuda +1 farkla
çıkıyor ve bu fark yayılımın içinde — tek koşu kıyaslansaydı o +1 bir etki
sanılabilirdi.

Toplam bir metrik "hangi TİP zorlaştı" sorusunu yutar, o yüzden ayrıca bir
**tip kırılımı** basılır (ölüm/koşu · ort. dövüş · ort. yenen hasar).

#### Tarama — `tara.js`

Taban + varyantları elle koşup tek tek karşılaştırmak yerine:

```bash
node Tools/Sim/tara.js --param statStep --oran 0.8,1.2 --level 1-10
node Tools/Sim/tara.js --param statStep --degerler 1.15,1.25,1.35 --kosu 6
node Tools/Sim/tara.js --param statStep,budgetGrowth --oran 0.9,1.1
```

- Taban değeri C# kaynağından okunur (`BalanceConfig.cs`, `LevelCurve.cs`) —
  `--oran` onun katıdır. Elle yazılsaydı kod değişince tarama sessizce yanlış
  noktanın etrafında dönerdi.
- **Tek seferde bir parametre.** Birden çok parametre verilirse taban BİR kez
  koşulur, her parametre ondan ayrı ayrı sapar. Etkileşim bu aracın sorusu değil.
- Tanımadığı argümanlar `run.js`'e geçer (`--level`, `--profil`, `--boost` …).
  Küme başına varsayılan 4 koşu.
- Çıktı tek tablo: her değer için `ortalama±sapma`, tabana göre `↑↓≈`
  (`--karsilastir` ile aynı kapı) ve **esneklik** = %Δmetrik ÷ %Δparametre.
  `ozet.csv` ve küme klasörleri `logs/sim/<damga>-tara-<param>/` altına yazılır.

### Tehdit regresyonu

```bash
node Tools/Balance/tehdit.js Tools/Balance/logs/sim/<klasor> [--min 5]
```

Her (tip, tier) bir nokta: ölen gemilerin ortalama dövüş süresi ve doğan gemi
başına oyuncuya verdiği hasar (`player_damage.gelen` + `component_damage.hasar`,
`kaynak` alanından). `tehdit ≈ α·dövüş + β·hasar` sabit terimsiz, ölüm sayısıyla
ağırlıklı oturtulur. R² ≳ 0.8 puanların tek bir α/β ile açıklandığını söyler;
artık sütunu hangi tipin puanının sapık olduğunu (+ pahalı, − ucuz). Klasör
verilirse bütün koşular birleştirilir. Hasar atfından önceki loglar reddedilir.

---

## Sahte oyuncu

| Parça | Dosya | Ne yapar |
|---|---|---|
| Nişan / ateş | `Assets/Scripts/Sim/SimPilot.cs` | hedef seçer, öngörülü nişan alır, gürültü bindirir |
| Boost | `Assets/Scripts/Sim/SimBooster.cs` | kalkan < %35 → kalkan boost'u; kalkan ≥ %95 ve kalabalık → silah boost'u (histerezisli, lazerde silah boost'u yok) |
| Alışveriş | `Assets/Scripts/Sim/SimShopper.cs` | iki profil + çıkmaz kaçınma (depo, jeneratör) + uzmanlaşma planı |
| Koşu yönetimi | `Assets/Scripts/Sim/SimRuntime.cs` | tohum, hızlandırma, bitiş, `--set` |
| Yapılandırma | `Assets/Scripts/Sim/SimConfig.cs` | komut satırı |

**İsabet modeli:** nişan açısına Gauss gürültüsü binder,
`sigma = nisan + nisan_hiz × hedefHızı`. Işın (lazer) ıskalamaz ve isabet
oranı paydasına girmez. Hız bileşeni şart: tek bir sabit oran hangi TİPİN
ıskalandığı bilgisini yok ederdi.

**İki profil şart:** tek politika kendi tercihini denge sanır. Bugüne kadarki
bütün stat eğrisi "en ucuz statı al" varsayımıyla kalibre edildi ve hiç
sınanmadı.

---

## Bilinen sınırlar

- **Determinizm tam değil.** Aynı tohum aynı olayları aynı sırayla verir;
  ölçülen kayma birkaç enkaz-toplama olayının 1–20 kare oynamasıdır (fizik
  iş parçacıklarının sıralaması). Miktarlar ve dövüş dizisi birebir aynı.
  A/B karşılaştırması için yeterli; bit düzeyinde tekrar isteniyorsa
  `Physics2D.simulationMode = Script` ile elle adımlamak gerekir.
- **Nişan hatası kalibre EDİLMEDİ.** Varsayılan değerlerle ölçülen isabet
  oranı %43; insandan ölçülen %52. `--nisan` / `--nisan-hiz` ile aranmalı.
- **Uzmanlaşma bir plan, karar değil.** `--uzman` sırası tabanı uyan
  turretlere atanır; sahte oyuncu duruma göre seçmez. Soru "doğru seçti mi"
  değil, "bu seçim dengeyi nasıl oynatıyor". `--uzman yok` eski davranış.
  Değişiklik `uzmanlasma` olayına yazılır (insan oturumlarında da).
- **Boost politikası tahmindir.** `SimBooster` eşikleri insan oturumlarından
  ölçülmedi. `--boost yok` eski davranışı (hiç basmamak) verir; Aralık 2026
  öncesi koşular boost'suzdur ve yeni koşularla doğrudan kıyaslanamaz.
- **Ölüm sonrası devam yok.** Koşu ölümle biter (`sebep=oldu`); gerçek oyuncu
  son levelden devam eder.
