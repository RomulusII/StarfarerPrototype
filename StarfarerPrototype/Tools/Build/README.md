# Build araçları

Android build'i bu makinede Unity'nin kendi yolundan **çalışmaz**. Sebep projede
değil, makinede; scriptler tek bir ortam değişkenini düzeltmek için var.

| Dosya | İşi |
|---|---|
| `_env.cmd` | Ortak kurulum — proje kökü, Unity yolu, TEMP düzeltmesi. Doğrudan çalıştırılmaz. |
| `build-android.cmd` | Editör kapalıyken APK üretir. Argümansız release, `dev` argümanıyla development. |
| `unity-editor.cmd` | Editörü düzeltme uygulanmış halde açar — Build & Run'ın çalışması için. |
| `build-web.cmd` | Yalnızca web build'i (`Builds\Web`). Build numarasını artırır; `apk` argümanıyla APK'yı da üretir (numaralı, kalıcı anahtarla imzalı, yanında `apk.json`). |
| `upload-web.cmd` | Yalnızca yükleme: `Builds\Web`'i sunucuya taşır ve yayına alır. `noswap` / `swaponly` argümanları. |
| `deploy-web.cmd` | İkisini arka arkaya çalıştırır; build düşerse yükleme yapılmaz. |

Unity sürümü `ProjectSettings/ProjectVersion.txt`'ten okunur, yani Unity
yükseltilince scriptleri güncellemek gerekmez. Unity başka bir yerdeyse
`UNITY_EXE` ortam değişkeniyle gösterilebilir.

---

## İmza anahtarı (Android)

Her APK/AAB **kalıcı bir anahtarla** imzalanır. Anahtar yoksa Android build'i
durur; Unity'nin debug anahtarına sessizce dönmez.

**Neden:** Android bir güncellemeyi yalnızca aynı anahtarla imzalanmışsa kabul
eder. Debug anahtarı her makinede ayrı ve rastgeledir
(`%USERPROFILE%\.android\debug.keystore`): başka bir makinede alınan APK
telefondakinin üstüne kurulamaz ("paket çakışıyor"), oyun içi güncelleme de
kırılır.

**Nerede:** repo DIŞINDA, her build makinesinde aynı yerde:

```
%USERPROFILE%\.starfarer\starfarer.keystore   ← anahtar (PKCS12, RSA 4096, 100 yıl)
%USERPROFILE%\.starfarer\signing.json         ← alias + şifre
```

`signing.json`: `{ "keystore": "starfarer.keystore", "alias": "starfarer", "password": "..." }`.
`keystore` göreli ise signing.json'ın klasörüne göredir. Başka bir yer için
`STARFARER_SIGNING` ortam değişkeni tam yolu gösterebilir.

**Neden repoda değil:** anahtarı ve şifresini eline geçiren, Starfarer adıyla
istediği kodu imzalar ve telefonlar onu meşru bir güncelleme sayar. Token'ın
aksine **iptal edilemez** — tek çare herkesin uygulamayı kaldırıp yeniden
kurması. Git geçmişine giren dosya da silinse bile kalır.

**Yeni makine:** `.starfarer` klasörünü olduğu gibi kopyala. Başka bir şey
gerekmez.

**YEDEK ŞART.** Anahtarı ya da şifresini kaybetmek, sızdırmakla aynı sonucu
doğurur: telefonlardaki kurulum bir daha güncellenemez. Klasörü bir şifre
yöneticisinde ya da çevrim dışı bir yerde sakla.

**Şifre hiçbir yere yazılmaz:** `AndroidBuild` signing.json'ı build anında
okur, `PlayerSettings`'e bellekte verir ve build bitince keystore yolunu,
alias'ı ve şifreleri geri alır — `ProjectSettings.asset` temiz kalır. Log'da
yalnızca `imza=starfarer.keystore/starfarer` görünür.

Anahtar 2026-12-06'da üretildi. Parmak izi (SHA-256, kamuya açık — APK'nın
içinde zaten yazar):
`24:85:11:8F:5F:E8:12:27:22:62:A1:C8:35:BC:3C:6A:4C:3F:FA:28:03:39:85:68:35:BC:D1:37:91:67:A8:E5`

Üretme komutu (anahtar kaybolursa değil — yeni bir proje için):
```
keytool -genkeypair -keystore starfarer.keystore -storetype PKCS12 -alias starfarer ^
        -keyalg RSA -keysize 4096 -validity 36500 -dname "CN=Starfarer"
```
`keytool` Unity'nin içinde: `...\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\`.

## Sürüm kodu ve oyun içi güncelleme

**versionCode = build numarası** (`-sfBuild`, `-sfVersionCode` verilirse o
kazanır). Android daha KÜÇÜK versionCode'u güncelleme saymaz; eskiden
ProjectSettings'te sabit 1'di. Değer build sonrası geri alınır.

Sonuç: telefona dağıtılan APK **`build-web.cmd apk` / `deploy-web.cmd apk`**
ile alınır. `build-android.cmd` numara geçmez, versionCode 1 kalır — o APK
numaralı bir kurulumun üstüne yüklenemez (sürüm düşürme); yalnızca yerel
`adb` denemesi içindir.

