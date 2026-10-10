using UnityEngine;

/// <summary>
/// Bir HUD canvas'ının içeriğini ekranın GÜVENLİ alanına çeker.
///
/// Telefonlarda ekranın köşeleri yuvarlak, bazılarında kenarda kamera deliği
/// ya da çentik var: oraya düşen yazı ve düğme görünmüyor ya da dokunulamıyor.
/// İki kaynak birleştirilir, büyük olan geçerli:
///   - <see cref="Screen.safeArea"/> — çentik / kamera deliği (Android, iOS)
///   - mobilde sabit bir asgari pay — yuvarlak köşeler. safeArea onları
///     çoğu cihazda BİLDİRMEZ, tarayıcıda hiçbir şeyi bildirmez.
///
/// Canvas'ı kuran kod hiçbir şey bilmek zorunda değil: <see cref="Apply"/>
/// canvas'ın çocuklarını bir "SafeArea" kökünün altına taşır ve sonradan
/// eklenen çocukları da her karede oraya alır. Çapalar ve konumlar köke göre
/// aynen geçerli kalır — yani her öğe kendiliğinden içeri çekilir.
///
/// TAM EKRANI KAPLAYAN çocuklar (çapası 0..1) taşınmaz: arka plan ve karartma
/// panelleri ekranın tamamını örtmeli, kenarda şerit bırakmamalı.
///
/// Masaüstünde pay sıfırdır (safeArea ekranın tamamı), kök canvas'ı doldurur.
/// </summary>
[DisallowMultipleComponent]
public class SafeArea : MonoBehaviour
{
    /// <summary>
    /// Mobilde ekran genişliğinin / yüksekliğinin bu kadarı her kenardan boş
    /// kalır. Yuvarlak köşe yarıçapı tipik telefonda ~120 fiziksel piksel;
    /// 2400×1080 ekranda %3.5 × %2.5 = 84 × 27 piksellik bir kutu o yayın
    /// içinde kalır.
    /// </summary>
    const float MobileInsetX = 0.035f;
    const float MobileInsetY = 0.025f;

    RectTransform _root;
    Rect          _lastSafe;
    Vector2Int    _lastScreen;

    /// <summary>Canvas'ın içeriğini güvenli alana alır. Tekrar çağrılırsa bir şey yapmaz.</summary>
    public static void Apply(GameObject canvasGo)
    {
        if (canvasGo.GetComponent<SafeArea>() != null) return;
        canvasGo.AddComponent<SafeArea>().Init();
    }

    void Init()
    {
        var go = new GameObject("SafeArea", typeof(RectTransform));
        _root = (RectTransform)go.transform;
        _root.SetParent(transform, false);

        // Kök, taşınacak ilk çocuğun yerine oturur: tam ekran arka planlar
        // önünde değil arkasında kalsın.
        for (int i = 0; i < transform.childCount; i++)
        {
            var c = transform.GetChild(i);
            if (c != _root && !IsFullScreen(c)) { _root.SetSiblingIndex(i); break; }
        }

        Adopt();
        Fit();
    }

    void LateUpdate()
    {
        Adopt();
        if (Screen.width != _lastScreen.x || Screen.height != _lastScreen.y ||
            Screen.safeArea != _lastSafe)
            Fit();
    }

    /// <summary>Kökün dışındaki (tam ekran olmayan) çocukları köke taşır.</summary>
    void Adopt()
    {
        if (transform.childCount <= 1) return;

        // Önce topla, sonra taşı: taşırken liste kayar. Sondan eklenir, yani
        // sonradan kurulan öğe öncekilerin üstünde çizilmeye devam eder.
        s_buffer.Clear();
        for (int i = 0; i < transform.childCount; i++)
        {
            var c = transform.GetChild(i);
            if (c != _root && !IsFullScreen(c)) s_buffer.Add(c);
        }
        foreach (var c in s_buffer) c.SetParent(_root, false);
        s_buffer.Clear();
    }

    static readonly System.Collections.Generic.List<Transform> s_buffer =
        new System.Collections.Generic.List<Transform>();

    static bool IsFullScreen(Transform t)
    {
        var r = t as RectTransform;
        return r != null && r.anchorMin == Vector2.zero && r.anchorMax == Vector2.one &&
               r.offsetMin == Vector2.zero && r.offsetMax == Vector2.zero;
    }

    void Fit()
    {
        _lastScreen = new Vector2Int(Screen.width, Screen.height);
        _lastSafe   = Screen.safeArea;

        float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
        var   s = _lastSafe;

        float left   = s.xMin;
        float right  = w - s.xMax;
        float bottom = s.yMin;
        float top    = h - s.yMax;

        if (Application.isMobilePlatform)
        {
            left   = Mathf.Max(left,   w * MobileInsetX);
            right  = Mathf.Max(right,  w * MobileInsetX);
            bottom = Mathf.Max(bottom, h * MobileInsetY);
            top    = Mathf.Max(top,    h * MobileInsetY);
        }

        // Oran olarak çapalanır: canvas ölçeğinden bağımsız
        _root.anchorMin = new Vector2(left / w, bottom / h);
        _root.anchorMax = new Vector2(1f - right / w, 1f - top / h);
        _root.offsetMin = _root.offsetMax = Vector2.zero;
    }
}
