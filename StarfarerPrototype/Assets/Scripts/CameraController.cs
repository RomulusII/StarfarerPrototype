using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Kamerayı oyuncunun AÇIK komutlarıyla kaydırır ve zoom yapar: klavyede
/// WASD (kaydırma) ve Q / E (yaklaş / uzaklaş), ekranın sol altında aynı işi
/// gören düğmeler (<see cref="CameraPadHUD"/>). C ve pedin ortası kadrajı sıfırlar.
///
/// İMLEÇLE KAYDIRMA KALDIRILDI. Eskiden imleç ekranın %80'inden sonra kamerayı
/// kaydırıyor, %90'ından sonra zoom-out yapıyordu. Kamera bir kontrol değil
/// NİŞANIN YAN ETKİSİYDİ: kenardaki bir düşmana nişan almak kadrajı o yöne
/// kaçırıyor ve dünyayı tam nişan alırken küçültüyordu. Nişan ile kadraj
/// artık iki ayrı el.
///
/// KADRAJ: Ana gemi sabit duruyor; kamerayı ona göre konumlandırırız. Hedef,
/// geminin EKRANDA belirli bir oranda durması: solda ve HUD'dan kalan dikey
/// bandın ortasında. İleri (sağ) tarafta böylece daha çok alan kalır.
///
/// Kayma dünya birimiyle değil ekran oranıyla verilir; Free Aspect'te pencere
/// en-boy oranı ve zoom değiştiğinde kadraj bozulmasın diye. Gerekli dünya
/// kayması her karede kameranın o anki yarı genişlik/yüksekliğinden türetilir.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraController : MonoBehaviour
{
    [Header("Kadraj")]
    [Tooltip("Gemi ekranın solundan bu oranda dursun. 0.5 = tam orta, 0.29 = solda.")]
    [Range(0.05f, 0.95f)] public float shipScreenX = 0.29f;

    [Tooltip("Gemi ekranın üstünden bu oranda dursun. Üstteki HUD şeridi hesaba " +
             "katılarak kalan bandın ortası: 0.52.")]
    [Range(0.05f, 0.95f)] public float shipScreenY = 0.52f;

    [Tooltip("Sola kaydırma menzili (birim), kadraj tabanından.\n\n" +
             "Eskiden iki yön de 8'di. Görüş geminin iki yanında %30 uzatıldı: " +
             "en geniş kadrajda gemiden sola 17.7 → 22.7, sağa 31.9 → 40.9 birim " +
             "(2.4 en-boy). İki yön AYRI çünkü gemi ekranın solunda duruyor — aynı " +
             "pay iki tarafta farklı oranlara denk gelir.")]
    public float panRangeLeft = 13f;

    [Tooltip("Sağa kaydırma menzili (birim), kadraj tabanından. Bkz. panRangeLeft.")]
    public float panRangeRight = 17f;

    [Tooltip("Dikey kaydırma menzili (birim), kadraj tabanının altında ve üstünde.\n\n" +
             "ViewBounds bunu da okur: doğum sınırları kaydırılabilen alanın dışında kalmalı.")]
    public float panRangeY = 3f;

    [Tooltip("Kaydırma hızı — saniyede ekran YÜKSEKLİĞİNİN bu kadarı. Zoom'dan bağımsız " +
             "hissettirsin diye dünya birimiyle değil kadrajla ölçülür.")]
    public float panSpeed = 0.9f;

    [Tooltip("Zoom hızı — saniyede ortographic size'ın bu oranı kadar (logaritmik).")]
    public float zoomSpeed = 0.8f;

    [Tooltip("Kameranın hedef konuma/zoom'a yetişme hızı. Yüksek = sert, düşük = süzülür.")]
    public float followSharpness = 10f;

    [Header("Upgrade Kadrajı")]
    [Tooltip("Upgrade ekranı açıkken gemi ekranın SOLUNDAN bu oranda dursun.\n\n" +
             "Ekranın kenarları panellerle kaplı: GENEL şeridi solda 0.11'e kadar, " +
             "OPSİYON DETAYI ve bileşen listesi sağda 0.785'ten sonra " +
             "(bkz. UpgradeUI.BuildListPanel / BuildHoverDetailPanel). Geriye kalan " +
             "boş bandın ortası 0.45 — ekranın ortası değil. Gemiyi 0.5'e koymak " +
             "onu sağa, listenin dibine itiyordu.")]
    [Range(0.05f, 0.95f)] public float upgradeShipScreenX = 0.45f;

    [Tooltip("Upgrade ekranı açıkken gemi ekranın ÜSTÜNDEN bu oranda dursun.\n\n" +
             "SLOT BİLGİSİ paneli üstteki %33'ü kaplıyor (UpgradeUI'da y 0.67–0.95). " +
             "Gemi 5 birimlik görüş alanının 2.4 birimini, yani yüksekliğin " +
             "%48'ini kaplıyor: üst kenarı panelin altında kalsın diye merkez " +
             "0.57'nin altına inemez. 0.60 biraz pay bırakır — geminin sırt " +
             "kulesi ve slot halkaları da panelin arkasına girmesin.")]
    [Range(0.05f, 0.95f)] public float upgradeShipScreenY = 0.60f;

    [Tooltip("Upgrade ekranındaki ortographic size.")]
    public float upgradeZoomSize = 2.5f;

    [Header("Zoom")]
    [Tooltip("Dinlenme hâlindeki ortographic size — oyun bununla başlar ve C onu geri getirir.")]
    public float minZoomSize = 5f;

    [Tooltip("En yakın zoom (ortographic size). Dinlenme kadrajından yakın: oyuncu " +
             "bir kalabalığa ya da gemiye yaklaşıp bakabilsin. Doğum sınırlarını " +
             "etkilemez — onları yalnızca EN GENİŞ kadraj belirler.")]
    public float closestZoomSize = 3.5f;

    [Tooltip("Tam zoom-out'taki ortographic size. ViewBounds bunu okuyup dünyanın " +
             "ne kadar geniş olması gerektiğini hesaplar — doğum noktaları ve toz " +
             "alanı buradan türer, o yüzden sabit değil ALAN olmalı.")]
    public float maxZoomSize = 7f;

    [Header("Cihaz Ölçeği")]
    [Tooltip("Mobilde kadrajı ekranın FİZİKSEL boyutuna göre daralt. PC'de etkisiz.")]
    public bool scaleZoomByScreenSize = true;

    [Tooltip("Editörde mobil ölçeğini denemek için. Gerçek cihazda gereksiz.")]
    public bool forceDeviceZoom = false;

    /// <summary>
    /// Kadrajın o anki genişliği: 0 = dinlenme, 1 = tam zoom-out.
    ///
    /// Neden var: zoom şu an bir kontrol değil, NİŞANIN YAN ETKİSİ — imleç
    /// kenara gittikçe dünya küçülüyor, yani hedef tam da nişan alırken
    /// ufalıyor. Bunun isabete zarar verip vermediği tartışmayla değil ölçümle
    /// bilinir: atış olaylarına bu alan yazılıyor ve isabet oranı zoom
    /// durumuna göre ayrılabiliyor.
    /// </summary>
    public static float ZoomOrani { get; private set; }

    PlayerShip _ship;

    private Camera _cam;

    private bool   _isUpgradeMode;
    private bool   _isRestoring;
    private Vector3 _savedPosition;
    private float  _savedSize;
    private Vector3 _targetPosition;
    private float  _targetSize;
    private System.Action _onZoomComplete;

    private const float ZoomSpeed = 5f;

    // Oyuncunun kadrajı: tabandan kayma (dünya birimi) ve istenen zoom.
    // Kamera her karede bunlara yumuşakça yetişir.
    Vector2 _offset;
    float   _wantedSize;

    void Awake()
    {
        _cam = GetComponent<Camera>();
        ApplyDeviceZoom();
        _wantedSize = minZoomSize;
    }

    // ── Cihaz ölçeği ──────────────────────────────────────────────────────────

    /// <summary>
    /// Telefonda her şey PC'dekiyle aynı dünya ölçeğinde çizilirse fiziksel
    /// olarak çok küçük kalır: 5 birimlik yarı yükseklik 27 inçlik bir monitörde
    /// rahat okunur, 6 inçlik bir telefonda değil. Çözüm çizim boyutlarını tek
    /// tek büyütmek değil, KADRAJI DARALTMAK — tek bir sayı bütün sahneyi
    /// (gemi, düşman, mermi, enkaz, HUD dışı her şey) aynı oranda büyütür.
    ///
    /// Ölçek SÜREKLİDİR, "tablet mi telefon mu" ikilisi değil. Sert bir eşik
    /// ("8 inçin altı telefondur") eşiğin iki yanındaki cihazları çok farklı
    /// gösterir ve — asıl sorun — <see cref="Screen.dpi"/> güvenilmez olduğu
    /// için cihazı YANLIŞ tarafa atabilir. Sürekli bir eğride yanlış okunan bir
    /// dpi küçük bir hata üretir, sınıf değiştirmez.
    /// </summary>
    void ApplyDeviceZoom()
    {
        if (!scaleZoomByScreenSize) return;
        if (!Application.isMobilePlatform && !forceDeviceZoom) return;

        float k = DeviceZoomFactor();
        minZoomSize     *= k;
        maxZoomSize     *= k;
        closestZoomSize *= k;
        upgradeZoomSize *= k;

        // Doğum ve silinme sınırları maxZoomSize'dan türer; önbellek düşmezse
        // düşmanlar eski (geniş) kadrajın kenarında, yani görünür alanın çok
        // dışında doğardı.
        ViewBounds.Invalidate();

        Debug.Log($"[CameraController] cihaz ölçeği k={k:0.00} " +
                  $"(köşegen {ScreenDiagonalInches():0.0}\" dpi {Screen.dpi:0}) " +
                  $"min={minZoomSize:0.00} max={maxZoomSize:0.00}");
    }

    /// <summary>Küçük ekranda kadraj bu kadar daralır (1 = PC ile aynı).</summary>
    const float PhoneZoom  = 0.70f;
    const float TabletZoom = 0.95f;

    /// <summary>Eğrinin uçları — bu köşegenlerin dışında ölçek sabitlenir.</summary>
    const float PhoneInches  = 5.5f;
    const float TabletInches = 10.5f;

    /// <summary>
    /// dpi okunamadığında varsayılan köşegen. TELEFON tarafına düşer: bilinmeyen
    /// bir Android cihazın telefon olma olasılığı çok daha yüksek ve hata
    /// yönü de daha ucuz — biraz fazla zoom rahatsız etmez, az zoom okunmaz.
    /// </summary>
    const float UnknownInches = 6.2f;

    /// <summary>
    /// Son hesaplanan cihaz ölçeği ve köşegen. Denge kaydına yazılır: sahadaki
    /// cihazlarda sınıflandırmanın doğru çalıştığı ancak böyle görülür.
    /// Tarayıcıdaki hata da tam olarak burada gizlenmişti — kimse bakmadığı
    /// için aylarca telefonlar tablet sayıldı.
    /// </summary>
    public static float CihazOlcegi  { get; private set; } = 1f;
    public static float CihazKosegen { get; private set; }

    /// <summary>
    /// Ekran sınıfı: 0 = telefon (≤ 5.5"), 1 = tablet ve üstü (≥ 10.5").
    /// Masaüstünde her zaman 1. Kadraj daraltmasıyla AYNI sınıflandırmayı
    /// kullanır — arayüz ölçeği (<see cref="HudLayout.UiScale"/>) buradan okur;
    /// ikisi ayrı eşik yazsaydı bir cihaz dünyada telefon, arayüzde tablet
    /// sayılabilirdi.
    /// </summary>
    public static float DeviceSizeT
    {
        get
        {
            if (!Application.isMobilePlatform) return 1f;
            float inches = ScreenDiagonalInches();
            if (inches <= 0f) inches = UnknownInches;
            return Mathf.InverseLerp(PhoneInches, TabletInches, inches);
        }
    }

    static float DeviceZoomFactor()
    {
        float inches = ScreenDiagonalInches();
        if (inches <= 0f) inches = UnknownInches;
        CihazKosegen = inches;
        CihazOlcegi  = Mathf.Lerp(PhoneZoom, TabletZoom,
                                  Mathf.InverseLerp(PhoneInches, TabletInches, inches));
        return CihazOlcegi;
    }

    /// <summary>
    /// Ekranın fiziksel köşegeni (inç). Okunamıyorsa 0.
    ///
    /// <see cref="Screen.dpi"/> Android'de üreticinin bildirdiği
    /// <c>DisplayMetrics.xdpi</c>'den gelir ve bazı cihazlarda 0, bazılarında
    /// tamamen uydurma bir sayıdır. Makul aralığın dışındaki değer KULLANILMAZ:
    /// yanlış bir dpi, dpi'siz kalmaktan daha kötüdür — sessizce yanlış bir
    /// kadraj üretir.
    /// </summary>
    static float ScreenDiagonalInches()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return TarayiciKosegen();
#else
        float dpi = Screen.dpi;
        if (dpi < 100f || dpi > 800f) return 0f;

        float w = Screen.width, h = Screen.height;
        return Mathf.Sqrt(w * w + h * h) / dpi;
#endif
    }

    /// <summary>Tarayıcı sınıflandırmasının uçları, CSS pikseli cinsinden.</summary>
    const float CssPhoneWidth  = 500f;
    const float CssTabletWidth = 1100f;

    /// <summary>
    /// Tarayıcıda ekran sınıfını CSS piksel genişliğinden kestirir ve yukarıdaki
    /// eğrinin beklediği "inç" karşılığını döndürür.
    ///
    /// NEDEN dpi KULLANILMIYOR: tarayıcıda <c>Screen.dpi</c> fiziksel yoğunluk
    /// DEĞİL, <c>96 × devicePixelRatio</c>. Ölçüldü: bir Pixel 8'de 192 çıkıyor,
    /// cihazın gerçek yoğunluğu ~430. Köşegen bu yüzden iki katı hesaplanıyor,
    /// telefon 9,3 inçlik bir tablet sanılıyor ve telefon için ayrılmış daraltma
    /// (0.70) hiç uygulanmıyordu — 0.89 uygulanıyordu. "Küçük ekranda her şey
    /// çok küçük" şikâyetinin ölçülmüş kaynağı buydu.
    ///
    /// CSS genişliği ise doğrudan "bu ekran ne kadar geniş görünüyor" sorusunun
    /// cevabı: telefon ~375-430, tablet ~768-1024, masaüstü 1200+. Fiziksel inç
    /// değil — ama sınıflandırmada aradığımız sinyal zaten fiziksel boy değil,
    /// ekrana kaç şeyin sığdığı.
    ///
    /// Masaüstü tarayıcı buraya HİÇ GİRMEZ: ApplyDeviceZoom yalnızca
    /// isMobilePlatform doğruyken çalışıyor ve tarayıcıda bu bayrak kullanıcı
    /// ajanından geliyor (ölçüldü, mobil tarayıcıda true).
    /// </summary>
    static float TarayiciKosegen()
    {
        float dpr      = Screen.dpi > 1f ? Screen.dpi / 96f : 1f;
        float cssWidth = Screen.width / Mathf.Max(dpr, 0.5f);

        return Mathf.Lerp(PhoneInches, TabletInches,
                          Mathf.InverseLerp(CssPhoneWidth, CssTabletWidth, cssWidth));
    }

    void Update()
    {
        if (_isUpgradeMode)
        {
            HandleUpgradeZoom();
            return;
        }

        // Açılış menüsünde kadraj oynamaz — menünün arkasındaki sahne bir fon.
        if (!StartMenuUI.IsOpen)
        {
            ReadControls();
            ReadAutoCamera();
        }

        // Elle kadraj ile otomatik kameranın katkısı TOPLANIR ve birlikte
        // sınırlanır: otomatik kamera açıkken de WASD / ped / joystick çalışır.
        Vector2 offset = new Vector2(
            Mathf.Clamp(_offset.x + _autoPan, -panRangeLeft, panRangeRight), _offset.y);
        float   size   = Mathf.Clamp(_wantedSize + _autoZoom * (maxZoomSize - minZoomSize),
                                     closestZoomSize, maxZoomSize);

        // Zoom önce: kadraj tabanı o anki size'dan türer.
        float k = 1f - Mathf.Exp(-followSharpness * Time.unscaledDeltaTime);
        _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, size, k);

        Vector2 basePos   = FramingBase();
        Vector3 targetPos = new Vector3(basePos.x + offset.x, basePos.y + offset.y, -10f);
        transform.position = Vector3.Lerp(transform.position, targetPos, k);

        // Kaydın okuyacağı hâl: 0 = dinlenme kadrajı, 1 = tam zoom-out.
        // Ham ortographic size değil ORAN yazılıyor; cihaz ölçeği min/max'ı
        // zaten kaydırıyor, yani 5.2 sayısı iki cihazda aynı şeyi anlatmaz.
        ZoomOrani = Mathf.InverseLerp(minZoomSize, maxZoomSize, _cam.orthographicSize);
    }

    /// <summary>
    /// Klavye ve ekran pedinin komutları. Süre DUVAR SAATİYLE ölçülür: hız
    /// kontrolü ×10'dayken kamera on kat hızlı kaymamalı, oyun durmuşken de
    /// kadraj oynatılabilmeli.
    /// </summary>
    // ── Otomatik kamera (imleç kenarda) ───────────────────────────────────────

    const string AutoCameraPref = "starfarer.autoCamera";
    static int s_autoCamera = -1;   // -1: henüz okunmadı

    /// <summary>
    /// OTOMATİK KAMERA: imleç (ya da nişan parmağı) ekranın kenarına yaklaştıkça
    /// kamera o yöne kayar ve uzaklaşır — eski davranış. Varsayılan KAPALI;
    /// upgrade ekranından açılır. Kontrol tercihi olduğu için PlayerPrefs'te
    /// (dil ve zorluk gibi).
    ///
    /// Kaldırılmıştı çünkü kadrajı nişanın yan etkisine çeviriyordu. Bazı
    /// oyuncular için o yan etki tam istedikleri şey — kenardaki düşmana nişan
    /// almak onu kadraja da getiriyor. Seçim artık oyuncunun.
    /// </summary>
    public static bool AutoCamera
    {
        get
        {
            if (s_autoCamera < 0) s_autoCamera = PlayerPrefs.GetInt(AutoCameraPref, 0);
            return s_autoCamera == 1;
        }
        set
        {
            s_autoCamera = value ? 1 : 0;
            PlayerPrefs.SetInt(AutoCameraPref, s_autoCamera);
            PlayerPrefs.Save();
        }
    }

    // Otomatik kameranın katkısı: yatay kayma (birim) ve zoom-out oranı (0..1).
    // Elle kadrajın ÜSTÜNE eklenir.
    float _autoPan, _autoZoom;
    float _autoPanTarget, _autoZoomTarget;

    /// <summary>
    /// Eski formülün aynısı: imleç ekran merkezinden %80 uzaklaşınca kayma,
    /// %90'dan sonra zoom-out başlar, t² eğrisiyle. İşaretçi yoksa (parmak
    /// kalktı) son hedef korunur — eski davranış da kamerayı yerinde bırakıyordu.
    /// </summary>
    void ReadAutoCamera()
    {
        if (!AutoCamera)
        {
            _autoPanTarget = _autoZoomTarget = 0f;
        }
        else if (!PointerInput.Locked && PointerInput.TryPosition(out Vector2 inputPos))
        {
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 delta  = (inputPos - center) / center;
            float   t      = Mathf.Clamp01(delta.magnitude);
            Vector2 dir    = delta.sqrMagnitude > 0f ? delta.normalized : Vector2.zero;

            float moveT = Mathf.Clamp01((t - 0.8f) / 0.2f);
            _autoPanTarget  = dir.x * moveT * moveT * (dir.x < 0f ? panRangeLeft : panRangeRight);
            _autoZoomTarget = Mathf.Clamp01((t - 0.9f) / 0.1f);
        }

        float k = 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime);
        _autoPan  = Mathf.Lerp(_autoPan,  _autoPanTarget,  k);
        _autoZoom = Mathf.Lerp(_autoZoom, _autoZoomTarget, k);
    }

    void ReadControls()
    {
        Vector2 pan  = CameraPadHUD.Pan  + CameraStickHUD.Pan;
        float   zoom = CameraPadHUD.Zoom + CameraStickHUD.Zoom;
        bool    reset = CameraPadHUD.ConsumeReset() | CameraStickHUD.ConsumeReset();

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed) pan.y += 1f;
            if (kb.sKey.isPressed) pan.y -= 1f;
            if (kb.dKey.isPressed) pan.x += 1f;
            if (kb.aKey.isPressed) pan.x -= 1f;
            if (kb.qKey.isPressed) zoom -= 1f;   // yaklaş
            if (kb.eKey.isPressed) zoom += 1f;   // uzaklaş
            if (kb.cKey.wasPressedThisFrame) reset = true;
        }

        if (reset)
        {
            _offset     = Vector2.zero;
            _wantedSize = minZoomSize;
            return;
        }

        float dt = Time.unscaledDeltaTime;

        if (pan.sqrMagnitude > 0f)
        {
            // Çapraz basış daha hızlı gitmesin
            if (pan.sqrMagnitude > 1f) pan.Normalize();
            _offset += pan * (panSpeed * 2f * _wantedSize * dt);
        }

        if (zoom != 0f)
            _wantedSize *= Mathf.Exp(Mathf.Clamp(zoom, -1f, 1f) * zoomSpeed * dt);

        _wantedSize = Mathf.Clamp(_wantedSize, closestZoomSize, maxZoomSize);
        _offset.x   = Mathf.Clamp(_offset.x, -panRangeLeft, panRangeRight);
        _offset.y   = Mathf.Clamp(_offset.y, -panRangeY, panRangeY);
    }

    /// <summary>
    /// Geminin istenen ekran oranında görünmesi için kameranın olması gereken yer.
    /// Kayma, o anki ortographic size ve en-boy oranından hesaplanır.
    /// </summary>
    Vector2 FramingBase()
    {
        if (_ship == null) _ship = FindFirstObjectByType<PlayerShip>();
        Vector2 shipPos = _ship != null ? (Vector2)_ship.transform.position : Vector2.zero;

        float halfH = _cam.orthographicSize;
        float halfW = halfH * _cam.aspect;

        // Ekran x'i sola kayarsa kamera sağa gider; ekran y'si aşağı inerse kamera yukarı
        return new Vector2(
            shipPos.x + (0.5f - shipScreenX) * 2f * halfW,
            shipPos.y + (shipScreenY - 0.5f) * 2f * halfH);
    }

    public void ZoomToShip(Vector3 shipPosition, System.Action onComplete)
    {
        _savedPosition  = transform.position;
        _savedSize      = _cam.orthographicSize;

        // Kamerayı gemiye ORTALAMAK gemiyi ekranın ortasına koyar — ama ekranın
        // ortası boş değil. Oyun içi kadrajla aynı formül kullanılır, yalnızca
        // oranlar upgrade panellerine göredir.
        float halfH = upgradeZoomSize;
        float halfW = halfH * _cam.aspect;

        _targetPosition = new Vector3(
            shipPosition.x + (0.5f - upgradeShipScreenX) * 2f * halfW,
            shipPosition.y + (upgradeShipScreenY - 0.5f) * 2f * halfH,
            -10f);
        _targetSize     = upgradeZoomSize;
        _onZoomComplete = onComplete;

        _isRestoring   = false;
        _isUpgradeMode = true;
    }

    public void RestoreFromUpgrade()
    {
        _targetPosition = _savedPosition;
        _targetSize     = _savedSize;
        _isRestoring    = true;
    }

    private void HandleUpgradeZoom()
    {
        float step = ZoomSpeed * Time.unscaledDeltaTime;

        transform.position    = Vector3.Lerp(transform.position, _targetPosition, step);
        _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, _targetSize, step);

        bool arrived = Vector3.Distance(transform.position, _targetPosition) < 0.01f
                    && Mathf.Abs(_cam.orthographicSize - _targetSize) < 0.01f;

        if (!arrived) return;

        transform.position    = _targetPosition;
        _cam.orthographicSize = _targetSize;

        if (_isRestoring)
        {
            _isUpgradeMode = false;
            _isRestoring   = false;
        }
        else
        {
            _onZoomComplete?.Invoke();
            _onZoomComplete = null;
        }
    }
}