**Güncelleme kontrolü** (`ApkUpdateCheck`): numaralı release APK'nın yanına
`Builds\Android\Starfarer.apk.json` yazılır (`{"build":33,...}`),
`build-web.cmd` onu `Builds\Web\apk.json` olarak oyunun yanına kopyalar.
Uygulama açılış menüsünde bu dosyayı okur; sunucudaki numara kendisininkinden
büyükse sürüm yazısının altında **GÜNCELLE (bN)** düğmesi çıkar. Düğme APK'yı
tarayıcıda açar, indirip kurmak oradan yürür — Android sessiz kurulum yapmaz,
son "Güncelle" dokunuşu kullanıcınındır.

- Numara **APK'nın** numarasıdır, web build'inin değil: APK'sız bir web
  dağıtımında `apk.json` eskisini anlatmaya devam eder, telefon boş yere
  "güncelle" demez.
- Numarasız (elle alınmış) bir APK hiç sormaz ve `apk.json` üretmez.
- Ağ yoksa ya da dosya okunamazsa düğme çıkmaz; oyun her zamanki gibi açılır.

---

## Sorun: "Unable to establish loopback connection"

Gradle adımı bu hatayla düşer. IL2CPP derlemesi başarıyla biter, `libil2cpp.so`
üretilir; iş yalnızca paketlemede kalır.

Mesaj yanıltıcı. Gerçek sebep sarmalanmış istisnadadır:

```
Caused by: java.net.SocketException: Invalid argument: connect
    at sun.nio.ch.UnixDomainSockets.connect0(Native Method)
    at sun.nio.ch.PipeImpl$Initializer$LoopbackConnector.run(PipeImpl.java:133)
```

JDK 17 Windows'ta `Pipe.open()` ve `Selector.open()` için **AF_UNIX** soketi
kullanır ve socket dosyasını geçici dizinde açar. Bu makinede
`AppData\Local\Temp` altında AF_UNIX soketi **açılamıyor**. Gradle istemcisi
daemon'a bağlanırken non-blocking IO'ya geçtiği için tam orada patlar.

### Nasıl daraltıldı

| Test | Sonuç |
|---|---|
| Blocking `ServerSocket` + `Socket` loopback | **çalışıyor** — genel bir firewall engeli yok |
| Winsock katalogu (`netsh winsock show catalog`) | temiz, hepsi Microsoft `mswsock.dll` — üçüncü parti LSP yok |
| `PipeImpl` el sıkışmasının NIO ile elle taklidi | **çalışıyor** — bind/connect/accept/secret hepsi tamam |
| `Pipe.open()` / `Selector.open()` | **başarısız** |
| `-Djava.net.preferIPv4Stack=true` | etkisiz |
| `--no-daemon` | etkisiz (`org.gradle.jvmargs` yüzünden yine fork ediyor) |
| `TEMP` başka bir dizine alınmış | **çalışıyor** |

Kısa 8.3 yol formu (`AKIN~1.AYA`) suçlu değil: aynı dizin uzun formda da
başarısız, başka bir dizin her iki formda da başarılı.

### Neden `JAVA_TOOL_OPTIONS` değil

`-Djdk.net.unixdomain.tmpdir=...` sorunu çözer ama **Unity bu değişkeni
java'ya geçirmeden eler.** Build logundaki 188 değişkenlik ortam dökümünde
`JAVA_TOOL_OPTIONS` yoktur; aynı dökümde `TEMP` ve kabuktan gelen diğer
değişkenler vardır — yani ortam sonuna kadar taşınır, spesifik olarak o
değişken süzülür. Muhtemelen JVM'in stderr'e bastığı `Picked up
JAVA_TOOL_OPTIONS:` satırı Gradle çıktı ayrıştırmasını bozduğu için.

Bu yüzden düzeltme `TEMP`/`TMP` üzerinden yapılır: AF_UNIX'in varsayılan dizini
`java.io.tmpdir`'dir, o da `TEMP`'ten gelir. Hiçbir JVM bayrağı gerekmez ve
Unity'nin elemesine takılmaz.

---

## İkinci sorun: kurumsal TLS (Zscaler)

Gradle bağımlılık indirirken:

```
PKIX path building failed: unable to find valid certification path to requested target
```

Ağ TLS'i açıp yeniden imzalıyor:

```
issuer: CN=Zscaler Intermediate Root CA (zscalerthree.net)
```

JDK kendi CA deposunu kullandığı için Zscaler kökünü tanımaz. Çözüm, JDK'yı
Windows'un zaten güvendiği depoya yönlendirmektir — doğrulamayı **kapatmaz**:

```
-Djavax.net.ssl.trustStoreType=Windows-ROOT
```

Bu scriptlerde **yok**, çünkü yalnızca bağımlılıklar önbellekte değilken gerekir
(`~/.gradle/caches`) ve Windows'a özgüdür. Gerekirse Gradle'ı elle çalıştırırken
`-Dorg.gradle.jvmargs` içine eklenir.

**Oyunu da ilgilendirir:** bu ağdaki bir PC build'i `BalanceUploader` ile log
gönderirken aynı duvara çarpabilir. Çarparsa veri kaybolmaz — gönderim
başarısız olur, dosya diskte kalır ve `BalanceUploader.UploadPending()` onu bir
sonraki açılışta gönderir.
