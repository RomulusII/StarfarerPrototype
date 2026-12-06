using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Geminin HP, kalkan ve enerji barları — oyunda VE upgrade ekranında aynı nesne.
///
/// Oyun sırasında solda üç ince ÇİZGİ: kamera ileriye bakarken geminin kendisi
/// kadrajın dışında kalabiliyor ve durumu başka hiçbir yerden okunmuyordu.
/// Upgrade ekranı açılınca çizgiler aynı yerde tam yükseklikteki barlara büyür
/// ve yazılar görünür. İki ayrı bar seti yazılsaydı biri diğerinden kayardı;
/// konumun sahibi <see cref="HudLayout"/>, GENEL şeridi yalnızca boşluk bırakır.
///
/// Kendi canvas'ı var çünkü upgrade canvas'ı kapanınca içindeki her şey de
/// kayboluyor. <see cref="UpgradeUI"/> bunu kurar ve açılıp kapanmayı bildirir.
/// </summary>
public class ShipStatusHUD : MonoBehaviour
{
    /// <summary>Çizgi ↔ bar geçişi, gerçek saniye — oyun hızından ve duraklatmadan bağımsız.</summary>
    const float GrowTime = 0.15f;

    // Oyunda düşman bilgi kutusunun (12) ALTINDA: o kutu sol üstte açılınca
    // çizgileri örtmeli. Upgrade ekranında GENEL panelinin (20) ÜSTÜNDE.
    const int SortCollapsed = 11;
    const int SortExpanded  = 21;

    class Bar
    {
        public RectTransform root;
        public RectTransform fill;
        public Text          text;
    }

    Canvas      _canvas;
    ShipLoadout _loadout;
    PlayerShip  _ship;

    Bar _hp, _shield, _energy;

    bool  _expanded;
    float _t = -1f;   // 0 = çizgi, 1 = tam bar; -1 = henüz yerleşmedi

    // Her karede taranıyor (oyunda da): dizi döndüren GetComponentsInChildren
    // kare başına çöp demekti.
    readonly List<ShieldGeneratorComponent> _shields = new List<ShieldGeneratorComponent>();
    readonly List<RepairUnitComponent>      _repairs = new List<RepairUnitComponent>();

    void Awake()
    {
        _canvas              = gameObject.AddComponent<Canvas>();
        _canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = SortCollapsed;

        HudLayout.SetupScaler(gameObject.AddComponent<CanvasScaler>());
        // GraphicRaycaster yok: barlar dokunuş almaz, altındaki oyunu engellemez.

        _hp     = MakeBar("HP",     new Color(0.12f, 0.22f, 0.12f, 0.88f), new Color(0.25f, 0.72f, 0.30f, 1f));
        _shield = MakeBar("Shield", new Color(0.10f, 0.14f, 0.26f, 0.88f), new Color(0.25f, 0.55f, 0.90f, 1f));
        _energy = MakeBar("Energy", new Color(0.22f, 0.14f, 0.04f, 0.88f), new Color(0.95f, 0.65f, 0.10f, 1f));

        SafeArea.Apply(gameObject);   // upgrade canvas'ıyla aynı kök → aynı yer
        Place(0f);
    }

    public void SetLoadout(ShipLoadout loadout)
    {
        _loadout = loadout;
        _ship    = loadout != null ? loadout.GetComponent<PlayerShip>() : null;
    }

    /// <summary>Upgrade ekranı açıldı (true) / kapandı (false).</summary>
    public void SetExpanded(bool expanded)
    {
        _expanded            = expanded;
        _canvas.sortingOrder = expanded ? SortExpanded : SortCollapsed;
    }

    // ── Kurulum ───────────────────────────────────────────────────────────────

