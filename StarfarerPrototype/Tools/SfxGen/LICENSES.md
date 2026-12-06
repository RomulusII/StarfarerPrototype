# Ses dosyalarının kaynağı ve lisansı

`Assets/Resources/Sfx/` altındaki bütün dosyalar bu klasördeki kodla
(`synth.js`, `sounds.js`, `gen.js`) üretildi. Kod da çıktısı da bu projenin
kendisine ait. Üçüncü taraf ses yok, örnek kayıt yok, dışarıdan indirilmiş
dosya yok.

## Dış kaynaktan gelen dosyalar

Henüz yok.

Dışarıdan bir ses bir dosyanın yerine konursa:

- Buraya bir satır yazılır: dosya, kaynak (URL), yazar, lisans, indirme tarihi.
- Dosyanın adı `gen.js` içindeki `keep` listesine eklenir. Eklenmezse üreteç
  dosyayı ezer.
- Yalnızca CC0 kabul edilir. Örnek: Kenney "Sci-Fi Sounds" ve "Impact Sounds"
  paketleri CC0 1.0.

Kabul edilmeyenler:

- CC-BY: oyuna bir krediler ekranı ister.
- CC-BY-NC: ticari kullanımı yasaklar.
- Sonniss GDC paketleri: ham dosyaların yeniden dağıtımını yasaklar. Repo
  herkese açık.

| Dosya | Kaynak | Yazar | Lisans | Tarih |
|---|---|---|---|---|
