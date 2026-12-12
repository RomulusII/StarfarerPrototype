# Starfarer — Claude Project Instructions

## Genel Bakış
Bu proje Unity 6.3 LTS ile geliştirilen 2D uzay oyunudur. Oyun hem PC hem mobil (Android) hedeflidir. Geliştirici C# konusunda uzmandır, Unity'yi orta seviyede bilmektedir. Claude Code (terminal tabanlı) ile birlikte geliştirme yapılmaktadır.

**GitHub:** https://github.com/RomulusII/StarfarerPrototype

---

## Hikaye
Uzak bir gezegenden dönen araştırma gemisi, FTL bubble'dan erken çıkmak zorunda kalır ve Oort bulutu bölgesinde, Dünya'ya 1 ışık yılı uzakta mahsur kalır. Yola devam etmek için kaynak toplamak gerekir. Kaynak toplarken küçük botların saldırısına uğrarlar — botlar ilerledikçe büyür ve tehlikeli hale gelir. Ekip Dünya ile iletişim kurmaya çalışırken botların kaynağını araştırır.

**Gizem:** Botların kökeni kasıtlı olarak belirsiz bırakılır. Her bölümden sonra çelişkili ipuçları ortaya çıkar — tanıdık semboller, hiç görülmemiş teknolojiler, hibrit yapılar. Araştırma gemisinin giderken bir şeyi tetiklemiş olabileceği ima edilir. Hikaye kesin bir cevap vermez.

**Anlatım:** Bölüm aralarında pilotların kısa diyalogları ile aktarılır. Hikayeye dayanmak yerine oynanış ön plandadır.

---

## Oyun Tasarımı

### Tür
Incremental Space Shooter with Base Management. Referans: FTL, Into the Breach ruhu.

### Temel Mekanikler
- **Ana gemi:** Devasa, sabit pozisyonda, mermilerden kaçamaz
- **Silah:** Mouse/touch ile nişan alınır, sol tık/dokunma ile ateş edilir
- **Silah tipleri:** Lazer (kalkana etkili, sürekli enerji tüketir), Plazma (şarj edip burst atar), Kinetik (mermili, enerji yemez)
- **Enerji sistemi:** Jeneratör ürettiği enerjiyi kalkan/silah arasında dağıtır; Boost sistemi anlık yönlendirme sağlar
- **Toplayıcı gemiler:** Tuşa basarak asteroid/enkaz bölgesine gönderilir, geri çağrılabilir
- **Kaynak:** 2 tip — Ham madde (fiziksel sistemler için), Enerji kristali (enerji sistemleri için)
- **Upgrade sistemi:** Anlık, bölüm içinde. Komponent satılıp başka şey alınabilir
- **Point defence:** Otomatik kısa menzilli sistemler, küçük hızlı hedeflere karşı

### Gemi Upgrade Slotları
Motor, Enerji Jeneratörü, Kalkan, Ana Silah (slot 1), Otomatik Turretler, İkincil Silahlar (point defence dahil)

### Ana Silah (Slot 1) — Tasarım Kararları
- Oyun başında **Raylı Top** ücretsiz kurulu gelir (bedava geldiği için kasten en zayıf taban: 10 hasar / 1.0 sn)
- Üç tip: **Raylı Top** (12 metal) · **Lazer** (35 kristal) · **Plazma** (38 metal)
- **Tier yoktur.** Tip satın alınır, sonra yalnızca stat seviyeleriyle güçlenir.
  Tipler birbirinin üstü değil, birbirinden FARKLI: sürekli ışın / atışlı / şarjlı
- Stat seviyeleri silah tipine bağlıdır ve kalıcıdır — tip değiştirip geri dönmek yatırımı silmez
- **Lazerde "Ateş Hızı" statı yoktur.** `WeaponController.UpdateLaser` fireRate'i hiç
  okumaz; satır listeleniyordu ve satın alınabiliyordu, yani oyuncu hiçbir şey
  yapmayan bir yükseltmeye ödeme yapıyordu
- **Stat yükseltmeleri yarı fiyat** (denge r18, `ComponentCatalog.WeaponStatBase`):
  taban lazer 28 · raylı 23 · plazma 30 (eskiden 55/45/60). Ana silah aynı
  paraya turretlerden verimsiz kalıyordu. Tip satın alma fiyatları değişmedi.
- Yeni tip satın alınınca `_unlockedWeapons` dict'e eklenir — normal slot mekanizması bypass edilir
- Upgrade UI'da slot 1 seçilince her tip için ayrı satır: kilitliyse **Satın Al**, açıksa **Seç**

### Boost Sistemi — Tasarım Kararları
- İki boost modu var: **Kalkan Boost** ve **Silah Boost** — birbirini iptal eder, toggle çalışır
- **Kalkan Boost aktif:**
  - Kalkan şarj hızı ×3, enerji maliyeti ×5
  - Silah hasarı ×1/3, mermi boyutu ×0.6
  - Lazer enerji maliyeti ×1/3
- **Silah Boost aktif:**
  - Silah hasarı ×2, mermi boyutu ×1.5
  - Lazer enerji maliyeti ×3
  - Kalkan şarjı durur
- Boost HUD upgrade ekranı açıkken gizlenir

### Düşman Çeşitliliği — Tasarım Kararları

**Uzak saldırganlar** (hareket ederken periyodik ateş, mermileri kalkan üzerinden hasar verir):
- **Swarm:** HP 20, hız **2.76**, lazer'e kırılgan (×1.5). Ateş hızı ~4sn.
  Hız 3 → 2.4 → 2.76: Swarm oyuncunun gördüğü İLK gemidir ve nişan almayı
  onun üstünde öğrenir; 3 birim/sn'de kadrajı yedi saniyede geçiyordu. Ama
  %20'lik kesinti fazla kaçtı — 2.4'te kadrajı geçmek 8.75 saniye sürüyor ve
  gemi bir tehditten çok bir engel gibi duruyordu. Kalan %8 nişan almayı
  öğrenmeye yetiyor; fazlası kalabalıkta okunmuyor, çünkü Swarm sahaya HER
  ZAMAN sürü hâlinde gelir.
- **Armored:** HP 80, hız 1.5, kinetike dirençli (×0.3), plazmaya zayıf (×1.8). Ateş hızı ~6sn, hasar 15.
  **Tehdit 9** (eskiden 4): eski değer ham HP'ye bakıyor, geminin bütün kimliğini
  — kinetik direncini — yok sayıyordu. Oyunun VARSAYILAN silahı bedava gelen raylı
  toptur ve ona karşı Armored'ın efektif HP'si **267**: oyundaki ikinci en yüksek
  değer, Kaleci'nin (333) %80'i. 4'te her bütçe Armored'ı iki-üç tane almaya
  yetiyordu. Yeni değer formülden gelir (bkz. "Tehdit Puanı — Formül").
- **Shield:** HP 50 + 40 kalkan, hız 2. Kalkana karşı kinetik (×1.5) kırar, lazer etkisiz (×0.25). Ateş hızı ~3sn.

**Yakın saldırganlar** (geminin kalkan çemberine kadar girer, komponentlere doğrudan ateş eder):
- **Bomber:** Gemiye yaklaşır (x≈2), hover ederken 3 mermi atar, her mermi rastgele bir operasyonel komponenti hedefler. Kalkan bypass eder. Sonra hızla geri çekilir.
- Bomber mermileri doğrudan `ShipComponentBase.TakeDamage()` çağırır — kalkan sistemi araya girmez
- İleride **Fighter** tipi de eklenebilir (tasarım henüz netleşmedi)

**Bölüm 5+ tipleri** — her biri oyuncunun bir sistemine baskı yapar, süs değildir:

| Tip | Tehdit | Davranış | Neyi zorlar |
|---|---|---|---|
| **Interceptor** (Avcı) | 4 | Çok hızlı, kırılgan, yüksek kaçamak | Turret hedeflemesi ve isabet |
| **Artillery** (Obüs) | 10 | Ekran kenarından uzun menzilli yavaş mermi | Menzil; oyuncuyu ilerlemeye zorlar |
| **Jammer** (Karıştırıcı) | 10 | Menzilindeyken jeneratör üretimini %40 kısar | Enerji — öncelik hedefleme |
| **Phantom** (Hayalet) | 8 | 4.5 sn'de bir 2 sn vurulamaz | Sürekli DPS yerine burst |
| **Regenerator** (Onarıcı) | 11 | Çevresini saniyede 6 HP onarır | DPS eşiği — yavaş build duvara çarpar |
| **Leech** (Sülük) | 7 | Komponentlere yapışır | Point Defence talebi |
| **Splitter** (Bölünen) | 8 | Ölünce ikiye ayrılır (%50 HP) | Alan hasarı talebi |
| **Juggernaut** (Kaleci) | 27 | Zırh +12, çok yavaş, 200 HP | Zırh eşiğinin doruk testi |
| **Barrier** (Bariyer) | 7 | Silahsız; önünde YÖNLÜ yay kalkanı, ana geminin önüne park eder | Ateş hattı — del, dolan ya da bekle |
| **Warden** (Muhafız) | 8 | Silahsız destek; bağlandığı geminin arkasında durur, çevresine +6 zırh aurası; kendisi 70 HP | Öncelik hedefleme — sürüyü PD/flak'e karşı zırhlar |
| **Conduit** (Besleyici) | 8 | Silahsız destek; kalkanlı bir geminin arkasında durur, 2 sn'de bir kalkanları %20 dolduran dalga yayar | Kalkan kırmak bir yarış olur — önce Besleyici |
| **Bastion** (Tabya) | 55 | Zırh 20, 400 HP, mevzi tutar (HoverFire) | Atış başına hasar — flak ve PD'nin doğal cevabı |

Jammer `EnergyBus.JamFactor` üzerinden üretimi kısar; Phantom faz sırasında
`IsValidTarget = false` döner (turretler boşa mermi harcamasın); Splitter
`EnemySpawner.Spawn` ile iki parça üretir; Regenerator aurası 0.25 sn'de bir tarar.

### Bariyer ve Yönlü Kalkan — Tasarım Kararları

Silahsız bir gemi. Hiç hasar vermez; tehdidi TAMAMEN dolaylıdır — ana geminin
önüne park edip **oyuncunun ateş hattını kapatır** ve arkasındaki filoya siper olur.

**Kalkan küresel değil, geminin önünde 100°'lik bir HİLAL.** Bu fark oyunun içine
ekstra bir parametreyle değil, GEOMETRİYLE girer: kalkan ayrı bir collider'dır
(`BarrierShield`, dilim şeklinde `PolygonCollider2D`). Önden gelen mermi ona
çarpar; yandan veya arkadan gelen onu ıskalayıp gövde collider'ına ulaşır ve
kalkanı hiç görmez. "Kenarından dolanmak" bir kural değil, sahnedeki şeklin
doğal sonucudur.

Collider ince bir şerit değil DİLİM: hızlı mermi ince şeridi bir karede atlayıp
içeri girebilir; dilim sektörün tamamını kapladığı için tünelleme olmaz.

**Şekil gerçek bir hilaldir** (yeni ay): dış kenar sabit yarıçapta — kalkan
yüzeyi — iç kenar ortada içeri girip UÇLARDA dış kenarla birleşir. Kalınlık
kosinüsle söner. Eskiden sabit kalınlıkta bir şeritti ve iki ucu da küt bitiyor,
kalkandan çok bir boru parçası gibi duruyordu.

Yay ayrıca **daha geniş yarıçaplı bir dairenin parçası** oldu — yani daha yatık:

| | yarıçap | açı | kiriş | sehim | yatıklık |
|---|---|---|---|---|---|
| eski | 1.25 | 120° | 2.17 | 0.62 | 0.289 |
| yeni | **2.0** | **100°** | **3.06** | 0.71 | **0.233** |

Kiriş %42 büyüdü. Açının daralması bir çelişki değil: "daha açık yay" ile
"daha geniş dairenin parçası" aynı şeyi ister — kıvrımın azalmasını.

Oyuncunun üç cevabı var, üçü de gerçek bir karar:

| Cevap | Bedeli |
|---|---|
| Kalkanı del | Kinetik ×1.5, lazer ×0.25 — silah seçimi belirleyici |
| Yayın kenarından dolan | Ana gemi sabit; nişan açısı sınırlı |
| Yok say, arkasındakileri vur | Mermilerin yayda erir |

**Kalkanı boşalınca kaçar, dolunca geri gelir.** Bu bir PENCERE açar: gövdesi
kasten kırılgandır (40 HP), yani pencereyi görüp kullanmak öğrenilebilir bir
beceridir. Kalkan güçlü (150) ve hızlı şarj olur (20/s, 2.5 sn gecikme) ki
pencere kapansın ve mekanik yaşasın — bir kez kırıp unutulacak bir engel olmasın.

Geri çekilirken **burun oyuncuda kalır** (`Reverse`, retro itki). Sırtını
dönseydi kalkan işe yaramaz hâle gelir ve geri çekilme bir ölüm cezasına
dönerdi. Geri geldiğinde farklı bir yükseklikte siper alır — hep aynı noktaya
dönmek oyuncuya bedava bir nişan hattı verirdi.

**Yuvası korunan filoya göre hesaplanır**, sabit bir "geminin sağı" değil:
siperin işi kendini korumak değil ARKASINDAKİLERİ korumak. Yuva, ana gemi ile
korunan filonun ağırlık merkezi arasındaki eksende, gemiden `engageRange`
kadar uzaktadır. Filo yukarıdan geliyorsa siper de yukarı kayar; sabit dursaydı
oyuncunun ateş hattı zaten açık kalır ve gemi hiçbir işe yaramazdı. Diğer
siperler bu hesaba katılmaz — siper sipere siper olmaz.

Üstüne yavaş bir yanal salınım biner (strafe). Salınım **deterministiktir**
(sinüs), oyunun geri kalanındaki kaçamak manevralarla aynı gerekçe: oyuncu
deseni öğrenip önünü kesebilmeli. Genlik 1.6 birim, periyot **10 sn** — ve bu
periyot geminin HIZ BÜTÇESİNDEN türer: 7 sn tepe noktada 1.44 birim/sn ister,
siperin max hızı 1.5, yani salınımı kovalarken koruma eksenini takip edecek
gücü kalmaz ve strafe "yavaş" değil sendeleyerek görünürdü.

**Siper gemisi manevra iticilidir** (`ShipMovement.omniThrust`). Roket
modelinde gemi yalnızca burnu doğrultusunda itebilir, yani yana kaymak için
burnunu çevirmesi gerekir — ve o an yay kalkanı oyuncudan kayardı. Yönlü kalkanı
olan bir gemi için yan süzülme bir süs değil, işleyişinin ön koşulu. Bunun için
`ShipMovement`e `AimAt()` eklendi: omni gemilerde burnu hareketten BAĞIMSIZ
çevirir. Boss'un davranışı korunur — çağırmayan gemide burun sabit kalır.

`EnemyMovementKind.Screen` üç durumlu: **Guarding → Retreating → (Leaving)**.
`ShipBrain` kurulmaz; siperin taktiği yörünge ya da dalış değil, bir yuvayı
tutmaktır. Ayrı bir "yaklaşma" durumu yoktu: manevra iticileriyle yaklaşma ile
tutma aynı hareket, `MoveToward` varınca zaten frenliyor.

**Dalga ilerlemesini ENGELLEMEZ** (`EnemyTypeData.BlocksWaveClear`). Bariyer
hiç hasar vermez; ölmesini beklemek leveli hiçbir şeyin olmadığı bir bekleyişte
kilitler, üstelik kalkanı boşalınca çekilip şarj olduğu için oyuncu onu köşeye
sıkıştıramaz bile. Dalga temizliği TEHDİT üretenlere bakar.

Geriye yalnızca siperler kalınca onlara **çekilme emri** verilir (`Withdraw` →
`Leaving`): koruyacak filo yoksa sahnede durmalarının anlamı yok ve dalga dalga
birikip oyuncunun ateş hattını kalıcı olarak kapatırlardı.

**Tek başına bir dalga oluşturamaz** (`RequiresEscort`). `FillByBudget` siperi
ancak dalgada koruyacak biri VARSA seçer; yalnız gelen bir bariyer bir olay
değil, yalnızca bir gecikmedir.

`FormationTemplate.CreateShieldWall()` bariyeri formasyonun EN ÖNÜNE koyar —
arkasındakilere siper olmazsa hiçbir şey ifade etmez.

**Kalkan şarjı artık veriden gelir** (`shieldRechargeRate` / `shieldRechargeDelay`).
Eskiden `EnemyBot` içinde sabitti (5/s, 4 sn), yani her kalkanlı tip aynı hızda
şarj oluyordu.

**Kalkan VE şarj hızı AYNI çarpanı alır** (`EnemySpawner.ApplyScaling`). Aynı
çarpan olması şart: yalnızca kalkan büyüseydi doldurma süresi de aynı oranda
uzar ve "boşalt, pencereyi kullan" mekaniği tek seferlik bir olaya dönerdi.
Pencerenin UZUNLUĞU her koşulda sabit: **7.1 sn**.

**Düşman statı düzleştikten sonra o çarpan artık yalnızca ZORLUKTUR** — kalkan
levelle büyümüyor (bkz. "Düz Düşman Statı"). Bariyerin kalkanı kampanya boyunca
150'de kalır (Kolay 120, Zor 180) ve pencere hep 7.1 saniyedir. Eskiden Lv100'de
1.662 kalkana çıkıyordu; o büyüme artık "aynı bariyerden daha çok gelmesi"
olarak geliyor.

**Tehdit puanı 8 → 3 → 7.** Bir ara 3'e indirilmişti: 8'de bir DALGANIN bütçesi
8'e ulaşana kadar hiç seçilemiyor, gerçek ilk çıkışı ~level 40'a kayıyordu.
Ama bu, ÇIKMA SORUNUNU fiyatı bozarak çözmekti — 285 efektif HP taşıyan bir
gemi dalga bütçesinden bir Swarm kadar yer kaplayamaz. Çıkma sorununu artık
`WaveData.guaranteedType` (bölümün tipi her levelde garanti) ve serbest modun
kendi kuralları çözüyor, dolayısıyla fiyat formüle geri döndü
(bkz. "Tehdit Puanı — Formül").

### Düşman Kalkanlarının Görünümü — Tasarım Kararları

**Düşman kalkanları soluk turuncu, oyuncununki mavi.** Bir bakışta ayrılmalı;
oyuncu ekranda beliren mavi bir hilalin kendi kalkanı olduğunu düşünmeli.

**Küresel kalkan artık DAİRE.** `BuildShieldVisual` `SkinLibrary.Get(...)`
çağırıyordu; "fx.shield" hiçbir SkinSet'te olmadığı için prosedürel yedeğe
düşüyordu — ve o yedek bir DİKDÖRTGEN. Yani oyundaki her kalkanlı düşman,
kalkanını **kare bir levha** olarak taşıyordu. Yuvarlak yedek artık çağıranın
kendi işi (`ShipComponentBase` halkasıyla aynı desen: skin varsa o, yoksa
çağıranın kendi şekli).

**Küresel kalkan ARTIK VURULABİLİR** (`BubbleShield`). Uzun süre yalnızca bir
sprite'tı: hasar gemi gövde collider'ından geçiyordu, dolayısıyla kabuğu kesip
gövdeyi ıskalayan mermi hiçbir şeye çarpmadan öbür taraftan çıkıyordu. Oyuncunun
GÖRDÜĞÜ ile oyunun BİLDİĞİ farklıydı — ekranda bir kabuk var ama mermiler içinden
geçiyor. Artık bariyerdeki desenin aynısı: gövdeden ayrı bir collider, sahibi
`owner`. Yarıçap sprite'ın kendisinden ÖLÇÜLÜR, ayrı bir sayı olarak yazılmaz —
bağımsız iki değer zamanla sapar ve tam bu hata geri gelirdi.

Kalkan boşalınca görsel nesne komple kapanır, dolayısıyla collider da kapanır ve
mermiler gövdeye ulaşır. Ayrı bir "collider'ı kapat" yolu YOK: tek anahtar.

`DamageUtil` iki kalkan tipini tek yerden çözer (`ShieldOwnerOf`). Dört ayrı
yerde "önce yayı sor, sonra küreyi sor" yazmak, üçüncü bir kalkan şekli
eklendiğinde üç yerin güncellenip birinin unutulması demekti.

**Kabuk bir DİSK değil bir YÜZEY.** İç dolgu 0.18 ve halka rim² ile yayvandı;
sonuç arkasındaki gemiyi ve yıldızları boyayan dolu bir daireydi. Şimdi iç dolgu
0.05, halka rim⁴ ile dar (`InR` 0.55 → 0.70) ve tepe alfa 0.13. Kural yine aynı:
kalkan belli belirsiz, parlama belirgin — kabuğun nerede olduğunu isabet anında
`ShieldEffect` hilali (0.55) söyler. Alfa `BarrierShield.ArcColor`dan AYRI
tutulur: dar bir hilalde doğru olan sayı, geminin birkaç katı alan kaplayan bir
dairede o bölgeyi boyuyor.

**Boss kalkanı ELİPS.** Aynı dikdörtgen hatası orada da vardı ve daha uzun
sürdü: boss gövdesi geniş olduğu için levha kocamandı. Boss'ta daire de doğru
şekil değil — gövdenin en-boy oranı her bölümde tam 2:1, daire ya burnu ve kıçı
açıkta bırakır ya da gövdenin kat kat üstüne taşar. Kabuk sprite'ı bu yüzden bir
**aspect** parametresi alıyor (`BubbleShield.Shell`) ve elipsi KENDİ İÇİNDE
çiziyor; transform uniform kalır (bkz. Kod Kuralları) ve halka yamulmaz.

Sprite üreteci artık tek yerde (`BubbleShield.Shell`), `EnemyBot` ve `BossShip`
onu paylaşıyor — iki kopya zamanla birbirinden sapardı ve bu hata tam olarak
öyle hayatta kalmıştı.

**Boss kalkanı hâlâ yalnızca görsel** — vurulabilir değil; `BubbleShield.owner`
`EnemyBot` tipinde olduğu için collider'ı da ortak hâle getirmek ayrı bir iş.

**Boss gövdesinin hitbox'ı GÖRÜNEN SİLUETTİR** (`BossShip.FitColliderToBody`):
paylaşılan gövde sprite'ının fizik şekli, gövdeye uygulanan aynı ölçekle kökte
bir `PolygonCollider2D`. Eskiden sınırlayıcı kutuydu (bodyWidth × bodyHeight) ve
sprite o tuvalin yalnızca %88 × %64'ünü dolduruyor — gövdenin üstündeki ve
altındaki boşluk da vuruluyordu (Obüs Hattı'nda fark edildi, onda menzilden
dövüldüğü için ıskalar belirgin). Ölçülen (bölüm 1): kutu 2.06 × 1.03, siluet
2.04 × 0.70. Bütün boss'lar aynı sprite'ı paylaştığı için hepsi düzeldi —
vurmak hepsinde biraz zorlaştı. Hardpoint'lerin kendi collider'ları değişmedi.

**Her iki kalkan da çarpma hilali gösterir** — ana gemidekinin aynısı
(`ShieldEffect`). `ShieldEffect.Spawn` artık yarıçap, renk ve yay genişliği
alıyor; hilal dokusu genişliğe göre önbelleklenir.

Yay kalkanda hilal iki yönden de kalkanın sınırlarına oturtulur:

- **Açısal:** dar tutulur (20°) ve çarpma açısı `±(yarıAçı − 20°)` aralığına
  sıkıştırılır. Yoksa yayın ucuna yakın bir isabet, kalkanın olmadığı boşlukta
  parlar.
- **Radyal:** parlamanın iç kenarı yayın iç kenarıyla aynı orandadır (0.78).
  Varsayılan 0.60 ile parlama yayın **1.9 katı** kalınlığında oluyor ve yüzeyin
  İÇİNE, kalkanla gemi arasındaki boşluğa taşıyordu — efektin "yanlış yerde"
  görünmesinin sebebi buydu: konumu doğruydu, bandı fazla kalındı.

Efekt düşman kalkanlarında **gemiye bağlanır** (ebeveyn olarak gemi verilir,
kalkanın kendisi değil — onun ölçeği zaten yarıçap kadar). Ana geminin kalkanı
sabit olduğu için gerekmiyordu; hareket eden bir düşmanda parlama yerinde kalıp
geride kalıyordu.

**Kalkan belli belirsizdir, parlama belirgin.** Yay alfası 0.16'ya indi (sprite
gradyanıyla birlikte 0.04–0.16), boşalmış hâli 0.04. Parlama ise 0.55 tepe
alfayla yarım saniyede söner: kalkan neredeyse görünmezken isabet onu bir an
için ortaya çıkarır.

Çarpma noktası yalnızca merminin kendisinde biliniyor. `TryDamage`'a bir
parametre daha eklemek yerine, zaten o konumu elinde tutan çağıran taraf
`DamageUtil.ShieldFlash(collider, hitPos)` çağırıyor. Yüzey tipi hasardan ÖNCE
okunuyor — bu vuruş kalkanı düşürecek olsa bile çarpmanın kendisi kalkana olmuştur.

### Savaş Uçaklarına Karşı Tutum — Tasarım Kararları

İki AYRI soru, iki ayrı cevap. Eskiden ikisi de örtük olarak "evet"ti: her düşman
en yakın tehdide (ana gemi VEYA savaşçı) kilitlenip peşine düşüyordu. Bir avuç
savaşçı bir Kaleci'yi sahnenin dışına kadar çekebiliyordu — düşman kavis üstüne
kavis çiziyor, ana gemi hiç ateş almıyordu.

| Soru | Kural | Nerede |
|---|---|---|
| **Kovalar mı?** (hareket hedefi) | `mass ≤ 2.5` **ve** `agility ≥ 1.0` | `EnemyTypeData.PursuesFighters` |
| **Ateş eder mi?** (ateş hedefi) | silah Kinetik veya Lazer | `EnemyTypeData.CanEngageFighters` |

Ağır top (Cannon) yavaş ve iri bir mermi atar: savaşçıyı ıskalar ve o atış ana
gemiye gitmemiş olur. Bomba ve komponent burst'ü zaten ana gemiye özgü
silahlardır. Hantal bir lazer gemisi ise dibindeki avcıyı görmezden gelmemeli —
ama peşinden de gitmemeli.

`EnemyBot` bu yüzden iki ayrı hedef tutar: `_brain`'in hareket hedefi ve
`_fireTarget`. Namlu ateş hedefine döner. Ateş hedefi taraması 0.25 sn'de bir
yapılır (en hızlı ateş eden tip 1.4 sn'de bir atıyor, yani hiçbir atışı geciktirmez).

| Tip | Kovalar | Ateş eder | Neden |
|---|---|---|---|
| Swarm, Interceptor | ✓ | ✓ | küçük, kıvrak, kinetik |
| Phantom | ✓ | ✓ | hafif, lazer |
| Shield, Jammer, Regenerator | — | ✓ | ağır ama lazerli |
| Splitter | — | ✓ | ağır, kinetik |
| Armored, Artillery, Juggernaut | — | — | ağır top: hem yakalayamaz hem ıskalar |
| Bomber, Leech, BombRunner | — | — | zaten komponent/bomba hedefliyor |

### Çarpışma Hasarı — Kaldırıldı

**Düşman gemileri ana gemiye çarptığında hasar VERMEZ; üstünden geçerler.**

Bu bir eksiklik değil, karar. Ana gemi sabit ve kaçamıyor — temas hasarı,
oyuncunun hiçbir kararının engelleyemeyeceği bir sızıntı olurdu. Tehdit menzilli
silahlardan gelir; onlara karşı kalkan, turret, Point Defence ve savaşçılar
gerçek bir cevap üretir.

Mekanizma yazılmıştı ama hiçbir zaman devrede olmamıştı:
- `EnemyBot.OnTriggerEnter2D` boştu, `_contactDamage` atanıp hiç okunmuyordu.
- `BossShip` kod yolu vardı ama `BossShipData.contactDamage` **hiçbir boss
  factory'sinde set edilmiyordu** — yani her boss için ilk satırda `return`.

13 düşman tipinde ve boss verisinde `contactDamage` alanı taşınıyor, ölçekleme
onu çarpıyor ve düşman bilgi kutusu gösteriyordu; hiçbiri bir şey yapmıyordu.
Alan tamamen kaldırıldı — yalan söyleyen veri, olmayan veriden kötüdür.

**Asteroitler istisna ve kasten öyle:** onlar VURULABİLİR. Çarpmaları
engellenebilir bir olay olduğu için hasar vermeleri oyuncuya bir karar sunar —
"şunu vurayım mı yoksa düşmana mı odaklanayım". Temas hasarı orada duruyor
(`Asteroid.HitShip`).

### Işınlar ve Zırh — Tasarım Kararları

Zırh eşiği **atış başına** işler. Işınların atışı yoktur; hasarı her KAREDE
uyguluyorlardı ve bu iki ayrı hataya yol açıyordu:

1. **Kare hızı hasarı değiştiriyordu.** 46 DPS'lik bir ışın 60 fps'te kare
   başına 0.77 hasar veriyor; zırhı 6 olan hedefte bu %10'a kırpılıyor ve
   ışın gücünün %90'ını kaybediyordu. 120 fps'te oyuncu **yarı hasar** veriyordu.
2. **Zırh, ışını orantısız eziyordu.** Lv25'te zırh 2.2; ana lazerin etkin
   hasarı 46 → **4.6 DPS**'e düşüyordu. Lazer turreti 1.87 → **0.20 DPS**.

**Çözüm: hasarın SIKLIĞI ile zırhın ISIRIĞI birbirinden ayrıldı.**

İlk denemede hasar biriktirilip seyrek aralıklarla tek atış olarak
uygulanıyordu. Zırh doğru ısırıyordu ama yeni bir sorun doğdu: hedef yarım
saniye boyunca hiç hasar almamış gibi duruyor, sonra barı bir anda düşüyordu —
ışının vurduğu GÖRÜNMÜYORDU. İki kötü seçenek arasında sıkışmıştık.

Doğru çözüm, zırhı bir miktar değil bir ORAN olarak hesaplamaktır
(`BalanceConfig.BeamArmorEfficiency`):

    efektif_dps = max(dps − N × zırh, dps × 0.10)
    oran        = efektif_dps / dps

`N` = `beamArmorBitesPerSecond` (2): zırhın ışını saniyede kaç kez ısırdığı.
**Bu sayı fiziksel bir gerçek değil, açık bir denge koludur** — ışının atışı
yoktur, eşiği uygulayabilmek için bir referans sıklık gerekir. 2 seçildi çünkü
lazer turretinin 0.5 sn'lik yanmasını tam bir "atış" sayar.

Sonuç bir oran olduğu için hasarın uygulanma sıklığından BAĞIMSIZDIR. Bu yüzden
ışınlar artık **her karede** minik hasar verir: oyuncu barın akıcı düştüğünü
görür, zırh yine de doğru miktarda ısırır ve sonuç kare hızından etkilenmez.
Hedefe zırhın uygulandığı bildirilir (`armorPreApplied`), ikinci kez kesilmez.

Ölçülen sonuç (stat yükseltmesi olmadan, ham DPS'e karşı):

| | Lv1 | Lv25 | Lv50 | Lv75 |
|---|---|---|---|---|
| Ana lazer, ESKİ (kare başına) | 45.2 | 4.6 | 4.6 | 4.6 |
| Ana lazer, şimdi | 46.0 | 41.6 | 32.8 | 20.8 |
| Lazer turreti, ESKİ | 1.87 | 0.20 | 0.20 | 0.20 |
| Lazer turreti, şimdi | 4.33 | 3.61 | 2.13 | 0.43 |
| *(kıyas)* kinetik turret | 5.99 | — | 2.70 | — |

Lazer turreti kinetik turretle aynı ligde; geç levellerde zırha kaybetmesi
kasıtlıdır (tablo yükseltmesiz silahı gösterir — hasar statı yükseldikçe ham
dps büyür ve zırhın sabit ısırığı oransal olarak küçülür).

Geç levellerde ışının hâlâ zırha kaybetmesi **kasıtlıdır** — tablo yükseltmesiz
silahı gösteriyor. Hasar statı yükseldikçe atış başına hasar da büyür ve zırhın
sabit ısırığı oransal olarak küçülür; Sv10 ana lazerde atış başına 107 hasar,
zırh 20'ye karşı %81'i geçer.

### Lazer Turreti — Hızlı Hedef Tercihi

Işın anlıktır, ıskalamaz. Mermili turretler hızlı ve kaçamak hedefleri sık sık
ıskalar ama puanlama formülünde isabet oranı yoktu — sonuç, lazer turretinin
mermili turretlerin zaten rahat vurduğu yavaş ve iri hedeflere kilitlenmesiydi.

`TurretTargeting.Select` artık açık bir `speedBias` alıyor; lazer uzmanlaşması
**1.5** geçer, diğerleri 0. Hedefin puanı hızıyla birlikte en fazla 2.5 katına
çıkar (doyma noktası 4 birim/sn — Avcı ~5, Swarm ~3).

Mermili turretlere ceza YAZILMADI: iki taraflı bir model tüm dengeyi kaydırırdı,
oysa çözülmek istenen tek şey ışının rolünü bulmasıydı. Enerji turretinin
uzmanlaşmamış hâli de `WeaponType.Laser` hasarı verir ama MERMİ atar — ona hız
tercihi tanınmadı.

### Lazer Görünümü — Renk Hasar Seviyesinden

**Oyuncu ışınının rengi silahın HASAR stat seviyesinden gelir** ve ışık tayfını
izler: Sv0 kırmızı → ~Sv2 sarı → ~Sv4 yeşil → ~Sv8.5 mavi → Sv10 mor
(`LaserBeam.SpectrumColor`, ton 0 → 0.78 doğrusal, doygunluk 0.85). Ana lazer
seviyeyi `ShipLoadout.GetWeaponStatLevel`'dan, lazer turreti kendi `damage`
izinden alır; kayıttan kurulan turret ışını rengi sahibinden yeniden türetir.
Düşman lazeri turuncu kalır. Çarpma kıvılcımı ışının renginde (%25 beyaza çekik).

**Etrafında titreşen bir hale var:** çekirdeğin (0.05 → 0.02) altında ayrı bir
şerit (0.22 → 0.10), aynı renkte, tepe alfa 0.14, enine yumuşak kenarlı doku.
Genişliği ve parlaklığı Perlin gürültüsüyle 9 Hz'te kıpırdar; süre GERÇEK
zamandır — oyun hızı 10x'te titreme cızırtıya dönmesin. Görseldir, kayda girmez.
**Oyunda denenmedi.**

Lazer turretinin hasarı da 12 → **26** çıkarıldı (efektif 2.0 → 4.33 DPS).
Eski değerin gerekçesi "ışın hiç ıskalamaz, çarpanı 3.0" idi; o çarpan hiçbir
zaman ölçülmemişti ve mermili turretler de çoğu hedefi vuruyor. Isınma
1.35 kabul edildi. Ana lazer 40 → 46.

**Işın döngünün YARISINDA yanar** (`TurretController.LaserDutyCycle` = 0.5).
3 sn'lik döngüde 1.5 sn ateş, 1.5 sn soğuma; eskiden 0.5 sn yanıp 2.5 sn
susuyordu ve ışın çakıp sönen bir flaş gibi okunuyordu. Işının saniyelik
hasarı 26 → **8.67**: ortalama DPS birebir aynı (4.33), değişen hasarın zamana
yayılması.

- Yanma süresi ATEŞ HIZI statıyla birlikte kısalır — sabit bir süre olsaydı
  hızlanan döngü önceki ışın bitmeden yenisini açar, iki ışın üst üste binerdi
  (eski 0.5 sn'lik yanma Sv8'den sonra zaten biniyordu).
- Görev oranı sabit olduğu için ateş hızı statı ışının YOĞUNLUĞUNU da çarpar
  (`LaserBeamDps`); yoksa ortalama DPS'i hiç değiştirmeyen bir yükseltme olurdu.
- **Bedeli zırhta:** ışın zırhı saniyelik hasarından düşerek öder
  (`BeamArmorEfficiency`), yani aynı ortalamayı daha düşük yoğunlukla veren ışın
  zırha karşı daha çok kaybeder — yükseltmesiz, Muhafız aurasındaki (+6) bir
  hedefe tabana (%10) düşer. Oyunda denenmedi.

### Düz Düşman Statı — Tasarım Kararları

**Çöp gemilerin statı levelle BÜYÜMEZ.** Bir Swarm 1. levelde neyse 100.
levelde de odur: aynı HP, aynı hasar, aynı zırh. Levelin zorluğu yalnızca
**kaç tane** geldiğinden ve **hangi tiplerin** geldiğinden gelir.
(`EnemyScaling.ForLevel` artık yalnızca zorluk çarpanını taşır.)

**Boss bu kuralın dışında** — `BossHullHP` hâlâ levelle büyür.

**Neden: tehdit puanı yalan söylüyordu.** `threatScore` tip başına sabit bir
sayı ama o tipin gerçek değeri levelle şişiyordu — Lv100'de aynı gemi 9.8× HP,
4× hasar ve +20 zırh taşıyor, yani "1 puan" Lv1'de bir şey, Lv100'de ~39 katı
bir şey. Bu birim dört sistemde birden kullanılıyor: dalga bütçesi, gelir,
serbest modun rampası, valfin saha tavanı. Dördü de enflasyona uğramış bir
birimle hesap yapıyordu. Üstelik tehdit formülünün veriyle doğrulanması
(aynı tipin her levelde tek bir α/β'ya oturması) yapısal olarak imkânsızdı.

**İkinci gerekçe: geç oyunda dalga diye bir şey kalmamıştı.** Lv100'ün en büyük
dalgası 33 puandı; ortalama tip maliyeti 9 olduğuna göre bu **üç-dört gemi**
demek. Yüz levellik kampanyanın finali, ekrana üç şişman süngerin süzülmesiydi.
Büyümenin tamamı HP barının uzamasına gidiyordu — ve uzun HP barı "tehlike"
değil "mermi süngeri" diye okunur.

**Kaybolan büyüme bütçeye devredildi** ve yer değiştirme TAMDIR:

| | Lv10 | Lv25 | Lv50 | Lv100 |
|---|---|---|---|---|
| Eski: bütçe × HP çarpanı | 10.9 | 23.1 | 79.8 | **956.9** |
| Şimdi: düz bütçe | 10.9 | 23.1 | 79.8 | **957.0** |
| Level başına gemi | 9 | 9 | 19 | **139** |
| En büyük dalgadaki gemi | 6 | 3 | 6 | **46** |

`budgetGrowth` 1.027 → **1.05093** (= 1.027 × 1.0233). Sapma en fazla %0.01.

**Gelir de korundu — ama düzeltme BÜYÜMEYE değil TABANA yazıldı.** İlk hesap
"`dropGrowth` 1.0 olsun, çarpımlar zaten denk" diyordu; ölçünce denk
olmadığı görüldü: 1.027×1.022 = 1.04959 ile 1.05093×1.0 arasındaki binde 1.3'lük
fark 99 levelde bileşik olarak **%11.3 gelir şişmesi** üretiyor.
`dropGrowth`'u 0.9989'a çekmek geliri düzeltirdi ama "tehdit başına drop bir
sabittir" ifadesini bozardı. Sabit kaldı, değeri değişti:
`baseDropPerThreat` 2.1 → **1.8972**. Kampanya geliri fark %0.00.

**Bedeli — tek kol, üç iş.** Düz statta sayım tek para birimidir: EHP, gelen DPS
ve ekran kalabalığı artık birlikte hareket eder. Bugün ayrıydılar (HP 9.8× /
hasar 4× / sayı 14×). Sayıyı 137×'e çıkarmak EHP'yi korur ama gelen DPS'i
56× yerine **137×** yapar, yani geç oyun ~2.4 kat ölümcül.

Korunacak eksen olarak **EHP seçildi**, çünkü ölçüm iki taraftan da aynı yeri
gösteriyordu: level süresi 0.84 dk (hedef 3–4) ve 8 koşuda **0 ölüm, gövdeye
geçen hasar %0**. Hem çok kısa hem tehlikesizdi; EHP'yi korumak ikisini birden
düzeltir. Doğrulanacak.

**`budgetGrowth` bir ALT SINIRDIR.** Zırhın da düzleşmesi ayrıca bir
kolaylaştırmadır ve etkisi silaha göre ×0.78 (Sv10 raylı top) ile ×0.10
(Point Defence) arasında değişir — yani build'e bağlıdır ve kağıtta
fiyatlanamaz. Gerçek katsayıyı simülasyon söyleyecek.

**DOKUNULMADI: kaçamak manevra ve manevra kabiliyeti eğrileri.** Erken
levellerin düz ve hantal uçması bir stat değil bir ÖĞRENME rampasıdır; oyuncu
nişan almayı yavaş hedeflerde öğrenir. `evasion` ve `mobility` eskisi gibi
levelden gelir.

**Serbest mod bir güç ekseni kaybetti.** Rampa (temizlenen tehdit) artık yalnızca
tip açıyor, saha tavanı koyuyor ve uçuşu kıvraklaştırıyor — düşmanı
GÜÇLENDİRMİYOR. Kampanyadaki devir oraya kendiliğinden ulaşmaz, çünkü serbest
modun bütçesi ayrı bir formülden gelir. Telafi noktası `budgetScale` /
`budgetExponent`; **ölçmeden dokunulmadı** (denge r1'in kuralı: iki kadranı aynı
anda oynatma).

**Ölçülen bir artefakt:** level 10 → 25 arasında gemi SAYISI artmıyor (9 → 9),
çünkü o aralıkta bütçe küçük ve kadroyu α değil "hangi tip bütçeye sığıyor"
belirliyor. Lv50'den sonra düzeliyor. Sorun mu, yoksa "orta bölümler tip
çeşitliliğiyle zorlaşır" olarak doğru mu — ölçülecek.

### Dalga Kompozisyonu — Kuvvet Yasası

Dalga kadrosu kurulurken tip seçimi **ağırlıklıdır**:

```
ağırlık(tip) = threatScore ^ (−alfa)        alfa = 0.5
```

Eskiden bütçeye sığan tipler arasından **düzgün rastgele** seçiliyordu, yani
Swarm ile Kaleci eşit sıklıkta geliyordu ve dalganın dokusu yalnızca bütçenin
tükenme sırasından doğuyordu. Düşman statı düzleşip sayı tek para birimi hâline
gelince bu seçim dalganın KARAKTERİNİ belirleyen şey oldu.

Kuvvet yasasının iki sonucu birbirinden bağımsızdır:

```
adet payı  ∝ tehdit^(−alfa)
bütçe payı ∝ tehdit^(1−alfa)
```

"Ucuzlar kalabalık olsun ama bütçenin azını yesin" ancak **0 < alfa < 1**
aralığında sağlanır: alfa ≥ 1 bütçeyi de ucuzlara kaydırır, alfa ≤ 0 ağırları
hem pahalı hem kalabalık yapar. **0.5 özel bir noktadır** — adet oranı ile bütçe
oranı tam ayna olur (c^−0.5 ile c^+0.5 birbirinin tersi).

Ölçülen (Lv100 bütçesi, 400 örnek):

| tip | tehdit | adet payı | bütçe payı |
|---|---|---|---|
| Swarm | 1 | **%19.8** | %2.7 |
| Avcı | 4 | %9.5 | %5.3 |
| Armored | 9 | %6.4 | %7.9 |
| Bomb Runner | 13 | %5.0 | %9.0 |
| Kaleci | 27 | %3.5 | **%12.9** |

Swarm, Kaleci'den 5.2 kat kalabalık; Kaleci bütçenin 5.2 katını yiyor. Ortalama
gemi maliyeti 9.14 → **7.24**, yani aynı bütçe ~%26 daha çok gemi.

**Neden bant değil kuvvet yasası:** bant sınırları ("%20 hafif / %45 orta /
%35 ağır") tehdit puanları değiştiği anda kırılır — Bariyer 3→7, Armored 7→9
daha yeni oldu. Kuvvet yasası havuz büyüdükçe kendini ayarlar ve tek alandır.
Bantın tek gerçek üstünlüğü, ağırlara bugünkünden DAHA ÇOK bütçe payı
verebilmesi: kuvvet yasasıyla bütçe payı en fazla maliyetle orantılı olabilir,
üstüne çıkamaz.

**İleride alfa dalga başına ezilecek** ve levelin karakteri olacak: yüksek alfa
(~2) aynı bütçeyi ~450 gemiye çevirir (**cümbüş**), negatif alfa az ve ağır bir
duvar kurar. Negatif ucun şu anda karşılığı yok — havuzun en pahalısı Kaleci
(27) olduğu için "seyrek ve ağır" bir dalga kurulamıyor. Ağır zırhlı tipin
gerekçesi süs değil, yapısal olarak budur.

### Tehdit Puanı — Formül

`threatScore` oyunun en çok iş yapan sayısı: **dalga bütçesini** harcar
(`ChapterManager.FillByBudget`), **geliri** belirler (`threatScore × dropPerThreat`)
ve **serbest modun rampasını** ilerletir. Uzun süre elle konmuş sezgisel
sayılardı ve ölçünce tutarsız oldukları görüldü — neredeyse yalnızca YETENEĞİ
fiyatlıyor, dayanıklılığı hiç saymıyorlardı:

- **Bomber:** 10 HP, 1.11 DPS → tehdit **10**. Oyunun en kırılgan gemisi,
  Swarm'la aynı statta ama on katı fiyatta.
- **Armored:** raylı topa karşı 267 efektif HP → tehdit **4**. Kaleci'den
  sonraki en dayanıklı gemi, Kaleci'nin beşte biri fiyatta.
- **Bariyer:** ortalama 285 efektif HP → tehdit **3**.

Formül artık açık:

    tehdit = dayanıklılık × (DPS + 1) + yetenek

**dayanıklılık** ve **DPS** Swarm'a normalize edilmiş oranlardır (Swarm = 1).
Sonuç, toplam 127'de kalacak şekilde ölçeklenir (k ≈ 0.234) — böylece tabloyu
düzeltmek gelir eğrisini ve dalga büyüklüklerini KAYDIRMAZ, yalnızca aralarındaki
dağılımı düzeltir.

**Dayanıklılık dirençlerden türer**, ham HP'den değil: gövde ve kalkanın üç
silah tipine karşı efektif HP'sinin geometrik ortalaması. Ham HP kullanmak tam
olarak Armored hatasını üretiyordu.

**Çarpım, toplam değil.** Dayanıklı VE vurucu bir gemi, ikisinin toplamından
fazlasıdır: uzun yaşadığı için toplam verdiği hasar da o kadar büyür. `+1`
sıfır hasarlı gemiyi (Bariyer) formülden düşürmemek için: hasarı olmayan bir
engel de temizlenmesi gereken bir şeydir, ama yalnızca dayanıklılığı kadar.

**Yetenek puanı elle ve gerekçelidir** — üç kalemden oluşur:

| Kalem | Ölçüt | Alanlar |
|---|---|---|
| Özel yetenek | mekaniğin kendisi | Bomber +6 (kalkan bypass), Onarıcı +7 (alan iyileştirme), Karıştırıcı +5 (enerji kısar), Hayalet +4 (vurulamazlık), Bölünen +4 (ikiye ayrılır), Sülük +4 (yapışır), Bariyer +3 (ateş hattı), Bomb Runner +3 (PD talebi), Kaleci +3 (zırh 12), Armored +2 (direnç primi), Obüs +1 (zırh 3) |
| **Menzil** | `fireRange`, Swarm'ın 6.5'ine göre | Obüs +3 (10.5 — ekran dışından döver) |
| **Manevra** | `hız × çeviklik`, Swarm'ın 4.5'ine göre | Avcı +3 (12.4), Sülük +1 (7.3) |

Menzil ve manevra yetenek sayılır çünkü ikisi de statta görünmeyen bir ISABET
maliyeti dayatır: menzil oyuncuyu ilerlemeye zorlar, manevra turretlerin ve elle
nişanın ıskalamasına yol açar. İkisi de Swarm'a GÖRE ölçülür, yani referans gemi
kendi kendine prim yazmaz.

| tip | dayanıklılık | DPS oranı | stat | yetenek | **tehdit** | (eski) |
|---|---|---|---|---|---|---|
| Swarm | 1.00 | 1.00 | 0.5 | 0 | **1** | 1 |
| Avcı | 1.43 | 1.90 | 1.0 | +3 | **4** | 6 |
| Bomber | 0.57 | 1.85 | 0.4 | +6 | **6** | 10 |
| Bariyer | 16.32 | 0.00 | 3.8 | +3 | **7** | 3 |
| Shield | 6.48 | 3.33 | 6.6 | 0 | **7** | 5 |
| Sülük | 1.72 | 3.57 | 1.8 | +5 | **7** | 8 |
| Hayalet | 2.58 | 5.00 | 3.6 | +4 | **8** | 10 |
| Bölünen | 4.01 | 3.75 | 4.5 | +4 | **8** | 12 |
| Armored | 5.62 | 4.17 | 6.8 | +2 | **9** | 7 |
| Obüs | 3.43 | 6.19 | 5.8 | +4 | **10** | 9 |
| Karıştırıcı | 5.94 | 2.92 | 5.4 | +5 | **10** | 11 |
| Onarıcı | 5.15 | 2.67 | 4.4 | +7 | **11** | 13 |
| Bomb Runner | 2.00 | 20.00 | 9.8 | +3 | **13** | 12 |
| Kaleci | 12.13 | 7.33 | 23.6 | +3 | **27** | 20 |
| Muhafız | 4.01 | 0.00 | 0.9 | +7 | **8** | 10 |
| Besleyici | 3.43 | 0.00 | 0.8 | +7 | **8** | — |
| Tabya | 22.90 | 8.33 | 50.0 | +5 | **55** | — |

**Bariyer 3 → 7 bilinçli bir geri dönüştür.** Daha önce 8'den 3'e indirilmişti
çünkü 8'de bir dalganın bütçesine hiç sığmıyor ve ~level 40'a kadar hiç
çıkamıyordu. O sorunu artık `WaveData.guaranteedType` ve serbest modun kendi
kuralları çözüyor; fiyatı yapay olarak düşük tutmak gerekmiyor. 285 efektif HP
taşıyan bir gemi dalga bütçesinden bir Swarm kadar yer kaplayamaz.

**Bomb Runner'ın 20× DPS'i abartılıdır** — o sayı bomba hasarıdır (30 hasar /
2.5 sn) ve bomba VURULABİLİR. Formül onu 13'e çıkarıyor; gerçekte Point
Defence'li bir oyuncu için çok daha ucuz. Ölçülüp elle düşürülebilir.

**Kaleci 27**, formülün doğal sonucu: 12× dayanıklılık ve 7× hasar çarpılıyor.
Bir dalga bütçesi 27'ye ancak çok geç ulaşır, ama bölüm 10'un tanıtılan tipi
olduğu için `guaranteedType` onu her levelde sahneye koyar.

### Normal Düşman Gücü — Denge r19

**Boss ile normal gemi arasındaki uçurum daraltıldı.** Ölçülmeden önceki
gözlem (oyuncudan): oyundaki tek zorlayıcı faktör boss'lardı; normal gemiler
çok hızlı ölüyor ve hasar veremiyordu.

| Tip grubu | HP | Hasar |
|---|---|---|
| Bölüm 1–3'te tanıtılanlar (Swarm, Armored, Shield, Bariyer) | ×1 | **×2** |
| Bölüm 4+ tanıtılanlar (diğer 13 tip) | **×2** | **×2** |
| Boss ve hardpoint'ler | ×1 | ×1 |

Çarpanlar `BalanceConfig` ("Normal Düşman Gücü"), uygulandıkları yer tek inşa
yolu (`EnemySpawner.ApplyScaling`) — tipin fabrika değerleri değişmedi, yani
aşağıdaki tehdit tablosunun "dayanıklılık / DPS" sütunları ESKİ statları
gösterir. Boss dronları da bu yoldan geçtiği için güçlendi.

**Tehdit puanları formülden yeniden hesaplandı** (aynı referans: eski Swarm = 1):
Swarm 1, Avcı 6, Bomber 7, Bariyer 7, Muhafız/Besleyici 9, Sülük 11, Shield 12,
Armored 14, Hayalet 17, Bölünen 20, Onarıcı 22, Karıştırıcı 24, Obüs 26,
Bomb Runner 41, Kaleci 92, Tabya 194. (Aşağıdaki tablo r18 öncesidir.)

**Tehdit enflasyonu** (`threatInflationByChapter`): puanlar büyüyünce dalgadaki
ortalama gemi maliyeti bölüm havuzuna göre şu oranda arttı (kompozisyon alfası
0.5 ile hesaplandı):

| Bölüm | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|
| Enflasyon | 1.00 | 1.16 | 1.26 | 1.46 | 1.28 | 1.37 | 1.55 | 1.61 | 1.85 | 1.94 |

- Dalga bütçesi bununla **çarpılır** (`ThreatBudget`) → gemi SAYISI eskisi gibi.
- Normal düşmanın drop'u bununla **bölünür** (`EnemyBot`, `EnemySpawner.EconomyInflation`)
  → gelir eskisi gibi. Bölünmeseydi bütçe artışı geliri de katlar, oyuncu da
  aynı oranda güçlenir ve zorluk artışının yarısı kaybolurdu.
- Boss primi etkilenmez (boss güçlenmedi).
- **Serbest mod:** enflasyon rampanın denk levelinin bölümünden. Bütçe ve
  tehdit tavanı (tip kilidi + valf) onunla çarpılır, rampaya sayılan
  temizlenen tehdit ona bölünür — rampanın hızı aynı kalır.
- **Açık:** serbest modda tip kilidi `tehdit ≤ tavan` ile açılıyor; puanların
  bir kısmı enflasyondan hızlı büyüdü (Obüs 10 → 26, tavan en fazla ×1.94),
  yani bu tipler serbest modda eskisinden geç açılır.

### Zırhlı Tipler — Tabya ve Muhafız

Levelden gelen taban zırh kaldırıldığında (bkz. "Düz Düşman Statı") zırh
eşiğinin geç bölümlerdeki işi boşta kaldı: 13 tipin 10'u zırhsızdı ve çok
sayıda zayıf atış yapan build'ler — tam da kalabalığın cevabı olarak eklenen
Flak ve Point Defence — cezasız güçlendi. İki tip bu boşluğu kapatır, ikisi de
FARKLI bir iş yapar. Tanıtılan tip değiller, havuzlara eklenirler.

| | Tabya | Muhafız |
|---|---|---|
| Tehdit | **55** | **8** (eskiden 10) |
| HP / zırh | 400 / **20** | 70 / 2 |
| Davranış | mevzi tutar (HoverFire), top 30 hasar / 6 sn | silahsız destek — bkz. "Destek Gemileri" |
| Havuzda | 8. bölümden (level 71) | 6. bölümden (level 51) |
| Sınadığı | atış başına hasar | öncelik hedefleme |

**Tabya — oyunun en ağır zırhı.** Zırh 20'ye karşı 10 hasarlı raylı top atış
başına 1, Sv10 raylı top (93) 73, nükleer başlık (110) 90 geçirir. Flak (12) ve
PD (8) tabana düşer. Kaleci'den ayrışması bilinçli: Kaleci üstüne **sürer**
(Charge) ve kinetiğe dirençlidir; Tabya menzilde **durur** ve direnci yoktur —
kimliği yalnızca zırh. İkisi üst üste binseydi raylı top hiç işlemezdi.

İkinci işi yapısal: **kompozisyon alfasının AĞIR ucunu açar.** Havuzun en
pahalısı Kaleci (27) iken "seyrek ve ağır" bir dalga kurulamıyordu; 55 puanlık
bir gemi bütçenin büyük bir dilimini tek başına yer. 8. bölümde dalga bütçeleri
(~50–90) onu taşıyacak büyüklükte.

**Muhafız — zırh aurası.** Menzilindeki (4.5) DİĞER gemilere +6 zırh.
Onarıcı'nın zırh eşleniği: o HP'yi geri getirir, bu HP'nin gitmesini
zorlaştırır. Kalabalık temasıyla çarpışır: tek başına PD ve flak yemi olan bir
sürü, başında bir Muhafız varsa o silahları etkisiz kılar (PD 8 → 2, flak 12 →
6, raylı top 10 → 4). Sürü "çok sayıda kolay hedef" olmaktan çıkıp **öncelik
hedefleme sınavına** döner — Karıştırıcı'nın enerjiye yaptığını zırha yapar.

| Karar | Gerekçe |
|---|---|
| **+6, +8 değil** | +8 başlangıç raylı topunu %80 kesiyor, korunan sürüyü başlangıç donanımına karşı neredeyse ölümsüz yapıyordu |
| **Üst üste binmez** — en yüksek aura geçerli | Toplansaydı üç Muhafız aynı Swarm'a +18 verir ve onu her silaha karşı ölümsüz yapardı |
| **Kendini korumaz**, 70 HP | Öncelik hedefi olduğu açık kalmalı |
| **Süreli verilir** (0.6 sn, tazeleme 0.25 sn) | Menzilden çıkan gemi kendiliğinden kaybeder — ayrı bir "kaldır" yolu yok |
| **Aura görünür** — zırh verdiği her gemiye soluk bir ışın | Görünmeyen aura "bu neden ölmüyor" sorusunu cevapsız bırakırdı (bkz. "Destek Gemileri — görsel dil") |

Onarıcı ile Muhafız **tek tarama ve tek sayacı** paylaşır (`EnemyBot.UpdateAuras`,
`_auraTimer`): ikinci bir sayaç, kayda eklenmesi unutulacak ikinci bir alan
olurdu. Alınan aura zırhı ve kalan süresi kayda girer. Düşman bilgi kutusu zırhı
`ArmorValue`'dan okuduğu için aura bonusu orada kendiliğinden görünür.

**Tehditler formülden** (bkz. "Tehdit Puanı — Formül"); yetenek puanları mevcut
ölçekten: Tabya +5 (zırh 20; Kaleci'nin 12'si +3), Muhafız +7 (Onarıcı'nın
aurasıyla aynı).

**Tabya'nın skin'i yok** — prosedürel dikdörtgenle çiziliyor. Muhafız'ınki var
(bkz. "Destek Gemileri"). **Oyunda denenmedi.**

### Düşman Tier'ları — Tasarım Kararları (denge r14)

Aynı tipin güçlü sürümleri. Davranış, hız ve çeviklik AYNI; değişen
dayanıklılık, hasar ve zırh. Sahibi `EnemyTier`.

| Tier | Ad | HP / kalkan | Hasar | Zırh | Tehdit | Renk |
|---|---|---|---|---|---|---|
| T1 | — | ×1 | ×1 | +0 | ×1 | tipin kendi rengi |
| T2 | Zırhlı | ×1.8 | ×1.3 | +1 | ×2.3 | bronz |
| T3 | Ağır | ×3 | ×1.7 | +3 | ×4.7 | çelik mavisi |
| T4 | Elit | ×5 | ×2.2 | +6 | ×10 | altın |

| Karar | Gerekçe |
|---|---|
| Tier **kendi tehdit puanını** taşır | Dalga bütçesinden gücü kadar yer yer (daha az gemi), enkaz tehditten türediği için gücüyle orantılı düşer — ayrı bir kural gerekmedi. "Düz düşman statı" kararıyla çelişmez: o karar gizli sertleşmeye karşıydı, tier hem görünür hem dürüst fiyatlı |
| Tehdit çarpanı **kağıt tahmini** | Formül Swarm/Avcı/Armored için elle uygulanıp ortalandı. `enemy_spawn` / `enemy_death` `tier` taşır — ölçünce tip başına düzeltilir |
| Zırh eki **küçük** (+1/+3/+6) | Swarm T4'e +9, başlangıç topunu atış başına 1'e düşürüp gemiyi ölümsüz yapardı |
| **Ağır tipler** (taban tehdit ≥ 50 — r19'da 20'den; Kaleci, Tabya) en fazla **T2** | Kaleci T4 1.000 HP, 18 zırh — dalga değil duvar |
| **Boss ve boss dronları** tier almaz | Boss kendi eğrisiyle büyüyor |
| Destek gemileri ve Bariyer için **ayrı kural yok** | Silahsızlar, hasar çarpanı boşa düşer; aura gücü çarpılmaz — yalnızca HP ve zırh büyür |
| Tier **tip seçildikten SONRA** zarla atılır | Havuza ayrı tip olarak girselerdi dağılımları kompozisyon alfasına karışır, ayarlanamazdı. Tier kalan bütçeye sığmazsa alt tier'a iner |
| **Tanıtım leveli** (bölümün 1.) ve garanti tip tier'sız | Oyuncu tipi önce sade hâliyle öğrenir |
| Bölünen'in parçaları **tier'ı taşır** | T3'ten T1 parça çıkması bölünmeyi bir dönüşüm yapardı |

Zar tablosu (`EnemyTier.DistributionFor`), serbest modda rampanın denk geldiği levelden:

| Bölüm | T1 | T2 | T3 | T4 |
|---|---|---|---|---|
| 1–3 | %100 | — | — | — |
| 4–5 | %80 | %20 | — | — |
| 6–7 | %60 | %30 | %10 | — |
| 8–9 | %40 | %35 | %20 | %5 |
| 10 | %25 | %35 | %25 | %15 |

**Görünüş:** siluet aynı, zırh plakaları tier renginde. Sprite'lar ELLE
çizilmez: `Tools/SkinGen/tiers.js` her düşman sprite'ını aynı poligonlarla,
paletin zırh rolleri (kanat, kenar, koyu panel) tier rengine çevrilmiş olarak
yeniden çizer; gövde, ışık ve sensör lensi tipin kimliği olarak kalır. 16 tip ×
3 = 48 sprite, anahtar `enemy.<tip>.t2…t4`, bulunamazsa tabana düşer. Her gemi
paletini `pal` alanında taşır; rol, parçanın renk NESNESİyle tanınır.

Gövdenin altında **tier − 1 kadar chevron** (`TierMarker`, dönmez): renk
körlüğü ve kendi rengi tier rengine yakın tipler (altın T4 ile sarı Avcı /
Muhafız) için. Tier renkleri iki yerde yazılı — `tiers.js` ve
`EnemyTier.ColorOf` — ve aynı kalmalı.

**Kayıt:** tier ölçeklenmiş verinin içinde (`EnemyState.dataJson`). Henüz
doğmamış kollar tip ADIYLA yazıldığı için tier ada eklenir ("Swarm#3",
`EnemyTier.Encode`); yazılmasaydı kaydet/aç ile düşman zayıflatılabilirdi.
Kaydet → yükle → kaydet testi level 52, 82, 95'te tier'lı düşmanlarla birebir.

**Oyunda denenmedi.** Tier sprite'ları oyunda görülmedi; bakılacaklar: tier
okunuyor mu, chevron gövdeye çok mu yakın, Bariyer T4 (tehdit 70, kalkan ×5)
geç bölümde bir duvar mı.

### Destek Gemileri — Muhafız ve Besleyici

İki SİLAHSIZ gemi, ikisi de başka bir gemiyi güçlendirir. Muhafız ilk hâlinde
zayıf lazerli bir HoverFire gemisiydi; tehdidinin tamamı zaten aurasıydı ve
silah yalnızca onu ateş hattına sokuyordu. Besleyici onun kalkan eşleniği.

| | Muhafız | Besleyici |
|---|---|---|
| Tehdit | **8** | **8** |
| HP / zırh | 70 / 2 | 60 / 0 |
| Etki | menzildeki (4.5) DİĞER her gemiye **+6 zırh** | 2 sn'de bir dalga; ulaştığı kalkanlı gemiyi **maks. kalkanının %20'si** kadar doldurur |
| Kimi korur | destek olmayan her gemiyi | yalnızca KALKANLI gemileri (Kalkan, Karıştırıcı, Bariyer) |
| Havuzda | 6–10. bölüm | 6, 7, 8, 10 — 9. bölümde kalkanlı tip yok |

**Hareket — `EnemyMovementKind.Support`** (`EnemyBot.UpdateSupport`):

| Durum | Davranış |
|---|---|
| Korunacak gemi var | En yakınına bağlanır, onun oyuncuya göre **arkasında** (1.8 birim) durur; burnu korunana dönük |
| Yalnız | Oyuncudan en az 10 birim uzağa çekilir, alanda kalır, yavaşça yana kayar (genlik 2, periyot 10 sn); burnu oyuncuya dönük |

- **Bağ yapışkandır:** korunan ölene kadar hedef değişmez. Her taramada en
  yakını seçseydi iki gemi arasında gidip gelir, hiçbirinin arkasında duramazdı.
- **Çekilme noktası yalnız kaldığı AN bir kez seçilir** (`_retreatAnchor`, kayda
  girer). Her karede "oyuncudan uzağa" yeniden hesaplansaydı yana kayma yönü
  kendi hareketiyle döner ve gemi oyuncunun etrafında yörüngeye girerdi.
- **Oyun alanından ÇIKMAZ.** Dalga temizlenmesini engeller (`BlocksWaveClear`),
  yani oyuncu onu kovalayıp bitirmek zorunda; kaçıp kaybolsaydı leveli
  kilitlerdi. Çekilme noktası varsayılan kadrajın içinde (sağ kenar ~12.6).
- **Manevra iticili** (`omniThrust`), siperle aynı gerekçe: bir noktayı tutar,
  kavis çizmez.
- Hız 2.0 — korunana yetişebilmeli (Kalkan 2.0, Swarm 2.76).

**Dalga kuruluşu — refakat kuralı** (`EnemyTypeData.EscortSatisfied`). Destek
gemisi ancak dalgada koruyacağı biri VARSA seçilir; Besleyici için bu biri
kalkanlı olmalı. Destek gemileri refakat SAYILMAZ (`CountsAsEscort`) — iki
Muhafız birbirini koruyarak bir dalga oluşturamaz. Kampanyanın dalga dolumu
(`FillByBudget`) ve serbest mod (`RollUnlockedType`) aynı soruyu aynı yerden sorar.

**Besleyici'nin dalgası:**

| Karar | Gerekçe |
|---|---|
| Dolum hedefin **şarj gecikmesini beklemez** | Bütün anlamı bu: kalkanı dövülen gemi normalde ateş kesilene kadar şarj olmaz, Besleyici o sırada da doldurur. Kalkan kırmak bir yarışa döner |
| Etki cephe gemiye **VARDIĞI AN** | Anında değil: oyuncu dolumu dalganın gemiye değdiği anda görür. Cephe yarıçapı hem etkiyi hem görseli verir (`PulseRadius`) — ayrı yaşasalar saparlardı |
| Yolculuk **1.2 sn**, yavaşlayarak (`1−(1−x)²`) | "Çok hızlı olmayan" — radyasyon gibi yayılır, şok dalgası gibi fırlamaz |
| **Üst üste binmez** — alan gemi 1.5 sn yeni dalga almaz | Yolculuktan uzun, aralıktan kısa: tek Besleyici her dalgasında doldurur, ikincisi araya giremez. İki Besleyici bir Kalkan'ı ölümsüz yapmamalı |
| Dolan kalkanda **isabet hilali** yanar | Oyuncu kalkanın nerede olduğunu zaten o dilden okuyor |
| Aynı dalgadaki iki Besleyici senkron atmaz | Sayaç doğuşta rastgele fazla başlar |

**Bariyer + Besleyici ölçülmedi.** 170'lik kalkana her dalga 34 ekliyor
(17/sn), Bariyer'in kendi şarjı 24/sn ve 2.5 sn gecikmeli. Birlikte Bariyer'in
"boşalt, pencereyi kullan" mekaniğini kapatabilirler. Oran tip başına
ayrılmadı — önce oyunda görülecek.

**Görsel dil — iki gemi iki ayrı dil konuşur** (`SupportAuraFx`). İkisi de
"bu gemi neden ölmüyor" sorusunun cevabı ve cevaplar karışmamalı:

- **Muhafız:** zırh verdiği her gemiye soluk bir ışın huzmesi; huzmenin içinde
  gemiden hedefe akan soluk zırh ikonları (küçük arma kalkanı). Kimin
  korunduğunu TEK TEK gösterir. Bağlar aura taramasıyla (0.25 sn) kurulup kopar.
- **Besleyici:** merkezden dışa yayılan, önde bir halka ve arkasında daha silik
  ikincisi — bir dalga. Rengi düşman kalkanlarının turuncusu: doldurduğu şeyin rengi.
- **Menzil halkası ikisinde de çok soluk** (α 0.05 / 0.04; Muhafız'ınki eskiden
  0.22'ydi). Aura bir KALKAN değildir ve kalkan kabuğunun diliyle — parlak
  kenarlı daire — konuşmamalı; eski hâli bir küre kalkan gibi okunuyordu.

**Sprite'lar** (`Tools/SkinGen/enemies.js`): Muhafız ince bir gövde ve iki
yanında ona DEĞMEYEN iki kalın zırh plakası — zırhı kendine giymiyor, dışarı
uzatıyor; burundaki prizma ışınların çıktığı yer. Onarıcı'nın yuvarlak emitör
halkasından bilinçli olarak köşeli. Besleyici ortada iç içe halkalı iri bir
reaktör ve çapraz dört radyatör kanadı — dışarı bir şey YAYAN, X'e yakın,
oyundaki hiçbir gemiye benzemeyen bir siluet. Hitbox içi doluluk %74.2 / %68.6.

**Kayıt:** bağ (kimlikle), tarama sayacı, çekilme noktası, dalga sayacı ve yaşı,
alıcının kilit süresi. Salınım fazı ve yanal pay siperin alanlarını paylaşır —
iki hareket tipi aynı gemide bir arada olamaz. Dalganın aday listesi kaydedilmez,
kayıttan dönünce ilk karede yeniden toplanır. **Kaydet → yükle → kaydet testi
koşulmadı.**

**Oyunda denenmedi.**

### Zırh Eşiği — Tasarım Kararları

```
efektif = max(hasar − zırh, hasar × 0.10)
```

Zırh **atış başına** ve **dirençlerden önce** uygulanır. Sıra önemli: ters olsaydı
dirençli düşmanlarda zırh iki kez cezalandırırdı.

Neden var: gemi DPS'i silah ve turretlerin **toplamı**, maliyet ise dışbükey —
zırh olmadan çok sayıda zayıf silah, az sayıda güçlü silahı her zaman yener.
Zırh bu eşitliği bozar ve atış başına hasarı ödüllendirir. Zırh 18'e karşı
10 hasarlı bir atış 1.0, 60 hasarlı bir atış 42 geçirir.

**Turret hedeflemesi zırhı bilir** (`ITurretTarget.ArmorValue`). Zırh
`RawDamageToKill`'e gömülemez çünkü etkisi turretin atış hasarına bağlıdır;
turret `EffectiveShotDamage`'ını bildirir, `TurretTargeting` cezayı hesaplar.
Bu olmadan turret asla vuramayacağı hedefe kilitlenip mermi harcardı.

**Zırh artık YALNIZCA tipin kendi özelliğidir** (`EnemyTypeData.armor`). Levelin
taban zırhı (`LevelCurve.Armor`, 0 → 20) kaldırıldı — eğri, üssü ve alanı
silindi.

Gerekçe düz stat kararının kendisiyle aynı (bkz. "Düz Düşman Statı"): yarısı
düzleşmiş bir düşman düzleşmemiştir. Lv100'ün 20 zırhı, 10 hasarlı raylı topa
karşı **%90 kesinti** demekti — `hpGrowth`'un ürettiğinden daha büyük bir
efektif HP çarpanı. Üstelik tehdit formülünün "dayanıklılık" terimi doğrudan
efektif HP'den türüyor, yani levelle büyüyen zırh tehdit puanını her levelde
yeniden yalanlıyordu.

Eşiğin amacı — atış başına hasarı ödüllendirmek — kaybolmadı, **kompozisyona
taşındı**: baskı zırhlı tipler sahneye çıktığında gelir. Oyuncuya "aynı Swarm
gizemli biçimde sertleşti" diye değil, "artık Kaleci yolluyorlar" diye görünür.

**Zırh taşıyan tipler:** Tabya (20), Kaleci (12), Onarıcı (4), Obüs (3),
Muhafız (2) — ve Muhafız'ın aurası menzilindeki her gemiye **+6** ekler. Düz
stata geçildiği an 13 tipin 10'u zırhsız kalmış, eşik nadiren ateşlenir ve çok
sayıda zayıf atış yapan build'ler (Point Defence, Gatling, Flak) geç oyunda
belirgin biçimde güçlenmişti. İki yeni tip bu boşluğu kapatmak için eklendi
(bkz. "Zırhlı Tipler").

**Gelecek:** Büyük düşman gemilerinin attığı **area-effect bombalar** komponentlere de hasar verebilir (tasarım kararı bekliyor).

### Komponent Kataloğu — Tasarım Kararları

Tüm komponent tanımlarının tek sahibi **`ComponentCatalog`**. Önceden tanımlar hem
`ShipLoadout` hem `UpgradeUI` içinde ayrı ayrı üretiliyordu; aynı kalkanın iki farklı
adı, statı ve maliyet kaynağı vardı.

**Katman ayrımı:** `ComponentCatalog` ne var → `ShipLoadout` ne kurulu → `UpgradeUI`
nasıl gösteriliyor.

**Tek kalkan tipi.** Başlangıçta kurulu gelen kalkan mağazadakinin ta kendisidir;
ayrı bir "başlangıç sürümü" yoktur. Enerji sistemi olduğu için kristalle alınır.

**Bedava başlangıç komponentleri normal `sellValue` taşır** — oyuncu bedava geleni
satıp yerine başka bir şey kurabilsin diye bilinçli. Stratejik esneklik.

**Tier zinciri yok, her komponentin tek sürümü var.** Değerler eski zincirin ORTA
halkasından (Mk2) alındı; tier'ların taşıdığı güç stat eğrisine devredildi.

| Komponent | Kaynak | Fiyat | Sv0 | Sv10 (×9.31) | Statlar |
|---|---|---|---|---|---|
| Kalkan Jeneratörü | Kristal | 45 | 100 kalkan, 1.8 şarj | 931, 16.8 | Max Kalkan · Şarj Hızı |
| Enerji Jeneratörü | Metal | 65 | 18 üretim | 168 | Üretim · **Kapasitör** |
| Onarım Birimi | Metal | 55 | 4.0 tamir | 37 | Tamir Hızı · **Zırh** · **Gövde** |
| Depo | Metal | **50** | +900 metal / +350 kristal | +8.381 / +3.259 | Kapasite |
| Hangar | Metal | 20 | 1 toplayıcı, 0 savaşçı | — | 7 iz (bkz. HangarComponent) |
| Raylı / Enerji Turret | Metal | 22 | DPS 6 | DPS 56 | Hasar · Ateş Hızı · Menzil (Sv5) |
| Füze Turret | Metal | 28 | DPS 6 | DPS 56 | Hasar · Ateş Hızı · Menzil (Sv5) |

Eski tavanla karşılaştırma (Mk3 × 1.25⁸ = ×5.96 → Mk2 × 1.25¹⁰ = ×9.31):
kalkan 1013 → 931, jeneratör 167 → 168, onarım 41.7 → 37.3. Tavan neredeyse
yerinde kaldı; kaybolan şey tier basamakları oldu.

**Depo kapasitesi zincirin ÜSTÜNDEN alındı**, ortasından değil: tavan en pahalı
yükseltmeyi tutabilmek ZORUNDA. Sv10 kalkan yükseltmesi 6.164 kristal tutuyor;
200 tabanlı bir depo maxlansa bile 1.912 tutardı, yani sistem kilitlenirdi —
para birikir ama tavana çarpıp yanardı. 350 tabanla maxlanmış tek depo 3.259,
iki depo 6.568 tutar.

Depo hem FİYAT hem stat olarak kasten ucuzdur (50 metal): bir güç yükseltmesi
değil, başka yükseltmelerin ön koşuludur. Pahalı olsaydı oyuncu, ilerlemesini
açan şeyi satın alabilmek için ilerlemesi gereken bir kısır döngüye girerdi.

**Depo komponenti.** Kaynak tavanı artık sabit değil: `ResourceInventory` taban
kapasiteyi (150 metal / 100 kristal) kurulu depoların toplamıyla topluyor. Yıkılan
veya deaktif olan depo kapasite vermez — hasar almak biriktirdiğin kaynağı da yakar.

Kapasite kilidi bilinçli ve artık ilerlemenin ana kapılarından biri: ilk birkaç
stat seviyesi taban tavanla (150 metal / 100 kristal) alınabilir, sonrası için
önce depo kurmak, sonra deponun kapasitesini yükseltmek gerekir.

**Kapasitör — jeneratörün ikinci izi.** `EnergyBus`ın tamponunu (max enerji)
büyütür. Üretim AKIŞI, kapasitör STOKU belirler ve ikisi farklı sorunları çözer:
turretlerin aynı anda ateşlemesi, plazma şarjı ve kalkan boost'u anlık olarak
üretimin çok üstünde enerji ister — tampon boşsa o atışlar hiç yapılamaz.
Üretimi yükseltmek bunu da çözer ama çok daha pahalıya; tampon dar bir cevaptır.

**Her seviye tamponu ikiye katlar** (`capacitorStatStep = 2.0`, denge r15; önce 1.5) — oyundaki tek
statStep istisnası ve bilinçli. Sebep: kapasitör bir AKIŞ değil STOK. Üretim
tüketimle yarışır (statStep 1.25'e karşı energyGrowth 1.30) ve o yarış
dengelidir; tampon o yarışa hiç girmez, yalnızca ne kadar süre burst
yapabildiğini belirler. 1.25 ile ilk seviye 98 metala **+6 enerji** veriyordu,
yani oyundaki en zayıf yükseltmeydi.

    bonus(L) = tabanTampon × (2^L − 1)

Taban EnergyBus'tan OKUNUR, sabit yazılmaz — "her seviye +%50" ifadesi taban
kapasite değiştiğinde de doğru kalsın diye.

**Maliyeti jeneratörün ÜRETİM izinin yarısıdır** (`capacitorStatCostFactor`
= 0.5). İkisi aynı tabanı paylaşıyordu ama aynı şeyi satmıyorlar: üretim her
saniyeye dokunur, tampon yalnızca BURST anlarına. Aynı fiyata üretim almak
neredeyse her zaman daha doğruydu — yani tampon bir seçenek değil, tuzaktı.

| Sv | Max enerji | O seviyenin fiyatı | (eski) |
|---|---|---|---|
| 0 | 50 | — | — |
| 1 | 100 | **49** | 98 |
| 5 | 1.600 | **363** | 726 |
| 10 | 51.200 | **4.442** | 8.883 |

İzi sonuna kadar götürmek 11.200 metal — kampanya gelirinin (~45.800) dörtte
biri. Eskiden 22.400'dü, yani tek başına gelirin yarısı.
Sv10 tamponu, Sv10 jeneratörün ~5 dakikalık tam üretimini depolar (1.5 ile 17 sn'di).
**Oyunda denenmedi** — geç seviyeler pratikte sınırsız tampon demek; Sv5 (1.600)
zaten bütün burst ihtiyacını karşılıyor olabilir.

Büyüme seviye içinde çarpımsal, **jeneratörler arası toplamsaldır** (zırh iziyle
aynı gerekçe): çarpımsal olsaydı ikinci jeneratör birincinin katı kadar tampon
üretir ve tek doğru oyun "hepsini jeneratörle doldur" olurdu.

**Gövde — onarım biriminin üçüncü izi** (anahtarı tarihsel olarak `armor`;
kayıtlarda o adla durur, ekranda eskiden "Zırh" yazıyordu). Ana geminin
`maxHullHP`'sini yükseltir.
Onarım birimine bağlanması tematik değil yapısal: gövde bakımı zaten o modülün
işi ve zırh aynı slotta tamir hızıyla rekabet ediyor — "daha çok HP" ile "HP'yi
daha hızlı geri kazan" arasında gerçek bir seçim doğuyor. Bonuslar **toplanır**,
çarpılmaz (`base × (1.25^sv − 1)` her birim için ayrı ayrı): çarpılsaydı ikinci
onarım birimi birincinin katı kadar değer üretir ve tek doğru oyun "hepsini
onarım birimiyle doldur" olurdu. **Denge r19:** etki ×1.5 (`hullBonusScale`, Sv10
gövdesi 200 → 2.693; eskiden 1.862) ve maliyet çarpanı ×3 → **×2** — ileri oyunda
gemi çok hızlı ölüyordu. Eski gerekçe: doğrudan hayatta kalma
satın alan bir iz, diğerleriyle aynı tabandan başlamamalı.

**Zırh — onarım biriminin ikinci izi** (`plating`, denge r10). Gövdeye gelen
her isabetten sabit hasar düşer, düşmanlardaki eşiğin aynısı:
`max(hasar − zırh, hasar × 0.10)`, seviye başına **+0.5**. Işınlarda oran olarak
(`BeamArmorEfficiency`, `PlayerShip.TakeDamage(beamDps)`).

| Zırh seviyesi | 2 (zırh 1) | 4 (zırh 2) | 6 (zırh 3) |
|---|---|---|---|
| Swarm (3) | 2 | 1 | 0.3 |
| Avcı (4) | 3 | 2 | 1 |
| Armored (15) | 14 | 13 | 12 |
| Tabya / bomba (30) | 29 | 28 | 27 |

Kalabalığın cevabıdır, ağır tipleri önemsizleştirmez — oyunun "bazı anlarda
geçici olarak aşırı zorlaşması" çok sayıda küçük isabetten geliyordu.

| Karar | Gerekçe |
|---|---|
| **Yalnızca gövde**, kalkandan sonra | Komponentlere işleseydi Bomber (2) ve Sülük (3) zırh 2'de etkisiz kalır, Point Defence talebi ortadan kalkardı |
| Birden fazla birimde **en yüksek** geçerli | Toplansaydı iki birim Swarm'ı hiç hasar veremez yapardı |
| **Yalnızca BİR birim** zırh taşıyabilir (`CanTakePlating`) | En yüksek geçerli olduğu için ikinci birime basılan zırh hiçbir şey yapmazdı; iz orada hiç listelenmez. Zırhlı birim satılınca yeniden açılır |
| Çalışmayan birimin zırhı sayılmaz | Gövde bakımını yapan modül çalışmıyorsa kaplama da tutmaz |
| Maliyet çarpanı **×2** (`platingStatCostFactor`) | Gövde izinden ucuz: ağır toplara karşı genel bir hayatta kalma satmıyor |

**"Enerji Verimi" izi kaldırıldı** — Zırh onun yerine geldi. Yalnızca birimin
tamir sırasında çektiği 1 enerji/sn'yi azaltıyordu (Sv10'da bile 0.89/sn
tasarruf), üstelik en yüksek iz olduğunda komponentin kayıtlı tüketimini
(2.5 × 1.3^sv) büyütüyordu: Sv1 0.75/sn fazla yakıp 0.2/sn tasarruf ediyordu —
yani net zarar eden bir yükseltmeydi. Kayıtlardaki seviyeleri iadesiz DÜŞER
(`ComponentCatalog.IsRetiredStat`).

**Onarım birimi boştayken enerji çekmiyor.** Enerji isteği eskiden hedef
aranmadan ÖNCE yapılıyordu: tamir edilecek bir şey yokken de saniyede 1 enerji
yanıyordu.

### Yükseltme Sistemi — Tasarım Kararları

**TEK EKSEN: stat seviyeleri (0–10).** Tier zincirleri kaldırıldı.

Neden: iki eksen aynı şeyi — güç — iki farklı fiyat eğrisiyle satıyordu ve
"önce hangisini alayım" sorusunun her zaman tek bir doğru cevabı vardı (tier
ucuzdu, stat pahalı). Karar gibi görünen ama karar olmayan bir seçim. Daha
önce bir kez kaldırılıp geri alınmıştı; o seferki gerekçe "upgrade ekranı 9
tane tek-butonluk Yükselt'e indi" idi. Bu sefer derinlik başka yerden geldi:
tavan 8'den **10**'a çıktı, onarıma **Zırh**, depoya **Kapasite** izi eklendi.
Silah tipleri ve turret uzmanlaşmaları zaten duruyor — onlar güç değil
KARAKTER seçtiriyor, yani tier değiller.

Sayıların sahibi `BalanceConfig`.

| Ayar | Değer | Not |
|---|---|---|
| `MaxStatLevel` | **10** | eskiden 8; tier'ların gücü buraya devredildi |
| `statStep` | 1.25 | seviye başına güç (sabit) |
| `statCostGrowth` | **1.65** | seviye başına maliyet; eskiden 2.5 |
| `armorStatCostFactor` | 3.0 | zırh izinin maliyet çarpanı |
| `capacitorStatCostFactor` | **0.5** | kapasitör izi — tampon üretimin yarı fiyatına |
| `sellRefundRatio` | 0.40 | kurulum + stat harcamasının iadesi |
| `energyGrowth` | 1.30 | seviye başına enerji tüketimi |

**Neden 2.5 değil 1.65:** 10 seviye ile 2.5 tutulamazdı. Taban 60'la Sv10 tek
başına **230.000** kaynak eder; kampanyanın TOPLAM geliri ise ~45.700. Son
seviyeler var ama alınamaz olurdu — tavanı yükseltmenin bütün anlamı kaçardı.
Fayda seviye başına sabit ×1.25, maliyet ×1.65 olduğu için maliyet faydadan
hâlâ çok daha hızlı büyür; istenen buydu.

| İz | Taban | Sv1 | Sv5 | Sv10 | Sonuna kadar toplam |
|---|---|---|---|---|---|
| Turret hasar/ateş | 33 | 33 | 245 | 2.991 | 7.543 |
| Silah hasar (raylı, r18'de yarıya indi) | 23 | 23 | 170 | 2.085 | 5.258 |
| Kalkan (kristal) | 68 | 68 | 504 | **6.164** | 15.542 |
| Jeneratör üretim | 98 | 98 | 726 | 8.883 | 22.400 |
| Onarım → **Gövde** (×2, r19) | 83 | 166 | 1.231 | 15.047 | 37.943 |

Referans: Lv100'de bir levelin geliri ~2.070. Yani son stat seviyesi geç bir
levelin 1.5–3 katı gelir eder; zırhın sonu kasten ulaşılamaz bir anıt.
Odaklanmış bir build kampanya boyunca 2–4 izi sonuna kadar götürebilir.

**Kristal en dar kaynak.** Kalkan izi tek kristal harcayan komponent ve Sv10'u
6.164 tutuyor; kristal geliri ise yalnızca kalkanlı düşmanlardan ve %25'lik
asteroit şansından geliyor. Ölçülecek ilk şey bu.

**Neden 1.5 değil 1.25:** turret ve ana silahta hasar **ve** ateş hızı ikisi de
DPS'e çarpımsal giriyor. 1.5 ile Lv5/Lv6 demek `1.5^11 = 86×` demekti; ölçülen
oyuncu üstünlüğü kampanya boyunca 4.5× → 26.5×'e kayıyordu. İlk 25 level
sağlamdı, kırılma 50'den sonra başlıyordu.

| Level | 1 | 25 | 50 | 75 | 100 |
|---|---|---|---|---|---|
| `statStep = 1.5` (eski) | 4.5 | 3.9 | 11.1 | 21.0 | **26.5** |
| `statStep = 1.25` (şimdi) | 4.5 | 3.2 | 4.4 | 4.9 | **4.3** |

Simülasyon "en ucuz statı al" davranışı ve %100 isabet varsayar; mutlak
değerler değil, **eğrinin şekli** güvenilirdir.

**Düzeltilen üç hata:**

Tier'lar kalkınca iki eski hata da konusuz kaldı: stat seviyelerinin tier
yükseltmesinde silinmesi ve "Mk1'de statları maxla, sonra tier atla" istismarı.
`ComponentDefinition.statCostBase` duruyor ama artık zincirin son halkasına
değil, komponentin kendi fiyatına (×1.5) dayanıyor.

**Satış iadesi stat harcamasını da kapsar.** Eskiden yalnızca `sellValue`
dönüyordu: kalkana binlerce kristal stat basıp satan oyuncu 18 kristal alıyordu.
Artık `(kurulum + stat harcaması) × 0.40`, ve stat başına maliyet çarpanı
(zırhın ×3'ü) iadeye de yansır. Sat butonu tutarı gösterir.

### Enerji Bütçesi — Tasarım Kararları

`EnergyBus`ın üretim/tüketim muhasebesi uzun süre yazılıydı ama **kapalıydı**:
her komponent `Awake`'de `energyConsumption = 0f` yapıyordu, dolayısıyla
`TotalConsumption` her zaman sıfırdı. Artık besleniyor.

```
tüketim = baseEnergyCost × 1.30^(en yüksek stat seviyesi)
```

**En yüksek seviye kullanılır, toplam değil.** Toplama bağlansaydı yedi izli
Hangar, iki izli turretten katbekat fazla enerji yerdi; oysa ikisi de "aynı
derecede yükseltilmiş". Yan etkisi bilinçli: geride kalan bir izi yükseltmek
bedavadır, en yüksek izi zorlamak enerji ister.

| Aşama | Üretim | Tüketim | Net |
|---|---|---|---|
| Başlangıç (Jeneratör + Kalkan + Hangar) | 18.0 | 5.0 | +13.0 |
| Sv10 jeneratör | 168 | — | — |
| Sv10 kalkan | — | 48.3 | — |
| Sv10 turret | — | 13.8 | — |

Tavanda bir maxlanmış jeneratör kabaca **bir kalkan + iki turret** besler.
Tier'lar kalktıktan sonra bu tablo yeniden ölçülmedi — başlangıç eskisinden
rahat (Mk1 yerine Mk2 değerleriyle başlanıyor), tavan ise neredeyse aynı yerde.
**Test edilecek.**

**Enerji yetersizliği kaynak yetersizliğinden AYRI gösterilir** — ikisi aynı gri
butonla anlatılsaydı oyuncu jeneratörü suçlamayı akıl edemezdi. Yükseltme satırı
turuncuya döner, ek enerji yükünü (⚡) ve ne kadar eksik olduğunu yazar.

Kapı hem stat hem tier yükseltmesinde, hem de kurulumda uygulanır; kaynak
kontrolünden ÖNCE — kaynağı harcayıp enerjiye takılmak kötü bir sürpriz olurdu.

### Kayıt ve Level Seçimi — Tasarım Kararları

100 level tek oturumda oynanamaz; kayıt olmadan eğrinin ikinci yarısı test bile
edilemez.

- **İki katman:** level BAŞI kaydı (PlayerPrefs, level sınırında yazılır) ve
  DÜNYA kaydı (dosya, sahnenin tamamı — bkz. "Tam Kayıt"). Ölünce dünya kaydı
  silinir ve son tamamlanan levele dönülür.
- **PlayerPrefs + JsonUtility, tek slot.** Prototip için yeterli; "kayıt slotu
  seçme" akışı oynanışa bir şey katmıyor.
- **Komponent tanımları runtime'da üretildiği için referansları kaydedilemez.**
  Tip + (turret ise) uzmanlaşma + (silah ise) silah tipi yazılır,
  `ComponentCatalog.Resolve` ile geri bulunur.
- **Kayıt formatı v2.** Tier'lar kaldırılınca v1 kayıtları geçersiz oldu ve
  PlayerPrefs anahtarı da değişti (`starfarer.save.v2`) — göç etmeye çalışmak
  "Mk3 kalkanım Mk1 oldu" gibi sessiz kayıplar üretirdi.
- **Kaynaklar slotlar kurulduktan SONRA yazılır** — tavan depo komponentlerine
  bağlı; önce yazılsaydı taban tavana kırpılırdı.
- **Level seçimi ulaşılmış en yüksek levelle sınırlı** ve bölüm başlarına atlar
  (1, 11, 21 …). İstenen her levele atlamak testi kolaylaştırırdı ama ilerlemeyi
  anlamsız kılardı; bölüm ortasından başlamak da o bölümün yeni düşman tipini
  tanıtan leveli atlamak demek olurdu.
- **Dünya kaydı ölümle SİLİNİR.** Kalsaydı "Devam Et" ölümden hemen önceki
  ana döndürür, ölüm bedelsiz bir geri sarmaya dönerdi. Kayıt; upgrade
  ekranındaki ANA MENÜ ile, `OnApplicationPause` ile (telefonda uygulamayı arka
  plandan kapatmak) ve `OnApplicationQuit` ile yazılır.
- **Level sınırında yazılan kayıt dünya kaydını siler** — o artık bitmiş bir
  levelin ortasını anlatıyor.
- **Yeni oyun eski kaydı HEMEN siler.** Eskiden BAŞLA kaydı silmiyor, ilk level
  sonunda üstüne yazıyordu — o ana kadar menüye dönen oyuncu "Devam Et"te hâlâ
  eski kampanyayı buluyordu. Ulaşılmış en yüksek level silinmez.
- **Zorluk kayıttan GERİ YÜKLENMEZ.** Eskiden "Devam Et" kayıttaki zorluğu
  sessizce yazıyordu; menüde Zor işaretliyken Kolay oynanabiliyordu. Seçim
  artık PlayerPrefs'te hatırlanıyor (`starfarer.difficulty`) ve menüde işaretli
  olan oynanan zorluktur. Kayıttaki `difficulty` alanı yalnızca bilgi.
  (Kayıttan dönen DÜŞMANLAR doğdukları zorluğun çarpanını taşır — sayıları
  kayıttan gelir; yeni doğanlar menüdeki zorluğu kullanır.)

### Tam Kayıt — Tasarım Kararları

Menüye dönülüp devam edilince oyun **bırakıldığı anın aynısına** döner: her
geminin pozisyonu, yönü, hız vektörü, HP'si, kalkanı, yapay zekâ fazı ve
zamanlayıcıları; uçuştaki mermiler, bombalar, ışınlar; enkaz, asteroitler,
toplayıcıların kargosu. Sahibi `WorldSave`, veri yapıları `WorldState`.

**Neden tam, neden kısmi değil:** eksik kayıt bir KAÇIŞ YOLUDUR. İlk sürüm
yalnızca rampa sayaçlarını yazıyordu; devam edince saha boş başlıyor ve bir
sonraki dalga geliyordu — kötü giden dalgayı kapatıp açarak silmek mümkündü.
Mermiler kaydedilmeseydi kalkana yaklaşan bir bombadan da aynı yolla
kurtulunurdu. Kampanyada level ortası kaydının olmamasının sebebi (kaynak
kasma açığı) da tam kayıtla ortadan kalktı: devam eden oyun kaldığı yerden
sürer, levelin başına dönmez.

**Neden dosya:** yoğun bir anda ~100 KB. WebGL'de PlayerPrefs toplamda ~1 MB ve
tek blok; `persistentDataPath` tarayıcıda IndexedDB'ye gider ve şablonda
otomatik senkron açık. Dosyalar `save/kampanya-dunya.json`,
`save/serbest-dunya.json`; simülasyon `save-sim/` kullanır (sim player'ı oyunla
aynı ürün adını taşıyor, test gerçek kaydı silerdi).

**Üç kural:**

| Kural | Gerekçe |
|---|---|
| Mutlak `Time.time` ASLA yazılmaz — kalan ya da geçen süre yazılır | Uygulama yeniden açılınca Time.time sıfırdan başlar; mutlak değer silahı dakikalarca susturur ya da her şeyi aynı anda tetiklerdi |
| Nesneler arası referans KİMLİKLE yazılır (0 yok, -1 ana gemi; komponent = slot+1) | Hedef, formasyon, toplanan enkaz, güdümlü füzenin hedefi |
| Her sınıf KENDİ durumunu yazar ve okur (`CaptureState` / `RestoreState`) | Alanlar private kalır; kayıt sistemi sınıfların içini bilmez |

**Kayıt için değişen dört yapı** — hepsi davranışı korur, yalnızca durumu
okunur kılar:

| Önce | Sonra | Neden |
|---|---|---|
| `Destroy(go, ömür)` (mermi, bomba) | `lifeTime` alanı + Start'ta Destroy | Gecikmeli Destroy'un kalan süresi okunamaz |
| Coroutine (turret şarjörü, boss ölüm sekansı, dalga/level arası bekleme) | Sayaç | Coroutine'in ilerlemesi kaydedilemez |
| Kalkan yeniden aktifleşmesi animasyon callback'ine bağlı | Jeneratör süreyi kendisi sayar | Callback beklenen bir an kaydedilemez |
| Serbest mod durumu spawner'ın ilk Update'inde uygulanıyordu | `ResumeFreeRun` anında uygular | Geri yüklenen dünya bir kare sıfır sayaçlarla yaşıyordu |

**İki aşamalı geri yükleme.** Önce bütün nesneler kurulup kimlik tablosuna
yazılır, sonra referanslar çözülür. Kurulumunu Start'ta yapan sınıflar
(`EnemyBot`, `BossShip`, `Asteroid`) kayıttaki hâli Start'ın SONUNDA uygular —
önce uygulansaydı Start tam HP, rastgele ateş sayacı ve yeni yaklaşma açısıyla
üstüne yazardı. Son adım `WorldRestoreFinisher`'dır (yürütme sırası −10000):
bütün Start'lar bitmiş, hiçbir nesne henüz Update çalıştırmamıştır. Işınlar
(namlular Start'ta kuruluyor), silah beklemesi (mutlak zamana karşı) ve
`Random.state` orada kurulur.

**Ölçeklenmiş düşman verisi olduğu gibi yazılır** (`JsonUtility.ToJson`),
tip adından yeniden türetilmez: düşman doğduğu levelin ve zorluğun
çarpanlarını taşır. İki tuzak: JsonUtility `ScriptableObject`'in ADINI yazmaz
(ayrı alan) ve nesne referanslarını örnek kimliğiyle yazar — o kimlik yeniden
açılışta geçersiz, hatta başka bir nesneye denk gelebilir. Tek referans alanı
`splitInto` fabrikadan (`EnemyTypeData.ByName`) yeniden bağlanır. Boss'un
tanımı addan kurulur (`BossShipData.ForName` — drone havuzları referans), SAYILARI
kayıttan ezilir.

**Kayıt telemetriye yazılmaz.** Geri kurulan düşman `enemy_spawn`, geri kurulan
enkaz `resource/dustu` üretmez — yazılsaydı tehdit ve gelir ölçümü aynı şeyi
iki kez sayardı. Bu yüzden `EnemySpawner.Rebuild` ve `Debris.Rebuild` ayrı yollar;
tek inşa yolu (`EnemySpawner.Build`) ortak.

**Bilerek kaydedilmeyenler:** görsel efektler (kıvılcım, patlama, parlama);
asteroidin kaya DOKUSU (her asteroit rastgele çizilir — boyut, HP, konum
aynı, doku farklı); oyuncunun basılı tuttuğu girdi (sürekli lazer, plazma
şarjı — menüye dönülürken zaten iptal); bölüm geçiş anlatımının içindeki yer
(geçiş baştan oynar).

**Kaydet → yükle → kaydet testi** (`SaveRoundTrip`, simülasyonda
`--kayit-testi kampanya|serbest --kayit-ani S`). Koşu belirtilen anda dünyayı
yazar, sahneyi yeniden yükler, "Devam Et" yoluyla geri yükler ve hiçbir nesne
Update çalıştırmadan dünyayı YENİDEN yakalar; iki JSON satır satır
karşılaştırılır (sayılar 1e-3 toleransla). Kayıt ~25 sınıfa dağılmış ~150 alan:
sonradan eklenen ve kayda eklenmeyen bir alan çökme üretmez, devam edilen
oyunda sessizce yanlış davranır. Bu test onu yakalamanın tek yolu.

**KURAL: bir sahne sınıfına durum taşıyan bir alan eklendiğinde kayda da
eklenir ve bu test koşulur.**

**Testin yakaladığı geri yükleme hataları** (üçü de oyunda görülemeyecek kadar
küçüktü, ama "dünya kayıttaki anda durur" iddiasını yanlışlıyordu):
- Geri yükleme karenin ortasında çalışıyor (menü coroutine'i). Aynı karenin
  LateUpdate'inde hareket modeli bir kare ilerliyor, bitirici bir SONRAKİ
  karede çalışıyordu: yaş +1/60 sn, gemiler birkaç yüzde birim kaymış.
  Geri yükleme süresince `Time.timeScale = 0` ve hareket modeli
  `WorldSave.IsRestoring` iken entegrasyon yapmaz — timeScale tek başına
  yetmedi, çünkü o karenin deltaTime'ı zaten hesaplanmıştı.
- Namlunun dünya açısı gövdenin yönünden ÖNCE yazılıyordu; gövde dönünce
  çocuk namlu da kayıyordu.
- `splitInto` JSON'a örnek kimliğiyle yazılıyordu — yazılmıyor artık.

**Test sonucu** (8 senaryo, hepsi birebir): level 1, 10 (boss + hardpoint'ler),
21, 31, 61, 81 (bölünen), 91 ve serbest mod. **Sınanmamış kalanlar:** sahte
oyuncu savaşçı hangarı satın almadığı ve test anlarında sahnede bulunmadıkları
için savaşçılar, bombalar, lazer ve plazma ışınları, boss ölüm sekansı ve
bölüm geçişi sırasındaki kayıt. Kodları yazılı, test edilmedi.

Kaydın yakaladığı iki mevcut hata düzeltildi:
- `TurretController.RebuildVisual` bütün çocukları siliyordu — komponentin
  konum halkası ve HP barı dahil. Uzmanlaşma değiştiren turret halkasını ve
  HP barını kaybediyordu; kayıttan kurulan uzmanlaşmış turret ise yanlış
  renkte kalıyordu (görsel Awake'te varsayılan uzmanlaşmayla kuruluyordu).
- Kayıt yüklenirken atılan başlangıç kalkan jeneratörü, kayıtta jeneratör
  yoksa tam kalkanını yetim havuza taşıyordu (`ShieldGeneratorComponent.Discard`).
- `BoostController.Mode` statikti ve yeni oyuna sızıyordu.

### Kaynak Ekonomisi — Tasarım Kararları

**İki kaynak:** Ham madde (metal) fiziksel sistemler için, Enerji kristali enerji
sistemleri için.

**Toplama zinciri:** Düşman/asteroit yok olur → `Debris` düşer → `CollectorShip`
toplar → hangara döner → `ResourceInventory`'ye boşaltır.

**Enkaz (`Debris`) kuralları:**
- **Görsel ölçek %50 büyük** (`DebrisScale` = 1.5). Toplama tamamen mesafeye
  bakar — enkazın collider'ı yok — yani bu sayı oynanışı değil yalnızca
  OKUNABİLİRLİĞİ değiştirir. `localScale`'e uygulanır çünkü iki çizim yolu var
  (skin sprite'ı ve `PxW/PxH`'den üretilen prosedürel sprite); ölçek ikisini de
  aynı oranda büyütür, `PxW/PxH`'yi büyütmek yalnızca ikincisini etkilerdi.
- Hız iki bileşenli: **saçılma** (patlama itmesi, ~1 sn'de söner) + **sabit sola
  kayma** (0.3 birim/sn, kalıcı). Enkaz asla durmaz; vaktinde toplanmazsa soldan
  çıkıp kaybolur. Tamamen dursaydı ekranın sağında kalan enkaz toplayıcının
  menzili (hangardan 12 birim, solda 24) dışında sonsuza dek asılı kalırdı.
- **Şekil KÖKENDEN, renk KAYNAK TİPİNDEN gelir** — iki ayrı eksen
  (`DebrisOrigin` / `ResourceType`). Bir gemi hem metal hem kristal enkaz
  bırakabilir ve ikisi de gemi parçasına benzemelidir; tek eksene bağlansaydı
  "kristal enkaz" ile "kaya enkazı" aynı şey olurdu.
  - **Ship** — gemi parçasına benzeyen çizgiler, plakalar, kirişler (6 varyant)
  - **Rock** — YALNIZCA şekilsiz silik lekeler (4 varyant). Kayanın parçası
    kayadır; düz kenar, perçin ya da simetri taşımaz.
  - Varyant doğarken rastgele seçilir. Tek sprite ile sahnedeki onlarca enkaz
    kopyala-yapıştır görünürdü.
- **Boy 0.12 → 0.18 birim** (ham madde 12×10 → 18×15 piksel; kristal ×1.35).
  0.12 ekranda ~9 piksel demekti: enkazın silueti okunmadan toplanıp gidiyordu.
  Skin tuvali (48×40 → 72×60) ve prosedürel yedek AYNI oranda büyür — iki yol
  aynı boyu vermek zorunda, yoksa skin aç/kapa boyut değiştirirdi.
- Renk: ham madde kahverengi, kristal parlak camgöbeği. Sprite'lar **gri
  tonlamalıdır** ve rengi `sr.color` çarpar — `SkinLibrary.Tint` KULLANILMAZ,
  o skin varken beyaza düşürüp metal/kristal ayrımını silerdi.
- İki şekilde kaybolur: soldan çıkarak (asıl yol, sahnenin genişliğine göre
  ~50–107 sn) veya 180 sn'lik ömrü dolarak (emniyet). Görsel uyarı hangisi önce
  gelecekse ona göre işler: kaybolmasına 25 sn kala solmaya başlar, 8 sn kala
  yanıp söner.
- Toplayıcı, topladığı enkaz sola kayarken onunla birlikte sürüklenir; enkaz
  menzil dışına çıkarsa bırakır — yoksa toplayıcı sahneden dışarı çekilirdi.
- **Menzil sola doğru 2 kat uzun** (`CollectorShip.LeftRangeFactor`): hangardan
  sağa ve yukarı-aşağı 12, sola 24 birim — daire değil elips. Enkaz hep sola
  kaydığı için toplayıcı ona yanaşıp birlikte sürüklenirken 12'lik daire kısa
  geliyor, enkazı yarım bırakıp dönüyordu. Menzilin tamamı büyütülmedi: sağ taraf
  dövüş alanı, oraya daha derin dalan toplayıcı düşmanın içine uçar.

**Savaşçılar asteroitleri de vurur.** Hedef seçimi `ITurretTarget` üzerinden
yapılır ve iki tarama SIRALIDIR: önce menzildeki düşmanlar, hiç yoksa
asteroitler. Sıralı olması bilinçli — yanı başındaki bir kaya, uzaktaki bir
düşmandan yakın olsa bile savaşçıyı dövüşten çekmemeli. Asteroit ateş etmez ama
sürüklenip ana gemiye çarpar, üstelik parçalanınca kaynak bırakır; boş gezen bir
savaşçının onu görmezden gelmesi için sebep yok.

**Toplayıcı kuralları:**
- Tip ayrımı yapmaz, ne bulursa toplar. Kargo tip başına ayrı sayılır (`_cargo[]`),
  kapasite toplam üzerinden işler, hangarda hepsi kendi envanterine boşaltılır.
- Toplanacak enkaz kalmadıysa ve kargoda bir şey varsa boşta beklemez — ana gemiye
  dönüp boşaltır. Sadece kargo boşken hangar etrafında bekler.
- Enkaz 180 saniye sonra kaybolur; toplanamayan kaynak yanar.
- **Kargo KESİRLİ tutulur.** Eskiden kargo tam birime yuvarlanıyor, artan kesir
  ayrı bir birikeçte bekliyor ve hangarda boşaltılırken sıfırlanıyordu. Level 1'de
  bir asteroit parçası 0.5 kaynak düşürür — yani asteroitten gelen kristalin
  TAMAMI, metalin de her seferin artığı sessizce yanıyordu. Kristal ayrıca
  parça başına %12 olasılıkla düştüğü için neredeyse hep tek başına kalıyor
  ve tam birime hiç ulaşamıyordu: oyuncu asteroitlerden hiç kristal alamıyordu.
  `ResourceInventory.Add` de artık `float` alır.
- **DOLU deposu olan kaynağı hedef almaz.** Tip ayrımının tek istisnası budur ve
  dolu depoda ortaya çıkar: toplayıcı ne bulursa aldığı için kargosunu dolmuş
  tiple dolduruyor, boşaltmaya dönüyor (kaynak tavanda yanıyor), dönüşte yine
  aynı tipi alıyordu. Yani **metal dolduğu anda kristal toplama pratikte
  duruyordu** — hâlbuki bir kaynağın dolması diğerini engellememeli. Doluluğun
  sahibi envanterdir (`ResourceInventory.IsFull`), hedef seçimi de HUD uyarısı
  da oradan okur; iki ayrı eşik yazılsaydı biri diğerinden sapardı.
- **Hasar alınca ALARM** (`CollectorShip.SoundAlarm`). Hasar alan toplayıcı
  kendisini ve **4 birim** içindekileri **10 sn** alarma geçirir; yeni hasar
  süreyi tazeler ve yine yayar. Ölen toplayıcı da uyarır. Yalnızca hasar ALAN
  yayar — uyarılan zinciri taşımaz, yoksa tek isabet bütün filoyu alarma geçirirdi.
  Hasarın üç yolu (mermi, lazer, bomba) tek `TakeDamage`'dan geçer. Alarmda:
  - **Mermiden kaçar:** 0.15 sn'de bir 3 birim içindeki gövde mermilerini tarar;
    0.6 birimden yakın geçecek ve 1.2 sn içinde varacak olan tehdittir. En erken
    varanın yoluna dik, hattından uzak tarafa 0.6 sn kaçar (roket modelinde önce
    burnunu çevirmesi gerekiyor). Toplama yarıda kalırsa enkaza yeniden yanaşır.
    Mermi listesi `EnemyBullet.Active` — her taramada sahneyi gezmemek için.
  - **Zikzaklı uçar** (`wanderAngle` 0 → 22°, alarm bitince 0).
  - **Yalnızca ARKADAKİ enkazı alır:** hangarın sağındaki (dövüş tarafı) hedefi
    bırakır ve sağdaki enkazı seçmez. Arkada yoksa kargosunu boşaltmaya döner.
  - **Burnunda kırmızı ışık** 0.8 sn'de bir 0.18 sn yanar; konum sprite'ın
    sınırından ölçülür. Görsel, kayda girmez.
  - Lazerden ve bombadan KAÇAMAZ (ışın anlık, bomba `EnemyBullet` değil);
    onlara karşı korunma geri çekilmedir.
  - Alarm, tarama ve kaçış sayaçları kayda girer (`CollectorState`).
  - **Oyunda denenmedi.** Sayılar tahmin; kaçışın gerçekten isabet önleyip
    önlemediği ölçülmedi.
- **HP barı** (`HealthBar`, ince: 0.3 × 0.04) — HP tamken gizli.
- **Hangarda tamir:** hangara 1.5 birim yakınken saniyede maks. HP'nin %10'u
  (sıfırdan 10 sn), enerji harcamaz. **HP %50'nin altına düşen toplayıcı işi
  bırakır**, kargosuyla hangara döner, boşaltır ve tam dolana kadar hangarın
  yanında bekler (`Phase.Repairing`, enum'un SONUNA eklendi — kayda int yazılır).
  Yalnızca "dönerken tamir" yetmezdi: enkaz varken toplayıcı hangarda hiç
  beklemiyor, boşaltır boşaltmaz yeniden çıkıyordu.

**Geminin kendi kristal ambarı 50 → 100.** Kristal metalden çok daha yavaş
akıyor: yalnızca kalkanlı düşmanlardan ve asteroitlerin %25'inden geliyor.
50'lik tavanla oyuncu ilk kalkan yükseltmesini biriktiremeden tavana çarpıp
kaynağı yakıyordu — yani depo kurulana kadar kristal TOPLAMANIN anlamı yoktu.

**Kristal kaynakları:**

**Kristal parçası KENDİ tabanını taşır.** Metal ve kristal aynı miktarı
paylaşıyordu ama bu hiç gerekçelendirilmemişti — tek bir kod yolunu
paylaşmalarından düşmüştü. Level 1'de parça başına 0.5 kaynak × %12 düşme
olasılığı, yani tam parçalanmış bir büyük asteroit **0.37 kristal** veriyordu;
sayaç kıpırdamıyordu. Nadir düşen şey İRİ düşmeli: `asteroidCrystalMin = 3`.
Enkaz da parlak camgöbeği ve daha iri çizilir (eski mavimsi gri ~7 pikselde
kahverengi metalden ayırt edilemiyordu).

| Kaynak | Kristal | Not |
|--------|---------|-----|
| Kalkanlı düşman | `maxShield × 0.15` | Kalkan teknolojisi kristal tabanlı. |
| Asteroit (tam parçalanmış büyük) | ~4.7 | `asteroidCrystalChance` = %25, kristal parça başına en az 3 birim |
| Boss (komuta gemisi) | `maxShield × 0.15` | Kalkanlı gemiyle aynı kural, 2–3 parçaya bölünür. Miktar henüz dengelenmedi. |

Üç sayının sahibi `BalanceConfig` ("Kristal"), yani sim `--set` ile ezebilir.

**Kristal artırıldı (denge r22).** Eskiden "kristal talebi arzın altında" deniyordu;
bilgisayar (kurulum 40 + yükseltmeler 120 / 198 / 327 = **685**) ve kalkan izi
geldikten sonra ölçüm tersini gösterdi. Bilgisayar turret isabetinin ana kolu:
Sv3 bilgisayar turret isabetini **%35 → %53** çıkarıyor, alınan hasarı level
başına %23 düşürüyor (`bilg-yok` / `bilg-max`, odak, level 1–40, 5'er koşu;
Sv3 `aim*NoComputer` ezmeleriyle taklit edildi).

| Toplanan kristal (birikimli) | Lv10 | Lv20 | Lv30 |
|---|---|---|---|
| Eski (%12, 0.10) | 24 | 133 | 343 |
| Yalnızca asteroit %25 | 54 | 195 | 412 |
| **Şimdi (%25, 0.15)** | **56** | **205** | **525** |

Koşular: `bilg-yok` (taban), `kristal-ast25`, `kristal-ast25-kalkan15` — odak
profil, level 1–40, 5'er koşu. Ulaşılan level, isabet ve level süresi gürültünün
içinde (≈): sim odak profilde kristali yalnızca kalkan izine harcıyor (koşu başına
365) ve bilgisayarı hiç almıyor, yani FAYDAYI ölçemiyor — ölçülen şey yalnızca
arz. Bilgisayarın kurulumu + ilk yükseltmesi (160) eskiden ~level 20'de, şimdi
~level 16'da biriktirilebilir (başka harcama olmadan). Tavanda yanan kristal her iki tarafta 0.

**Bedeli:** asteroidin aynı parçası ya metal ya kristal düşürür, yani asteroit
METALİ ~%15 azaldı (asteroit gelirin ~%18'i → toplam metal ~%3).

**Metal sıfırdan başlar.** `ResourceInventory.metal = 0`. Önceki 500 değeri test içindi.

### Gelir Eğrisi — `BalanceConfig`

Gelir artık sabit değil, levelden türer. Sayıların tek sahibi `BalanceConfig`
(ScriptableObject; `Resources/BalanceConfig.asset` yoksa C# varsayılanları
kullanılır — `EnemyTypeData` factory'leriyle aynı desen).

Düşman geliri `threatScore × dropPerThreat(level)`. Eskiden çarpan sabit **×4**'tü
ve gelir yalnızca wave bütçesiyle büyüyordu; 100. levelde gereken kaynağı üretmek
**125× düşman** spawn etmeyi gerektirirdi. İki eksene ayrıldı:

| Bileşen | Formül | Lv1 → Lv100 |
|---|---|---|
| Level tehdit bütçesi | `9 × 1.053^(n−1)` | 9 → 1.494 (r8; önceden `7 × 1.05093^(n−1)`, 7 → 957) |
| Tehdit başına drop | `1.8972` (SABİT) | değişmez |
| Asteroit bütçesi | `10 × 1.035^(n−1)` | 10 → 301 |
| Boss primi | `25 × drop × 3` | bölüm kapanışı |

Kampanya toplam geliri **≈45.800** — eğriler birkaç kez değişti ama toplam her
seferinde korundu.

**Tehdit başına drop artık bir SABİTTİR.** Düşman statı düzleştiği için tehdit
puanı dürüst bir sabit oldu (bkz. "Düz Düşman Statı"); sabit bir şeyin birim
fiyatının levelle büyümesi için sebep yok. Gelirin tamamı tek bir şeyden gelir:
**kaç gemi öldürdüğünden**. Bir Swarm 1. levelde ne düşürürse 100. levelde de
onu düşürür.

**Bütçe büyümesi İKİ EĞRİNİN ÇARPIMIDIR:** `1.027 × 1.0233 = 1.05093`.

- **1.027** — oyuncunun güç eğrisi. Oyuncu kampanya boyunca ~13.8 kat
  güçleniyor; bütçe aynı oranda büyürse level SÜRESİ sabit kalır ve büyümenin
  tamamı dalga BOYUTUNA gider. `13.8^(1/99) = 1.0267`.
- **1.0233** — eskiden düşmanın HP eğrisiydi (`LevelCurve.hpGrowth`). Çöp
  gemiler levelle büyümediği için o büyüme buraya devredildi.

**Neden level başına %10-15 değil:** 100 level bileşik faizdir.

| oran / level | Lv10 | Lv50 | Lv100 |
|---|---|---|---|
| %10 | 17 | 750 | **87.700** |
| %15 | 25 | 6.600 | **7.100.000** |
| %5.1 | 11 | 80 | 957 |

%10 ile 100. levelin bütçesi 87.700 tehdit puanı, yani tek levelde 87.700
Swarm eder. **Hissedilen birim BÖLÜMDÜR** ve orada artış ×1.64 olur.

**Gelir sabit tutuldu — ama düzeltme büyümeye değil tabana yazıldı.**
`budgetGrowth` 1.027 → 1.05093 çıkarken `dropGrowth` 1.022 → **1.0** oldu; bu
tek başına geliri **%11.3 şişiriyordu**, çünkü 1.027×1.022 = 1.04959 ile
1.05093 arasındaki binde 1.3'lük fark 99 levelde bileşik olarak birikiyor.
Telafi `baseDropPerThreat` 2.1 → **1.8972** ile yapıldı: büyümeye yazmak
"drop bir sabittir" ifadesini bozardı. Ölçülen fark %0.00.
(Daha önce: `budgetGrowth` 1.018 → 1.027 çıkarken `dropGrowth` 1.031 → 1.022.)

**Asteroit geliri artık süre bazlı bir kaçak değil.** `Asteroid.SmallResourceAmount`
sabit 5 iken asteroit geliri düşman gelirinin **3 katıydı** ve bölümü uzatarak
sınırsız farm edilebiliyordu. Artık levelin asteroit bütçesinden türer
(≈14 büyük asteroit × 6.25 parça varsayımıyla) ve düşman geliriyle birlikte büyür.
Bu varsayım level süresinin ~3.5 dakika olmasına dayanır — gerçek süre saparsa
asteroit payı da sapar, ölçülecek.

### Asteroitler — Tasarım Kararları

`Asteroid` düşman değildir; ateş edilmezse sürüklenip gemiye çarpar.

- Üç boyut: **Large → Medium → Small**. Her boyut yok edilince 2–3 parçaya bölünür.
- **Hız iki bileşenlidir:** `_drift` (sürüklenme, korunur) + `_separation` (ayrılma itmesi,
  sönümlenir). Parça, ana parçanın sürüklenmesinin %50'sini miras alır ve küçük bir
  ayrılma itmesi alır; itme ~0.5 sn'de söner. Sonuç: parçalar dağılıp uzaklaşmaz,
  ana parçanın yanıbaşında kümelenir.
- **HP barı var** — düşmanlarla aynı `HealthBar`. HP tamken görünmez, hasar alınca çıkar.
- **Silah dirençleri:** kinetik **×2.0**, lazer **×0.25**, plazma nötr. Kayaya karşı
  raylı top; lazer neredeyse işe yaramaz.
- Yalnızca **Small** enkaz bırakır. Büyük parçalar sadece bölünür — kaynak için
  zinciri sonuna kadar götürmek gerekir.
- Gemiye çarparsa hasar verir ve **dağılır** (bölünmez, kaynak bırakmaz). Kalkan
  aktifse kalkanda dağılır, değilse gövdeye vurur.
- Hasar `DamageUtil` üzerinden gelir; tüm silahlar ve turretler otomatik işler.

| Boyut | HP | Sprite | Çarpma hasarı | Ölünce |
|-------|-----|--------|---------------|--------|
| Large | 60 | 68px | 30 | 2–3 Medium |
| Medium | 28 | 40px | 18 | 2–3 Small |
| Small | 12 | 22px | 8 | 1 enkaz (5 birim) |

Bir büyük asteroidin tam zinciri: **205 HP → ~6.2 küçük parça → ~25 metal + ~3.7 kristal**.
Bu HP kinetik ile ~103'e düşer, lazer ile ~820'ye çıkar.

**Spawn:** `ChapterManager.UpdateAsteroidField()` bölümün `asteroidCount` yoğunluğunu
korur — sayım parçaları da kapsar, yani bölünen bir asteroit alanı doldurur.
Asteroitler wave ilerlemesini engellemez (`UpdateWaitClear` onları saymaz).
Yoğunluk `ChapterData.AsteroidsForChapter()`: bölüm 1–2 → 2, 3–6 → 3, 7+ → 4.

### Gemi Hareket Modeli — Tasarım Kararları

Tüm AI gemileri (`EnemyBot`, `FighterShip`, `CollectorShip`) `ShipMovement` üzerindeki
**roket-itkili uçuş modelini** kullanır. Amaç: gemiler kaymak yerine uçsun.

**Kurallar:**

1. **İtki yalnız burun doğrultusunda.** Gemi yana doğru hızlanamaz — arkasında roket
   varmış gibi kuyruktan buruna doğru ivmelenir.
2. **Dönüş hızı ankı hıza bağlıdır.** Dururken kendi ekseninde dönebilir, tam hızda
   yavaş döner. Kavis yarıçapı = hız / dönüş hızı → hızlıyken geniş çember,
   yavaşken dar çember.
3. **Hareket vektörü burnu takip eder** (`grip`). Klasik fizikte böyle olmaz; bilinçli
   bir tercihtir, uzay gemisi hissini doğal kılar. `grip < 1` ise kavislerde dışa
   savrulma kalır. Dönmek hız kaybettirmez — sadece yön değiştirir.
4. **Kalan yanal kayma sönümlenir**, drift her zaman toparlanır.
5. **Burun saptıkça gaz kesilir** (90°+ sapmada tamamen). 70°'den sonra retro devreye
   girer. Gemi önce yavaşlar, döner, sonra ivmelenir — U dönüşü bir manevradır.
6. **Varışta fren.** `MoveToward` fren mesafesini v²/(2a) ile hesaplar. Hedef geminin
   kavis çemberinin içinde kalıyorsa (`IsInsideTurnCircle`) dönerek ulaşılamaz —
   gemi yavaşlar, kavis daralır, hedef erişilebilir olur. Bu olmadan ağır gemiler
   hedefin etrafında sonsuz çember çizer.
7. **Komut Update'te, entegrasyon LateUpdate'te.** Aynı karede çift ilerleme olmaz.
   Komut verilmeyen kare = süzülme (coast). **Entegrasyon alt adımlarla yürür**
   (`ShipMovement.MaxStep` = 0.02 sn): oyun hızı 10x'te kare süresi 0.17–0.33
   sn'ye çıkıyor ve 3 birim/sn'lik toplayıcı tek karede 0.5–1.0 birim atlayıp
   0.3 birimlik varış eşiğinin üstünden geçiyor, geri dönüyor, yine aşıyordu
   (10x'te toplayıcıların sağa sola gidip gelip hiç toplamaması). Kare eşit
   parçalara bölünür; tek karelik komut her parçada aynen uygulanır, yalnızca
   `MoveToward` hedefe göre her parçada YENİDEN çözülür (gaz/fren kararı konuma
   bağlı). 1x'te 60 fps tek adımdır, davranış birebir aynı kalır. MaxStep bir
   denge kolu değil sayısal kararlılık payıdır: en hızlı gemi (Avcı ~5 birim/sn)
   0.02 sn'de 0.1 birim gider, en küçük eşiğin içinde kalır.
8. **Nişan alırken net, diğer zamanlarda kaçamak — ve kaçamak DETERMİNİSTİK.**
   Ateş menzilindeyken gemi burnunu hedefe net çevirir. Diğer tüm anlarda burun
   sabit bir desende salınır (`evasive: true`). Desen rastgele değil:

       sapma = evasionAngle × (sin θ + 0.35 · sin 2.5θ) / 1.35

   Tek sinüs ilk bakışta çözülür; ikinci harmonik deseni okunması zor ama
   **öğrenilebilir** kılar — rastgelelikte olmayan bir ustalaşma alanı açar.
   Harmonik 2.5 = 5/2 olduğu için desenin gerçek periyodu `evasionPeriod`'un
   **iki katıdır** (4π); faz bu yüzden 4π'de sarılır, 2π'de sarmak dalgada
   kırılma yaratır.

   Tek rastgele öğe spawn'daki başlangıç fazıdır — aynı desendeki gemiler senkron
   uçmasın diye. Davranışın kendisi öngörülebilir kalır.
9. **Kaçış radyal değil çapraz, ve imzalı.** Hedeften tam ters yönde kaçmak tahmin
   edilebilir. Kaçış yönü, uzaklaşma vektörünün `escapeAngle` kadar döndürülmüş
   hâlidir — **açı sabittir, taraf her kaçışta değişir** (sağ, sol, sağ...).
   Oyuncu "bu tip önce sağa, sonra sola kırar" kalıbını öğrenebilir. Yalnızca ilk
   taraf spawn'da rastgelelenir.
10. **Kaçamak davranış bölüme göre ölçeklenir.** `ChapterData.enemyEvasionMultiplier`
   hem `evasionAngle` hem `escapeAngle` değerlerini çarpar; `ChapterManager`
   düşmanın runtime kopyasına uygular — `enemyHpMultiplier` ile aynı mekanizma.

**Uçuş karakteri parametreleri** (`EnemyTypeData` içinde, tip başına):

| Tip | agility | grip | evasionAngle | evasionPeriod | escapeAngle | Karakter |
|-----|---------|------|--------------|---------------|-------------|----------|
| Swarm | 1.5 | 0.95 | 18° | 1.4 sn | 40° | Küçük, kıvrak — hızlı titrek imza |
| Shield | 0.85 | 0.85 | 12° | 2.2 sn | 40° | Orta sınıf, dengeli |
| Armored | 0.55 | 0.72 | 6° | 3.4 sn | 30° | Hantal — yayvan ve az salınım |
| Bomber | 1.15 | 0.93 | 15° | 1.7 sn | 40° | Hızlı avcı |
| BombRunner | 0.6 | 0.8 | 0° | — | 0° | Düz hat bomba koşusu — salınım ve kaçış yok |
| Fighter (oyuncu) | 1.4 | 0.94 | 12° | 1.6 sn | 40° | Kıvrak avcı |
| Collector (oyuncu) | 1.6 | 0.97 | 0° | — | — | İş gemisi — düz ve verimli gider |

`evasionAngle` salınımın tepe açısı, `evasionPeriod` tipin **uçuş imzası** — oyuncunun
öğreneceği şey budur; desenin tam tekrarı bunun iki katında olur (Swarm: 2.8 sn).
`escapeAngle` kaçarken radyal yönden sapma. Değerler **tam** seviyedir (bölüm 8+).

**Zorluk eğrisi** — `ChapterData.EvasionForChapter()` = `Mathf.InverseLerp(1f, 8f, bölüm)`.
1. bölümde kaçamak davranış **tamamen kapalı**, 8. bölümde tam açık, arası doğrusal.

| Bölüm | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8+ |
|-------|---|---|---|---|---|---|---|----|
| Çarpan | 0.00 | 0.14 | 0.29 | 0.43 | 0.57 | 0.71 | 0.86 | 1.00 |

Tam açıkken Swarm'da ~27° burun genliği, 29 birimlik yolda ~1.6 birim rota salınımı,
kaçışta radyal yönden ~26° sapma.

`agility` dönüş hızı çarpanıdır, kavis yarıçapı ile ters orantılıdır.
Referans dönüş hızı = `enginePower / mass × 30 × agility` derece/sn.

**Kaçamak eğrisi UÇUŞUN KENDİSİNİ de kapsar** (`LevelCurve.MobilityMultiplier`).
Uzun süre yalnızca SALINIM açısına uygulanıyordu: 1. levelde `evasionAngle` 0'a
iniyor, ama gemi hâlâ 3 birim/sn giden ve **135°/sn** dönen bir Swarm'dı. Yani
"ilk leveller düz uçar" kuralı kağıt üstünde geçerliydi; oyuncunun ıskaladığı
şey salınım değil, DAR KAVİSTİ.

Çarpan hem `enginePower`'a hem `agility`'ye uygulanır. Dönüş hızı ikisinin
ÇARPIMI olduğu için gemi çarpanın **karesi** kadar hantallaşır:

| Denk level | 1 | 5 | 9 | 13 | 25+ |
|---|---|---|---|---|---|
| Manevra çarpanı (`startMobility` 0.7 → 1) | 0.70 | 0.75 | 0.80 | 0.85 | 1.00 |
| Swarm hızı | 1.93 | 2.07 | 2.21 | 2.35 | 2.76 |
| Swarm dönüş hızı | **61°/sn** | 70 | 80 | 90 | **124°/sn** |
| Swarm min kavis yarıçapı | 2.80 | 2.61 | 2.45 | 2.30 | 1.96 |

Yarıçap satırı taban hızdan BAĞIMSIZDIR ve hız değişimlerinde güncellenmez:
hem hız hem dönüş hızı tabanla doğrusal ölçeklendiği için oran sadeleşir.
Üstteki iki satır ise tabana bağlıdır — 2.4 dönemi boyunca bu tablo eski
3.0 tabanıyla kalmıştı.

Kavis yarıçapı `orbitRadius`'un (Swarm: 3.5) altında kaldığı için `ShipBrain`'in
yörünge davranışı değişmez — gemi aynı deseni uçar, yalnızca daha yayvan ve
tahmin edilebilir uçar.

**Çarpan `agility`'nin ÜSTÜNE YAZILMAZ**, ayrı bir alanda taşınır
(`EnemyTypeData.maneuverScale`). Sebebi mekanik: `agility` aynı zamanda tipin
KİMLİĞİDİR — `PursuesFighters` eşiği (≥ 1.0) onu okur. Ölçek doğrudan agility'ye
yazılsaydı erken levellerde Swarm'ın çevikliği 1.5 → 1.05 → 1.0'ın altına iner
ve gemi sessizce "savaşçı kovalamaz" sınıfına geçerdi; bir levelin zorluğu bir
tipin davranış kuralını değiştiremez.

**İstisna — `omniThrust`:** Boss/taşıyıcı gibi devasa gemiler manevra iticileriyle
her yöne itebilir, burun yönü hareketten bağımsızdır. Bu gemiler kavis çizmez,
mevki tutar. 1–5, 8 ve 9 numaralı kurallar onlar için geçerli değildir.

**Taktik AI (`ShipBrain`) ile ilişki:** Brain'in verdiği her yön komutu artık
"burnunu şuraya çevir ve it" anlamına gelir, anlık hız değişimi değil. Bu yüzden
`Orbit` yörünge yarıçapı `MinTurnRadius`'un altına inemez, `HoverFire` geri
çekilirken 180° dönmek yerine burnu hedefte tutup retro ile uzaklaşır.

Kaçamak manevra kararı da Brain'e aittir: `Approaching` ve `Disengaging` her zaman
kaçamaklıdır, `Engaging` sırasında ise yalnızca ateş menzili dışındayken. Bomber'ın
`AttackRun`'ında salınım, hedefe `fireRange × 2` mesafesine girene kadar açıktır —
nişan hattına girdikten sonra kesilir.

### Komponent HP Sistemi — Tasarım Kararları
- Her komponent kendi `currentHP / maxHP`'sini `ShipComponentBase`'de tutar
- Oyuncu komponentlerin HP'sini göremez (UI şimdilik yok; ileride eklenebilir)
- HP sıfırlandığında zorluk ayarına göre davranış:
  - **Easy:** Komponent deaktif kalır (`_deactivated = true`), GO yok edilmez. RepairUnit maxHP'ye tamir edince otomatik yeniden açılır.
  - **Normal / Hard:** `ShipLoadout` slot'u temizler, GO yok edilir. Yeniden kurulum gerekir.
- `DifficultyManager.Current` statik; oyun başında ayarlanır (default: Normal)
- **Zorluk düşmanı da ölçekler** (`BalanceConfig.easyEnemyMultiplier` /
  `hardEnemyMultiplier`): Kolay ×0.8, Normal ×1, Zor ×1.2. HP (kalkan ve şarjı
  dahil) ve hasar AYNI çarpanı alır — yalnızca HP'yi büyütmek Zor modu tehlikeli
  değil sadece uzun yapardı. Uzun süre zorluğun TEK etkisi yukarıdaki komponent
  kuralıydı: Normal ile Zor birebir aynı oyundu, serbest modda ise (komponent
  kaybı nadir) seçim hiçbir şey değiştirmiyordu.
  - Normal düşmanlar `EnemyScaling.ForLevel` içinde çarpılır — kampanya ve
    serbest mod aynı yoldan geçtiği için tek satır ikisini de kapsar.
  - Boss o yoldan geçmez; `BossShipData.CreateForChapter` gövdeyi, hardpoint
    HP'sini ve hardpoint hasarını ayrıca çarpar.
  - **Gelir değişmez:** drop tehdit puanından gelir, HP'den değil. Kolay aynı
    kaynağı daha az emekle verir — bilinçli.
  - Telemetri oturum satırı `zorluk` alanını taşır; denge revizyonu 3.
- RepairUnit en düşük HP oranlı komponenti önceliklendirir; Easy modda deaktif komponentleri de tamir eder

### Nişan ve Bilgisayar — Tasarım Kararları

**Nişan İSABETİ bilgisayardan gelir** (`FireControl`, `ComputerComponent`).
Bilgisayarsız turret hedefin ŞU ANKİ konumuna ateş eder ve atış başına
birkaç derece sapar. Sonuç kendiliğinden anlamlı: yana uçan gemiyi pek
vuramaz, kendisine doğru geleni (öngörü gerektirmeyen radyal hareket) vurur.

| | Bilgisayar yok | Sv0 | Sv3 (tavan) |
|---|---|---|---|
| **Öngörü** — nişan hedeften buluşma noktasına ne kadar kayar | 0 | 0.30 | 1.00 (eski davranış) |
| **Hassasiyet** — atış başına sapma tavanı | ±4° | ±3° | ±0.4° (taban) |
| **Güdüm** — füze dönüş hızı çarpanı | ×0.6 | ×0.8 | ×1.57 |

- **Stat tavanı 3, diğer komponentler 10** (`ComputerComponent.StatCap`,
  `ShipComponentBase.MaxLevel`; denge r17). Sv3 değerleri eski Sv10 değerleri,
  adımlar buna göre büyüdü (öngörü +0.2333, hassasiyet ×0.511, güdüm ×1.252).
  İsabet üç kademede tamamlanır; on küçük adım bir karar değil bir vergiydi.
- **Stat fiyatı iki katı** (`statCostBase` = 120): 120 / 198 / 327 kristal,
  toplam 645. Normal tabanla maxlamak 322'ye iniyor, bilgisayar bir "kur ve
  unut" kalemine dönüşüyordu — kristalin eriyeceği yer olma gerekçesi kalmazdı.
- Eski kayıtlarda 3'ün üstündeki seviyeler yüklenirken **iadesiz kırpılır**.

- Sayıların sahibi `BalanceConfig` ("Nişan — Bilgisayar"). Güdüm `statStep`
  (1.25) kullanmaz: dönüş hızı 7 katına çıkınca füze hiçbir hedefi kaçırmaz.
- Sapma **üçgen dağılımlı** (iki düzgün sayının ortalaması): çoğu atış
  merkeze yakın gider. Düzgün dağılımda sapma olduğundan büyük okunurdu.
- **Işın sapmaz ve öngörmez** — ışının kimliği "ıskalamaz".
- **Elle modda bilgisayarın payı yok** — nişanı oyuncu alıyor.
- Bilgisayar **gemide tektir** (`ShipLoadout.InstallComponent`, upgrade
  listesinde kuruluysa görünmez). İsabet bir toplam değil tek bir sistemin
  kalitesi. **Kristalle alınır (40)** — kristal talebi arzın altında kalıyordu.
- Yıkılınca bütün turretler bilgisayarsız isabete düşer, ana silah elle moda
  döner: Bomber'ın doğal hedefi.

**Oyunda denenmedi. Turret DPS'leri %61 isabete göre ayarlıydı** — bilgisayarsız
nişan bunu belirgin biçimde düşürecek. Denge revizyonu **13**; simülasyonla
ölçülmeli (sahte oyuncu bilgisayarı "ucuz" profilde alabilir).

#### Nişan modları

Her turret ve ana silah için üç mod (`AimMode`, sıra kayda yazılır — Otomatik 0):

| Mod | Hedefi kim seçer | Nişanı kim alır |
|---|---|---|
| **Elle** | — | oyuncu (namlu imlece döner, tetiğe bastıkça ateş) |
| **Seçili hedef** | oyuncu (sol tık) | silah |
| **Otomatik** | silah (`TurretTargeting`) | silah |

| Kural | Gerekçe |
|---|---|
| **Point Defence hep otomatik**, bölüm upgrade ekranında hiç yok | Bombayı kalkana varmadan vurmak insan tepkisini bekleyemez |
| **Füzeler elle olamaz** | Güdüm bir hedef ister, imleç hedef değildir |
| **Ana silahta Seçili/Otomatik bilgisayar ister** | Elle nişan oyunun temel eylemi; bedava otomatiğe dönmemeli. Otomatik nişanın kalitesi de bilgisayardan gelir, yani yükseltmesi düşük bir bilgisayarla iyi bir oyuncunun elle nişanı daha isabetlidir |
| **Tek anahtar: VARSAYILAN / ÖZEL** (HUD'da boost'ların yanında, `FireControl.CustomAiming`) | Varsayılan: turretler otomatik, ana silah elle. Özel: upgrade ekranındaki seçimler. Seçimler silinmez, yalnızca devre dışı kalır — savaşın ortasında iki düzen arasında tek dokunuşla gidip gelinir. Kontrol tercihi olduğu için PlayerPrefs'te |
| **Mod turret başına** | Lazer ve raylı top farklı yerlere nişan almalı — oyuncu birini kendi yönetip diğerini bırakabilmeli |

**Seçili hedef** (`TargetMarker`):
- Sol tık hem hedef seçer hem ateş eder. Tıklanan noktada hedef varsa
  işaretlenir (yakalama yarıçapı 0.6; kalkana tıklamak gemiyi seçer).
- **Boşluğa tıklamak işareti SİLMEZ.** Silseydi elle ateş eden ana silahın her
  atışı — öngörü için hedefin ÖNÜNE, boşluğa tıklanır — seçili hedef modundaki
  turretleri boşa düşürürdü. İşaret hedef yok olunca kalkar.
- İşaretli hedef yoksa ya da menzil dışındaysa silah **boşta bekler**, kendi
  hedefini seçmez — seçseydi otomatikten farkı kalmazdı.
- Geçici olarak vurulamayan hedef (Hayalet fazı) işareti kaybetmez; nişangâh
  sönükleşir, silahlar bekler.
- **Nişangâh yalnızca seçili hedef modunda bir silah varken** görünür (ve
  tıklama ancak o zaman hedef seçer): hiçbir şeyin kullanmadığı bir işaret
  "bu ne yapıyor" sorusunu doğururdu. Kesik halka + içe bakan çentik —
  vurulabilir mühimmatın köşe parantezinden ayrı okunsun.

**Ana silahın otomatiği** (`MainGunAim`): silahla aynı nesnede, ondan önce
çalışır; namluyu 360°/sn ile döndürür ve 2°'ye girince tetiği çeker. Ateş
yolları (`WeaponController`) kimin bastığını bilmez. Plazma **tam şarjla**
bırakılır; lazerin hızlı hedef tercihi lazer turretiyle aynı.

**Kayıt:** turret modu `SlotSave.aimMode`, ana silah `SaveData.mainGunAim`
(eksikse Elle), işaretli hedef ve ana silahın kilidi `WorldState.markedTarget`
/ `mainGunTarget`. **Kaydet → yükle → kaydet testi koşulmadı.**

**Bilgisayarın skin'i yok** — prosedürel halkayla çiziliyor.

### Otomatik Turretler — Tasarım Kararları

Slot'a kurulunca otomatik ateş açar, oyuncu müdahalesi gerekmez. Enerji tüketir.

**Fire Rate skalası:** Düşük = 20sn'de 1 atış (`fireRate=20f`) · Orta = 5sn'de 1 (`fireRate=5f`) · Hızlı = saniyede 1 (`fireRate=1f`)

**Mermi ömrü** saniye cinsinden tanımlanır (`Destroy(go, lifeTime)`). Ömür × hız = efektif menzil.

| Tip | Fire Rate | Hasar | Mermi Hızı | Enerji | Ömür | Özellik |
|-----|-----------|-------|------------|--------|------|---------|
| **Gatling** | Hızlı (1f) | Düşük | Orta | Düşük | 3s | Şarjör + reload mekaniği |
| **Plazma** | Düşük (20f) | Orta | Düşük | Yüksek | 4s | — |
| **Lazer** | Orta (5f) | Orta | Yüksek | Yüksek | 4s | — |
| **Roket** | Çok düşük (15f) | Yüksek | Orta | Düşük | 7.7s | Güdümlü, **çarpınca patlar** (yarıçap 1.2) |
| **Nükleer Başlık** | Çok düşük (30f) | Çok yüksek (110) | Çok düşük (**1.25**) | Orta | **21.6s** | Güdümlü, hantal döner, **yarıçap 3.2** |
| **Flak** | Hızlı (2f) | **Kıymık başına 3** | Orta (6) | Orta | **1.33s** | **Şarapnel** — menzil 8, 30 kıymık (menzil 4), buluşma noktasında patlar |
| **Point Defence** | Çok hızlı (0.28f) | Düşük/atış, **28.6 DPS** | **Çok yüksek (20)** | Düşük | 0.6s | Menzil 10.4 — önce mühimmat, sonra hafif gövde, sonra her şey |

**Hedefleme — puanlama formülü** (`TurretTargeting`):

    puan = tehdit × aciliyet / (öldürme süresi + mermi uçuş süresi)

- **öldürme süresi** = (bu silahla öldürmek için gereken ham hasar) / (turretin DPS'i).
  Dirençler burada devrededir — raylı top Armored'ı 44 saniyede bitirir, o yüzden ona
  yönelmez; asteroidi ×2 ile yarı sürede bitirir.
- **uçuş süresi** = mesafe / mermi hızı. Uzak hedef hem geç vurulur hem kaçırılır.
- **aciliyet** = ana gemiye yaklaştıkça 1 → 2.5. Kalkana dayanmış bomber acil,
  uzaktaki swarm değil.

"En yakın", "en çok zarar vereceğim" ve "en çabuk öldüreceğim" böylece tek bir orana
iner: *dikkatimin saniyesi başına ne kadar tehdit ortadan kalkar*.

**Kilitlenme:**
- Hedef her karede değil, `ReevaluateInterval` (0.35 sn) aralıklarla değerlendirilir.
- Kilitli hedef geçerli ve **menzildeyken** kilit korunur. Menzil =
  `bulletLifeTime × bulletSpeed` (PD için 5.5 birim).
- Rakip hedef ancak puanı kilitli hedefin **1.6 katı** olursa kiliti kırar.

Ölçülen davranış (raylı top, DPS 6, tam HP yakın Swarm'a kilitli):

| Rakip hedef | Puan | Kiliti kırar mı? |
|---|---|---|
| Kalkana dayanmış Bomber (10 HP) | 9.81 | **kırar** |
| 3 HP kalmış yakın Swarm | 2.23 | **kırar** |
| Başka bir tam HP Swarm | 0.51 | kıramaz |
| Kalkanlı gemi | 0.54 | kıramaz |
| Büyük asteroit | 0.32 | kıramaz |
| Armored (kinetiğe dirençli) | 0.13 | kıramaz |

**Hedef tipleri** `ITurretTarget` arayüzünü uygular: `EnemyBot`, `BossShip`,
`Asteroid`, `Bomb`. Yeni bir hedef tipi eklemek için `TurretController`'a
dokunmak gerekmez — arayüzü uygulamak yeterlidir.

Point Defence yalnızca `IsPointDefencePriority` olan hedefleri alır: bombalar,
yakın saldırgan gemiler (Approach / BombRun / AttackRun) ve küçük asteroit parçaları.

**PD ÜÇ KADEMELİ SEÇER** (`PointDefenceClass`) ve kademe MUTLAK önceliktir —
puanla çözülmez:

1. Menzilde **mühimmat** (bomba/füze) varsa YALNIZCA ona ateş eder ve kilit
   histerezisi uygulanmaz — bomba kalkana varmadan vurulmalı, 0.35 saniyelik
   bir gecikme bile onu kaçırmaya yeter.
2. Mühimmat yoksa **hafif gövdeli** gemilere ve küçük asteroit parçalarına.
3. İkisi de yoksa menzildeki **her gemiye**.

Üçüncü kademe eskiden yoktu ("büyük/zırhlı gövdeye hiç ateş etme, 8 hasar
zırhta erir"). O gerekçe düz stat kararıyla büyük ölçüde geçersiz kaldı:
levelden gelen +20 zırh yok, 13 tipin 11'i zırhsız. Boştaki bir PD'nin
menzildeki gemiye ateş etmemesi saf israftı. Zırhlı hedefte eşik hâlâ işliyor
ve puanlama onu biliyor, yani PD zırhlı gemiyi ancak başka bir şey yokken seçer.

**Kademe atlaması kilidi kırar, düşüşü kırmaz.** İri gövdeye kilitli PD'nin
menziline küçük bir gemi girerse hemen döner; küçük gemiye kilitliyken iri bir
gövdenin yaklaşması kilidi bozmaz. Puanla çözülseydi yakındaki iri bir gövde,
biraz ötedeki küçük gemiyi puanla geçip PD'yi asıl işinden alıkoyabilirdi.

**Eskiden hiçbir şeye ateş etmiyordu.** Filtre `movementKind ∈ {Approach,
BombRun, AttackRun}` idi; bölüm 1–3'ün havuzunda (Swarm=Strafe,
Armored=HoverFire, Shield=Charge, Barrier=Screen) bu üçünden hiçbiri yok —
yani PD turreti bölüm 4'e kadar tek el bile ateş etmiyordu. Ölçü artık
GÖVDE KÜTLESİ (`EnemyTypeData.IsLightHull`, eşik 2.5) ve bu eşik savaşçı
kovalamayla AYNI: "küçük gemi" oyunda tek bir kavram olmalı.

### Kalabalığın Cevabı — Alan Hasarı

Düşman statı düzleşince dalgalar 4 gemiden 46'ya çıktı (Lv100) — ama oyuncunun
cephaneliğinde **tek bir alan hasarı yoktu**: beş turret uzmanlaşması da, üç ana
silah da tek hedefliydi. Tek hedefli bir cephanelik kalabalığa matematiksel
olarak yetişemez; cevabı eklenmeden gelen kalabalık bir cümbüş değil bir duvar
olurdu. Üç parça eklendi, üçü de mevcut mimariye oturuyor.

| | Yarıçap | Tek hedefe DPS | Kimlik |
|---|---|---|---|
| **Flak** (kinetik) | kıymık menzili 4 | doğrudan isabet 12 kıymık × 3 | kalabalığı biçer, zırhı çizer — bkz. "Flak — Şarapnel" |
| **Güdümlü roket** | 1.2 | 4.0 (değişmedi) | patlama yalnızca KALABALIKTA kazanç |
| **Nükleer başlık** | 3.2 | **3.67** (güdümlüden düşük) | formasyonu siler, boss'ta zayıf |

**Tek yol: `DamageUtil.AreaDamage`.** Roket ve nükleer başlık aynı fonksiyondan geçer
(flak denge r11'de bu yoldan çıktı, kendi yolu `DamageUtil.Shrapnel`)
(`HitEffect.SpawnImpact` ile aynı gerekçe: ikinci bir yol sessizce sapar).
Dört karar:

- **Aynı hedefe iki kez vurmaz.** Kalkanlı bir geminin gövdesi ve kalkanı AYRI
  collider'lardır; naif bir tarama o gemiye iki kez hasar verirdi. Alıcılar
  kimliğe göre tekilleştirilir ve kalkan gövdeye tercih edilir — dışarıdan gelen
  patlama önce kabuğa çarpar. İki geçişte yapılır; tek geçişte sonuç collider
  sırasına bağlı olur, aynı patlama bazen kalkana bazen gövdeye vururdu.
- **Boss gövdesi ve hardpoint'leri AYRI alıcılardır**, ikisi de vurulur —
  uzayda farklı parçalar, aynı şeyin iki collider'ı değil.
- **Kenar sönümü %40.** Sönüm olmasa patlama sert kenarlı bir daire olur ve
  atışı kalabalığın merkezine koymanın kenarına koymaya üstünlüğü kalmazdı.
  Sıfıra söndürmek de yanlış: efektif yarıçap gösterilenden küçük kalır.
  Mesafe hedefin merkezinden değil collider'ının en yakın noktasından ölçülür —
  boss gibi iri bir gövdede merkez ölçüsü, patlama gövdenin üstündeyken "uzak" derdi.
- **Bombalar da patlamada ölür.** Bomba `TryDamage`'ın bilmediği tek alıcı
  (çağıranlar onu özel ele alıyor); patlamanın içinde kalan bir bombanın sağ
  çıkması, oyuncunun gördüğü ile oyunun bildiği arasında fark olurdu.

**Patlayan mermide ayrı "doğrudan hasar" yoktur.** Çarptığı hedef de patlamanın
içindedir ve mesafesi ~0 olduğu için tam hasarı zaten alır. Bu yüzden güdümlü
roketin sayıları DEĞİŞMEDİ ve tek hedefe karşı eskisiyle birebir aynı: füze
tabanı kalabalığın cevabı olurken boss'un cevabı olmuyor.

**Nükleer başlık bir yükseltme değil bir TAKAS.** Tek hedefe DPS'i güdümlüden
düşük — biri her durumda daha iyi olsaydı ortada karar kalmazdı. Daha hantal da
döner (dönüş hızı 150 → 70): geniş patlaması kaçamak hedefi zaten yakalıyor,
üstüne keskin güdüm onu her açıdan üstün kılardı. Menzil 27'de tutuldu, yavaş
mermi zaten yeterli bir bedel.

**Flak zırha karşı zayıf ve bu kasıtlı** — zırh eşiği KIYMIK başına ısırır
(bkz. "Flak — Şarapnel"). Bir döngü doğuyor: kalabalık flak'i ister, flak
zırhı davet eder. Ağır zırhlı tipler (Aşama 4) flak'in doğal cevabı.

### Flak — Şarapnel (denge r11)

Flak alan hasarı VERMEZ, kıymık saçar (`DamageUtil.Shrapnel`). Mermi
**nişan aldığı buluşma noktasına varınca** (`TurretBullet.fuse`, turretin
`PredictIntercept` sonucuna olan mesafe) ya da yolda ilk çarptığı hedefte
patlar; menzil sonunda da patlar, sessizce kaybolmaz.

| | Değer | Neden |
|---|---|---|
| Kıymık | **30**, her biri **3** hasar (`turretShrapnel`, `turretDamage`) | Zırh kıymık BAŞINA ısırır: zırhsız gemiye 3, zırh 2'ye 1, Muhafız aurasında (+6) %10 |
| Turret menzili | **8** = ana geminin boyunun (4) iki katı (ömür 8/6 sn) | Yakın savunma silahı; 27 birimde ekranın öbür ucuna ateş ediyordu |
| Kıymık menzili | **4** (`turretBlastRadius`) = ana geminin boyu | Kıymığın gidebildiği mesafe |
| Dağılım | açılar **tamamen rastgele** (koni içinde / 360°) | Düzgün aralık + sapma bir çark gibi, fazla düzenli okunuyordu. Kümelenip delik açması kabul — bir gemi bazen şanslı çıkar |
| Doğrudan isabet | kıymıkların **%40**'ı (12) hedefe | `ShrapnelDirectShare` |
| Kalanı | geliş yönünde **100°'lik koni** (±50°), hedefin ARKASINA | `ShrapnelConeHalfAngle`; kıymıklar hedefin kendi collider'larını — kalkanı dahil — delip geçer |
| Havada patlama | 30 kıymık **360°** | Patlama noktası bir geminin içindeyse o gemi doğrudan isabet sayılır |
| Sönüm | **yok** — geometriden gelir | Uzaktaki hedef daha dar açı kaplar, daha az kıymık yakalar (~1/mesafe) |
| Siper | kıymık yolundaki İLK hedefte durur | Öndeki gemi arkadakini korur, kalkan kıymık emer |

**Kıymıklar anlık ışındır (hitscan)**, nesne değil: 30 `Physics2D.Raycast`,
paylaşılan tampon, sıfır bellek ayırma. Kıymık başına GameObject kurulsaydı
kayda 30 nesne girer, her isabet ayrı kıvılcım patlaması doğururdu. Görsel
aynı ışının üstünden gider (`HitEffect.SpawnShrapnel`): her kıymığın hızı
rastgele (menzil / 0.5 sn, ±%35), çarpan kıymık çarptığı noktada söner —
gösterilen kıymık hasar veren kıymığın kendisidir. Maliyet eski patlamanın 35
kıvılcımıyla aynı ligde. **Bedeli:** hasar anlık, görsel yavaş — 2 birimdeki
hedefe kıymık ~0.25 sn sonra varır ama hasar o anda yazılmıştır. İlk hâlde
tam menzile 0.22 sn'de varıyordu ve "aşırı hızlı" bulundu; gecikme oyunda
göze batıyorsa hasar kıymığın varışına ertelenebilir (kayda girecek bekleyen
isabetler demek).

**Geride gri bir bulut kalır** (`HitEffect.SpawnFlakCloud`): 3–4 yumuşak leke,
büyüyerek ~2.5 sn'de solar. Flak'in klasik imzası; oynanışa dokunmaz, kayda
girmez.

**Efekt ve kalkan hilali hedef BAŞINA bir kez** oynar, toplanan hasarla —
12 kıymık yiyen gemi 12 patlama doğurmaz.

**Log:** patlama başına tek `shot_hit`, `yakalanan` (ayrı hedef) ve `kiymik`
(değen kıymık) alanlarıyla. **Hiçbir şeye değmeyen havada patlama `shot_hit`
yazmaz** — o bir ıskadır.

**Bir hata kapatıldı:** aynı karede ölü bir gemiye gelen ikinci isabet ölümü
yeniden işliyordu (çift enkaz, çift bölünme, çift `enemy_death`) — Destroy
kare sonunu bekliyor. Şarapnel bunu kural hâline getirdiği için
`EnemyBot.TakeDamage` artık HP'si bitmiş gemiye hasar yazmıyor.

**Hedefleme DPS'i gerçeğin altında** (3 / 2 = 1.5): turret kıymık hasarını
atış hasarı sanıyor. Puanlama göreli olduğu için hedef sırası bozulmuyor ve
zırhlı hedef doğru biçimde cezalandırılıyor. **Oyunda denenmedi**, sim
uzmanlaşma satın almadığı için ölçülemiyor.

**Log'a TEK isabet yazılır**, yakaladığı hedef sayısı ayrı alanda
(`shot_hit.yakalanan`). İsabet oranı `shot_hit / shot_fired` olarak
hesaplanıyor; sekiz gemi yakalayan bir flak mermisi sekiz satır yazsaydı oran
%100'ü aşar ve metrik sessizce anlamsızlaşırdı.

**Patlama efekti yarıçapı GÖSTERİR** (`HitEffect.SpawnBlast`): kıvılcımlar 360°
saçılır ve hızları yarıçaptan türer (`yarıçap / ömür`), yani saçılma tam
patlama kenarında söner. Yarıçap oyuncuya başka hiçbir yerde gösterilmiyor;
"şuraya atarsam üçünü birden yakalarım" ancak yarıçap görünürse düşünülebilir.

**Üstüne bir ŞOK DALGASI biner** (`ShockWave`): merkezden hasar yarıçapına kadar
çok hızlı büyüyen, büyüdükçe silikleşen bir halka. Kıvılcımlarla aynı bilgiyi
verir ama tek bir ÇİZGİ olarak: saçılan onlarca kıvılcımdan sınırın tam nerede
bittiğini okumak kalabalıkta zor, halkanın kenarı onu bir anda söyler.

| Karar | Gerekçe |
|---|---|
| Yarıçap = **hasar yarıçapının kendisi** | Ayrı bir "görsel büyüklük" olsaydı oyuncu yanlış bir nişan alma dersi öğrenirdi — kıvılcım kuralının aynısı |
| Büyüme **yavaşlayarak** (`1−(1−t)³`) | Doğrusal büyüme bir patlama değil, açılan bir çember gibi okunuyor |
| Süre 0.192–0.432 sn (yarıçapla) | Geniş patlama biraz daha uzun yaşar ama şok dalgası her boyutta ANİ olmalı. İlk değerler (0.16–0.36) gözle fazla çabuk bitiyordu; üç sayı da 1.2 ile çarpıldı, yani eğrinin şekli aynı kaldı ve her yarıçapta tam %20 uzadı |
| Alfa 0.65 → **%10**, orada yok edilir | Sıfıra indirmek son kareleri görünmeyen bir nesneyi beklemekle geçirirdi |
| Sprite `BubbleShield.Shell`'den | Şekil birebir aynı (içi boş, kenarı parlak daire) ve üreteç önbellekli. İkinci bir halka üreteci, zamanla sapan iki kopya demekti — bu hata kalkan kabuğunda bir kez yaşandı |
| sortingOrder 24 (kıvılcımların altı) | Dalga sınırı çizer, kıvılcım olayı anlatır |

**Bombada şok dalgası YOK** — çünkü bombanın alan hasarı yok, tek hedefe vurur
(`Bomb.OnTriggerEnter2D`). Halka çizmek, olmayan bir yarıçapı göstermek olurdu.

**İki tuzak kapatıldı:**
- `TurretController` def'ten statları "0 ise mevcut değeri koru" deseniyle
  alıyor. Patlama yarıçapında 0 bir eksiklik değil BİR DEĞERDİR ("patlamaz");
  o desenle atansaydı Flak'ten Gatling'e geçen turret patlamaya devam ederdi.
  Yarıçap koşulsuz atanır.
- `TurretSpecType` kayda `(int)` olarak yazılıyor. `NuclearRocket`
  `HomingRocket`'in hemen ardına kondu; ondan sonrakiler (`ClusterMissile`,
  `DecoyLauncher`) hiç ulaşılamayan değerler, yani hiçbir kayıt bozulmadı.
  Kural enum'un üstünde yazılı.

**Park edildi — lazer yansıması.** Lazerin delip geçmesi reddedildi (lazerin
kimliği tek hedefe sürekli DPS). Yansıma ilginç ama ucuz değil: çarpma normali,
N sekme segmenti, segment başına hasar ve çok parçalı görsel gerekir. Flak ve
roketlerin sonucu görüldükten sonra, kalabalık cevabı hâlâ eksikse ele alınır.

**Oyunda denenmedi.** Yarıçaplar (1.2 / 1.8 / 3.2) formasyon aralığından
tahmin edildi, ölçülmedi. Sim bunları ölçemiyor — sahte oyuncu uzmanlaşma
satın almıyor.

### Mermi Görünümü — `ProjectileLook`

Mermiler oyun ölçeğinde neredeyse görünmüyordu (turret mermisi 0.08 × 0.04
birim, Swarm mermisi 0.024). Bütün mermiler — ana silah, turret, savaşçı,
düşman, boss — görselini tek yerden alır:

    görsel ölçek = 1.7 × clamp((hasar / 10)^0.3, 0.85, 2.0)

- **Boyut HASARDAN türer**, mutlak hasardan: yükseltilen mermi büyür (Sv10
  raylı top 2×), nükleer başlık gatling mermisinden iri görünür. Kayıttan
  kurulan mermi de boyutunu hasarından bulur, ayrı bir kayıt alanı gerekmez.
- **Görsel ayrı bir çocuk nesnedir, collider kökte kalır** — bu bir
  okunabilirlik değişikliği, denge değil. Kökteki ölçekler (boost ×1.5/×0.6,
  düşman mermisinin hasara bağlı ölçeği) isabet alanı kuralıdır ve aynen
  duruyor; düşman mermisinde kök ölçeği görselden düşülür, yoksa hasar iki kez
  sayılırdı.
- **Parlaklık:** renk %35 beyaza çekilir ve arkasına merminin renginde yumuşak
  bir hâle (α 0.45) konur. Oyunda denenmedi — kalabalık bir dalgada hâlelerin
  sahneyi boyayıp boyamadığına bakılmalı (`GlowAlpha`, `GlowSize`).

### Mermi Hızı — Turretler Ana Silahla Aynı Hızda Atar

Kinetik ve enerji turretlerin mermisi **6 birim/sn** uçar; ana silahın hızının
AYNISI (`WeaponController.UpdateKinetic`). Eskiden 9 ve 14'tü, yani oyuncunun
kendi atışı sahnedeki en yavaş mermiydi: nişan alırken öğrendiği "önde tutma"
hissi turretlerinkiyle çelişiyordu.

Füzeler kasten DAHA YAVAŞ (7 → **5**, güdümlü roket 4.5 → **3.5**): ağır ve
gecikmeli silahlar.

| | eski hız | yeni hız | eski ömür | yeni ömür | menzil |
|---|---|---|---|---|---|
| Raylı Turret | 9 | **6** | 3.0 | **4.5** | 27 (sabit) |
| Enerji Turret | 14 | **6** | 4.0 | **9.33** | 56 (sabit) |
| Füze Turret | 7 | **5** | 5.0 | **7.0** | 35 (sabit) |
| Gatling | 9 | **6** | 3.0 | **4.5** | 27 (sabit) |
| Güdümlü Roket | 4.5 | **3.5** | 6.0 | **7.71** | 27 (sabit) |

**ÖMÜRLER HIZLA BİRLİKTE AYARLANIR — bu bir seçim değil, zorunluluk.** Menzil
`bulletLifeTime × bulletSpeed`'tir (`TurretController.EffectiveRange`); yalnızca
hızı düşürmek turretlerin menzilini sessizce kırpardı (enerji turretinde
56'dan 24'e). Yukarıdaki her ömür, menzil ESKİSİ GİBİ KALSIN diye yeniden
hesaplandı. Değişen tek şey **uçuş süresi**.

Bunun ölçülmesi gereken bedeli var: uzun menzilde mermi daha uzun uçtuğu için
öndeleme (`TurretController` ikinci derece denklemi) kaçamak hedeflerde daha çok
ıskalayacak. `shot_fired` / `shot_hit` çifti tam da bunu ölçüyor.

**İSTİSNALAR:** Point Defence (20'de kalır — bombayı kalkana varmadan
karşılamak zorunda), Lazer (ışın, mermi hızı kavramı yok), Plazma (zaten 5,
yani ana silahtan yavaş; yükseltmek "düşsün" isteğine ters olurdu).

### Turret Menzili — Yükseltme İzi (denge r20)

Yukarıdaki tablolardaki menziller artık **katalog menzilidir**, yani
turretin Sv4'teki menzili. Menzil üçüncü bir stat izine bağlandı
(`TurretController.RangeKey`, sayılar `BalanceConfig` "Turret Menzili"):

    menzil = katalog menzili × (0.6 + 0.1 × sv)        sv 0…5

| Sv | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| Çarpan | %60 | %70 | %80 | %90 | **%100** | %110 |
| Raylı / Gatling / Roket (27) | 16.2 | 18.9 | 21.6 | 24.3 | 27 | 29.7 |
| Füze (35) | 21 | 24.5 | 28 | 31.5 | 35 | 38.5 |
| Enerji (56) | 33.6 | 39.2 | 44.8 | 50.4 | 56 | 61.6 |

**Point Defence ve Flak ayrı, dar bir eğri izler** (denge r21,
`shortTurretRangeStep`): kısa menzilleri kimlikleri olduğu için Sv0 katalog
menzilidir — düşürülmez — ve her seviye yalnızca **+%5** ekler.

    menzil = katalog menzili × (1 + 0.05 × sv)        sv 0…5

| Sv | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| Çarpan | %100 | %105 | %110 | %115 | %120 | %125 |
| Point Defence (10.4) | 10.4 | 10.9 | 11.4 | 12.0 | 12.5 | **13.0** |
| Flak (8) | 8 | 8.4 | 8.8 | 9.2 | 9.6 | **10** |

Aşırı olmadığının ölçüsü: tavanda bile ikisi de diğer turretlerin **Sv0**
menzilinin (16.2) altında kalır, yani "en kısa menzilli turretler" kimliği
hiçbir yükseltme bileşiminde bozulmaz. Flak tavanda ana geminin 2.5 boyu
(eskiden 2). PD'nin hedefleme menzili sabit bir sayı (`PDRange`) ama mermi
ömrü onunla aynı oranda büyür — mermi menzilin ucuna varamazsa menzili
artırmak işlevsiz kalırdı. Obüs ~11 birimde durur; öndeki slottaki PD ona
Sv0'da da yetişiyordu (slotlar ±1.3), yani PD izi yeni bir hedef sınıfı açmaz.

| Karar | Gerekçe |
|---|---|
| **Toplamsal** adım, statStep değil | Çarpımsal 1.25 ile Sv2 %94, Sv3 eski menzili geçerdi — iz iki tıkta biterdi |
| **Tavan 5** (`turretRangeCap`, `ShipComponentBase.MaxLevelFor`) | Menzil bir eşik kararı (Obüs'e yetişiyor mu), ince ayar değil; bilgisayarın tavanı 3 ile aynı gerekçe |
| Ömrü çarpar, **hızı değil** | Menzil = ömür × hız; hız nişan hissinin parçası (bkz. "Mermi Hızı") |
| **Point Defence ve Flak'te ayrı eğri** (r21) | Kısa menzil kimlikleri: Sv0 düşürülmez, adım yarı (%5). r20'de izleri hiç yoktu |
| Fiyat diğer turret izleriyle **aynı taban** | Sonuna kadar 570 metal; hasar izinin (7.543) onda biri |
| Enerji kuralı aynı (en yüksek iz) | Menzili Sv5'e çekmek tüketimi 1.3⁵ yapar — hasar izi zaten oradaysa bedava |

Uzmanlaşma değiştiren turret menzil seviyesini korur; PD/Flak'e geçince aynı
seviye dar eğriden okunur (Sv3 uzun turrette %90, PD'de %115), geri dönünce
uzun eğriye döner. r20'de iz PD/Flak'te uyuyor ama enerjide sayılıyordu; artık
her uzmanlaşmada bir etkisi var. **Oyunda denenmedi** — erken bölümlerde %60'lık
menzilin turretleri yalnızca gemiye yaklaşan düşmanlara bağlaması isteniyor;
Obüs (menzil 10.5) Sv0 raylı topun (16.2) içinde kalıyor.

**Dar rolün karşılığı yüksek DPS.** Menzil 5.5 → 4.0 → 5.2 → **10.4** (kalkan küresi 2.5;
turretler gövdede ±1.3 yayılı, yani en uzak slottan bile kabuğun 1.4 birim
dışına ulaşır ve bombayı kalkana değmeden karşılar). Mermi ömrü menzille
BİRLİKTE büyümeli: 0.32 sn = 6.4 birim yol, hedefleme menzilinin bir tık ötesi. Buna karşılık 8 hasar / 0.28 sn = **28.6 ham DPS**, diğer turretlerin
~4.8 katı. Mermi hızı 8 → **20**: bomba 2.5 hızla geliyor, eski hızda menzilin
ucundaki bir bombaya mermi 0.5 sn'de gidiyordu ve bomba o sürede 1.25 birim
ilerliyordu — durdurmak kıl payına kalıyordu. Şimdi uçuş 0.2 sn, bomba 0.5 birim.

Avcı öldürme süresi (yükseltmesiz): Lv5 **1.0 sn**, Lv12 1.2 sn, Lv25 2.1 sn.
Lv50'de 15.4 sn'ye çıkıyor — PD zırha en duyarlı turret, çünkü çok sayıda zayıf
atış yapıyor ve zırh eşiği tam olarak bunu cezalandırıyor. Hasar statı Sv3 ile
Lv50'de 2.4 sn. Yani PD geç oyunda yatırım İSTER; bu bir kusur değil, zırh
eşiğinin PD üzerindeki doğal sonucu.

**Ana silahın mermisi de yolu süpürür** (`Bullet.Update`, `TurretBullet.Sweep`
ile aynı desen). Yalnızca trigger'a güveniyordu; oyun hızı 10x'te kare 0.33 sn'ye
çıkınca 6 birim/sn'lik mermi karede 2 birim atlıyor ve 0.2 yarıçaplı gövdenin
içinden değmeden geçebiliyordu. Işın `adım + yarı boy` kadar atılır, isabet
efekti çarpma NOKTASINDA oynar; trigger merminin üstüne gelen hedefler için
yerinde kalır, `_spent` bayrağı ikisinin aynı karede iki kez hasar yazmasını
önler. Oyundaki üç mermi yolundan (ana silah, turret, düşman) ikisi artık
süpürüyor; `EnemyBullet` hâlâ yalnızca trigger — düşman mermileri yavaş ve ana
gemi büyük, henüz gözlenen bir kaçak yok.

**Vurulabilir mermiler.** Bomba oyundaki tek vurulabilir mermi tipi (HP 1,
`ITurretTarget` uygular, `TurretBullet` ayrıca kontrol eder):

| Ne | Vurulabilir mi | Neden |
|---|---|---|
| Bomba (BombRunner) | evet | `ITurretTarget` + HP 1 |
| Düşman mermisi (`EnemyBullet`) | hayır | HP yok, hedef arayüzü yok |
| Düşman roketi | — | `EnemyWeaponKind.Rocket` tanımlı ama hiçbir kod yolu üretmiyor |
| Oyuncunun güdümlü roketi | (evet) | HP 3 taşıyor ama düşman tarafında onu vuran hiçbir şey yok |

**Vurulabilir olan farklı GÖRÜNÜR.** Bomba ile düşman mermisi neredeyse aynı
renkteydi (ikisi de sıcak turuncu yumru) ve oyuncu hangisinin durdurulabileceğini
göremiyordu — PD'nin ateş etmemesini menzil hatası sanmasının bir sebebi buydu.
Bomba artık `ShootableMarker` taşıyor: etrafında yanıp sönen köşe parantezleri.
İşaret merminin sprite'ına GÖMÜLMEZ, ayrı bir çocuk nesnedir — yanıp sönme
merminin kendi görselini karartmamalı ve yeni bir vurulabilir tip eklendiğinde
tek satırla ona da takılabilmeli. Halka değil parantez: halka kalkan/aura
okuması yaratıyor, köşe parantezi evrensel "nişan alınabilir" dili.

`PointDefenceClass.Munition` füzeler için hazır duruyor ama ortada füze yok:
`EnemyWeaponKind.Rocket` ölü bir enum değeri, oyuncunun roketinin HP'si de
uyuyan bir yetenek. Düşman roketi eklendiğinde tek yapılacak şey ona
`ITurretTarget` + `Munition` vermek.

### Level Bandı — Tasarım Kararları

Her level başında ekranın üstünde ~2.9 saniye görünen bant: level numarası,
bölüm numarası ve sektör adı (boss levelinde ayrıca "BOSS").

Neden var: **bölüm içi level geçişi tamamen sessizdi.** Oyuncu 2.5 saniye
bekleyip yeni bir dalga görüyordu ama bir levelin bittiğini, kaçıncı levelde
olduğunu ya da hangi sektörde savaştığını hiçbir yerden okuyamıyordu —
100 levellik bir kampanyada yer duygusu tamamen kayboluyordu.

**Bant tam ekranın yerini almaz, ARALARINI doldurur.** Bölüm geçişi (her 10
levelde bir) mürettebat diyaloğu ve hikâye metniyle akışı durdurmayı sürdürüyor;
level geçişi ise bir olay değil bir RİTİM — her levelde akışı durdurmak 100 kez
tekrarlanacak bir kesinti olurdu.

`ChapterManager.BeginLevel` çağırır, yani kayıttan devam etme ve bölüm geçişi
sonrası dahil her level başlangıcı kapsanır. Bant oynanışa hiç dokunmaz:
`GraphicRaycaster` yok, hiçbir `Graphic` raycast almaz. Süre
`Time.unscaledDeltaTime` ile ölçülür — hız kontrolü ×2'ye alındığında bant
yarı süre görünmemeli, süresi duvar saatidir. Canvas sortingOrder 45, yani
bölüm geçiş ekranının (50) ALTINDA: ikisi üst üste gelirse anlatım kazanır.

### Açılış Menüsü — Tasarım Kararları

Oyun `StartMenuUI` ile başlar; menü kapanana kadar bölüm sistemi **kurulmaz**,
dolayısıyla arkada düşman spawn olmaz.

| Seçim | Sonuç |
|---|---|
| **BAŞLA** · **DEVAM ET** | `ChapterManager` kurulur, normal dalga akışı |
| **SERBEST MOD** · **DEVAM ET** | `ChapterManager` kurulmaz, `EnemySpawner.debugFreeSpawn` açılır |
| **ZORLUK** | `DifficultyManager.Current` — Kolay / Normal / Zor, iki modu da etkiler |

Her mod kendi satırında: solda başlat, sağda devam. **DEVAM ET kayıt yokken de
ekranda durur**, sönük ve basılamaz — kayıt varken ortaya çıkan bir düğme
yerleşimi kaydırıyordu ve aynı noktaya dokunan oyuncu bir oturumda BAŞLA'ya,
diğerinde DEVAM ET'e basıyordu. Serbest modun devam düğmesi serbest modun
rengini taşır: satırın iki düğmesi aynı modun iki kapısı.

**Kayıt varken BAŞLAT iki dokunuş ister.** İlk dokunuş düğmeyi "kayıt silinecek —
tekrar bas" uyarısına çevirir, 4 sn içinde ikincisi başlatır. Ayrı bir "YENİ
OYUN" düğmesi yerine var olan düğmenin ne yapacağını dürüstçe söylemesi seçildi;
tek dokunuşla silmek, yan yana duran BAŞLA/DEVAM ET'te bir yanlış dokunuşun
bütün kampanyayı götürmesi demekti.

**Upgrade ekranında ANA MENÜ** (KAPAT'ın solunda). Sahneyi yeniden yükler, yani
ölümdeki RESTART ile AYNI yoldan menüye döner — ikinci bir "oyunu sök" yolu,
sıfırlanması unutulan bir statiğin sızması demekti (yetim kalkan havuzu hatası
tam böyle doğmuştu). Her iki modda dünya olduğu gibi kaydedilir (bkz. "Tam
Kayıt"); onay istemez, kaybedilecek bir ilerleme yok.

Zorluk seçimi buraya taşındı; daha önce yalnızca Game Over panelindeydi ve oyuncu
zorluğu ancak öldükten sonra değiştirebiliyordu.

**Game Over ekranında zorluk seçimi YOK — yalnızca RESTART var.** İki ekranda
da sorulunca aynı karar iki kez alınıyordu: Game Over'da seçilen zorluk,
RESTART'ın döndüğü açılış menüsünde hemen tekrar değiştirilebiliyordu. Zorluğun
tek sahibi `StartMenuUI`.

**Serbest modun zorluğu SAATTEN DEĞİL, YOK EDİLEN DÜŞMANDAN gelir.**

Eskiden geçen süreden bir *seviye* hesaplanıyordu (`_freeElapsed += Time.deltaTime`).
O saat oyuncunun yaptığı hiçbir şeye bakmıyordu: gemileri öldürebilsen de
öldüremesen de, kaynak toplasan da toplamasan da düşmanlar güçleniyordu. Geri
düşen oyuncu bir daha toparlayamıyordu ve bunun kendini besleyen bir tarafı
vardı — saha dolduğu için enkaz düşmüyor, yani toparlanmak için gereken kaynak
da akmıyordu.

Ölçü artık oyuncunun **temizlediği tehdit puanı**: kampanyanın dalga kurarken
kullandığı para biriminin AYNISI (`ThreatBudget`). Kaleci öldürmek 20 puan,
Swarm öldürmek 1 puan ilerletir; `threatPerRampLevel` (20) puan bir seviye eder.
Yalnızca gerçek ölüm sayılır — ekrandan çıkarak kaybolan gemi oyuncunun
kazanımı değildir. Sonuç kendini dengeler: takılan oyuncuda zorluk durur, hızlı
temizleyende hızlı yükselir.

### Serbest mod DALGA gönderir, tek tek gemi değil

Eskisi sabit bir aralıkta bir gemi doğuruyordu: sahne ne doluyor ne boşalıyordu
— ne bir dalganın gerilimi ne de aralardaki nefes vardı, yalnızca düz bir
sızıntı. Artık kampanyayla aynı dalga ritmi geçerli; ayrıldığı tek nokta
**bekleme kuralı**:

| | Sonraki dalga ne zaman gelir |
|---|---|
| **Kampanya** | Öncekinin TEMİZLENMESİ beklenir |
| **Serbest** | `waveInterval` (20 sn; ilk iki dalga arası 10) dolunca — ya da saha erken temizlenirse HEMEN |

"Bitmeden başlamaz" kuralı kampanyada anlamlı (level bir bütündür), serbest
modda değildi: oyuncu son bir gemiyi kovalarken oyun duruyordu. Erken bitirmek
artık cezalandırılmıyor, ÖDÜLLENDİRİLİYOR — sonraki dalga beklemeden gelir.

**İKİ AYRI KADRAN VAR ve karıştırılmamalıdır:**

| Kadran | Neyi belirler | Nereden gelir |
|---|---|---|
| **Dalga bütçesi** | KAÇ TANE gemi | Oyuncunun TOPLADIĞI kaynak |
| **Rampa seviyesi** | NE KADAR SERT | Oyuncunun temizlediği tehdit |

İkisini aynı anda artırmak, log'da hangisinin fazla geldiğini okumayı imkânsız
kılardı. Aynı gerekçeyle **`waveInterval` SABİTTİR**: sıklık ve büyüklük aynı
anda açılırsa ölçüm iki bilinmeyenli olur. Önce tek kadranla ölçüp sonra karar
vereceğiz.

### Dalga bütçesi saatten kaynağa taşındı (denge r1)

Bütçe eskiden her dalgada **×1.10 bileşik** büyüyordu ve dalgalar sabit bir
saatte geldiği için bu, oyuncu ne yaparsa yapsın 10 dakikada ~17× bütçe
demekti (ölçülen 11×; farkı valfin geciktirdiği dalgalar kapatıyor). Yani
rampadan sökülen saat bütçede duruyordu — üstelik daha sert biçimde, çünkü
rampa doğrusal, bileşik büyüme üsteldi.

**Ölçüm.** Dört serbest oturumda dakika başına *oyuncunun verdiği hasar ÷
sahaya gelen HP* oranı:

| dakika | tarayıcı (195311) | PC (025043) |
|---|---|---|
| 0 | 3.45 | 2.75 |
| 5 | 1.43 | 1.30 |
| 7 | **1.03** | 1.43 |
| 11 | — | **0.77** |

1.0'ın altı, geleni öldürmenin matematiksel olarak imkânsız olduğu yerdir.
Aynı aralıkta oyuncunun ateş gücü 2–3×, gelen HP 6.6–14.8× arttı.

**Para birimi neden TOPLANAN KAYNAK.** Öldürülen düşman pozitif geri besleme
yapar: büyük dalga → çok öldürme → daha büyük dalga. Üstelik oyuncunun tercihi
değildir, geleni öldürmek zorundadır. Kaynak ise oyuncunun güce çevirebildiği
tek şeydir; zorluğu ona bağlamak zorluğu oyuncunun GÜÇ EĞRİSİNE bağlamaktır.
Sayılan miktar depoya GİREN kaynaktır — tavana çarpıp yanan kısım oyuncunun
eline geçmez, güce dönüşmez, zorluğu da ilerletmemeli.

```
güç   = max(toplanan / resourcePerPower,  idlePowerPerMinute × dakika)
bütçe = 1 + budgetScale × güç ^ budgetExponent
```

| alan | değer | neden |
|---|---|---|
| `resourcePerPower` | 75 | 75 kaynak = 1 güç seviyesi |
| `budgetScale` | 5.0 | ölçülen oturumlara oturtuldu |
| `budgetExponent` | 0.58 | **1'in altı kasıtlı**: gelir doğrusal artarken zorluk kök gibi artar, yani ilerledikçe pay AÇILIR — zırh eşiğinin geride kalana verdiği ayrı cezanın karşılığı |
| `idlePowerPerMinute` | 0.2 | zemin, sürücü değil: kaynak yolu bunu her zaman geçer. Sırf toplamayarak zorluğu dondurup sonsuza dek güvenli farm yapmayı engeller |

Bileşik büyüme kalktığı için bütçe artık bir ÖNCEKİ bütçeye bakmıyor: geç
kalan oyuncu, bir daha asla yakalayamayacağı bir eğrinin altında kalmıyor.
Aynı oturumlara uygulandığında oran ortalama 2.16'da kalıyor, en düşük nokta
1.30 ve düşüş eğilimi kayboluyor. 20. dakikada bütçe ~17, eski formülde 830.

**Rampaya (düşman gücü) DOKUNULMADI** — hâlâ temizlenen tehditten geliyor.
Bütçe küçülünce öldürülen tehdit de kendiliğinden yavaşlar, yani rampa da
yumuşar. İki kadranı aynı anda oynatmak, hangisinin işe yaradığını okumayı
imkânsız kılardı; bu ölçüm sırasının kuralı.

%10 BİLEŞİKTİR ve hızlıdır — 20 saniyelik bir tempoda:

| dalga | dk | bütçe | rampa | denk kampanya leveli |
|---|---|---|---|---|
| 0 | 0.0 | **1** | 0.0 | 1 |
| 1 | 0.2 | **3** | 0.1 | 1 |
| 10 | 3 | 7 | 2.1 | 4 |
| 20 | 6 | 18 | 7.7 | 13 |
| 30 | 10 | 48 | 22.4 | 35 |

Bu oran bir BAŞLANGIÇ TAHMİNİDİR; doğrusu `wave` olaylarının log'undan
bulunacak.

### Açılış elle konur, formül üçüncü dalgadan devralır

İlk dalga **1 tehdit** (tek Swarm), ikincisi **3** ve arası yalnızca 10 saniye.
Bu iki sayı formülden GELMEZ, `startWaveBudget` / `secondWaveBudget` /
`openingInterval` olarak elle konur — %10 büyüme 1'i 1.1 yapar, yani ikinci
dalga birincinin aynısı olurdu. Açılış bir eğri değil, iki adımdır: oyuncu
ilkinde tek gemiyi tanır, ikincisinde kalabalığın geldiğini anlar.

Bileşik büyüme 3'ten devam ettiği için eğrinin tamamı eski hâline göre ~1.5×
yukarı kaydı — bunun yan etkisi boss'un ARTIK ULAŞILABİLİR olması: eşik (40)
29. dalgada, yani ~10 dakikada aşılıyor. Ölçülen ilk oturumda bütçe 35'te
kalmış ve boss hiç gelmemişti.

### Valf TEHDİTLE ölçülür ve süresizce bekletemez

Saha doluyken zamanlı dalga ertelenir. Bu valfin iki kuralı da ÖLÇÜMLE düzeldi.

**Birincisi: ölçü gemi sayısı değil TEHDİT PUANI.** "4 gemi" derken 4 Swarm
(tehdit 4) ile 4 Kaleci (tehdit 108) aynı sayılıyordu; valf erken oyunda
boğuyor, geç oyunda hiçbir şey ifade etmiyordu. Tehdit puanı zaten dalga
bütçesiyle aynı para birimi: "sahada ne kadar iş var" ile "dalgada ne kadar iş
gönderiyorum" aynı soru.

**İkincisi: gecikmenin bir sınırı var** (`maxWaveDelay`, 15 sn). Ölçülen ilk
oturumda 3. dalga 40.5, 4. dalga 61.6 saniye gecikmişti ve sebebi şaşırtıcıydı:
ekran BOŞ DEĞİLDİ, dört Swarm dolaşıyordu. Oyuncu ilk 150 saniyede ana silahla
asteroitlere 56, Swarm'lara 21 isabet almış; Swarm'ların ortalama yaşam süresi
44.5 saniye ama ateş altında geçirdikleri süre yalnızca 10 saniye. Yani oyuncu
kazıyordu ve valf onun adına oyunu duraklatıyordu.

Farm etmek için bir süre olmalı — ama sınırsız olmamalı. Süre dolunca dalga
sahada ne olursa olsun gelir, yani bir dalga en fazla `aralık + 15` saniye
gecikebilir.

**BOSS serbest modda BÖLÜM SINIRINDA gelir** (denge r16). Kampanyanın
kuralının aynısı: rampanın denk leveli bir bölümün son levelini (10, 20, …)
geçtiği ilk dalgada o bölümün boss'u gelir — ilk boss rampa ~6'da Nöbetçi,
sonra her bölümde bir tane, bölüm 9'da iki Dreadnought, bölüm 10'dan sonra
her bölüm boyunda bir Kovan Zihni. Boss BÜTÇEDEN ÖDENMEZ; dalganın normal
kadrosu onun refakatidir. Geçilen sınır kayda girer (`FreeRunState.bossChapter`).

Eskiden boss bütçe eşiğine (`bossMinBudget` 40) bağlıydı ve o eşik bütçenin
dalga başına %10 bileşik büyüdüğü dönemde konmuştu (29. dalga, rampa ~22).
Denge r1 bütçeyi toplanan kaynağa bağlayınca eşik güncellenmedi ve iki kadran
gelir üzerinden kilitlendi: gelir tehdit başına sabit (~2 kaynak), 40 bütçe
~2.600 kaynak, o kaynak ~1.300 temizlenmiş tehdit, yani rampa 60+ ve denk
level 91+. **Ölçülen yedi oturumun yedisinde ilk boss Kovan Zihni'ydi**
(level 100 statları: 4.890 HP, zırh 20, yedi hardpoint) ve oyuncu 40 saniye
içinde öldü. Oyuncunun becerisinden bağımsız, yapısal bir sonuçtu.

**Boss sahnedeyken yeni dalga GELMEZ** — tek istisna budur. Boss dövüşü zaten
sahnenin tamamını istiyor; üstüne dalga bindirmek onu bir dövüş değil bir
kalabalık yapardı. Boss'un statları kampanyadaki gibi bölümün son levelinden
gelir (`BossShipData.CreateForChapter`).

**Açık kalan:** rampanın denk leveli doğrusal ilerliyor (20 tehdit = 1 rampa,
1 rampa = 1.5 level) ama kampanyanın birikimli tehdidi üstel. İlk 10 levelde
ikisi örtüşüyor (~120 tehdit); level 50'de kampanya 1.900, serbest 670;
level 100'de 29.000'e karşı 1.330. Yani geç bölümlerin boss'u serbest modda
kampanyadakinden çok daha az güçle karşılanıyor. Ölçülüp karar verilecek.

Dalga kadrosu formasyon düzeninde doğar; formasyon seçimi ve sıralama kampanyayla
AYNI koddan gelir (`ChapterManager.PickFormation` / `SortByFormation`), doğurma
işi de öyle (`EnemySpawner.SpawnFormation`) — iki mod arasında ikinci bir kopya
kalmadı.

Sahne taraması kare başına değil `ScanInterval` (0.25 sn) aralıklarla yapılır:
`FindObjectsByType` bütün sahneyi gezer ve "saha temizlendi mi" sorusunun
saniyede 60 kez sorulmasının karşılığı yok.

| | Formül | 0 puan | 90 | 150 | 250 | 350 |
|---|---|---|---|---|---|---|
| Açık tipler | `threatScore ≤ 1 + seviye × 0.7` | Swarm | +Avcı | +Bomber | +Bariyer, Shield, Sülük, Hayalet, Bölünen, **Armored** | +Obüs, Karıştırıcı, Onarıcı, BombRunner |
| Sahadaki tehdit tavanı (valf) | `6 + seviye × 2` (tavan 60) | **6** | 15 | 21 | 33 | 45 |
| Denk kampanya leveli | `1 + seviye × 1.5` | 1 | 8 | 12 | 20 | 27 |
| Manevra / kaçamak | o levelin `LevelCurve` değerleri | 0.70 / 0.00 | 0.79 / 0.29 | 0.84 / 0.46 | 0.93 / 0.79 | 1.00 / 1.00 |

`threatPerLevel` 0.4 → 0.7: tehdit tablosu formüle geçince tüm sayılar yükseldi
(Armored 7 → 9, Bariyer 3 → 7), yani AYNI kilit oranı tipleri çok daha geriye
atıyordu. Kilit tehdit puanı cinsinden ölçüldüğü için tablo değişince onun da
ölçeklenmesi gerekti — açılış sırası ve mesafeleri korundu.

**SAYI ile TİP ayrı kollardır.** Rampa iki kez toptan yavaşlatıldı ve ikisinde de
oyunun başı sıkıcı hâle geldi: sahada tek bir Swarm, altı saniyede bir yenisi.
Oysa bir Swarm daha eklemek TEMPO'yu artırır, yeni bir TİP açmak DUVAR örer.
Şimdi sayı hızlı büyüyor (dalga bütçesi ×1.10), tipler yavaş açılıyor.

**Rampa kendi ölçekleme formülünü YAZMIYOR**, yalnızca bir kampanya leveli
seçiyor (`EquivalentLevel`) ve çarpanları `LevelCurve`'den okuyor. Ayrı
formülün en tehlikeli parçası zırhtı: `armor = seviye × 1.2` ile birkaç
dakikada **6 zırh** oluşuyordu; kampanyada 6 zırha ancak ~level 45'te ulaşılır,
oysa oyuncu serbest modda başlangıç donanımıyla. O tuzak artık iki kez kapalı —
tek formül var ve o formül zırhı hiç ölçeklemiyor.

**Rampa artık düşmanı GÜÇLENDİRMİYOR.** Düşman statı düzleştikten sonra
(bkz. "Düz Düşman Statı") rampanın taşıdığı tek şey uçuş karakteri; HP, hasar ve
zırh levelden gelmiyor. Yani serbest modun rampası üç iş yapıyor: tip açmak,
saha tavanı koymak, uçuşu kıvraklaştırmak. Sertlik tamamen dalga bütçesinden —
yani oyuncunun topladığı kaynaktan — geliyor.

Bu bir sadeleşme ama aynı zamanda **kapatılmamış bir açık**: kampanyada kaybolan
HP büyümesi bütçe katsayısına devredildi, serbest modun bütçesi ise AYRI bir
formülden geldiği için aynı devir oraya ulaşmadı. Serbest mod ölçülebilir
biçimde kolaylaştı. Telafi noktası `budgetScale` / `budgetExponent`;
**ölçmeden dokunulmadı** — denge r1'in kuralı, iki kadranı aynı anda oynatmamak.

**Açılış SIRASI artık doğru.** Tehdit tablosu formülden gelince sıra
kendiliğinden düzeldi: Avcı (4) → Bomber (6) → Shield/Sülük (7) → **Armored (9)**.
Gerçek zorluk sırası da bu — Avcı 25 HP'lik bir kağıt uçak, Shield'in kalkanını
kinetik ×1.5 ile kırarsın, Armored ise başlangıç silahına karşı 267 efektif
HP'lik bir duvar. Eskiden tehdit 4'le Armored hepsinden ÖNCE geliyordu.

**AĞIR TİP YALNIZ GELİR** (`heavySoloRatio` = 0.5). Tehdit puanı o anki tavanın
yarısından büyük olan tipten sahada en fazla BİR tane bulunur. Ölçü mutlak değil
görelidir: yeni açılan tip tanım gereği tavanın tepesindedir, yani hep yalnız
gelir; havuz büyüyüp o tip sıradanlaştıkça kendiliğinden çoğalır. Armored ~229
puanda açılıyor, ÇİFT gelebilmesi için tavanın 18'e çıkması — yani ~487 puanlık
bir temizlik — gerekiyor. Yeni açılan ağır bir tipin AÇILDIĞI AN çifter gelmesi,
oyuncunun eline yeni bir cevap geçmeden iki katı duvar demekti.

**Siper gemisi serbest modda da iki kurala tabidir** (`RollUnlockedType`):
yalnız gelmez ve aynı anda en fazla `maxBarriersAlive` (1) tane bulunur.
Birincisi kampanyada zaten vardı (`FillByBudget`), serbest modda HİÇ YOKTU —
oysa gerekçe modun değil, gemi tipinin kendisine ait. İkincisi yeni ve serbest
moda özgü bir boşluğu kapatıyor: kampanyada dalga bittiğinde siperlere çekilme
emri verilir (`Withdraw`), serbest modda böyle bir an yoktu. Siper hiç hasar
vermez, ölmez (kalkanı boşalınca çekilip şarj olur) ve sayılmaz — yani hiçbir
şey onu sahneden çıkarmıyordu. Üç siper bir DUVAR eder: oyuncunun ateş hattı
tamamen kapanır ve yapabileceği bir şey kalmaz.

`EnemySpawner.debugLevel` doldurulursa rampa devre dışı kalır ve o levelin
sabit zorluğu kullanılır.

Serbest modda küçük bir asteroit alanı da kurulur (3 asteroit) — yoksa hiç
kaynak akmaz ve oyuncu hiçbir şey inşa edemez.

Menü açıkken oyun `SpeedController.Pause()` ile durdurulur — `Time.timeScale`
doğrudan ezilmez, hız sistemiyle çakışmasın diye. `StartMenuUI.IsOpen` açıkken
Tab / upgrade ekranı kilitlidir. Canvas runtime'da kurulur (GameManager deseni),
ayrı sahne gerekmez.

### Spawn Mimarisi — Tasarım Kararları

Sorumluluk ayrımı:

| | Karar | Uygulama |
|---|---|---|
| `ChapterManager` | **NE** spawn edilecek — bütçe, dalga, formasyon, hangi bölüm | — |
| `EnemySpawner` | — | **NASIL** kurulacak: GameObject, HealthBar, bölüm çarpanları |
| `AsteroidSpawner` | — | Alan yoğunluğunu korur |

**Tek inşa yolu.** Oyunda `AddComponent<EnemyBot>()` çağıran tek yer
`EnemySpawner.Spawn()`. Bölüm çarpanları (HP / hasar / kaçamak) orada uygulanır,
dolayısıyla ikinci bir yol sessizce ondan sapamaz. Boss'un drone üretimi de bu
yoldan geçer.

Çağıran bölümü bilmek zorunda değildir: `Spawn(data, pos)` çarpanları
`ChapterManager.CurrentChapter`'dan okur. Açıkça `Spawn(data, pos, chapter)`
denirse o bölüm, `null` denirse çarpansız düşman kurulur.

**Base class yok.** `EnemySpawner` ve `AsteroidSpawner` ortak bir soyutlamadan
türemiyor; paylaştıkları tek şey "sahne kenarından bir şey üretmek" ve o üç satır.
Ortaklık gerçekten belirginleşirse sonra çıkarılır.

**Serbest mod** (`EnemySpawner.debugFreeSpawn`) dalga sistemini beklemeden düşman
akıtır; test içindir, varsayılan kapalıdır ve `ChapterManager` sahnedeyken
otomatik kapatılır. Aynı `Spawn()` metodunu çağırdığı için gerçek oyundan farklı
bir düşman üretmesi mümkün değildir — eskiden ayrı bir kod yolu olduğu için
çarpansız düşman üretiyor ve testi yanıltıyordu.

### Dalga Temposu — %90 Eşiği, Kollar ve Cümbüş

Düz statla dalgalar onlarca gemiye çıkınca eski akış iki yerden kırıldı:
sonraki dalga ancak SON gemi ölünce geliyordu (son üç gemiyi kovalamak leveli
dakikalarca, hiçbir şeyin olmadığı bir bekleyişte uzatıyordu) ve dalganın
bütün gemileri tek noktada doğuyordu (46 gemi üst üste binmiş upuzun bir
kolondu). Üç kural bunları çözüyor ve üçü de `ChapterManager`'da.

**1. Ara dalgalar %90'da geçer** (`BalanceConfig.waveClearRatio`). Dalganın
tehdidinin %90'ı yok edilince sonraki dalga gelir. **Kalanlar KAÇMAZ** —
savaşmaya devam eder, yeni dalga onların üstüne biner. Üst üste binme
kalabalığın asıl hissi.

- Yalnızca **o dalganın** gemileri sayılır: her gemi doğduğu dalganın seri
  numarasını taşır (`EnemyBot.waveTag`). Önceki dalgadan kalanlar yeni dalganın
  eşiğini etkilemez.
- **Payda kadronun TAMAMIDIR**, doğmuş gemiler değil — kollar hâlinde gelen bir
  dalgada ilk kol hızla ölürse henüz doğmamış kollar sayılmadan dalga
  "temizlendi" sanılırdı. Kollar bitmeden dalga zaten bitmez.
- Küçük dalgalarda kural kendiliğinden devre dışı: 3 Swarm'da %10 = 0.3 tehdit,
  yani hepsi ölmeli. Kıyas kayan noktaya karşı payla yapılır; 10 × (1 − 0.9)
  float'ta 1'in hemen altına düşebilir ve kalan tek Swarm yuvarlamaya kalırdı.
- Bölünen'in parçaları ve boss dronları etiketsizdir: ara eşiğe girmezler,
  diğer artıklar gibi savaşmaya devam ederler.
- **Biten dalganın SİPERLERİ çekilir**, savaşan gemileri değil. Eskiden her
  dalga sonunda sahne boşaldığı için siperler de çekiliyordu; artık ara dalgalarda
  kimse çekilmediğinden level içinde birikir ve üç siper bir duvar ederdi.

**Levelin SON dalgası tam temizlenme bekler** — ve o an sahnedeki HER
engelleyici gemi sayılır, hangi dalgadan kalmış olursa olsun. Level sınırı temiz
olmalı: kayıt alınıyor, bant çıkıyor, bölüm sonunda diyalog ekranı açılıyor.
Level başı kaydı gemileri tutmadığı için sınırda sağ kalan bir gemi, kapatıp
açarak silinebilen bir kaçış yolu olurdu.

**2. Büyük dalga KOLLAR hâlinde gelir.** 12 gemiye kadar her şey eskisi gibi
tek seferde doğar. Daha büyük kadro önce kollara **kart dağıtır gibi** dağıtılır
(sırayla kesilseydi ilk kol bütün öncüleri, son kol bütün ağırları taşırdı), her
kol kendi formasyonunu seçer ve 1.5 sn arayla gelir. Kuralın ruhu korunur:
dalga bir OLAYDIR, damla damla sızmaz.

**3. Cümbüş** — her bölümün **5. levelinde** orta dalga (`surgeLevelInChapter`).

| | Değer | Neden |
|---|---|---|
| Kompozisyon alfası | **2** (normal 0.5) | Swarm, Kaleci'den 729× sık seçilir; aynı bütçe ~3.4× gemi |
| Bütçe payı | levelin **%55'i** | diğer dalgalar kalanı eski oranlarıyla paylaşır |
| Uyarı | bant + **5 sn** nefes (normal 2) | oyuncu upgrade ekranında karar verebilsin |

**Cümbüş bütçe EKLEMEZ, yeniden dağıtır.** Levelin toplamı değişmediği için gelir
eğrisi ve ekonomi etkilenmez; değişen levelin ŞEKLİ. Ölçülen (toplam her levelde
±1 korunuyor):

| Level | Normal dalgalar | Cümbüş leveli | Cümbüş dalgası | Kol |
|---|---|---|---|---|
| 5 | 2/3/3 | 2/**5**/2 | 5 gemi | 1 |
| 25 | 6/8/9 | 4/**13**/6 | 8 gemi | 1 |
| 45 | 16/20/26 | 11/**34**/17 | 18 gemi | 2 |
| 75 | 48/60/75/94 | 30/37/**152**/58 | 74 gemi | 7 |
| 95 | 129/162/202/253 | 80/100/**411**/156 | **197 gemi** | 17 |

**Neden ORTA dalga:** son dalga tam temizlenme bekler; cümbüş sonda olsaydı %90
kuralı onun için hiç işlemez ve oyuncu ~190 geminin son birkaçını kovalardı.
Ortada olunca kalanları son dalganın üstüne biner.

**Neden deterministik (hep 5. level):** kaçamak manevra desenleriyle aynı
gerekçe — oyuncu kalıbı öğrenip ona göre hazırlanabilmeli.

**Uyarı aynı banttır** (`LevelBannerUI.ShowSurge`), ayrı bir UI öğesi değil:
oyuncu o bandı her levelde görüyor ve yerini biliyor.

**Kayıt:** `EnemyBot.waveTag`, dalganın seri numarası ve doğurduğu tehdit, ve
**henüz doğmamış kolların kadrosu** (tip adıyla) kaydedilir. Kolların ortasında
kaydedip açmak dalganın geri kalanını silerdi — tam kayıt kuralının kapattığı
kaçış yolunun aynısı. Dalga etiketi geri yüklemede `Start`'ı BEKLEMEZ, gemi
kurulurken atanır: `ChapterManager` aynı karede sahneyi sayarsa etiketsiz
gemileri görüp dalgayı erkenden geçirirdi. Geri yükleme sürerken temizlik
kontrolü hiç yapılmaz (`WorldSave.IsRestoring`).

**Kaydet → yükle → kaydet testi bu değişiklik için KOŞULMADI** — proje kuralı
gereği koşulmalı (`--kayit-testi`), sim player'ı yeniden alınarak.

**Ölçülmemiş / açık:**
- **Erken cümbüşler yumuşak.** Bölüm 1–3'te cümbüş dalgası 5–8 gemi, normal
  dalgadan birkaç fazlası; "aşırı kalabalık" ancak bölüm 5'ten sonra başlıyor.
  Ayar noktası `surgeBudgetShare` — ama oynamadan dokunulmadı.
- **Performans tavanı ölçülmedi.** Lv95 cümbüşü ~197 gemi, üstüne önceki
  dalgaların artıkları ve mermileri.
- Temizlik taraması artık kare başına değil 0.25 sn'de bir (`FindObjectsByType`
  bütün sahneyi geziyor ve sahne onlarca gemiye çıktı).

### Formasyon Sistemi — Düzeltilen Hata

Formasyon şablonları (`FormationTemplate`) yazılmıştı ama **hiç çalışmıyordu**;
üç ayrı sebepten, üçü aynı anda:

1. **Dalganın gemileri `spawnInterval` (3 sn) arayla TEK TEK doğuyordu.**
   Altı gemilik bir dalga 18 saniyeye yayılıyor, ilk gelen ölmeden sonuncusu
   doğmuyordu — formasyonun var olduğu bir an hiç oluşmuyordu.
2. **`RoleSlot.offset.x` hiç okunmuyordu**, yalnızca `.y`. Ok formasyonunun
   tamamı x ekseninde tanımlıdır (0.6 / 0.2 / 0 / −0.4), dolayısıyla hangi
   şablon seçilirse seçilsin düzen aynı dikey çizgiye çöküyordu.
3. **Doğan gemi anında kendi `ShipBrain`'ini çalıştırıyor ve RASTGELE bir
   yaklaşma açısı seçiyordu** (`_approachAngle = Random.Range(0, 360)`).
   Formasyon yalnızca bir doğum ofsetiydi; uçuş sırasında korunmuyordu.

Ayrıca gemi sayısı yuva sayısını aşınca indeks mod alınıyor, fazla gemiler
öndekilerin tam üstüne doğuyordu.

**Artık grup gerçek** (`FormationGroup`): tek bir *çapa* noktası hedefe doğru
ilerler, gemiler o çapaya göre kendi yuvalarını tutar.

| Karar | Gerekçe |
|---|---|
| Çapa **en yavaş üyenin** hızıyla gider (×0.85) | Yoksa hızlılar öne fırlar ve formasyon ilk saniyede dağılır |
| Formasyonda **salınım kapalı** | Kaçamak manevra düzeni bozar; düzenli gelen bir filo dağınık bir sürüden daha tehditkâr görünür |
| Çapa hedefe 9 birim kalınca **dağılır** | Formasyon bir YAKLAŞMA düzenidir, dövüş düzeni değil. Yakın dövüşte tipe özgü davranış (yörünge, dalış, bomba koşusu) çok daha ilginç |
| 30 sn emniyet süresi | Hedefe varamayan bir çapa yüzünden dalga sonsuza dek formasyonda kalırsa level de ilerlemez |
| Bomba / komponent burst'ü formasyonda ateşlenmez | Onlar tipin kendi davranışına ait, yaklaşma sırasında anlamsız |

`WaveData.spawnInterval` ve `ChapterData.defaultSpawnInterval` silindi —
dalga tek bir olay olduğuna göre "dalga içi aralık" diye bir şey yok.

### Bölüm Yapısı — 100 Level, 10 Bölüm, 10 Boss

**Bölüm = 10 level. Her bölümün 10. leveli boss levelidir.** Tek gerçek sayı
`GameProgress.CurrentLevel`'dır (1–100); bölüm ondan türer.

**Zorluk bölümden değil LEVELDEN gelir.** Bölüm sınırı yalnızca tema ve yeni bir
düşman tipi getirir — zorluk orada sıçramaz, sürekli akar. Eskiden her bölümde
elle yazılmış `enemyHpMultiplier` ve wave dizileri vardı; 10 bölüm için idare
edilebilirdi, 100 level için edilemez.

**Ama zorluk artık STATTAN değil SAYIDAN gelir** (bkz. "Düz Düşman Statı"):

| Formül | Değer | Lv100 |
|---|---|---|
| Bütçe `ThreatBudget(n)` | `9 × 1.053^(n−1)` (r8) | **1.494 (166×)** |
| Çöp gemi HP / hasar / zırh | **levelden gelmez** | 1.0 / 1.0 / +0 |
| `EvasionMultiplier(n)` | `n = 1..25 arası doğrusal` | 1.0 |
| `MobilityMultiplier(n)` | `0.7 → 1.0`, aynı eğri | 1.0 |
| `HpMultiplier(n)` — **yalnızca boss** | `1.0233^(n−1)` | 9.8× |

`DamageMultiplier(n)` ve `Armor(n)` eğrileri SİLİNDİ — çağıranları kalmamıştı
ve çalışmayan bir eğriyi taşımak, olmayan eğriden kötüdür.

**Wave'ler elle yazılmaz.** `ChapterManager` levelin tehdit bütçesini dalgalara
böler (level < 50 → 3 dalga, sonrası 4).

**Dalga bütçesi GEOMETRİK bölünür:** her dalga bir öncekinden %25 daha ağırdır
(`BalanceConfig.waveBudgetGrowth`). Eskiden eşit bölüşüm + son dalgaya sabit bir
zam vardı; level düz gidip sonunda tek sıçrama yapıyordu. Artık baştan sona
tırmanıyor: Lv75'te dalgalar 9 / 11 / 14 / 17.

**OYUNUN İLK LEVELİ İSTİSNADIR ve elle yazılır:** `1 / 3 / 3`
(`ChapterManager.OpeningWaveBudgets`). Level 1 bir denge eğrisi değil bir
TANIŞMADIR — oyuncu ilk dalgada tek gemiyi tanır, ikincisinde kalabalığın
geldiğini anlar.

Formül bunu üretemiyor: geometrik bölüşümde ikinci dalganın birinciye ORANI,
büyüme katsayısının kendisidir. Level 1 bütçesi 7 iken yuvarlama ikinci dalgayı
2'ye çakılı tutuyor — büyümeyi 1.25'ten 2.5'e çıkarmak bile 1/2/4 veriyor.
"1 sonra 3" için taban bütçeyi 10'a çıkarmak gerekirdi ve o değişiklik level 1'i
değil YÜZ LEVELİN HEPSİNİ %43 kaydırırdı (üstelik geliri sabit tutmak için
`dropPerThreat`i de düşürmek gerekirdi). Onboarding zaten özel bir andır;
bedeli üç sayıdır, kampanyanın tamamı değil.

**Toplam tam 7** — levelin bütçesinin aynısı, ve bu bir kısıt. 1/3/5 denendi:
level 1'i 9'a çıkarıyordu, oysa level 2 formülden 2/2/3 = 7 geliyor. Oyuncu
level 1'i beş gemilik dalgayla bitirip level 2'ye iki gemiyle başlıyordu — bir
TESTERE DİŞİ. Son iki dalganın eşit olması "level tırmanır" kuralından bir ödün
ama levellerin ARASINDAKİ akış, bir levelin İÇİNDEKİ tırmanıştan önemli.

Bir ara `waveBudgetGrowth` 1.25 → 1.6 yapılmıştı, aynı amaçla (7 bütçeyi
1/2/3'e bölmek için). İşe yarıyordu ama bedeli yüz levelin tamamında daha sivri
son dalgalardı: Lv100'ün son dalgası 33'ten 43'e çıkıyordu. Açılış elle
yazılınca o gerekçe kalktı ve katsayı 1.25'e geri alındı.

**BİR DALGA TEK BİR OLAYDIR VE FORMASYONLA GELİR.** 12 gemiye kadar bütün
gemiler aynı anda doğar; daha büyük dalgalar 12'lik formasyonlar hâlinde 1.5 sn
arayla KOLLAR hâlinde gelir. Ayrıntı: "Formasyon Sistemi" ve "Dalga Temposu"
bölümleri.

**Üç özel level tipi:**
- **Bölümün 5. leveli** cümbüştür — bkz. "Dalga Temposu".
- **Bölümün 1. leveli** yalnızca o bölümün yeni tipini getirir. Oyuncu bir tipin
  davranışını kalabalık içinde öğrenemez.
- **Bölümün 10. leveli** boss: önce escort dalgası, sonra boss + refakat.

| Bölüm | Level | Sektör | Yeni tip | Boss | Sınadığı şey |
|---|---|---|---|---|---|
| 1 | 1–10 | İlk Temas | Swarm | Nöbetçi | temel mekanik |
| 2 | 11–20 | Devriye Hattı | Armored | Devriye Lideri | silah tipi seçimi |
| 3 | 21–30 | Kalkan Duvarı | Shield | Kalkan Matriksi | kalkan katmanı |
| 4 | 31–40 | Bomba Yağmuru | Bomber | Bombardıman Platformu | Point Defence |
| 5 | 41–50 | Avcı Sürüsü | Interceptor | Zırhlı Kale | zırh eşiği (zırh 12) |
| 6 | 51–60 | Uzun Menzil | Artillery | Obüs Hattı | menzil |
| 7 | 61–70 | Karartma | Jammer, Phantom | Karıştırıcı | enerji |
| 8 | 71–80 | Onarım Kovanı | Regenerator, Leech | Kovan Anası | DPS eşiği |
| 9 | 81–90 | Bölünen Sürü | Splitter | İkiz Dreadnought (×2) | hedef bölme |
| 10 | 91–100 | Kovan Zihni | Juggernaut | Kovan Zihni | hepsi (zırh 20) |

**Bölümün TANITILAN TİPİ her levelde garanti** (`WaveData.guaranteedType`, son
dalgaya konur). Dalga bütçesi levelin bütçesinin ~%40'ı olduğu için ağır bir tip
uzun süre HİÇBİR dalgaya sığmaz: level 12'de en büyük dalga 4 puanken Armored 7,
Bomber 10, Jammer 11 puan. Yani "Zırhlı birimler tespit edildi" diyen bölüm 2,
tanıtım levelinden sonra tek bir zırhlı göstermeden bitiyordu — bölüm kimliğini
yalnızca ilk levelinde taşıyordu. Garanti, `FillByBudget`'ın boş-dalga kuralıyla
aynı gerekçeye dayanır: bütçeyi bir tip kadar aşmak, bölümün kimliğini hiç
göstermemekten iyidir.

**Boss'lar formülden türer** (`BossShipData.CreateForChapter`): gövde
`500 × HpMultiplier(n)`, hardpoint sayısı `2 + bölüm/2`, her biri
`120 × HpMultiplier(n)`. Elle yazılan tek şey mekanik ve isimdir.

Eski `CreateCarrierCommand()` duruyor ama artık çağrılmıyor — referans olarak
bırakıldı.

---

## Teknik Kararlar

### Ortam
- **Unity 6.3 LTS** (6000.3.11f1)
- **Template:** Universal 2D
- **Input:** New Input System (UnityEngine.InputSystem) — eski Input sistemi KULLANILMAZ
- **Render:** URP 2D
- **Platform:** PC + Android + WebGL

### Kod Kuralları
- `FindObjectOfType` yerine `FindFirstObjectByType` kullan (Unity 6 uyumu)
- Mouse input: `Mouse.current.position.ReadValue()`
- Touch input: `Touchscreen.current.primaryTouch.position.ReadValue()` — null check ile
- Tüm objelerin scale'i **uniform** olmalı (X=Y=Z). Şekil ve proporsiyon bilgisi sprite texture boyutundan gelir
- Prefablar: `Assets/Prefabs/` klasöründe
- Scriptler: `Assets/Scripts/` klasöründe

### Sahne Hiyerarşisi Kuralları
- Health/Shield barları her zaman ilgili objenin **child'ı** olmalı
- WeaponMount, PlayerShip'in child'ı
- Body (gövde sprite), PlayerShip'in child'ı
- Barlar world space'de her zaman dik ve yatay kalır (`rotation = Quaternion.identity`)

---

## Mevcut Scriptler

| Script | Görev |
|--------|-------|
| PlayerShip.cs | Ana gemi, sabit pozisyon, `TakeDamage(amount, bypassShields)` |
| WeaponMount.cs | Mouse'a dönen silah noktası |
| WeaponController.cs | Kinetic/Laser/Plasma ateş mantığı, Boost çarpanları |
| Bullet.cs | Oyuncu mermisi — hareket, trigger collision, 3sn sonra yok |
| BarrierShield.cs | Yönlü yay kalkanı — ayrı collider, önden gelen mermiyi emer |
| BubbleShield.cs | Küresel kalkanın çarpışma yüzeyi — kabuk artık vurulabilir |
| FormationGroup.cs | Bir dalganın birlikte uçan gemi grubu — çapa + yuvalar |
| ViewBounds.cs | Kameranın en geniş kadrajı; doğum ve silinme sınırları buradan türer |
| EnemyBot.cs | Data-driven düşman — hareket, ateş, direnç, zırh eşiği, faz/bölünme/onarım aurası, destek gemisi (zırh aurası, kalkan dalgası) |
| SupportAuraFx.cs | Destek gemilerinin görseli — Muhafız'ın ışın/ikon bağları, Besleyici'nin dalgası, soluk menzil halkası |
| Asteroid.cs | Parçalanabilir asteroit — Large→Medium→Small, çarpma hasarı, enkaz bırakır |
| Debris.cs | Enkaz — sürüklenip durur, kökene göre şekil + tipe göre renk, ömür sonunda solup yanıp söner |
| ShootableMarker.cs | Vurulabilir mühimmatın etrafında yanıp sönen köşe parantezleri |
| LevelBannerUI.cs | Her level başında üstte 2–3 sn görünen level / bölüm bandı |
| FireControl.cs | Nişan modu kuralları (`AimMode`, VARSAYILAN/ÖZEL anahtarı) ve nişan isabetinin tek sahibi |
| ComputerComponent.cs | Atış kontrol bilgisayarı — öngörü / hassasiyet / güdüm, gemide tek |
| MainGunAim.cs | Ana silahın Seçili hedef / Otomatik modları — namluyu döndürür, tetiği çeker |
| TargetMarker.cs | Sol tıkla işaretlenen hedef ve üstündeki nişangâh |
| ComponentCatalog.cs | Tüm komponent tanımlarının tek sahibi — ne var, kaça, hangi zincirle |
| BalanceConfig.cs | Gelir ve zırh eğrilerinin tek sahibi (SO; asset yoksa varsayılan) |
| LevelCurve.cs | Düşman ölçeklemesi: kaçamak ve manevra levelden türer; HP/hasar/zırh DÜZ (yalnızca boss levelle büyür) |
| BalanceLog.cs | Denge ölçümü — ham olay kaydı (JSONL), her build'de açık |
| SimRuntime.cs | Simülasyon koşusu — tohum, hızlandırma, `--set` ezmeleri, bitiş |
| SimPilot.cs | Sahte oyuncunun nişan ve ateşi — isabet modeli burada |
| SimShopper.cs | Sahte oyuncunun alışverişi — iki profil, çıkmaz kaçınma |
| SimConfig.cs | Koşunun komut satırı yapılandırması |
| GameProgress.cs | Kampanyadaki yer: 100 level, 10 bölüm, bölüm başına 1 boss |
| SaveSystem.cs | Kayıt girişi — level başı kaydı (PlayerPrefs) + dünya kaydına yönlendirme |
| WorldSave.cs | Dünyanın tam kaydı — yakalama, dosya, kimlik tablosu, iki aşamalı geri yükleme |
| WorldState.cs | Tam kaydın veri yapıları, sahne nesnesi başına bir kayıt |
| SaveRoundTrip.cs | Simülasyonda kaydet → yükle → kaydet testi |
| StorageComponent.cs | Depo — kurulu olduğu sürece kaynak tavanını yükseltir |
| ITurretTarget.cs | Turretlerin nişan alabileceği her şeyin ortak arayüzü |
| CombatArea.cs | Dogfight sınırları — savaşçılar ekrandan çıkmasın |
| TurretTargeting.cs | Hedef puanlama formülü + kilit histerezisi |
| ShipMovement.cs | Roket-itkili uçuş modeli — burun itkisi, hıza bağlı dönüş, grip, fren |
| ShipBrain.cs | Taktik AI — Orbit/Strafe/HoverFire pattern'ları, ShipMovement'e komut verir |
| EnemyBullet.cs | Düşman mermisi — hull modu (kalkan üzerinden) veya komponent modu (doğrudan) |
| EnemySpawner.cs | Düşmanın TEK inşa yolu — GameObject, HealthBar, level ölçeklemesi. Serbest test modu içerir |
| AsteroidSpawner.cs | Asteroit alanının yoğunluğunu korur |
| StartMenuUI.cs | Açılış ekranı — kampanya / devam / serbest mod / zorluk / level seçimi |
| WebChrome.cs | Tarayıcı sayfasının APK / tam ekran düğmelerini yalnızca menü ve upgrade ekranında gösterir (`Plugins/WebGL/WebChrome.jslib`) |
| StarField.cs | Sürekli derinlikli toz; alan `ViewBounds.Visible`'dan, sayı yoğunluktan türer |
| CameraController.cs | Kadraj: WASD/ped/joystick ile kaydırma ve zoom, isteğe bağlı otomatik (imleç kenarda) kamera, cihaz ölçeği |
| CameraPadHUD.cs | Masaüstünde sol alttaki kamera pedi — WASD/Q/E/C ile aynı işi gören basılı tutulan düğmeler |
| CameraStickHUD.cs | Dokunmatikte yüzen kamera joystick'i + dikey zoom şeridi |
| HealthBar.cs | Can/kalkan barı, SpriteRenderer tabanlı, child olarak eklenir |
| GameManager.cs | HP sıfırlanınca Game Over, Restart, TimeScale yönetimi |
| ShipComponentBase.cs | Tüm komponentlerin base class'ı — HP, TakeDamage, zorluk-aware yıkım |
| ShipLoadout.cs | 10 slot yönetimi, silah zinciri + switch sistemi |
| ComponentDefinition.cs | ScriptableObject — komponent istatistikleri ve upgrade zinciri |
| DifficultyManager.cs | Easy/Normal/Hard statik seçim |
| BoostController.cs | Shield/Weapon boost toggle (static) |
| BoostHUD.cs | Boost butonları Canvas, upgrade açıkken gizlenir |
| ShieldGeneratorComponent.cs | Kalkan üretimi, Boost çarpanları |
| GeneratorComponent.cs | Enerji üretimi |
| RepairUnitComponent.cs | En hasarlı komponenti otomatik tamir eder |
| EnergyBus.cs | Enerji dağıtım sistemi — üretim/tüketim muhasebesi, Jammer kısar (JamFactor) |
| ResourceInventory.cs | Ham madde + kristal envanteri |
| UpgradeUI.cs | Tab ile açılan upgrade ekranı, 4 panel layout |
| SlotVisual.cs | World-space slot göstergesi — dolu slotta halka, boş slotta daire |
| EnemyInfoHUD.cs | Fare düşman üstündeyken sol üstte açılan bilgi kutusu |
| HudLayout.cs | Üst şeridin ve sol GENEL şeridinin ortak ölçüleri — bar yüksekliği, YÜKSELT/KAPAT dikdörtgeni, gemi durum barlarının yeri; bütün canvas'ların ölçekleyicisi (`SetupScaler`, telefonda arayüz ×1.2) |
| SafeArea.cs | HUD canvas içeriğini güvenli alana çeker — çentik + mobilde yuvarlak köşe payı |
| SpeedController.cs | Oyun hızı (1x / 3x / 10x) ve oyuncunun duraklatması (❚❚ düğmesi, P tuşu) |
| EnemyTier.cs | Düşman tier'ları — çarpanlar, zar tablosu, kayıt kodlaması |
| TierMarker.cs | Tier'lı düşmanın altındaki chevron işareti |
| ComponentStats.cs | Komponent sayaçları (hasar, isabet, emilen, üretilen…) + `DamageSource` hasar kaynağı kapsamı |
| EnergyBar.cs | Üst HUD şeridi: metal + kristal barları ve uyarı satırı (adı tarihsel — enerji barı sola taşındı) |
| ShipStatusHUD.cs | Solda HP / kalkan / enerji: oyunda ince çizgi, upgrade ekranında yazılı tam bar |
| HitEffect.cs | Çarpma kıvılcımlarının tek giriş noktası (`SpawnImpact`) + DeathEffect |
| Audio/Sfx.cs | Ses efektlerinin tek giriş noktası (`Play` / `Ui` / `StartLoop`) + ses düzeyi ayarı |
| Audio/SfxManager.cs | Çalıcı: 24'lük havuz, kare başına birleştirme, kopya tavanı, öncelik, ekran ve zoom kuralları, döngüler |
| Audio/SfxId.cs | Ses olayları ve kuralları (`SfxTable`) — dosya adları `Tools/SfxGen/sounds.js` ile aynı |
| ProjectileLook.cs | Mermi görünümünün tek sahibi — boyut hasardan türer, parlaklık + hâle; collider'a dokunmaz |
| SkinLibrary.cs | TÜM görsel üretiminin tek giriş noktası — skin varsa sprite, yoksa prosedürel dikdörtgen |
| SkinSet.cs | Skin'lerin tek sahibi (SO; Resources/SkinSet.asset). Ana aç/kapa anahtarı burada |
| SkinId.cs | Skin anahtarları. Düşman/boss anahtarları tip adından türer |
| HitboxOverlay.cs | Teşhis aracı — collider sınırlarını sprite üstüne çizer |

---

## Ana Silah Menzili — Tasarım Kararı

Menzil **kadrajdan türer**, sabit sayıdan değil (`ViewBounds.MaxShotRange`):
ana gemiden görünür alanın en uzak köşesine olan mesafe + pay = **36 birim**.

Eskiden iki ayrı sabit vardı ve ikisi de kameradan habersizdi — kinetik mermi
3 saniye yaşıyordu (× 6 hız = **18 birim**), lazer ışını **22 birim** menzilliydi.
Zoom-out ile görünür alan x ekseninde +32'ye açılınca mermiler ekranın
ORTASINDA buharlaşıyordu: oyuncu nişan alıp ateş ediyor, mermi hedefe hiç
varmıyordu.

| | eski | yeni |
|---|---|---|
| Kinetik | 18 birim (3 sn ömür) | 36 birim (5.9 sn ömür) |
| Lazer | 22 birim | 36 birim |
| Plazma | 60 birim | değişmedi — zaten yeterliydi |


Turret menzilleri BİLEREK dokunulmadı: onlar `bulletLifeTime × bulletSpeed`
ile tanımlı birer DENGE değeri, kadraj sınırı değil.

## Kamera Sistemi

### Mobilde Kadraj Ekranın FİZİKSEL Boyutuna Göre Daralır

Telefonda her şey PC'dekiyle aynı dünya ölçeğinde çizilirse fiziksel olarak çok
küçük kalır: 5 birimlik yarı yükseklik 27 inçlik bir monitörde rahat okunur,
6 inçlik bir telefonda değil. Çözüm çizim boyutlarını tek tek büyütmek DEĞİL,
**kadrajı daraltmak** — tek bir sayı bütün sahneyi (gemi, düşman, mermi, enkaz)
aynı oranda büyütür. `minZoomSize`, `maxZoomSize` ve `upgradeZoomSize` aynı
çarpanı yer.

**Ölçek SÜREKLİDİR, "tablet mi telefon mu" ikilisi değil:**

| köşegen | çarpan | `minZoomSize` |
|---|---|---|
| ≤ 5.5" | 0.70 | 3.50 |
| 6.2" (varsayılan telefon) | 0.73 | 3.67 |
| 8" | 0.82 | 4.12 |
| ≥ 10.5" | 0.95 | 4.75 |
| PC | 1.00 | 5.00 |

Sert bir eşik ("8 inçin altı telefondur") iki sorun üretirdi: eşiğin iki
yanındaki cihazlar çok farklı görünür, ve — asıl sorun — **`Screen.dpi`
güvenilmezdir**. Android'de üreticinin bildirdiği `DisplayMetrics.xdpi`'den
gelir; bazı cihazlarda 0, bazılarında tamamen uydurma bir sayıdır. Sürekli bir
eğride yanlış okunan bir dpi küçük bir hata üretir, SINIF DEĞİŞTİRMEZ.

Makul aralığın (100–800 dpi) dışındaki değer hiç kullanılmaz — yanlış bir dpi,
dpi'siz kalmaktan kötüdür, çünkü sessizce yanlış bir kadraj üretir. O durumda
6.2 inç varsayılır: bilinmeyen bir Android cihazın telefon olma olasılığı çok
daha yüksek ve hata yönü de daha ucuz — biraz fazla zoom rahatsız etmez, az
zoom okunmaz.

Çarpan `Awake`'te uygulanır ve ardından `ViewBounds.Invalidate()` çağrılır:
doğum ve silinme sınırları `maxZoomSize`'dan türer, önbellek düşmezse düşmanlar
eski (geniş) kadrajın kenarında, yani görünür alanın çok dışında doğardı.

Editörde denemek için `CameraController.forceDeviceZoom`. Gerçek cihazda
gereksiz — `Application.isMobilePlatform` zaten ayırıyor.

**Upgrade kadrajı ayrı hesaplanır.** `ZoomToShip` kamerayı gemiye ORTALIYORDU,
yani gemi ekranın tam ortasına geliyordu — ama ekranın ortası boş değil: üstte
SLOT BİLGİSİ paneli (üstten %5–33), solda GENEL şeridi (0.11'e kadar), sağda
opsiyon detayı ve bileşen listesi (0.785'ten sonra). Geminin sırt kulesi panelin
arkasında kalıyordu.

Oyun içi kadrajla AYNI formül kullanılır (`shipScreenX/Y` mantığı), yalnızca
oranlar panellere göredir: `upgradeShipScreenX = 0.45` (boş bandın ortası,
ekranın ortası değil), `upgradeShipScreenY = 0.60` (panel şeridinin altı).

Ölçülen sonuç — gemi 4×2.4 birim, zoom size 2.5:

| | Değer |
|---|---|
| Gemi ekran yüksekliğinin | %48'i |
| Üst kenar (üstten) | 0.360 — panel 0.33'te bitiyor, %3 pay |
| Yatay kapladığı | %33–45 (en-boy oranına göre) |
| Sol / sağ kenar | 0.23–0.28 / 0.62–0.68 — iki panel arasında |

Dikey hesap en-boy oranından bağımsızdır (`orthographicSize` yarı yüksekliktir);
yatayda 16:9'dan 2.4'e kadar test edildi, hepsinde panellerin dışında kalıyor.
- **Kadraj:** Ana gemi (0, -2)'de sabit. Kamera gemiye göre konumlanır ve gemiyi
  ekranda **soldan %29**, **üstten %52** oranında tutar — yani solda ve HUD şeridinden
  kalan dikey bandın ortasında. İleri (sağ) tarafta böylece daha çok alan kalır.
- Kayma dünya birimiyle değil **ekran oranıyla** verilir (`shipScreenX/Y`); Free Aspect'te
  pencere en-boy oranı ve zoom değişince kadraj bozulmasın diye. Gerekli dünya kayması
  her karede kameranın o anki yarı genişlik/yüksekliğinden türetilir.
- **Temel pozisyon:** Orthographic Size: 5 (dinlenme kadrajı)

### Kamera Kontrolü — Tasarım Kararları

**İmleçle kaydırma artık İSTEĞE BAĞLI — varsayılan KAPALI.** Eskiden imleç
ekranın %80'inden sonra kamerayı yatayda kaydırıyor, %90'ından sonra zoom-out
yapıyordu. Kamera bir kontrol değil NİŞANIN YAN ETKİSİYDİ: kenardaki bir düşmana
nişan almak kadrajı o yöne kaçırıyor ve dünyayı tam nişan alırken küçültüyordu.
Önce tamamen kaldırıldı, sonra **OTOMATİK KAMERA** olarak geri geldi: bazı
oyuncular için o yan etki tam istedikleri şey. Upgrade ekranında ANA MENÜ'nün
üstündeki **KAMERA ELLE / OTOMATİK** düğmesi açar
(`CameraController.AutoCamera`, PlayerPrefs — kontrol tercihi).

- Formül eskisinin aynısı (%80 kayma, %90 zoom, t², yumuşatma 3/sn).
- Otomatik kameranın katkısı elle kadrajın **ÜSTÜNE eklenir** ve birlikte
  sınırlanır — açıkken de WASD / ped / joystick çalışır.
- İşaretçi yoksa (parmak kalktı) son hedef korunur; eski davranış da kamerayı
  yerinde bırakıyordu.

| Girdi | Klavye | Masaüstü ekran (`CameraPadHUD`, sol alt) | Dokunmatik (`CameraStickHUD`) |
|---|---|---|---|
| Kaydır | W A S D | dört yön düğmesi | sol şeritte **yüzen joystick** |
| Yaklaş / uzaklaş | Q / E | + / − | en soldaki **zoom şeridi** (yukarı = yaklaş) |
| Kadrajı sıfırla | C | pedin ortası | joystick bölgesine **çift dokunuş** |

**Dokunmatikte ped yerine yüzen joystick** (`Application.isMobilePlatform`;
ikisi aynı anda kurulmaz). Başparmak sol şeridin (ekranın %5–22'si) neresine
değerse çubuğun merkezi orası olur — sabit bir ped, ekrana bakmadan doğru
düğmeyi bulmayı ister. Sapma 120 px'te tam hız, %12 ölü bölge, çıktı analog.
Zoom şeridi aynı mantıkla: değdiğin yer sıfır, uzaklık hız. Şerit UI olduğu
için oradaki dokunuş nişan sayılmaz; bedeli şeridin içine nişan alınamaması,
bu yüzden dar tutuldu ve gemi (soldan %29) dışında kalıyor.

| Karar | Gerekçe |
|---|---|
| Düğmeler BASILI TUTULDUKÇA çalışır, birden fazlası aynı anda | Kaydırma bir süreç; çapraz kaydırma ve kaydırırken zoom mümkün olmalı |
| Kaydırma hızı **kadraja göre** (saniyede ekran yüksekliğinin 0.9'u) | Dünya birimiyle sabit olsaydı yakın zoom'da fırlar, uzakta sürünürdü |
| Zoom **logaritmik** | Her basış kadrajı aynı ORANDA değiştirir |
| Süre **duvar saatiyle** | Hız ×10'dayken kamera on kat kaymamalı; oyun duruyorken de kadraj oynamalı |
| Menzil: sola 13 / sağa 17 (eskiden ±8; görüş geminin iki yanında %30 uzatıldı), **dikey ±3**, zoom 3.5–7 | Dikey kaydırma yeni; `ViewBounds` onu da kapsar (doğum sınırları kaydırılabilen alanın dışında). En yakın zoom doğum sınırını etkilemez — onu yalnızca EN GENİŞ kadraj belirler |
| Kayma **kadraj tabanına göre** tutulur | Zoom değişince gemi ekranda aynı oranda kalır |
| Ped sol altta | Sağ el nişan alıyor (fare / sağ başparmak) |

**Fareyle pede basmak ateş sayılmaz** (`CameraPadHUD.AnyHeld`) — sol tuş aynı
tuş; yoksa pedi tutan oyuncu ana silahı pede doğru ateşlerdi.

**Dokunmatikte nişan parmağı UI'da BAŞLAMAYAN ilk dokunuştur**
(`PointerInput.TryAimTouch`). Eskiden birincil dokunuş okunuyordu: sol başparmak
pedi tutarken sağ başparmak nişan alınca namlu pede dönüyor, ateş kesiliyordu —
iki parmakla oynamak mümkün değildi. Seçilen parmak kalkana kadar nişan parmağıdır.

**Oyunda denenmedi** — joystick bir telefonda hiç denenmedi.

---

## Denge Ölçümü — `BalanceLog`

Bugüne kadarki bütün denge sayıları **%100 isabet** varsayımıyla kalibre edildi
ve hiçbiri oyunda ölçülmedi. Tehdit puanı formüle bağlandı (bkz. "Tehdit
Puanı — Formül") ama formülün kendisi de doğrulanmadı. Ölçüm altyapısı bunun
için var.

**Ham olay kaydedilir, özet değil.** "Ortalama TTK" kaydetseydik sonradan
"peki KİNETİK ile Armored'a karşı TTK neydi" diye soramazdık. Ham olaydan her
özet türetilebilir, tersi olmaz. Format JSONL (satır başına bir JSON),
`Application.persistentDataPath/balance/<tarih>-<mod>.jsonl`.

**Editörde açık, build'de kapalı.** Ölçüm bir geliştirme aracı; oyuncunun
diskine yazmasının anlamı yok.

| Olay | Ne verir |
|---|---|
| `enemy_spawn` / `enemy_death` | **TTK**, yaşam süresi, yenen hasar → tehdidin doğrulanması |
| `shot_fired` / `shot_hit` | **İsabet oranı** (kaynak × silah × hedef tipi) |
| `player_damage` | Ölüm sebebi dağılımı; kalkanın yuttuğu / gövdeye geçen; **kaynak** tip + tier |
| `component_damage` | Komponente doğrudan gelen hasar (Bomber, Sülük) — `player_damage` bunu görmüyordu |
| `resource` (`dustu` / `toplandi`) | Gelir, toplama oranı, **tavanda yanan kaynak** |
| `upgrade` | Yükseltme temposu — oyuncu güç eğrisinin gerçeği |
| `wave` | Kağıttaki bütçe ile sahneye çıkan KADRO farkı |
| `level_start` / `level_end` | **Level süresi**, biterken HP ve envanter |

### Oturum künyesi ve DENGE REVİZYONU

Kaydın ilk satırı (`session`) onun kimliğidir: platform, cihaz, işletim,
GPU, ekran, dil, Unity sürümü. Dağıtılan build'lerden veri gelmeye
başlayınca "bu kayıt nereden geldi" ilk soru oldu — Android ile PC
kayıtları sunucuda başka türlü ayrılamıyordu.

Sürüm İKİ ayrı sayıdır (`GameVersion`) ve karıştırılmamalıdır:

| alan | log | ne zaman değişir |
|---|---|---|
| `GameVersion.Surum` | `surum` | Oyuncunun gördüğü sürüm — mağazaya giden numara |
| `GameVersion.Denge` | `denge` | **Her denge değişikliğinde**: bir formül, bir sabit, bir düşman değeri |

Ayrımın sebebi: aynı `1.0.0` altında onlarca ayar denemesi yapılır. Mağaza
sürümü değişmeden formül değişir ve o iki dönemin kayıtları aynı havuzda
toplanırsa ortalama iki ayarın ortasını gösterir — hiçbirini anlatmaz, üstelik
kaybı fark etmek de mümkün olmaz. `analyze.js` künyede revizyonu basar;
alanın HİÇ OLMAMASI da bir cevaptır: 2026-09-05 öncesi, bütçenin saatte
büyüdüğü build.

**KURAL: dengeyi etkileyen her değişiklikte `GameVersion.Denge` artırılır.**

`surum` `Application.version`'dan DEĞİL `GameVersion`'dan okunur: ilki
ProjectSettings'te unutulmuş bir "1.0" idi ve editörde koşarken build'in
numarasını hiç vermez. Ters yön build script'lerinde kapatıldı — üç build
script'i de `PlayerSettings.bundleVersion`'a `GameVersion.Surum` yazar, yani
paketin sürümü ile log'daki sürüm ayrılamaz.

Ölçmek istediğimiz asıl şey tehdit puanının doğrulanmasıdır:

    gözlenen_tehdit ≈ α · (o gemiye harcanan oyuncu-saniyesi)
                    + β · (o geminin oyuncuya verdiği hasar)

Formülün çıktısı bununla karşılaştırılınca **artıklar** hangi yetenek puanının
yanlış olduğunu doğrudan söyler. Bomb Runner'ın 13'ü fazla mı, Kaleci'nin 27'si
az mı — tahminle değil kalıntıyla anlaşılır.

**İsabet oranı ölçülmemiş tek kritik bilinmeyendir** ve bütün TTK'ları doğrudan
çarpar: gerçek oran %60 ise tablodaki her süre 1.67 katına çıkar. Işınlar
paydaya girmez, ıskalamazlar.

**Satırlar iç içe geçemez** — tek paylaşılan StringBuilder. Alan değerlerinde
başka bir şey loglayan metot çağrılmamalı.

### Sonraki adımlar

- **Analiz scripti** (`Tools/Balance/analyze.js`) — JSONL okur, metrik tablolarını
  basar. İlk gerçek log dosyası görülmeden yazılmayacak; formatı varsayıp
  yazmak, aynı hatayı bir kez daha yapmak olur.
- **Headless simülasyon** — KURULDU ve koştu (2026-09-02). Ayrıntı:
  "Headless Denge Simülasyonu". İsabet oranı önce insandan ölçüldü, sonra
  simülasyona kondu; tersi kendi varsayımını doğrulamak olurdu.
- **Seed'li rastgelelik** — var (`--seed`). Aynı tohum aynı koşuyu veriyor;
  ölçülen tek kayma birkaç enkaz-toplama olayının kare düzeyinde oynaması.
- **Duyarlılık analizi** — kolu hazır (`--set ad=değer`, yeniden derleme
  gerektirmez); tarama betiği `Tools/Sim/tara.js` (tek seferde bir parametre,
  esneklik sütunu). Geniş bir tarama henüz KOŞULMADI.

### Hedef eğriler (ne "denge" sayılır)

| Metrik | Hedef | Neden |
|---|---|---|
| Level süresi | 3–4 dk | Asteroit geliri zaten buna dayanıyor |
| Oyuncu/düşman güç oranı | kampanya boyunca 4–5 arası düz | Zaten yazılı hedef |
| Kaynak yanması | < %15 | Üstü toplayıcı/depo sorunudur |
| Bir tipin toplam hasar payı | < %30 | Üstü o tipin fiyatı yanlış |
| Tehdit tahmin hatası | R² > 0.8 | Formül işini yapıyor demek |

## Skin Sistemi

Tüm görsel üretimi `SkinLibrary` üzerinden geçer. Eskiden 12 dosyaya dağılmış
53 ayrı `MakeTex`/`Sprite.Create` çağrısı vardı; hepsi tek imzada toplandı.

### Aç / kapa

`Assets/Resources/SkinSet.asset` içindeki `enabled` alanı. **Bu bir asset
alanıdır — değiştirmek derleme TETİKLEMEZ**, Play sırasında bile kapatılabilir.
Asset hiç yoksa da sistem kapalı sayılır ve oyun prosedürel dikdörtgenlere döner.

Aç/kapa anahtar bazında da çalışır: SkinSet'te yalnızca `enemy.swarm` doluysa
sadece Swarm gerçek görselle çıkar, gerisi dikdörtgen kalır. Tip tip göç edilebilir.

### Hitbox — sprite'tan TÜRER

Sprite şeklin tek kaynağıdır. Hitbox onun `SkinEntry.hitboxScale` ile
daraltılmış halidir (`SkinLibrary.TryApplyCollider`):

    collider = sprite'ın physics shape'i (veya sınırları) × hitboxScale

Bağımsız değil, **türev**. Neden daraltma var: itki alevi, anten, glow gibi
dekoratif parçalar bounding box'ı şişirir ama vurulabilir olmamalı.

Yön asimetrisi kasıtlıdır:
- **Oyuncunun VURDUĞU** hedeflerde (düşman, boss, hardpoint) hitbox siluete
  yakın olmalı — `hitboxScale` 0.85'in altına inmemeli, yoksa "vurdum ama
  saymadı" hissi oluşur.
- **Oyuncuya GELEN** hedeflerde (PlayerShip, savaşçı) hitbox daha küçük
  olabilir — kıl payı kurtuluş becerikli hissettirir.

Skin yokken `EnemyTypeData.EffectiveHitboxWidth/Height` kutusuna düşülür, yani
mevcut denge sayıları aynen korunur. Skin ile hitbox **birlikte** açılıp kapanır.

### Sanat spec'i

1. Opak gövde kütlesi `bodyWidth × bodyHeight` kutusunun içinde kalacak
2. Burun **sağa (+X)** bakacak. Oyunda `Euler(0,0,facingAngle)` uygulanır ve
   düşmanların varsayılan facing'i 180°'dir — sağa bakan sprite oyuncuya döner
3. Alev / anten / glow kutunun dışına taşabilir, vurulmaz sayılır
4. Siluet dışbükeye yakın olacak. İçbükey siluet (X, halka, çatal kanat) box
   collider'da boşluğu doldurur — poligon moduna geçilmeli
5. Export `bodyWidth × bodyHeight`'ın **4 katı** piksel, import'ta **PPU 400**.
   Dünya boyutu birebir aynı kalır, piksel yoğunluğu 4× olur (zoom ve mobil için)
6. Import'ta **Mesh Type = Full Rect**. Tight, saydam kenarları kırpar ve
   `sprite.bounds` küçülür — hitbox ofset hesabı kayar
7. **Rengi koddan gelen sprite GRİ TONLAMALI çizilir**, kod `sr.color` ile
   çarpar. Turret tabanı/namlusu/mermisi (6 uzmanlaşma) ve enkaz (2 kaynak
   tipi) böyledir: alternatif aynı şeklin 18 ve 20 renkli kopyasını çizmekti.
   Bu sprite'lara `SkinLibrary.Get` yedek rengi olarak **beyaz** verilir —
   yedeğe renk gömülseydi skinli yolda renk iki kez çarpılır ve nesne kararırdı.

### Doluluk: hangi sayıya bakılır

Önceki not "siluet kutuyu %70 doldurmalı" diyordu; **bu kural yanlıştı**.
Sivri burunlu hiçbir gemi bunu tutturamaz — Swarm'ın sınırlayıcı kutu doluluğu
%44 ve bu normaldir. Doğru ölçü, kutunun değil **hitbox'ın içindeki** doluluktur:

> Hitbox dikdörtgeninin içindeki opak piksel oranı **%60'ın altına düşmemeli.**

Altına düşüyorsa hitbox kütlenin olmadığı yeri kaplıyor demektir ve o boşluğa
atılan mermi hiçbir şeye çarpmaz. `SkinEntry.hitboxRect` bu yüzden var: hitbox
sınırlayıcı kutuya değil, siluetin gövdesine oturur. Değerleri üreteç ölçer.

### Üreteç — `Tools/SkinGen/`

Sprite'lar poligon tanımlarından üretilir (Node, dış bağımlılık yok):

```
node Tools/SkinGen/gen.js
```

| Dosya | İçerik |
|---|---|
| `raster.js` | Poligon rasterleştirici — 4×4 alt-örnekleme, `mode: "erase"` ile delik |
| `palette.js` | Gövde/kanat renginden gölge-ışık-lens tonlarını türetir |
| `enemies.js` | 12 düşman tipi |
| `player.js` | Ana gemi gövdesi + namlu |
| `components.js` | Komponent slot ikonları |
| `props.js` | Gemi olmayan her şey: mermiler, bomba, füze, enkaz, turret parçaları |
| `boss.js` | Paylaşılan boss gövdesi + 5 hardpoint tipi |
| `ships.js` | Swarm + hepsini toplayan liste |
| `gen.js` | PNG'leri yazar, `hitboxRect` ölçer, doluluk basar |
| `install.js` | `.meta` ve `SkinSet.asset`'i yazar |
| `sheet.js` | Tüm gemileri tek kontakt sayfasında dizer |

**Import ayarlarının sahibi `install.js`'tir, Unity değil.** Unity bir PNG'yi
önce görürse kendi varsayılanlarıyla import eder — PPU 100, Sprite Mode
**Multiple**, Mesh Type **Tight**. Üçü de yanlıştır: gövde 4 kat büyük çıkar,
`fileID: 21300000` çözülmeyebilir ve Tight saydam kenarları kırptığı için
`sprite.bounds` küçülüp hitbox ofseti kayar. `install.js` her çalıştırmada
meta'yı yeniden yazar ama **GUID'i korur** — GUID değişseydi SkinSet
referansları kopar ve sprite alanları None'a düşerdi.

Akış: `node Tools/SkinGen/gen.js` (çiz) → `node Tools/SkinGen/install.js`
(meta + SkinSet). İkincisi `hitboxRect`'i yeniden ölçtüğü için siluet
değiştiğinde elle bir şey güncellemek gerekmez.

**Çalıştırınca doğan iki gürültü — commit'e alınmamalı:**
- `gen.js` TÜM PNG'leri yeniden yazar. Pikseller birebir aynıdır; değişen
  yalnızca zlib çıktısıdır (Node sürümü). Dokunulmayan sprite'lar geri alınmalı.
- `install.js`'in meta şablonu Unity 6.3'ün gerisinde: Unity'nin eklediği
  Standalone/Android/WebGL override bloklarını siler ve `ignoreMipmapLimit`
  alanını eski adına (`ignoreMasterTextureLimit`) döndürür. Unity import'ta
  hepsini yeniden yazar, yani zararsız ama her seferinde 22 dosya kirlenir.
  Şablon güncellenene kadar meta'lar `git checkout` ile geri alınıyor.

`Tools/` klasörü `Assets/` dışında olduğu için Unity onu derlemez.

Göz kontrolü (dama zemin + hitbox çerçevesi):

```
node Tools/SkinGen/preview.js Assets/Art/Enemies/Swarm.png 5 out.png --rect=23,8,188,64
```

### Doğrulama

`SkinSet.showHitboxOverlay` açıldığında collider sınırları sprite'ın üstüne
çizilir (yeşil = kutu, sarı = poligon). Örtüşmeyi tablodan hesaplamak yerine
gözle görmek için. Çağrı noktalarına dokunmaz, skin sistemine henüz girmemiş
nesnelerde de çalışır.

### Performans notu

Prosedürel dikdörtgenler artık önbelleğe alınıyor — aynı (boyut, renk, pivot)
tek sprite paylaşıyor. Eskiden her düşman/mermi doğuşunda yeni bir `Texture2D`
ayrılıyordu. Renk animasyonu `SpriteRenderer.color` üzerinden yapıldığı için
paylaşım güvenli.

`PolygonCollider2D`, `BoxCollider2D`'den pahalıdır. Basit siluetlerde
`SkinEntry.colliderMode = Box` tercih edilmeli.

---

## Ana Gemi Siluet ve Slot Düzeni — Tasarım Kararları

Gemi **4.0 × 2.4 birim** (tuval 1600×960, PPU 400). Eskiden 4×1'di.

**Neden büyüdü:** slot ızgarası dünya `y = ±0.8`'deydi ve komponent ikonu
0.35 birim çapında (`ShipComponentBase.k_ringSize`), yani `0.975`'e kadar
uzanıyordu. Gövde `0.5`'te bittiği için komponentler geminin **tamamen dışında,
boşlukta asılı** duruyordu.

**Üst sınır kalkan küresi:** `ShieldEffect.ShieldRadius = 2.5`, gövdenin
yarı-köşegeni `√(2.0² + 1.2²) = 2.33`. Daha büyük bir gemi kalkanın dışına taşar.

**Slotlar gövdeyi takip eder, ızgara değildir.** Izgarayı koruyup gemiyi
büyütmek denendi: slotları kapsamak gövdenin dört köşede de tam yükseklikte
olmasını gerektiriyor, yani siluet zorunlu olarak tuğlaya dönüyor — pruva
kaması, kıç basamağı, yükselen güverte hattı hiçbiri yapılamıyor. Çözüm ters
yönden geldi.

| Yapı | Slotlar | Not |
|---|---|---|
| Kıç makine bloğu (kalın, tam yükseklik) | 0, 3, 7 | 4 itici arkasında; jeneratör ve kalkan burada başlar |
| Sırt kulesi (gövdeden yükselir) | 1, 4 | Slot 1 **ana silah** — namlu kuleden yukarı uzanır |
| Bel gövdesi (dar, iki omuzla bağlanır) | 5, 8 | |
| Karın hangar modülü | 6 | Bindirme ağızları — hangar burada başlar |
| Baş kesimi (köprü + kamalı pruva) | 2, 9, 13 | 13 pruva kamasında |
| Aralar (blok–kule, blok–hangar, karın) | 10, 11, 12 | |

**10 → 14 slot.** Yeni dördü SONA eklendi ki eski kayıtların slot numaraları
aynı yere düşsün; bel slotları (5, 8) onlara yer açmak için y −0.15 → 0'a
çekildi. Slot sayısının tek sahibi `PlayerShip.SlotPositions` —
`ShipLoadout.slotCount` ondan türer. Yeni slotlar sprite'ın ışık şeritlerinin
üstüne düşebilir (ör. 12); siluet yeniden çizilmedi.

`PlayerShip.SlotPositions` ile `Tools/SkinGen/player.js` **birebir eşleşir**;
biri değişirse diğeri de değişmeli. Dönüşüm: `canvas = (800 + 400x, 480 + 400y)`.
`ComponentCatalog.StartingLoadout`'un slot numaraları (0, 3, 6) bilinçli olarak
korundu — makine bloğu ve hangar modülü zaten doğru yerler.

**HealthBar geometrisi gövdeden türer.** Sahnede `barOffsetY = 0.7` yazıyordu
ve bu 4×1'lik eski gövdeye göreydi; yeni gövdede bar hull'un içinde kalırdı.
`PlayerShip.Start` artık sprite bounds'undan hesaplıyor.

**Hitbox bir denge değişikliğidir.** Ölçülen dikdörtgen ~4×2.2 birime çıktı
(eskiden 4×0.63); `hitboxScale = 0.90` ile siluetin bir tık içinde kalıyor.
Görünür gövdesine isabet eden merminin saymaması daha kötü olurdu. Kalkan
açıkken fark yok — `EnemyBullet` önce 2.5 birimlik kalkan küresine çarpıyor,
gövde collider'ına hiç ulaşmıyor. **Kalkan kapalıyken gövdenin kesit alanı ~3×
büyüdü; test edilecek.**

### Yan profil — denenip bırakılanlar

İlk sürüm iki ucu da sivrilen bir mercekti ve üstünde baştan başa geniş bir açık
band vardı; ikisi de bir gövdenin **plan görünümünün** işaretidir ve gemi deniz
gemisi gibi okunuyordu. Yandan bakan bir gemi dikeyde simetrik değildir.

- **Güvertede dikilen radyatör kanatçıkları ve dik sensör direği** → BACA gibi
  okunup tam kaçınılmak istenen deniz gemisi işaretini geri getiriyordu.
- **Tüm gövdeyi kaplayan dikey çerçeve ızgarası + yatay dikiş çizgileri** →
  silueti konteynere/çite çeviriyordu. Pencere sıraları uzunluğu zaten veriyor.
- **Kulenin koyu iç paneli** → yükselen bir yapı değil, gövdede delik gibi
  okunuyordu. İç panel gövde tonunda: açık çerçeve içinde içeri çekilmiş yüzey.
- **Kulenin `p.light` iç paneli** → kule gemideki en parlak şeye dönüp köprüyle
  yarışıyordu. Parlak olan tek yer köprü olmalı.
- **Açık tonlu burun plakası** → gövdenin devamı gibi okunup kama etkisini
  yiyordu. Mahmuz gövdeden **koyu**: dövülmüş zırh plakası.

Pencere ve ışık sıraları slot bantlarının **arasına** konur (tuvalde
`y = 90..250 / 350..550 / 730..900` şeritleri komponent ikonlarıyla dolar);
aksi halde ikonların altında kaybolurlar.

---

## Kalkan Yetim Havuzu — Düzeltilen Hata

Kalkan jeneratörü satıldığında/yok edildiğinde yansıtılmış kabuk hasar emmeye
devam etsin diye statik bir "yetim havuz" (`s_orphanShield`) vardı. Havuzun
değişmez kuralı olmalıydı — **yalnızca hiç jeneratör yokken var olabilir** —
ama bu kural hiçbir yerde uygulanmıyordu. Üç belirti aynı kökten çıkıyordu:

1. **HUD kalkan barı hiç azalmıyor**, upgrade ekranı ise azaldığını gösteriyor.
   `GetTotalShield()` yetim havuzu canlı jeneratörün üstüne EKLİYOR, oran 1'i
   aşıp kırpılıyordu. Oysa `AbsorbDamageAll` önce jeneratörü boşaltıyor,
   havuza hiç dokunmuyordu.
2. **Kalkan bitip çöküş animasyonu oynadıktan SONRA bar azalmaya başlıyor.**
   Asıl kalkan çoktan bitmiş; barın gösterdiği gizli havuz ancak o noktadan
   sonra tüketilmeye başlıyordu.
3. **İkinci bir çöküş animasyonu.** Yetim havuz da bitince `AbsorbDamageAll`
   kendi çöküşünü oynatıyordu.

İki kaynağı vardı:
- **Statik alan sahne yeniden yüklendiğinde sıfırlanmıyordu.** Ölüm → restart
  sonrası yeni oyun, önceki oyunun kalkan artığıyla başlıyordu; bar ilk andan
  itibaren yalan söylüyordu.
- **İki jeneratörden biri yok edilince**, diğeri hayattayken havuz açılıyordu
  (Normal/Hard'da komponentler yok edilebiliyor).

Düzeltme: jeneratörler statik bir listede kayıtlı tutuluyor
(`OnEnable`/`OnDisable`); yetim havuz yalnızca **son** jeneratör ölürken
açılıyor ve `AnyShieldActive` / `GetTotalShield` / `GetTotalMaxShield` /
`AbsorbDamageAll` jeneratör varken havuzu hiç saymıyor. `ResetStatics()`
`ShipLoadout.Awake` ve `ClearAllSlots` tarafından çağrılıyor.

## Çarpma Efektleri — Tasarım Kararları

**Tek giriş noktası: `HitEffect.SpawnImpact`.** Oyundaki her çarpışma oradan
geçer — ana silah, turret, savaşçı mermisi, düşman ve boss mermisi, komponent
mermisi, bomba, asteroit çarpması, boss sürtmesi.

Eskiden yalnızca oyuncunun ana kinetik silahı kıvılcım çıkarıyordu. Turret
mermisi, düşman mermisinin kalkana çarpması, bomba ve asteroit çarpması sessizce
hasar veriyordu; oyuncu vurulduğunu ancak barın kısalmasından anlıyordu — yani
en çok geri bildirim gereken an, oyuncunun HASAR ALDIĞI an, en sessiz andı.

**Patlamanın boyutu HASARDAN türer.** Ayrı bir "büyüklük" parametresi olsaydı
her çağrı noktası kendi tahminini yazardı ve efekt hasarla ilgisini kaybederdi.

    kıvılcım sayısı = clamp(3 + hasar × 0.3, 3, 16)
    boyut çarpanı   = clamp(0.85 + hasar × 0.012, 0.85, 1.7)

10 hasar = 6 kıvılcım, yani ana silahın bugünkü görüntüsü birebir korunur;
3 hasarlı Swarm mermisi ile 60 hasarlı roket kendiliğinden farklı görünür.

**Renk ÇARPILANI anlatır, çarpanı değil** (`ImpactSurface`). Oyuncunun bir
bakışta okuması gereken şey "neye isabet etti" — kendi mermisinin ne olduğunu
zaten biliyor. Asteroit kalkana çarparsa mavi, gövdeye çarparsa taş rengi kıvılcım.

| Yüzey | Renk | Nerede |
|---|---|---|
| `Hull` | sıcak sarı | metal gövde, savaşçı, toplayıcı, düşman |
| `Shield` | camgöbeği | kalkan kabuğu (hilal efektine ek olarak) |
| `Rock` | tozlu kahve | asteroit |
| `Component` | mor | gemi komponenti (komponent mermileri kalkanı bypass eder) |

Collider'dan yüzeye çeviren `DamageUtil.SurfaceOf`, hedef tespitiyle aynı
dosyada durur: ikisi de "bu collider ne" sorusunun parçası ve ayrı yerlerde
yaşasalardı biri diğerinden sapardı.

**Kalkan iki katmanlı geri bildirim verir:** `ShieldEffect` hilali (merminin
açısında, kalkan yüzeyinde) + kıvılcım patlaması. Normal doğrudan kürenin
normali olduğu için kıvılcım kabuktan sekiyormuş gibi çıkar.

**Işınlar sayaçla kısılır.** Lazer ve plazma her kare hasar uygular; kıvılcımı
da her kare çıkarmak tek bir atış için saniyede yüzlerce parçacık demek olurdu.
İkisi de `SpawnLaserSparks`'ı ~0.05 sn aralıkla çağırır.

**Parçacık sprite'ı paylaşılır.** Eskiden her kıvılcım için ayrı bir
`Sprite.Create` çağrılıyordu — tek çarpışma 6 tane demekti. Artık her mermi
tipi kıvılcım çıkardığına göre yoğun bir dalgada yüzlerce ayrı Sprite nesnesi
doğardı. Renk `SpriteRenderer`'dan geldiği için paylaşım güvenli
(`SkinLibrary`'deki dikdörtgen önbelleğiyle aynı gerekçe).

## Ses Efektleri — Tasarım Kararları

**Tek giriş noktası: `Sfx`** (`Assets/Scripts/Audio/`). Oyun kodu yalnızca
`Sfx.Play(id, pos, size)`, `Sfx.Ui(id)` ve `Sfx.StartLoop(id, host)` çağırır.
Havuz, kopya sınırı ve ses düzeyi `SfxManager`'ın işidir. Her sesin kuralları
tek tabloda durur (`SfxTable`, `SfxId.cs`): dosya, ses düzeyi, öncelik, kopya
tavanı, en kısa aralık ve perde oynaması. Simülasyonda ve batchmode'da yönetici
hiç kurulmaz, çağrılar sessizce döner.

**Sesler ÜRETİLİR, indirilmez** (`Tools/SfxGen/`, Node, dış bağımlılık yok,
SkinGen ile aynı ilke):

    node Tools/SfxGen/gen.js            # hepsi
    node Tools/SfxGen/gen.js exp_nuke   # tek ses

| Konu | Karar |
|---|---|
| Lisans | Kod da çıktısı da projenin. Üçüncü taraf yok (`Tools/SfxGen/LICENSES.md`) |
| Sentez | sfxr tarzı. Osilatör, gürültü (beyaz/pembe/kahverengi), çatırtı, modal metal çınlaması, biquad filtre süpürmesi, doyum ve yankı katmanları |
| Varyant | Sık çalanlarda 4, nadirlerde 3. Aynı tarif farklı tohumla çalışır: perde, süre ve filtre ±%8–20 oynar. Yönetici bir önceki varyantı tekrar seçmez, üstüne ±perde ekler |
| Biçim | 16 bit, mono, 32 kHz WAV. 50 ses, 177 dosya, 6.9 MB (repo). Build'de sıkıştırılır |
| Gürlük | Tepe 0.89'a eşitlenir, ortalama (RMS) 0.22'yi aşarsa kısılır. Algılanan gürlük tepeden değil ortalamadan gelir. Bu yüzden oyundaki `Volume` olayın ÖNEMİDİR, dosyanın gürlüğü değil |
| Dış ses | CC0 bir dosya üretilenin YERİNE konabilir: oyun klibi adla yükler. `LICENSES.md`'ye yazılır ve `gen.js`'teki `keep` listesine eklenir |

Import ayarları `Assets/Editor/SfxImport.cs` (AssetPostprocessor) içinde,
`.meta` elle yazılmaz:

| Ses | Biçim | Yükleme | Neden |
|---|---|---|---|
| Kısa | ADPCM | Compressed In Memory | Çok sık çalıyor. ADPCM'i açmak neredeyse bedava, bellekte 3.5 kat küçük |
| Uzun ve döngü | Vorbis %50 | Decompress On Load | Vorbis'i her çalışta açmak telefonda pahalı. Uzunlar seyrek çaldığı için açık tutmak ucuz |
| Android | yukarıdakiler, 22050 Hz | | Telefon hoparlöründe fark duyulmaz |
| WebGL | tarayıcı AAC'ye çevirir | Decompress On Load | Unity'nin efektler için önerisi, gecikme düşük |

Hepsi mono. Oyun 2D, sağ-sol kanalı elle verilir. Hangi dosyanın uzun
sayılacağı ADINDAN anlaşılır (`_loop`, `exp_boss`, `exp_nuke`, `exp_large`,
`move_` …), çünkü import anında süre bilinmiyor.

### Kalabalık — Lv95 cümbüşünde ~200 gemi

| Kural | Neden |
|---|---|
| **Kare başına birleştirme**: aynı karede aynı sesten n istek gelirse TEK ses çalar, ×(1 + 0.3·log₂n) gür (en fazla ×1.6) | Aynı karede ölen yirmi Swarm yirmi patlama değil, bir gür patlama. Temsilci istek ekran merkezine en yakın olandır |
| **Kopya tavanı ve en kısa aralık ses başına** (`MaxVoices`, `MinInterval`) | Gatling saniyede onlarca kez ateş eder, duyulan en fazla 3 kopyadır |
| **24 kaynaklık havuz, öncelikle çalma** | Havuz doluysa önceliği en düşük ses susar (eşitse en eski). Yeni ses ondan da önemsizse hiç çalmaz. Sıra: oyuncu ölümü / boss final (100) > kalkan çöktü (98) > ana silah (90–95) > kendi gemine isabet (80–85) > boss > büyük patlamalar > turretler > düşman ateşi > çarpmalar (30–40) > kaçış itkisi (20) |
| **Kalabalık kısması**: aynı anda 6'dan fazla dünya sesi çalıyorsa yeni ses √(6/n) ile kısılır (öncelik < 90) | Toplam gürlük patlamaz |
| **Ekran dışı çalmaz** (`Anywhere` hariç: oyuncunun silahı ve gemisi, lazer turreti, boss, uyarılar, nükleer) | Kadraj dışındaki savaş duyulmamalı |
| **`Anywhere` ses ekran dışında `OffscreenGain` ile çalar**, kenardan uzaklaştıkça ayrıca ×1/(1 + uzaklık − 1) söner. Ana silah 0.8, lazer turreti 0.3, diğerleri 1 (kısılmaz) | Kamera kaydırılınca kadraj dışındaki kendi silahın susmamalı ama ekrandakinin önüne de geçmemeli (oyuncu isteği, Build 43) |
| **Ekranın ortasından kenarına ses ×1 → ×0.7 iner** (`SfxManager.Place`; uzaklık kare ölçüyle, köşe de kenar). Uyarı grubu (`SfxBus.Alert`, kendi gemisinin durumu) konumdan kısılmaz | Odak ekranın ortası. Gemi kadrajın %29'unda durduğu için kendi silahın varsayılan kadrajda ×0.87 |
| **Kamera uzaklaştıkça dünya sesleri kısılır** (en uzak kadrajda ×0.55, `CameraController.ZoomOrani`) | Uzak bakış uzak ses |
| **Stereo:** sağ-sol kanalı ekrandaki X'ten, `(x − 0.5) × 1.2`, en fazla ±0.7 | Sağdaki patlama sağdan gelir. Tam ±1 değil: tek kulaklıkta ses kaybolmasın |
| **Döngüler de konuma uyar**: kanal, konum kısması ve zoom her kare host'un yerinden yeniden hesaplanır | Kamera kayarken ana lazerin sesi kadrajla birlikte döner (Build 43'e kadar döngüler bunların hiçbirine uymuyordu) |

**Oyun hızı:** bütün sınırlar GERÇEK zamanla ölçülür (`Time.unscaledTime`) ve
perde hızla değişmez. 10x'te olaylar on kat sıklaşır, ama duyulan yoğunluk
tavanlarda kalır ve patlama yine patlama gibi duyulur. `Time.timeScale` 0
olunca döngüler durur. Arayüz sesleri her zaman çalar.

**Rastgelelik kendi üretecinden gelir** (`Sfx.Rng`, System.Random).
UnityEngine.Random kullanılsaydı her çalınan ses oyunun rastgele dizisini
kaydırırdı. Kayıt `Random.state`'i geri yüklüyor ve dünya o diziyle sürüyor.

### Hangi olay hangi ses

| Grup | Olay → ses | Kanca |
|---|---|---|
| Ana silah | Raylı Top `gun_rail`; Lazer döngü `gun_laser_loop` (ışın nesnesine bağlı, ışın yok olunca 0.08 sn'de söner); Plazma şarjı `gun_plasma_charge_loop` (perde 0.7 → 1.6, düzey 0.5 → 1, şarjla birlikte) ve atış `gun_plasma_fire` (boyu şarj oranından) | `WeaponController` |
| Turret | uzmanlaşma başına bir ses; uzmanlaşmamış turret taban tipininkini çalar (`TurretController.FireSfx`). Lazer turretinin `tur_laser`'ı ateşleme anında kısa bir tek atış (~0.55 sn); ışın sesten uzun yanar. Döngülerde de kopya tavanı işler (`SfxManager.StartLoop`) | `SpawnBullet` |
| Savaşçı | `fighter_fire`, ölümü `ExpSmall` | `FighterShip` |
| Düşman | Kinetic / Cannon / Rocket ayrı; lazer ışını `en_laser`; komponent atışı `en_component`; bomba bırakma `en_bomb_drop`; boss hardpoint'i `boss_fire` | `EnemyBot`, `BossShip` |
| Çarpma | **her mermi**, yüzeye göre: gövde, kalkan, kaya, komponent. Ses de rengin kuralını izler: ÇARPILANI anlatır. Boyu hasardan türer | `HitEffect.SpawnImpact` |
| Oyuncuya isabet | genel çarpmanın ÜSTÜNE gövde `player_hull_hit` ve kalkan `player_shield_hit` ayrı. Kalkan bu vuruşla sıfıra inerse `player_shield_down` | `PlayerShip.TakeDamage` |
| Kalkan devrede | `player_shield_up`, yalnızca TOPLAM kalkan sıfırdan dönünce (çöküş sesinin aynası); kayıttan dönüşte çalmaz | `ShieldGeneratorComponent.TriggerReactivation` |
| Gemi ölümü | gövde ölçüsünden üç boy: √(en×boy) < 33 küçük, < 50 orta, üstü büyük. Sınıf içinde size ince ayar verir. Son darbe lazerdense (`WeaponType.Laser`, turret lazeri dahil) YARI düzeyde çalar: ışın bir dalgayı art arda eritir, tam düzeydeki patlamalar lazeri bastırıyordu. Yalnızca düzey düşer, perde değişmez (`Sfx.Play`'in `volume` parametresi) | `EnemyBot.PlayDeathSound` |
| Boss | geliş `move_boss_arrive` (kayıttan dönüşte çalmaz); hardpoint yıkımı `exp_medium`; ölüm sekansında parça başına `exp_boss_piece`, sonunda `exp_boss_final` | `BossShip` |
| Alan hasarı | güdümlü roket `exp_rocket`, nükleer `exp_nuke`. Ayrım yarıçaptan: ≥ 2.5 (nükleer 3.2, roket 1.2; yarıçap yükseltilmiyor). Ayrı bir alan kayda girmesi gereken bir durum olurdu | `TurretBullet.Explode` |
| Flak | `exp_flak` | `TurretBullet.Detonate` |
| Asteroit | parçalanma ve gemiye çarpma `exp_asteroid`, boydan (Large 1.4 / Medium 1 / Small 0.65) | `Asteroid` |
| Bomba | gemiye ya da toplayıcıya çarpınca `exp_bomb`, havada vurulunca `ExpSmall` | `Bomb` |
| Oyun sonu | `exp_player` | `GameManager.TriggerGameOver` |
| Toplayıcı | alarm `collector_alarm` (yalnızca hasar ALAN çalar, 2 sn aralık bütün filoda ortak); ölümü `ExpSmall` | `CollectorShip` |

**Hareket sesi kasıtlı olarak SEYREK.** Gemi başına motor sesi ya da toplu bir
motor döngüsü YOK. 200 gemiye ayrı ses vermek imkânsız, toplu bir uğultu da
fona dönüşürdü. Onun yerine üç vurgu var:

| Olay | Kural |
|---|---|
| Kaçış manevrası `move_evade` | `ShipBrain` saldırıdan kopup kaçışa geçtiği AN. Her seferinde çalmaz, %35 zarla. Yalnızca kamera görüyorsa çalar. Bütün gemiler tek 1.8 sn aralığı paylaşır |
| Hangardan kalkış `move_launch` | savaşçı ve toplayıcı, her kalkışta |
| Dalga girişi `move_wave` | `FormationGroup`'un ilk üyesi kadraja girdiği AN, grup başına bir kez. Düşmanlar kadraj dışında doğuyor: doğumda çalsaydı ses gemiler görünmeden saniyeler önce gelirdi. Kollar hâlinde gelen dalga her kolda dener, 2.5 sn aralık seyreltir. Kayıttan dönen grup "gelmiş" sayılır |

**Tını kuralları (oyuncu geri bildirimi, Build 35):**

- Lazer sesinde **saf sinüs yok.** İlk sürümde 8 Hz titreyen 880 Hz'lik ve
  alçalan 2300 Hz'lik sinüsler vardı; kulakta "tencereye vurulmuş" gibi
  çınlıyordu. Build 35'te `buzz` geldi (testere + alt oktav kare, 50 Hz derin
  titreme, sert doyum). **Build 41 geri bildirimi: fazla arcade.** Şimdi ortak
  `beam` gövdesi: üç hafif akortsuz testere (koro) + yarım frekansta uğultu +
  dalgalanan cızırtı, 6 Hz'lik sığ titreme, hafif doyum. Ana lazer 130 Hz,
  turret 175 Hz, düşman 95 Hz ve kirli (bit indirgeme).
- **Lazer sesi ışın kadar SÜRMEZ.** Build 42'de turret ışınına bağlı döngü ve
  1.5 sn'lik düşman sesi denendi: uzun ses rahatsız etti (Build 43). Turret
  ~0.55 sn, düşman ~0.6 sn tek atış; tını aynı kaldı, düzeyler %30 kısıldı
  (ana lazer 0.30 → 0.21, turret 0.26 → 0.18, düşman 0.32 → 0.22). Ana lazer
  döngü kalır: süresini oyuncunun parmağı belirliyor. (İlk turret sesi
  0.35 sn'lik "arcade" bir vızıltıydı, Build 35–41.)
- **Küçük gemi patlaması asteroit kırılmasıdır** (oyuncu isteği): `ExpSmall`
  doğrudan `exp_asteroid` dosyalarını çalar, kendi dosyası yok. Build 42'de
  aynı tarif (`rubble`) ayrı üretilmişti ama 0.1 sn kısa ve farklı düzeyde
  olduğu için oyunda "değişmemiş" duyuldu. Savaşçı, toplayıcı ve havada
  vurulan bomba da bu sesi çalar. Eski `blast` küçük boyda tıslayan bir
  "pşşt" gibiydi.
- **Kalkan isabeti kapalı odadan gelen küt "dup"** (`thud`): hızla düşen alçak
  ton + boğuk tokmak gürültüsü, 600 Hz alçak geçiren, kuyruk ve yankı yok
  (enerjinin %94–97'si 600 Hz'in altında, ses 0.10–0.15 sn). Eskisi yükselen
  halka modülasyonlu bir "vıyy"dı. Düşman kalkanı 85 Hz, kendi kalkanın 65 Hz.
- **Kalkan inişi duran, devreye girişi kalkan bir elektrik motoru** (`motor`:
  temel + 2./3. harmonik, dönüşle orantılı kollektör dalgalanması, fırça
  hışırtısı). İniş serbest dönen motor gibi üstel yavaşlar (~720 → 40 Hz,
  1.5 sn), kalkış hızla çıkar (45 → 760 Hz, 0.5 sn) ve tepede kısa tutar.
- Hareket seslerinde **osilatör yok.** Yükselen testere tonu siren / alarm
  gibi ("vuiiiy") duyuluyordu. Şimdi ortak `passby`: yalnızca gürültü, merkezi
  çıkıp inen geniş bant (Q 0.6–0.9) + kahverengi uğultu — rüzgâr, geçen uçak.
  Boss gelişi (derin korna) bu kuralın dışında, beğenildi.
- Gövde isabetinde **metal çınlaması yok.** `clank` (uyumsuz modal tınlama)
  tepe/ortalama 107× ile neredeyse bir notaydı, "müzik aleti" gibi duyuluyordu.
  `hit_hull` artık kuru "tak": tıklama + taş çıtırtısı + gümleme (~0.09 sn),
  kayadan kısa ve parlak. `player_hull_hit` de aynı. `clank` yalnızca boss
  topunda kaldı.

### Arayüz

Sesi basılan düğme değil SONUÇ belirler:

| Ses | Ne zaman |
|---|---|
| `ui_component` | dolu slot, katalog satırı, stat etiketi, nişan modu, silah seçimi, satış: panel içi seçimler. `UpgradeUI.AddButton`'ın varsayılanı |
| `ui_slot_empty` | boş slota dokunmak |
| `ui_install` | komponent kurulumu, yeni silah tipi satın alma |
| `ui_upgrade` | stat yükseltmesi, turret uzmanlaşması |
| `ui_deny` | kaynak ya da enerji yetmedi. Eskiden bu durum sessizdi |
| `ui_menu` | oyun yönetimi: upgrade aç/kapat (Tab, YÜKSELT, KAPAT), ANA MENÜ, boost, nişan anahtarı, hız, duraklat, kamera ve ses anahtarı, RESTART |

Sonucu olan işlem kendi sesini `Voice` ile çalar ve `AddButton`'ın varsayılan
sesini bastırır. Böylece aynı tıklamada iki ses çalmaz. Slot sesi yalnızca
oyuncunun dokunduğu yolda çalar (`UpgradeUI.SlotPressed`): `OnSlotClicked`
panel her yenilendiğinde de çağrılıyor.

**Ses ayarı upgrade ekranında**, kamera anahtarının üstünde. Tek düğme
100 → 75 → 50 → 25 → KAPALI → 100 arasında gezer (`Sfx.Steps`). Varsayılan
%75, `PlayerPrefs` `starfarer.sfx.volume` (kontrol tercihi, kayda girmez).
Değişince ses yeni düzeyde çalar, oyuncu ne seçtiğini duyar. **Etiket metni
şimdilik koddadır** (`UpgradeUI.SoundLabel`, TR/EN/DE). `strings.txt`'e
taşınacak: o oturumda dosyada başka bir işin commit edilmemiş değişiklikleri
vardı. Açılış menüsüne ses ayarı konmadı, aynı sebepten.

### Platform

| | Kısıt | Karşılığı |
|---|---|---|
| WebGL | Tarayıcı ilk tıklama, dokunma ya da tuştan önce ses çaldırmaz | Açılış menüsü zaten tıklama istiyor. Öncesindeki istekler düşer, kuyruğa alınmaz |
| WebGL | Yalnızca pozitif perde | Döngü perdesi en az 0.05'e kırpılır |
| WebGL | `AudioMixer`'da yalnızca ses düzeyi çalışıyor, efekt ve filtre yok | Mixer kullanılmadı. Gruplar (`SfxBus`) ve düzey kodda. Bütün çeşitlilik dosyada ve perdede |
| WebGL | Sesler AAC'ye çevriliyor. AAC döngü noktasında tıkırdayabilir | **Denenmedi.** İki döngü (ana lazer, plazma şarjı) WebGL'de dinlenmeli |
| Android | Bellek ve kod çözme maliyeti | Mono, 22050 Hz, kısa seslerde ADPCM. Gerçek ses sayısı 32 (AudioManager), havuz 24 + döngüler |
| Android | DSP tamponu 1024, ses gecikmesi | Değiştirilmedi. Cihazda gecikme duyulursa ölçülüp 512'ye çekilir |

### Oyunda denenmedi

Bütün sayılar (düzey, öncelik, aralık, kopya tavanı, kalabalık eşiği, zoom
kısması) tahmindir ve kulakla ayarlanacak. Bakılacaklar:

- Lv95 cümbüşünde toplam ses bir duvara dönüyor mu?
- Gatling ve PD tıkırtısı yorucu mu?
- Çarpma sesleri silah sesini bastırıyor mu?
- Nükleer ve boss final yeterince ağır mı?

Zayıf kalan sesler CC0 bir dosyayla değiştirilebilir (yukarıdaki "Dış ses"
kuralı). Unity'de import edilip derlenmedi, yalnızca Roslyn'le derlendi:
`SfxImport` ilk açılışta 177 dosyayı içe aktarır.

## Ana Silah Slotu — Düzeltilen Hata

Slot 1'in "ana silah slotu" olduğu ÜÇ ayrı yerde ayrı ayrı ilan ediliyordu:
`PlayerShip` (`i == 1`), `ShipLoadout.Start` (`slotIndex: 1`) ve `UpgradeUI`
— sonuncusu bunu `_slotsByType[Weapon]` listesinden TÜRETİYORDU.

Kayıttan devam edildiğinde o liste boş kalıyordu: `SaveSystem.Apply` önce
`ClearAllSlots()` çağırıyor, sonra slotları geri kuruyor — ama silahlar slot
olarak kaydedilmiyor (ayrı listede tutuluyorlar). Sonuç: `WeaponSlot = -1`,
slot 1 **"Boş"** görünüyor, ana silah paneli hiç açılmıyor ve o slota kalkan
veya turret kurulabiliyordu.

Artık tek gerçek var: `ShipLoadout.WeaponSlotIndex`. Üçü de oradan okuyor,
`FinishRestore` slot kaydını geri yazıyor ve `InstallComponent` o slota
silah dışında bir şey kabul etmiyor.

**Slot tıklama alanı da küçültüldü** (yarıçap 0.3 → 0.2). Çizilen halkanın
yarıçapı 0.2; slot 1 ile slot 4 arası tam 0.6 birim olduğu için 0.3'lük
daireler kenar kenara değiyor ve aradaki piksellerde hangisinin tıklandığı
sıralamaya kalıyordu. Gördüğün şey tıkladığın şey olmalı.

## Slot Göstergesi — Tasarım Kararları

Upgrade ekranı açıkken her slotun üstünde bir işaret çizilir (`SlotVisual`,
sortingOrder 5). Kurulu komponent kendi sprite'ını **zaten aynı noktada**
çiziyor (`ShipComponentBase.SpawnVisual`, sortingOrder −5).

Eskiden slot göstergesi dolu bir daireydi ve dolu slotlarda opak yeşile
boyanıyordu: komponent ikonu tamamen kayboluyor, on slot da birbirinin aynı
yeşil düğmeye dönüyordu. Şeffaflığı artırmak yarım çözümdü — ikon soluk kalıyordu.

Artık iki farklı şekil kullanılıyor:

| Slot | Şekil | Renk |
|---|---|---|
| Boş | dolu daire | beyaz, α 0.28 |
| Dolu | **halka** (ortası tamamen şeffaf) | yeşil, α 0.55 |
| Ana silah | halka | sarı, α 0.60 |

Halkanın ortası boş olduğu için altındaki komponent sprite'ı hiçbir şey
kaybetmeden görünür; halka da tıklanabilirliği ve durumu anlatmaya devam eder.
İki sprite paylaşılır, slot başına doku ayrılmaz.

## Düşman Bilgi Kutusu — Tasarım Kararları

Fare bir düşmanın üstündeyken sol üstte (kaynak şeridinin altında) açılır.

Neden var: düşman tipleri davranışla ayrışıyor (zırh, direnç, faz, aura,
karıştırma) ama oyuncu ekranda yalnızca bir siluet ve iki bar görüyordu.
"Bu neden ölmüyor" sorusunun cevabı — zırh mı, direnç mi, aura mı — hiçbir
yerde yazmıyordu.

Gösterilenler: ad, rol, tehdit puanı · **HP** ve **KALKAN** barları (sayısal
değerleriyle) · **ZIRH** barı · silah tipi/hasar/ateş hızı · menzil ve çarpma
hasarı · hareket deseni · gövde ve kalkan dirençleri · savaşçılara karşı tutumu ·
özel yetenekler (karıştırma, faz, aura, bölünme) ve "ŞU AN VURULAMAZ" uyarısı.

**Enerji barı yok** çünkü düşmanların enerji havuzu yok — o üçüncü satırın
yerini zırh aldı; bu levelde vurmayı belirleyen sayı odur. Değerler ölçeklenmiş
runtime kopyasından okunur, yani asset'teki taban değil bu levelde gerçekten
geçerli olan sayı görünür. Boss ve hardpoint'leri de kutu açar.

## İstatistik Paneli — Tasarım Kararları

Upgrade ekranında slot bilgisi ile opsiyon detayı arasındaki panel: seçili
komponentin OYUN İÇİ sayaçları. Sayaçların sahibi `ComponentStats` — her
komponentte bir tane (`ShipComponentBase.Stats`), ana silahta her TİP için
ayrı (`ShipLoadout.WeaponStats`). Stat yükseltmeleriyle (`StatLevels`) ilgisi yok.

| Komponent | Satırlar |
|---|---|
| Turret / ana silah | toplam hasar · isabet · efektif DPS · dövüş süresi · kill · (PD'de ya da >0 ise) düşürülen mühimmat |
| Hangar | savaşçıların toplamı, turretle aynı + aldıkları hasar + kaybedilen savaşçı + kaybedilen toplayıcı |
| Kalkan jeneratörü | emilen hasar · doldurulan kalkan |
| Onarım birimi | gövdenin aldığı hasar (geminin toplamı) · onarılan gövde · onarılan komponent |
| Enerji jeneratörü | üretilen enerji |
| Depo | toplanan · toplanamayan · depo dolu yanan · kaybedilen toplayıcı · toplayıcıyla giden — metal ve kristal ayrı (geminin toplamı, her depo aynısını gösterir) |

| Karar | Gerekçe |
|---|---|
| **Hasar = hedefin GERÇEKTEN kaybettiği** HP + kalkan (zırh, direnç sonrası, ölüm taşması hariç) | Ham hasar sayılsaydı zırhlı hedefe yazılan rakam yalan söylerdi. Kurban FARKI ölçer (`EnemyBot.ReportDamage`), hesaplamaz |
| **Kaynak bir kapsamla taşınır** (`DamageSource.From(stats)`) | Hasar yolları (TryDamage, AreaDamage, Shrapnel) kaynak parametresi almıyor; almasaydı onlarca imza değişirdi. Kapsam dışındaki hasar hiçbir sayaca yazılmaz — boss ölürken hardpoint'lerin silinmesi kapsamı bilerek boşaltır |
| **Efektif DPS = hasar / dövüş süresi** | Dövüş süresi: turret bir hedefe kilitliyken, savaşçılardan HERHANGİ biri dövüşürken, ana silahın menzilinde (bütün kadraj) düşman varken. Menzili kısa turret uzakta ölen düşman yüzünden cezalandırılmaz; enerjisizlikten ateş edemediği süre sayılır — o build'in kusuru |
| **Işın atış saymaz** | Iskalamaz; paydası 0 kalır, isabet "—" görünür. Plazma bolt'tur, sayılır (bolt başına bir isabet) |
| **Patlayan mermi** hedef yakaladıysa isabet | Flak'in havada patlayıp hiçbir şeye değmeyen mermisi ıskadır — log'la aynı kural |
| **Kill yalnızca gemi** (düşman, boss) | Asteroit ve hardpoint hasara girer, kill'e girmez |
| **Komponentle doğar, satılınca ölür**; turret uzmanlaşma değiştirince SIFIRLANIR | Gatling'in isabet oranı ile Flak'inki aynı sayıya karışırsa ikisi de anlamsızlaşır — ana silah tiplerinin ayrı sayılmasıyla aynı gerekçe |
| **Toplanan kaynak = toplayıcının depoya indirdiği** | Satış ve uzmanlaşma iadesi sayılmaz, tavanda yanan kısım da |
| **Üç ayrı kayıp** | Toplanamayan: toplayıcı yetişemeden soldan çıkan ya da ömrü dolan enkaz (`Debris.Expire`). Toplayıcıyla giden: vurulup ölen toplayıcının kargosu (sayısıyla birlikte; hangar paneli de gösterir). Yanan: depoya ulaştı ama tavan doluydu. Cevapları farklı: daha çok toplayıcı / toplayıcıyı koru / depoyu büyüt |
| **Her iki kayıt katmanına girer** | Sayaçlar `SlotSave.counters` / `WeaponSave.counters`, geminin toplamları `SaveData` içinde — dünya kaydı da aynı `SaveData`'yı taşıdığı için tek yerden. Ölüm son level başı kaydına döndürür, sayaçlar da o ana döner. Uçuştaki turret/savaşçı mermisi sahibini slotla yazar (`TurretBulletState.owner`) |

## Üst Şerit ve Dokunmatik Düğmeler — Tasarım Kararları

Ölçülerin sahibi `HudLayout` — üç canvas (EnergyBar, BoostHUD, UpgradeUI) aynı
sayıları kullanır; üçü de 1920×1080 referanslı, match 0.5, yani piksel ölçüsü
üçünde de aynı yere düşer.

| Karar | Gerekçe |
|---|---|
| Barlar **53 px** (44'ten +%20), yazı 22 → 26 | Küçük ekranda okunmuyordu |
| **YÜKSELT sağ üstte**, upgrade ekranının **KAPAT**'ıyla AYNI dikdörtgen (180×68) | Oyuncu ekranı açtığı yerden kapatır. Eskiden alttaki boost şeridinin yanındaydı |
| Düğme bardan **kalın** ve kenardan **içeride** (sağ 18, üst 8 px) | Telefonlarda ekranın en kenarındaki dokunuşlar sık sık kaçıyor |
| Barlar sağda düğmeye yer bırakacak kadar **daralır** | Üst üste binmesinler |
| **ANA MENÜ** sol GENEL şeridinin dibine taşındı | KAPAT'ın solunda kalsaydı ya kristal barın ucunu örtecek ya da opsiyon panelini aşağı itecekti |
| Upgrade panellerinin üst kenarı **pikselle** verilir (barın ya da düğmenin altı) | Eski oran (0.95) en-boy oranı değişince piksel ölçülü şeritle çakışırdı |
| Tarayıcının tam ekran / APK düğmeleri **%50 büyük** (fare 51, dokunmatik 69 px), sağdan **22vw / 24vw** içeride | Köşedeyken upgrade ekranının bileşen listesinin (sağ %21.5) son satırlarını örtüyordu. Liste oranla çapalı, uzaklık da oranla (vw) |
| Hız düğmeleri 70×36 → **90×56**, yazı 22 → 30; en solda **duraklat** | Telefonda parmakla isabet ettirilemiyordu. Duraklat solda: hızlar arasında gezinen parmak ona basmasın |
| Üst şeritte yalnızca **metal ve kristal**, yarı yarıya | Enerji sola, HP ve kalkanın yanına taşındı (aşağıda) |

### Gemi Durum Barları — Solda HP, Kalkan, Enerji

Oyun sırasında ekranın solunda üç ince ÇİZGİ: HP, kalkan, enerji
(`ShipStatusHUD`). Kamera ileriye bakarken gemi kadrajdan çıkabiliyor ve
geminin durumu başka hiçbir yerden okunmuyordu. Upgrade ekranı açılınca
çizgiler AYNI YERDE yazılı tam barlara büyür.

| Karar | Gerekçe |
|---|---|
| Çizgi, upgrade ekranındaki barın **konumunda ve genişliğinde**; yükseklik 6 px (bar 62) | Oyuncu barı nerede bulacağını bir kez öğrenir; ekran açılınca göz yer değiştirmez |
| Çizgi barın **dikey ortasında** | Bar iki yöne eşit büyür — çizgi "açılıyor" gibi okunur |
| Geçiş **0,15 sn, gerçek zaman**, smoothstep | Oyun 10x'te de, duraklıyken de aynı sürede biter. Yazı yalnızca bar tam açıkken görünür |
| Çizgide **yazı yok**, yalnızca renk ve doluluk; arkada koyu iz | "Sadece çizgi" isteği. İz boş kısmı gösterir — oran okunur |
| **Tek nesne, iki hâl** — barların sahibi `ShipStatusHUD`, GENEL şeridi yalnızca boşluk bırakır (`StatBarsSlot`) | İki ayrı bar seti zamanla birbirinden sapardı. Konum `HudLayout`'tan (`StatBarTop`, `GeneralPanel*`); şerit layout'u da aynı sabitlerle kurulur |
| **Kendi canvas'ı**, ayrı kök nesne | Upgrade canvas'ı kapanınca çocuk canvas'lar da çizilmez. `UpgradeUI` onu kurar ve açılıp kapanmayı `SetExpanded` ile bildirir — yoklama yok |
| Sıralama: oyunda **11**, upgrade ekranında **21** | Oyunda düşman bilgi kutusu (12) sol üstte açılınca çizgileri örtmeli; ekranda GENEL panelinin (20) üstünde çizilmeli |
| Doluluk her karede **canlı değerden**; metin yalnızca bar açıkken | 10x'te de doğru, oyunda kare başına string yok. Kalkan/onarım taraması tekrar kullanılan listeyle (dizi ayırmaz) |
| Raycast yok | Barlar dokunuş almaz, altındaki oyunu engellemez |
| Enerji **uyarıları** üstteki uyarı satırında kaldı | Uyarı satırı bütün kaynakların olay yeri; bar gitti, olay gitmedi |
| `EnergyBar` sınıfının adı **değişmedi** | GameManager sahnede onu adıyla arıyor; adı artık tarihsel, sınıf yorumunda yazılı |

**Oyunda denenmedi.** Bakılacaklar: 6 px çizgi telefonda (×1.2 ölçekle 7.2)
okunuyor mu, açık zeminde (patlama, kalkan parlaması) kayboluyor mu, çizgiler
GENEL şeridindeki boşluğa piksel piksel oturuyor mu.

### Duraklatma

`SpeedController`da İKİ ayrı duraklatma var. Sistem duraklatması (upgrade ekranı,
menü, Game Over) ekran kapanınca biter; oyuncunun duraklatması (❚❚, P) oyuncu
kaldırana kadar sürer — upgrade ekranı açılıp kapanınca oyun DURAKLI kalır.
Hız seçmek duraklatmayı kaldırır. Duraklıyken ateş ve nişan kilitli
(`PointerInput.Locked`) ama düşman bilgi kutusu açık: durmuş sahneyi incelemek
duraklatmanın işi. Kamera da çalışır (duvar saatiyle).

## Güvenli Alan ve Arayüz Ölçeği — Tasarım Kararları

**Güvenli alan** (`SafeArea`). Telefonların köşeleri yuvarlak; oraya düşen bar,
düğme ve yazı görünmüyordu. HUD canvas'ları (`SafeArea.Apply`) içeriklerini bir
"SafeArea" kökünün altına taşır; çapalar köke göre aynen geçerli kalır, yani
her öğe kendiliğinden içeri çekilir. Sonradan eklenen çocuklar her karede
oraya alınır — canvas'ı kuran kod hiçbir şey bilmez.

| Karar | Gerekçe |
|---|---|
| Pay = max(`Screen.safeArea`, mobilde genişliğin %3.5'i / yüksekliğin %2.5'i) | safeArea çentiği bildirir ama yuvarlak köşeleri çoğu cihazda, tarayıcıda hiçbir şeyi bildirmez |
| Tam ekranı kaplayan çocuklar (çapa 0..1) **taşınmaz** | Arka plan ve karartma ekranın tamamını örtmeli, kenarda şerit bırakmamalı |
| Açılış menüsünde canvas değil **panel** güvenli alana alınır | Menünün tamamı tam ekran bir panelin içinde |
| Bölüm geçişi, Game Over, level bandı **dışarıda** | Ortalanmış içerik; geçiş ekranı balonu dünya→canvas dönüşümüyle konumluyor |

**Arayüz ölçeği** (`HudLayout.UiScale`). Canvas'lar ekran PİKSELİNE göre
ölçekleniyor: 1080 piksellik telefon ile 1080 piksellik monitör aynı arayüzü
çiziyor, telefonda her şey fiziksel olarak çok küçük kalıyordu. Kadraj bunu
zaten düzeltiyordu (cihaz ölçeği), arayüz düzeltmiyordu. Telefonda ×1.2,
tablette ×1 — kadrajla AYNI sınıflandırmadan (`CameraController.DeviceSizeT`).
Tarayıcıda sınıf CSS genişliğinden gelir; `Screen.dpi` orada `96 × dpr`dir,
fiziksel yoğunluk değil. Bütün canvas'lar ölçekleyiciyi tek yerden kurar
(`HudLayout.SetupScaler`). **Telefonda denenmedi** — upgrade ekranının oranla
çapalı panellerinde piksel ölçülü içerik %20 büyüdü, taşma olabilir.

## Upgrade Ekranı — Katalog Bilgisi

Boş slotun katalog satırına **tıklamak seçimdir**: bilgi (ad, tip, enerji,
fiyat ve açıklama) hover bitince de ekranda kalır. Eskiden tıklama da hover gibi
işliyordu ve dokunmatikte parmak kalkınca gelen "çıkış" bilgiyi aynı anda
siliyordu — telefonda hiç görünmüyordu. Açıklamalar metin tablosunda
`<ad anahtarı>.desc`; turret uzmanlaşmaları taban tipinkini kullanır.

## HUD Uyarıları — Tasarım Kararları

Barların hemen altında, tek satır (`EnergyBar`). İki kademe var ve ayrım
anlamlıdır:

| Kademe | Görünüm | Ne diyor |
|---|---|---|
| YAKLAŞIYOR | sarı, sabit | "önlem al" — `LOW ENERGY`, `METAL NEARLY FULL` |
| OLDU | kırmızı, 2.2 Hz nabız | "şu an kaybediyorsun" — `NO ENERGY`, `METAL FULL` |

Neden var: bar zaten doluluğu gösteriyor ama oyuncu savaş sırasında üç barı da
okumuyor. Enerjinin bittiğini ateş edemeyince anlıyordu; **deponun dolduğunu
ise hiç anlamıyordu** — tavana çarpan kaynak `Add()` içinde sessizce kırpılıyor,
toplayıcılar boşuna sefer yapıyordu. Uyarı barların yanına değil ALTINA konur:
üstteki şerit sayının yeri, bu satır olayın yeri.

Eşikler: enerji < %10, depo ≥ %90 (`ResourceInventory.NearFullRatio`). Depo
eşiği toplayıcının hedef seçimiyle **aynı kaynaktan** okunur — HUD "dolu" derken
toplayıcının hâlâ toplaması, ikisinin ayrı eşik yazmasının doğal sonucu olurdu.

Nabız `unscaledTime` ile sürer: upgrade ekranı açıkken oyun duruyor ama uyarı
orada da okunmalı — zaten oyuncunun sorunu çözmek için gideceği yer o ekran.
Uyarılar bir BİT MASKESİNE indirilir ve metin yalnızca maske değiştiğinde
yeniden kurulur; her karede string üretmek kare başına çöp demekti.

Metinler İNGİLİZCE ("NO ENERGY", "METAL FULL") — HUD'un geri kalanı Türkçe
etiketler taşıyor (ENERJİ / METAL / KRİSTAL), uyarı satırı ayrı bir öğe olarak
kendi içinde tutarlı. Tek yerden değiştirilebilir: `BuildWarningText`.

## HealthBar Sistemi
- SpriteRenderer tabanlı, Canvas kullanılmaz
- **Kalkan barı:** Mavi, maxShield > 0 ise her zaman görünür
- **Can barı:** Hasar alınca görünür, 3sn sonra gizlenir, timer hasar alınca sıfırlanır
- `TakeDamage(float amount)` metodu ile hasar verilir
- Barlar parent döndüğünde `rotation = Quaternion.identity` ile dik kalır

---

# Starfarer — Güncel Yapılacaklar Listesi

## Tamamlananlar

- [x] Enerji sistemi — EnergyBus, CoreGenerator
- [x] Kalkan sistemi — recharge delay, ShieldGeneratorComponent
- [x] Upgrade sistemi — ShipLoadout, ComponentDefinition (hardcoded)
- [x] Upgrade UI — layout, slot tıklama, hover detay, 4 panel
- [x] Kamera zoom — upgrade açılınca gemiye zoom, Tab'la geri
- [x] World slot daireleri — SlotVisual, renk göstergesi
- [x] Temel silah, mermi, düşman, spawner, GameManager
- [x] [Kur] / [Sat] / [Upgrade] butonları — kaynak yetersizse inaktif, maliyet kırmızı
- [x] ResourceInventory HUD — ham madde + kristal GeneralPanel'de
- [x] Silah tipleri — Kinetic/Laser/Plasma, her biri bağımsız stat izlerine sahip
- [x] Ana silah switch mekanizması — per-tip Satın Al / Seç / Upgrade, bağımsız upgrade
- [x] Boost sistemi — Kalkan/Silah boost toggle, BoostHUD, çarpan efektleri
- [x] Düşman çeşitleri — Swarm/Armored/Shield/Bomber, ateş sistemi, Bomber komponent hedefleme
- [x] Komponent HP sistemi — Easy deaktivasyon / Normal+Hard yıkım, DifficultyManager
- [x] Gemi hareket modeli — roket-itkili uçuş, hıza bağlı kavis, grip, kavis-içi hedef freni
- [x] Kaçamak manevra — nişan dışı burun salınımı + çapraz kaçış, bölüme göre ölçekli
- [x] Toplayıcı karışık kargo — tip başına sayım, hangarda tipe göre boşaltma
- [x] Asteroitler — Large→Medium→Small parçalanma, çarpma hasarı, enkaz bırakma
- [x] Asteroit cilası — HP barı, kinetik ×2 / lazer ×0.25 direnç, parçalar kümelenir
- [x] Enkaz cilası — sürüklenip durur, kristal mavimsi gri, ömür sonunda solup yanıp söner
- [x] Boss kristal düşürür; metal sıfırdan başlar; kaçamak eğrisi bölüm 1→8 doğrusal
- [x] Turret hedefleme — puanlama formülü, kilit histerezisi, menzil kapısı
- [x] Kadraj (oran tabanlı) + savaşçılara dogfight sınırı
- [x] Komponent kataloğu birleştirildi — ComponentCatalog tek sahip, tek kalkan tipi
- [x] Depo komponenti — kaynak tavanı kurulu depolardan türetiliyor
- [x] Onarım birimi yavaşlatıldı — taban 8.0 → 4.0
- [x] Deterministik kaçamak manevra — iki harmonikli desen + imza kaçışı
- [x] Spawn mimarisi ayrıştırıldı — tek inşa yolu, AsteroidSpawner, serbest test modu
- [x] Açılış menüsü — kampanya / serbest mod / zorluk seçimi

---

## Sıradaki Adımlar (öncelik sırasıyla)

- [x] Otomatik turretler — Gatling/Plazma/Lazer/Roket/Point Defence, slot pozisyonuna kurulur
- [x] Toplayıcı gemiler + kaynak toplama sistemi — Debris → CollectorShip → ResourceInventory
- [x] Stat upgrade sistemi — komponent başına çoklu stat, `1.25^seviye`, 10 seviye
- [x] Bölüm sistemi — 100 level / 10 bölüm / 10 boss, wave'ler bütçeden üretilir
- [x] Boss taşıyıcı gemi — 10 boss, `BossShipData.CreateForChapter` formülünden türer
- [x] Gelir eğrisi — `BalanceConfig`, asteroit farm kaçağı kapandı
- [x] Zırh eşiği — atış başına hasar ödüllendirilir, turret hedeflemesi zırhı bilir
- [x] Hitbox görselden ayrıldı — skin'ler dengeyi kaydırmayacak
- [x] 8 yeni düşman tipi — Interceptor / Artillery / Jammer / Phantom /
      Regenerator / Leech / Splitter / Juggernaut
- [x] Stat adımı 1.5 → 1.25 — oyuncu üstünlüğü kampanya boyunca düz kaldı
- [x] Enerji bütçesi açıldı — tüketim stat seviyesiyle büyür, jeneratör gerçek bir kapı
- [x] Satış iadesi stat harcamasını kapsıyor
- [x] **Level seçimi** — başlangıç menüsünde, ulaşılmış en yüksek levele kadar
- [x] **Kayıt/yükleme** — SaveSystem, level sınırlarında kaydeder
- [x] **Tier zincirleri kaldırıldı** — tek eksen: stat seviyeleri 0–10,
      `statCostGrowth` 2.5 → 1.65, kayıt v2
- [x] **Zırh statı** — onarım biriminin üçüncü izi, ana geminin max HP'sini yükseltir
- [x] **Ana gemiye zırh** — onarım biriminin Enerji Verimi izi yerine isabet başına
      hasar düşümü (seviye × 0.5), yalnızca gövdeye, tek birimde. Eski "Zırh" izi
      "Gövde" adını aldı. Boştaki onarım birimi enerji çekmiyor. Denge revizyonu **10**.
- [x] **Depo kapasite statı** — kaynak tavanı artık geç seviyeleri tutabiliyor
- [x] **Düşman bilgi kutusu** — fare düşman üstündeyken sol üstte açılır
- [x] **Slot göstergesi** — dolu slotlar halka çiziyor, komponent ikonu görünür kalıyor
- [x] **Savaşçılar asteroitleri de hedefler**
- [x] **Ağır düşmanlar savaşçı kovalamıyor** — hareket hedefi / ateş hedefi ayrıldı
- [x] **Çarpma efektleri birleştirildi** — `HitEffect.SpawnImpact` tek giriş noktası;
      düşman mermisi, bomba, asteroit ve kalkan çarpmaları da kıvılcım çıkarıyor
- [x] **Çarpışma hasarı kaldırıldı** — hiçbir zaman devrede değildi; `contactDamage`
      alanı düşman ve boss verisinden tamamen silindi
- [x] **Ana silah slotu düzeltildi** — kayıttan devam edince slot 1 "boş" görünüyordu
- [x] **Kalkan yetim havuzu düzeltildi** — bar donması, geç azalma, çift çöküş animasyonu
- [x] **Kapasitör izi** — jeneratörün ikinci statı, enerji tamponunu büyütür
- [x] **Işın hasarı kare hızından bağımsızlaştı** — zırh artık atış başına bir kez ısırıyor
- [x] **Lazer turreti hızlı hedefleri tercih ediyor** ve hasarı 12 → 26
- [x] **Headless denge simülasyonu** — oyunun kendisi batchmode'da ~43× hızlı
      koşuyor: sahte oyuncu (nişan + alışveriş), ÖLÇÜLMÜŞ isabet modeli,
      seed'li koşu, `--set` ile parametre ezme, paralel koşucu.
      Ayrıntı: "Headless Denge Simülasyonu — Tasarım Kararları"
- [x] **Düz düşman statı** — çöp gemiler levelle güçlenmiyor (HP, hasar, zırh);
      kaybolan büyüme bütçeye devredildi (`budgetGrowth` 1.027 → 1.05093),
      drop tehdit başına sabit oldu (taban 2.1 → 1.8972), dalga kompozisyonu
      `tehdit^(−0.5)` ağırlıklı seçime geçti. Toplam iş ve toplam gelir birebir
      korundu (sapma %0.01 / %0.00). Denge revizyonu **4**.
      **ÖLÇÜLMEDİ** — sim geç levelleri ölçemiyor (bkz. sim "Kalan işler").
- [x] **Kalabalığın cevabı** — `DamageUtil.AreaDamage` tek yolu; roket çarpınca
      patlar, Flak ve Nükleer Başlık uzmanlaşmaları, PD üçüncü kademe.
      Denge revizyonu **5**. Oyunda denenmedi.
- [x] **Dalga temposu** — ara dalgalar %90'da geçer (kalanlar savaşmaya devam
      eder), 12 gemiden büyük dalgalar kollar hâlinde gelir, her bölümün 5.
      levelinde cümbüş. Denge revizyonu **6**. Oyunda denenmedi; kayıt
      round-trip testi koşulmadı.
- [x] **Zırhlı tipler** — Tabya (tehdit 55, zırh 20) ve Muhafız (tehdit 10,
      +6 zırh aurası). Zırh eşiğini geç bölümlerde geri getirir, α'nın ağır
      ucunu açar. Denge revizyonu **7**. Oyunda denenmedi, skin'leri yok.
- [x] **Destek gemileri** — Muhafız silahsız destek gemisine döndü (tehdit
      8), yeni tip Besleyici (tehdit 8, kalkan dalgası %20 / 2 sn). Korunanın
      arkasında durur, yalnız kalınca uzaklaşır; ışın/dalga görselleri, iki
      sprite. Denge revizyonu **9**. Oyunda denenmedi; kayıt round-trip
      testi koşulmadı; Bariyer + Besleyici ölçülecek.
- [x] **Flak şarapnel atar** — 30 kıymık × 3 hasar, menzil 4, buluşma
      noktasında havada patlar; doğrudan isabette %40 hedefe, kalanı arkasına.
      Denge revizyonu **11**. Oyunda denenmedi.
- [x] **İstatistik paneli** — upgrade ekranında seçili komponentin sayaçları
      (hasar, isabet, efektif DPS, kill, emilen/üretilen/onarılan/toplanan);
      iki kayıt katmanına da girer.
- [x] **Nişan modları ve Bilgisayar** — 14 slot; turret isabeti bilgisayara
      bağlandı (öngörü / hassasiyet / güdüm); her turret ve ana silah için
      Elle / Seçili hedef / Otomatik, HUD'da VARSAYILAN/ÖZEL anahtarı.
      Denge revizyonu **13**. Oyunda denenmedi; kayıt round-trip testi
      koşulmadı; turret isabeti ölçülmeli.
- [x] **Düşman tier'ları** — T2 Zırhlı / T3 Ağır / T4 Elit; kendi tehdit
      puanı, palet varyantı sprite'lar (48), chevron işareti, bölüm 4'ten
      itibaren. Denge revizyonu **14**. Oyunda denenmedi.
- [x] **Turret menzili yükseltmeye bağlandı** — Menzil izi, tavan Sv5,
      %60 + %10/sv; PD ve Flak hariç. Denge revizyonu **20**. Oyunda denenmedi.
- [ ] **Denge testleri** — aşağıdaki listeye bak; sayıların hiçbiri oyunda denenmedi
- [ ] Point defence turretleri — küçük/hızlı hedeflere odaklı otomatik turret
- [ ] Mobil UI
- [ ] Ses efektleri
- [x] **Skin altyapısı** — SkinLibrary/SkinSet/SkinId, 53 çağrı tek imzada toplandı,
      hitbox sprite siluetinden türer, tek bool ile aç/kapa
- [~] Gerçek sprite'lar — 13 düşman + ana gemi + namlu + 5 komponent ikonu +
      23 prop (mermiler, bomba, füze, 10 enkaz varyantı, turret taban/namlu,
      savaşçı, toplayıcı, hangar gövdesi, vurulabilir çerçevesi).
      + boss gövdesi (10 boss paylaşır) + 5 hardpoint tipi.
      Asteroit ve kalkan kabuğu bilinçli olarak prosedürel kalıyor
      (bkz. Skin Sistemi).
- [x] **Vurulabilir mermi işareti** — bomba yanıp sönen köşe parantezleri taşıyor
- [x] **Level bandı** — her level başında üstte 2–3 sn level / bölüm / sektör

### Yeniden ele alınabilecekler

- **Enerji geç oyunda gevşiyor.** Erken ortada net akış +0.3'e kadar iniyor ama
  geç oyunda +38'e çıkıyor; jeneratöre yatırım yapan oyuncu için enerji bir
  kapı olmaktan çıkıyor. Ayar noktası `BalanceConfig.energyGrowth` (1.30).
  Önce oynanıp ölçülecek.
- **Puan havuzu alternatifi.** Denge yeniden ele alınırsa: seviye bir *puan
  havuzu* verir, oyuncu puanı statlar arasında dağıtır. Çarpımsal statlarda
  toplam güç dağılımdan bağımsız olur (`1.3¹⁰ = 1.3⁵ × 1.3⁵`), yani seçenekler
  durur ama tavan sabitlenir. Şu anki ayar yeterliyse gerekmez.

---

## Açık İşler — Kaynak Ekonomisi

Kristal çalışması sırasında çıkan, henüz kapatılmamış maddeler.

**Ertelendi (bilinçli karar):**
- Kristal talebinin arzın altında kalması. İleride eklenecek yetenekler kristal harcayacak;
  denge orada kurulacak, şimdi müdahale edilmeyecek.

**Teknik borç:**
- [x] **Menüde bölüm seçimi** — `StartMenuUI.BuildLevelSelect`, ulaşılmış en
  yüksek levele kadar bölüm başlarına atlar (bkz. "Kayıt ve Level Seçimi").

---

## Headless Denge Simülasyonu — Tasarım Kararları

**Kuruldu ve koşuyor** (2026-09-02). Denge parametrelerini elle deneyerek değil
ÖLÇEREK ayarlamak için. Kullanım ve argümanlar: `Tools/Sim/README.md`.

**Simülasyon ayrı bir model DEĞİL, oyunun kendisidir.** Sahte oyuncu gerçek
girdi yolundan nişan alıp ateş eder, gerçek mağazadan alışveriş yapar, gerçek
dalgalarla dövüşür. Ayrı bir denge modeli yazılsaydı ölçtüğümüz şey oyunun
dengesi değil MODELİN dengesi olurdu — bugüne kadarki bütün sayılar zaten öyle
bir kâğıt modelinden geliyor ve düzeltilmek istenen tam olarak bu.

### Nasıl koşar

| Karar | Gerekçe |
|---|---|
| **Standalone player**, editör playmode değil | Koşu binlercedir ve 12 iş parçacığı var; exe aynı anda N süreç olarak koşar. Editör tek örnektir ve batchmode'da playmode'a girmesi kırılgandır |
| **Süreç başına bir koşu** | Statik durum (BalanceLog, `CampaignFinished`, kalkan yetim havuzu) koşudan koşuya sızardı. Bu proje o hatayı bir kez yaşadı; süreç sınırı, sıfırlamayı unutmanın mümkün olmadığı tek sınırdır |
| **`Time.captureDeltaTime`** | Kare süresi duvar saatinden koparılır: deltaTime her karede TAM sabittir. `timeScale` ile hızlandırmak kare sayısını makinenin hızına bağlar ve determinizmi bozardı |
| **Parametreler komut satırından** (`--set ad=değer`) | Denge sayısı değiştikçe yeniden derlemek gerekseydi "her parametreyi ±%20 oynat" pratikte imkânsız olurdu. Ezme asıl asset'e yazılmaz (`BalanceConfig.UseRuntimeCopy`) — editörde koşan bir tarama projenin kalıcı dengesini kirletirdi |
| **Çözünürlük sabit** (1920×1080) | Kadraj (`ViewBounds`) kameradan türer, doğum sınırları da oradan. Oran koşudan koşuya değişseydi düşmanlar farklı yerlerde doğar, iki koşu kıyaslanamazdı |
| **Bitişi süreç bildirir** (`sim_end`) | Koşucu "artık bitmiştir" diye tahmin etseydi yarım koşuyu tam sayardı |

Ölçülen hız: tek süreçte **~43× gerçek zaman**; 8 koşu × 10 level, 11 paralel
süreçle **36 saniyede** bitti.

### Sahte oyuncu

Girdi oyunun GERÇEK yolundan verilir (`PointerInput.Source`): namlu döner,
mermi namlu ucundan çıkar, plazma şarj olur, lazer enerji yakar. Doğrudan
`WeaponController`'a bağlansaydık ölçtüğümüz şey oyunun ateş etmesi değil,
kendi yazdığımız kestirme olurdu.

**Hedef seçimi turretlerin formülünü kullanır** (`TurretTargeting`). Bu bir
tercih değil: elimizdeki tek YAZILI hedef seçme politikası o ve insan
oyuncunun ne seçtiği ölçülmedi. Ayrı bir sezgisel yazmak, ölçülmemiş bir
politikanın üstüne ikinci bir ölçülmemişi koymak olurdu.

**İki alışveriş profili şart** (`SimShopper`): tek politika kendi tercihini
denge sanır. Bugüne kadarki bütün stat eğrisi "en ucuz statı al" varsayımıyla
kalibre edildi ve hiç sınanmadı.

| Profil | Davranış |
|---|---|
| `ucuz` | her an alınabilecek EN UCUZ yükseltmeyi al — genişler, derinleşmez |
| `odak` | tek izi sonuna kadar götür, o iz için PARA BİRİKTİR |

**Çıkmaz kaçınma her iki profilde ortaktır** ve politika değil oyunun
kuralının sonucudur: istenen yükseltme kaynak TAVANININ üstündeyse depo,
enerji kapısına takılıyorsa jeneratör alınır. Yoksa oyuncu sonsuza kadar
alınamayacak bir şeyi bekler.

### İsabet modeli — tahmin değil, ÖLÇÜM

Nişan açısına Gauss gürültüsü biner: `sigma = aimError + aimErrorPerSpeed ×
hedefHızı`. Hız bileşeni şart — tek bir sabit oran (%52) hangi TİPİN
ıskalandığı bilgisini yok ederdi; Avcı ıskalamakla Kaleci ıskalamak aynı şey
değil ve tehdit formülünün doğrulanması tam olarak bu farkı sorar.

**Işın ıskalamaz:** lazere gürültü uygulanmaz ve isabet paydasına girmez.
Plazma bir ışın değil, uçan bir bolttur — o ıskalar.

Kalibrasyon (level 1–5, 4–8 koşu, `aimErrorPerSpeed` 0.5):

| nişan hatası | ana silah isabeti |
|---|---|
| 0.0° | **%58.8** ← yapısal tavan |
| **0.4°** | **%50.3** ← seçildi; insandan ölçülen %52 |
| 1.2° | %42.3 |
| 3.0° | %37.4 |

**Sıfır gürültüde bile %41 ıskalanıyor.** Mermi uçarken hedef ölüyor, kaçamak
manevra yapıyor ya da öngörü hedefin dönüşünü kaçıramıyor. Yani insanın
%52'si neredeyse tamamen YAPISAL; nişan hatası küçük bir düzeltmedir. Gürültü
büyük seçilseydi bu görülemezdi — ve "oyuncu kötü nişan alıyor" diye yanlış
bir sonuca varılırdı.

### İlk ölçüm (8 koşu × 10 level, profil `ucuz`)

| Metrik | Ölçülen | Hedef | Not |
|---|---|---|---|
| Level süresi | **0.84 dk** | 3–4 dk | insan oturumunda 2.0/1.1/0.7 dk idi; sapma doğrulandı |
| Ölüm | **0/8** | — | 10 levelde bir kez bile ölünmedi |
| Gövdeye geçen hasar | **%0** | — | kalkan hepsini yuttu (173 hasarın 173'ü) |
| Yükseltme | **10 levelde 2 adet** | — | insan oturumundaki "3.8 dakikada sıfır yükseltme" doğrulandı |
| Toplanamayan enkaz | **%55** | <%15 | insan oturumunda %23–27 idi |
| İsabet, ana | %50.3 | — | kalibre edildi |
| İsabet, turret | %61 | (insan %86) | fark açıklanmadı — düşman karışımı farklı olabilir |

Yani ilk on level **hem çok kısa hem tehlikesiz**, ve ekonomi yükseltmeye
yetmiyor. Üçü de daha önce insan oturumunda GÖRÜLMÜŞ ama tek oturumluk veriyle
"belki böyle oynandı" denebilirdi; simülasyon bunları tekrarlanabilir hâle
getirdi.

**Hiçbiri bu oturumda DÜZELTİLMEDİ.** Ölçüm aracı ile denge değişikliği aynı
oturumda yapılırsa, ölçümün kendisi doğrulanmadan ona göre karar verilmiş olur.

### Ölçüm için açılan yollar

Simülasyonun kurulması üç yeri ortak sahibe taşıdı — ikisi de zaten iki kere
yazılmaya adaydı:

- `ComponentCatalog.StatTracks` / `WeaponStatTracks` / `StatUpgradeCost` —
  stat izleri ve fiyatı `UpgradeUI` içindeydi. "Yükseltmeyi satın alan tek yer
  upgrade ekranıdır" doğru olduğu sürece orası da doğru yerdi; sahte oyuncu da
  satın almaya başlayınca kataloğa taşındı. İki yerde yazılsaydı simülasyon
  oyunda OLMAYAN bir izi satın alabilirdi.
- `PointerInput.Source` — nişan ve ateşin donanım dışı kaynağı.
- `WeaponController.KineticBulletSpeed` — öngörü hesabı için; sabit olarak
  `SpawnBullet` çağrısının içindeydi.
- **`kurulum` olayı** artık `ShipLoadout.InstallComponent` içinde loglanıyor:
  kurulum temposu insan oturumlarında da görünmüyordu, yani "sıfır yükseltme"
  ölçümü kurulumları hiç saymıyordu.

### Kalan işler

- **Duyarlılık taraması — betik hazır** (`Tools/Sim/tara.js`), yalnızca
  küçük bir doğrulama koşusu yapıldı. Hangi parametrelerin ve hangi level
  aralığında taranacağı ayrı bir karar.
- **Tehdit formülünün doğrulanması — betik hazır, sonuç yok.**
  `node Tools/Balance/tehdit.js <log klasörü>`:
  `tehdit ≈ α·dövüş-sn + β·gemi başına verilen hasar`, sabit terimsiz, ölüm
  sayısıyla ağırlıklı; α, β, R² ve tip başına artık basar. Hasar atfı yeni
  (`EnemyDamageSource`: mermi, bomba ve ışın ateşleyen geminin tipini ve
  tier'ını taşır, kayda girer; asteroit ve boss ayrı etiket). Atıftan önceki
  loglarla çalışmaz. Anlamlı bir koşu geç level ister — sim'in geç levelden
  başlama sınırına takılır (aşağıda). Doğrulama koşusu (`tehdit-dogrulama`
  level 1–11 + `tehdit-b3` level 21–24, 4'er tohum): yalnızca 4 nokta, β
  negatif çıktı — **sonuç değil, betiğin çalıştığının kanıtı.** Shield o
  aralıkta hiç hasar veremeden ölüyor (dövüş 6.7 sn, ateş menzili 4.5).
  Kaydet → yükle → kaydet: level 10, 35, 36, 38, 55 ve 90 (ikiz boss,
  `--set baseThreatBudget=0.02`) birebir; uçuşta bomba olan bir an yakalanmadı.
- **Turret uzmanlaşması — kapandı (plan olarak).** `--uzman` sırası tabanı
  uyan turretlere atanır (ucuz: PD, Flak · odak: Gatling, PD). Karar değil
  plan; `uzmanlasma` olayı insan oturumlarında da yazılır.
- **Boost — kapandı (tahmini politika).** `SimBooster`: kalkan < %35 → kalkan
  boost'u, kalkan ≥ %95 ve ≥ 4 düşman → silah boost'u, histerezisli. Eşikler
  insandan ölçülmedi; `--boost yok` eski davranış.
- **Determinizm tam değil.** Aynı tohum aynı olayları aynı sırayla veriyor;
  ölçülen tek kayma birkaç enkaz-toplama olayının 1–20 kare oynaması (fizik
  iş parçacıklarının sıralaması). Miktarlar ve dövüş dizisi birebir aynı.
- **Ölüm sonrası devam yok** — koşu ölümle biter, gerçek oyuncu son
  tamamlanan levelden devam eder.
- **`--level N-M` ile GEÇ LEVELDEN BAŞLAMAK ÖLÇÜM ÜRETMEZ.** Sahte oyuncu
  hangi levelden başlarsa başlasın `ComponentCatalog.StartingLoadout` ile ve
  **sıfır kaynakla** giriyor: bedava raylı top, tek jeneratör, tek kalkan.
  Level 40'tan başlatılan 6 koşunun 6'sı da 92–141 saniyede öldü — ama bu
  dengeyle ilgili değil. Kontrol koşusu bunu kanıtladı: ESKİ bütçe eğrisiyle
  (`--set budgetGrowth=1.027`) de 4/4 koşu aynı yerde öldü.

  Yani `--level 40-50` "level 40 dengeli mi" sorusunu değil, "başlangıç
  donanımı level 40'ı kaldırır mı" sorusunu ölçüyor — ve cevabı tasarım gereği
  hayır. Geç levelleri ölçmenin iki yolu var, ikisi de yazılmadı:
  (a) level 1'den kesintisiz koşmak (uzun), (b) başlangıç donanımını ve
  kaynağını o levele uygun hâle getiren bir "bootstrap" (o da neyin uygun
  olduğu varsayımını ölçüme sokar — asıl ölçülmek istenen şeyi baştan
  varsaymak olur).

  **Düz stat değişikliği bu yüzden ÖLÇÜLMEDİ.** Level 1–10 koşuları geçerli
  ama orada bütçe 7 → 11, yani değişikliğin etkisi zaten yok denecek kadar az.

---

## DEVAM NOKTASI — telemetri ve Android

Bu bölüm oturum devri içindir; iş bitince silinir.

### Çalışan ve doğrulanmış

- **`BalanceLog`** ham olay kaydı üretiyor, gerçek veri alındı (4 level, 740 olay).
  İlk ölçüm: **ana silah isabet oranı %52**, turret %86. Bugüne kadarki bütün
  TTK ve tehdit hesabı %100 isabet varsayıyordu — yani tablodaki her süre ~1.93
  ile çarpılmalı. `Tools/Balance/analyze.js` metrikleri basıyor.
- **Ölçülen diğer sapmalar:** level süreleri 2.0/1.1/0.7 dk (hedef 3–4),
  3.8 dakikada **sıfır yükseltme** (en ucuz komponent 20 metal, oyuncuda 29),
  enkazın %23–27'si toplanamıyor (hedef <%15).
- **Sunucu zinciri uçtan uca çalışıyor.** `Tools/Balance/server/log.php` →
  akinayan.de (IIS/Plesk/**PHP 5.4.45**) → `Tools/Balance/pull.js` →
  `Tools/Balance/logs/`. PHP 5.3 uyumlu yazıldı; `fn()`, `str_ends_with`,
  `hash_equals` ve `foo()['x']` bu sunucuda ÇALIŞMAZ.
- **Android girdisi** (`PointerInput`): `Mouse.current` telefonda null'dır ve
  `WeaponController`/`WeaponMount` onu kontrolsüz okuyordu — ilk karede
  çöküyordu. Upgrade ekranının tek girişi Tab tuşuydu; YÜKSELT (BoostHUD) ve
  KAPAT (UpgradeUI) düğmeleri eklendi.

### Yarım kalanlar

Yukarıdakilerin çoğu KAPANDI; kalanlar aşağıda.

- **Kapandı — derleme.** `BalanceUploader` ve `UploadConfig` dahil bütün
  `Assets/Scripts` Unity'nin Roslyn'iyle derlendi: 0 hata. Duran tek şey iki
  eski uyarı (`UpgradeUI._weaponDefs`, `EnemyBot._jamRefreshTimer`, CS0169).
- **Kapandı — Application Identifier.** `com.akinayan.starfarer`.
  minSdk 25, ARM64, IL2CPP. `ForceInternetPermission` 0 → 1 yapıldı: izin
  manifest'e "Auto" modunda kod kırpmasının kararıyla giriyordu, oysa gönderim
  artık gerçek build'lerin işi.
- **Kapandı — kayıt build'lerde açık.** `BalanceLog.Enabled` artık koşulsuz;
  eskiden `#if UNITY_EDITOR` ile build'de kapalıydı, yani dağıtılan bir
  build'den veri gelmesi mümkün değildi.
- **Kapandı — yeniden deneme.** `BalanceUploader.UploadPending()` eklendi.
  Sınıfın dokümanı "başarısızsa sonraki oturumda tekrar denenir" diyordu ama
  `Flush()` yalnızca AÇIK oturumun dosyasına bakıyor, yeni oturum yeni dosya
  açıyordu: kopan gönderim kalıcı kayıptı. PC'de daha kritikti — masaüstünde
  kapanışta coroutine bitirilmez, yani `OnApplicationQuit` gönderimi pratikte
  hiç tamamlanmaz. Artık kapanışta yarışmıyoruz, açılışta topluyoruz.

- **Kapandı — 403 Forbidden.** `UploadConfig.asset`'in `token` alanı BOŞTU.
  `log.php` ilk iş olarak `hash_equals(TOKEN, $_GET['t'])` yapar ve
  eşleşmezse 403 döner; kod tarafında hiçbir hata yoktu. Token dolduruldu
  (gerçek değer `Tools/Balance/pull.config.json` içinde; asset `.gitignore`'da,
  repo herkese açık). Sunucu `?ping=1` ile doğrulandı: PHP 5.4.45, `logs/`
  yazılabilir.

  Buna bağlı İKİ GERÇEK HATA daha kapandı:

  - **`UploadConfig.Active` token'a bakmıyordu.** Yalnızca endpoint kontrol
    ediliyordu, yani anahtarı olmayan bir istemci yine de çalıyordu. Artık
    token boşsa gönderim hiç başlamaz.
  - **4xx geçici hata sayılıyordu.** 403, ağ kopması ile aynı kefeye konup
    "sonraki oturumda tekrar denenecek" deniyordu — oysa yanlış yapılandırma
    asla kendiliğinden düzelmez. Yanlış token'la dağıtılan bir build her
    açılışta bütün birikmiş dosyaları tek tek gönderip 403 yiyor, hiçbirini
    silmiyordu. Artık 4xx'te gönderim o oturum için kapanır ve `LogError` ile
    sebebi (token/endpoint) açıkça yazılır.
- **Release build'de kaydın yazıldığı DOĞRULANMADI.** APK kuruldu, açıldı,
  Unity oyun döngüsü başladı, exception yok — ama `BalanceLog.Begin` ancak oyun
  başlayınca çalışır ve telefonda henüz oynanmadı. `balance/` klasörü yok.
- **Kurumsal ağ TLS'i açıyor** (`issuer: Zscaler Intermediate Root CA`). Bu
  ağdaki bir PC build'i gönderim yaparken aynı duvara çarpabilir; ölçülmedi.
  Çarparsa veri kaybolmaz, `UploadPending()` sonraki açılışta gönderir.

### Sıradaki ölçümler

1. Kampanyada **level 15'e kadar** oyna: Armored ve Bariyer verisi gelsin
   (tip başına ~20-30 ölüm istatistiksel eşik).
2. `dovus` alanı (ilk isabetten ölüme) yeni eklendi — tehdit doğrulamasının
   asıl girdisi. "Yaşam süresi" yanlış ölçüydü: gemi sahnede 18 sn durup son
   3 sn'de vurulmuş olabilir.
3. Telefonda bir oturum: isabet oranı dokunmatikte büyük ihtimalle düşecek ve
   tehdit kalibrasyonu cihaza göre ayrışacak.
4. Toplanınca formülü veriye oturt: `gözlenen_tehdit ≈ α·oyuncu-saniyesi +
   β·verilen hasar` regresyonu (`Tools/Balance/tehdit.js`), artıklar hangi
   yetenek puanının yanlış olduğunu söyler.

### Bilinen açık soru

Dalga bütçesi levelin bütçesinin ~%41'i, yani level 12'de en büyük dalga
**4 puan**. Armored 9, Bomber 6, Kaleci 27 — ağır tipler uzun süre hiçbir
dalgaya sığmıyor ve yalnızca `guaranteedType` sayesinde sahneye çıkıyor.
Bütçe tabanı (7) yükseltilmeli mi, dalga sayısı azaltılmalı mı? **Ölçmeden
karar verilmeyecek.**

---

## Açık İşler — Sıradaki Oturum

Sıra kararlaştırıldı: **hitbox ayrımı → denge testleri → skin'ler.**

- [x] **Hitbox'ları görselden ayır.** `EnemyTypeData.hitboxWidth/hitboxHeight`
  eklendi (0 = gövde boyutu kullanılır). `EnemyBot.ApplyStats` artık collider'ı
  buradan türetiyor. Skin'ler gelip `bodyWidth/bodyHeight` değiştiğinde vurma
  zorluğu kaymayacak. Avcı, Obüs, Onarıcı, Sülük ve Kaleci görselden küçük
  hitbox taşıyor.

  `Asteroid` da ayrıldı: yarıçap boyut başına sabit (`SmallHitRadius` …),
  sprite pikselinden türemiyor.

- [ ] **Denge testleri.** Ölçülecekler:

  - **Level süresi.** Asteroit geliri ~3.5 dakikalık level varsayımına dayanır;
    gerçek süre saparsa asteroit payı da sapar.
  - **İsabet oranı.** Düşman HP eğrisi %100 isabet varsayımıyla kalibre edildi.
    Gerçek oran %60 ise tüm TTK'lar 1.7× uzar.
  - **Zırh eşiğinin hissi.** Düşük seviye silahla zırhlı düşman "zor" mu
    hissettiriyor yoksa "silahım hiç işlemiyor" mu? `armorMinDamageRatio` (0.10)
    ve `armorExponent` (1.6) ayar noktaları.
  - **Yükseltme dengesi.** `statStep = 1.25` ile üstünlük düz kalıyor (4.5 → 4.3)
    ama bu simülasyon; gerçekte oyuncu daha odaklı oynar ve üstünlük artar.
    Hangi bölümde oyun kolaylaşıyor?
  - **Tier'sız eğri.** Hiçbiri oynanmadı. Bakılacaklar: (a) kristal en dar
    kaynak — kalkan Sv10 6.164 kristal tutuyor, kristal geliri yetiyor mu?
    (b) başlangıç eskisinden rahat (Mk1 yerine Mk2 değerleri) — ilk bölümler
    fazla kolay mı? (c) `statCostGrowth = 1.65` son seviyeleri gerçekten
    ulaşılabilir mi bırakıyor? (d) zırh izi ×3 çarpanla doğru fiyatta mı?
  - **Depo baskısı.** Kapasite artık zorunlu bir yatırım. Bu "ilginç bir karar"
    mı yoksa "her seferinde alınması gereken vergi" mi?
  - **Enerji baskısı.** Erken ortada jeneratöre yatırım zorunluluğu doğru mu
    hissettiriyor, yoksa "hiçbir şey yükseltemiyorum" duvarı mı?
  - **Kayıt akışı.** Ölünce son tamamlanan levele dönmek doğru ceza mı?
  - Kristal arz/talep, bölüm temposu, serbest mod rampası, uçuş hissi,
    onarım hızları, enkaz ömrü.

- [x] **Skin altyapısı kuruldu.** `SkinLibrary` tek giriş noktası; skin yoksa
  bugünkü prosedürel dikdörtgenlere düşer, görüntü birebir korunur. Hitbox artık
  sprite siluetinden türer (`hitboxScale`), skin ile birlikte açılıp kapanır.
  Ayrıntı: "Skin Sistemi" bölümü.

  `Assets/Resources/SkinSet.asset` oluşturuldu ve `enemy.swarm` girdisi işlendi.

- [~] **Skin'ler — çizim.** 20 sprite çizildi ve SkinSet'e işlendi: 13 düşman tipi,
  ana gemi gövdesi, ana silah namlusu, 5 komponent ikonu (jeneratör, kalkan,
  onarım, depo, kapasitör).

  Swarm oyunda doğrulandı. **Kalan 18'i oyunda görülmedi** — bakılacaklar:
  boyut (PPU 400/128 tuttu mu), namlu pivotu (0.5, 0 — namlu mount noktasından
  yukarı uzanmalı), komponent ikonlarının slot ızgarasında okunurluğu.

  **Ana gemi yeniden çizildi** — ayrıntı: "Ana Gemi Siluet ve Slot Düzeni".

  **Bilerek skin verilmeyenler:** Hangar ve Turret halkaları. İkisinin de kendi
  gövde görseli var; halkaya da ikon konsaydı üst üste binerdi.

  **Gemi olmayan 23 sprite eklendi** (`props.js`): bomba, düşman mermisi (gövde
  ve komponent), ana silah mermisi, turret mermisi, avcı mermisi, füze, turret
  taban + namlu, savaşçı, toplayıcı, hangar gövdesi, vurulabilir çerçevesi ve
  10 enkaz varyantı. **Hiçbiri oyunda görülmedi** — bakılacaklar: pivotu özel
  olanların hizası (turret namlusu/mermisi, füze, avcı mermisi mount noktasından
  +X uzanmalı), gri tonlamalı turret parçalarının uzmanlaşma renginde okunurluğu.

  **Hâlâ prosedürel — ve bilinçli olarak öyle:**
  - **Asteroit.** `Asteroid.BuildVisual` her asteroide özgü rastgele bir kaya
    üretiyor ve bunu ÖNBELLEĞE ALMIYOR; çeşitlilik kasıtlı. Tek bir skin,
    sahnedeki bütün kayaları aynı yapardı.
  - **Kalkan kabuğu** (`fx.shield`). Yarıçap, yay açısı ve renk runtime'da
    değişiyor (ana gemi küresi, düşman küresi, bariyer hilali); sabit bir
    sprite bunların hiçbirini karşılayamaz.

  **Jammer yeniden çizildi.** Sprite'ı vardı ama SİLUETİ dikdörtgen okuyordu:
  sekizgen bir blok, üst ve alt kenarı uzunluğunun çoğunda düz ve yatay, çanağı
  gövdeye yapışık ince bir yay. "Sprite var" ile "sprite işini yapıyor" aynı şey
  değil — ölçüt dosyanın varlığı değil, oyun ölçeğinde ne okunduğu.

  Yeni siluet: baştan sona eğimli (kuyrukta 120px, burunda 56px) gövde, önünde
  ayrı duran ve öne açılan kalın bir çanak, iki kalın süpürülmüş anten. Çanak
  gemi görevinin (yayın) tek göstergesi ve oyundaki başka hiçbir gemide yok.
  Hitbox içi doluluk %63.7. Denenip bırakılanlar üreteç dosyasında yazılı.

  **Boss gövdesi ve 5 hardpoint tipi çizildi** (`boss.js`). 10 boss TEK gövde
  sprite'ını (`boss.body`) paylaşır ve rengini koddan alır — `BossShip` zaten iki
  kademeli anahtar kullanıyordu (`boss.<ad>` → `boss.body`), yani mimari bunu
  bekliyordu. Bir bölümün boss'u gerçekten farklı görünmeliyse `boss.<ad>`
  eklemek onu bu yoldan çıkarır.

  Paylaşım mümkün çünkü **en-boy oranı her bölümde tam 2:1** (`bodyWidth =
  200 + bölüm×6`, `bodyHeight = 100 + bölüm×3`), yani tek tuval bütün bosslara
  UNIFORM ölçekle oturuyor (`FitToSize`).

  **Hitbox değişmedi:** `BossShip` collider'ı `boss.<ad>` anahtarıyla arıyor, o
  kayıtlı değil — veri kaynaklı kutu yerinde kaldı. Hardpoint tuvalleri ise
  verideki ölçünün TAM 4 katı, çünkü `FitToSize` orada collider'ı da taşıyan
  transform'u ölçekliyor; oran tutmasaydı görsel düzelirken hitbox kayardı.

  **Hâlâ eksik:** yok.

---

## Açık İşler — Hareket & Zorluk

- [ ] **Deterministik kaçış — testte doğrulanacak.** Desen ve imza kaçışı yazıldı;
  oyuncunun kalıbı gerçekten öğrenip öğrenemediği ancak oynayarak anlaşılır.
  Ayar noktaları: `EnemyTypeData.evasionPeriod` (imza), `WanderHarmonic` /
  `WanderHarmonicGain` (desenin karmaşıklığı).
- [x] **Kamera kontrolü** — imleçle kaydırma/zoom kaldırıldı; WASD + Q/E + C ve
  sol altta kamera pedi, dikey kaydırma eklendi (bkz. "Kamera Kontrolü").
- [x] **Yıldız alanı kadrajı karşılıyor.** Alan `ViewBounds.Visible`'dan (zoom-out +
  pan dahil, 4 birim pay) türer, sayı birim kare başına yoğunluktan (`density`).
- [ ] **Enkaz ömrü vs toplayıcı kapasitesi.** Enkaz artık sürüklenip durduğu için 180 sn
  gerçekten sahada duruyor — bölümün neredeyse tamamı. Asteroitlerle birlikte sahada
  çok daha fazla enkaz olacak; toplayıcılar yetişmezse kaynak yanar ve ekran kalabalıklaşır.
  Süre test sonrası kısaltılabilir.
- [ ] **Sistematik denge çalışması.** Düşman tehdit katsayıları (`threatScore`) deneme
  sonuçlarına göre belirlenmeli. Teknik borçlar ve eksik mekanikler bittikten sonra.

---

## Bekleyen Tasarım Kararları

- [ ] Fighter tipi düşman — Bomber'dan nasıl ayrışır? (tasarım netleşmedi)
- [ ] Savaşçı kovalama eşikleri (`mass ≤ 2.5`, `agility ≥ 1.0`) veriden değil
      koddan geliyor. Tip başına elle ayar gerekirse `EnemyTypeData`'ya açık
      bir alan eklenmeli — şimdilik türetilmiş olması 12 tipin hepsinde doğru
      sonucu veriyor.
- [ ] Area-effect bombalar — büyük düşman gemilerinden, komponentlere hasar verir mi?
- [ ] Komponent HP göstergesi — oyuncuya nasıl gösterilecek? (UI tasarımı yok)
- [x] Bölüm 9 İkiz Dreadnought: her boss kendi dikey şeridinde (`BossShip.lane`,
      üst 0.9…2.6 / alt −2.6…−0.9); doğum tek yoldan (`BossShip.Spawn`), şerit
      kayda girer. **Oyunda denenmedi.**
- [ ] Yörünge üssü — LEO'da modüler bir üs (docking, kontrol, yaşam birimi, yaşam
      desteği, depolar, iticiler...). Hikâyeyle çelişiyor (gemi Oort bulutunda,
      Dünya'ya 1 ışık yılı) — prolog olarak kurgulanabilir. Komponent listesi ve
      inşa şekli (ızgara/bitişiklik vs sabit slot) henüz kararlaştırılmadı.