    /// <summary><paramref name="id"/> yalnızca nesne adı — başlık her karede çevrilmiş metinden gelir.</summary>
    Bar MakeBar(string id, Color bgColor, Color fillColor)
    {
        var b = new Bar();

        var go = new GameObject(id + "Bar", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var bg = go.AddComponent<Image>();
        bg.color         = bgColor;
        bg.raycastTarget = false;

        // Yatay: GENEL şeridinin iç kenarları. Dikey: yeri Place'te konur.
        b.root           = (RectTransform)go.transform;
        b.root.anchorMin = new Vector2(0f, 1f);
        b.root.anchorMax = new Vector2(HudLayout.GeneralPanelRight, 1f);
        b.root.pivot     = new Vector2(0.5f, 0.5f);

        var fillGo = new GameObject("Fill", typeof(RectTransform));
        fillGo.transform.SetParent(go.transform, false);
        var fillImg = fillGo.AddComponent<Image>();
        fillImg.color         = fillColor;
        fillImg.raycastTarget = false;
        b.fill                  = (RectTransform)fillGo.transform;
        b.fill.anchorMin        = Vector2.zero;
        b.fill.anchorMax        = new Vector2(0f, 1f);
        b.fill.pivot            = new Vector2(0f, 0.5f);
        b.fill.anchoredPosition = Vector2.zero;
        b.fill.sizeDelta        = Vector2.zero;

        var txtGo = new GameObject("Txt", typeof(RectTransform));
        txtGo.transform.SetParent(go.transform, false);
        var txt = txtGo.AddComponent<Text>();
        txt.font          = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize      = 18;
        txt.fontStyle     = FontStyle.Bold;
        txt.color         = new Color(1f, 1f, 1f, 0.95f);
        txt.alignment     = TextAnchor.MiddleLeft;
        txt.raycastTarget = false;
        txt.enabled       = false;
        var tr              = (RectTransform)txtGo.transform;
        tr.anchorMin        = Vector2.zero;
        tr.anchorMax        = Vector2.one;
        tr.anchoredPosition = new Vector2(6f, 0f);
        tr.sizeDelta        = new Vector2(-6f, 0f);
        b.text = txt;

        return b;
    }

    /// <summary>
    /// Üç barı <paramref name="t"/> oranında yerleştirir: 0 çizgi, 1 tam bar.
    /// Çizgi barın DİKEY ORTASINDA durur — bar iki yöne eşit büyür.
    /// </summary>
    void Place(float t)
    {
        _t = t;
        float e = t * t * (3f - 2f * t);   // smoothstep: başta ve sonda yumuşak
        float h = Mathf.Lerp(HudLayout.StatLineHeight, HudLayout.StatBarHeight, e);

        PlaceBar(_hp,     0, h);
        PlaceBar(_shield, 1, h);
        PlaceBar(_energy, 2, h);

        bool showText = t >= 1f;
        _hp.text.enabled = _shield.text.enabled = _energy.text.enabled = showText;
    }

    static void PlaceBar(Bar b, int index, float height)
    {
        float centre = HudLayout.StatBarTop(index) + HudLayout.StatBarHeight * 0.5f;
        b.root.sizeDelta        = new Vector2(-2f * HudLayout.GeneralPanelPadX, height);
        b.root.anchoredPosition = new Vector2(0f, -centre);
    }

    // ── Güncelleme ────────────────────────────────────────────────────────────

    void Update()
    {
        float target = _expanded ? 1f : 0f;
        if (_t != target)
            Place(Mathf.MoveTowards(_t, target, Time.unscaledDeltaTime / GrowTime));

        // Doluluk her karede CANLI değerden okunur (oyun 10x'te de doğru).
        // Yazı yalnızca bar açıkken kurulur — oyunda kare başına string yok.
        bool texts = _t >= 1f;

        // HP — onarım birimlerinin toplam tamir hızıyla
        float hull    = _ship != null ? _ship.currentHullHP : 0f;
        float maxHull = _ship != null ? _ship.maxHullHP     : 1f;
        SetFill(_hp, hull, maxHull);
        if (texts)
        {
            float repair = 0f;
            if (_loadout != null)
            {
                _loadout.GetComponentsInChildren(_repairs);
                foreach (var ru in _repairs)
                    if (ru.IsOperational) repair += ru.repairRate * ru.GetMultiplier("repairRate");
            }
            SetText(_hp, hull, maxHull, Loc.T("upgrade.box.hp"), Rate(repair));
        }

        // Kalkan — bütün çalışan jeneratörlerin toplamı
        float sh = 0f, shMax = 0f, recharge = 0f;
        if (_loadout != null)
        {
            _loadout.GetComponentsInChildren(_shields);
            foreach (var sg in _shields)
            {
                if (!sg.IsOperational) continue;
                sh       += sg.currentShield;
                shMax    += sg.maxShield    * sg.GetMultiplier("maxShield");
                if (texts) recharge += sg.rechargeRate * sg.GetMultiplier("rechargeRate");
            }
        }
        SetFill(_shield, sh, Mathf.Max(1f, shMax));
        if (texts)
            SetText(_shield, sh, Mathf.Max(1f, shMax), Loc.T("upgrade.box.shield"),
                    shMax > 0f ? Rate(recharge) : Loc.T("upgrade.box.none"));

        // Enerji
        float eCur = 0f, eMax = 1f, eProd = 0f;
        var bus = EnergyBus.Instance;
        if (bus != null)
        {
            eCur  = bus.currentEnergy;
            eMax  = bus.maxEnergy;
            eProd = bus.TotalProduction;
        }
        SetFill(_energy, eCur, eMax);
        if (texts)
            SetText(_energy, eCur, eMax, Loc.T("upgrade.box.energy"), Rate(eProd));
    }

    static string Rate(float perSecond) =>
        perSecond > 0f ? "+" + perSecond.ToString("0.#", Loc.Culture) + "/s" : "";

    static void SetFill(Bar b, float cur, float max)
    {
        float ratio = max > 0f ? Mathf.Clamp01(cur / max) : 0f;
        if (!Mathf.Approximately(b.fill.anchorMax.x, ratio))
            b.fill.anchorMax = new Vector2(ratio, 1f);
    }

    static void SetText(Bar b, float cur, float max, string name, string rate)
    {
        string rateStr = string.IsNullOrEmpty(rate) ? "" : $"  ({rate})";
        b.text.text = $"{name}  {cur.ToString("0", Loc.Culture)}/{max.ToString("0", Loc.Culture)}{rateStr}";
    }
}
