using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Events;
using UnityEngine.EventSystems;

public class UpgradeUI : MonoBehaviour
{
    public static UpgradeUI Instance { get; private set; }
    public static bool IsPaused = false;

    private Canvas      _canvas;
    private ShipLoadout _loadout;

    // Türetmek yerine sabitten okunur. Türetilmiş hâli kayıttan devam edildiğinde
    // -1 dönüyordu (bkz. ShipLoadout.WeaponSlotIndex).
    const int WeaponSlot = ShipLoadout.WeaponSlotIndex;

    // Paneller
    private GameObject _generalPanel;
    private GameObject _slotInfoPanel;
    private GameObject _hoverDetailPanel;
    private GameObject _listPanel;

    private Text       _popupTitle;
    private GameObject _popupContent;

    // Genel panel — canlı stat kutuları
    private RectTransform _hpFill, _shieldFill, _energyFill;
    private Text          _hpStatText, _shieldStatText, _energyStatText;

    // SlotInfo sol sütun — kurulu bileşen temel bilgisi
    private Text _leftNameText;
    private Text _leftTypeText;
    private Text _leftEnergyText;   // eski tier satırı — artık enerji yükü
    private Text _leftCostText;
    private Text _leftUpgradeCostText;

    // SlotInfo sağ sütun — bileşen aktüel istatistikleri
    private Text _slotStatsText;

    // HoverDetail — opsiyon detayı (bileşen hover veya stat açıklaması)
    private Text _rightNameText;
    private Text _rightTypeText;
    private Text _rightEnergyText;  // eski tier satırı — artık enerji yükü
    private Text _rightCostText;
    private Text _optionDescText;

    // Seçili stat takibi
    private string _selectedStatKey  = null;
    private int    _selectedStatSlot = -1;

    // Tıklanarak seçilen katalog satırı. Hover çıkışı bilgiyi silmez, buna
    // döner: dokunmatikte parmak kalkınca "çıkış" geliyor ve tıklamanın
    // gösterdiği bilgi aynı anda siliniyordu — yani telefonda hiç görünmüyordu.
    private ComponentDefinition _selectedCatalogDef;
    private int    _currentSlotIndex = -1;


    // =========================================================================
    // Lifecycle
    // =========================================================================

    void Awake()
    {
        Instance = this;
        BuildCanvas();
        _canvas.enabled = false;
    }

    /// <summary>GameManager tarafından game over anında çağrılır.</summary>
    public void ForceClose()
    {
        if (_canvas == null) return;
        _canvas.enabled = false;
        IsPaused        = false;
        WebChrome.Refresh();
        FindFirstObjectByType<CameraController>()?.RestoreFromUpgrade();
    }

    void Update()
    {
        if (GameManager.IsGameOver) return;   // game over → hiçbir şey yapma
        if (StartMenuUI.IsOpen)      return;   // açılış menüsü → oyun girdileri kilitli

        // Tab (masaüstü) ve GERİ TUŞU (Android) aynı yere bağlanır. Geri tuşu
        // hiç ele alınmamıştı: Android'de varsayılan davranışı uygulamayı
        // KAPATMAKTIR, yani oyuncu oyunun ortasında yanlışlıkla çıkabiliyordu.
        // Girdi Sistemi geri tuşunu escape olarak sunar.
        var kb = Keyboard.current;
        if (kb != null && (kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
        {
            Sfx.Ui(SfxId.UiMenu);
            Toggle();
        }

        if (_canvas != null && _canvas.enabled)
        {
            UpdateStatBoxes();
            RefreshCameraToggle();

            // Sayaçlar oyun duraklıyken değişmez, ama satış/uzmanlaşma gibi
            // panel içi işlemler onları sıfırlayabilir. Yarım saniyede bir yeter.
            _statsRefreshTimer -= Time.unscaledDeltaTime;
            if (_statsRefreshTimer <= 0f)
            {
                _statsRefreshTimer = 0.5f;
                UpdateCombatStats();
            }
        }
    }

    /// <summary>
    /// Upgrade ekranını açar/kapatır. Tab tuşu ve ekran düğmesi AYNI yoldan
    /// geçer — Android'de klavye yok, yani Tab tek giriş kaldığı sürece upgrade
    /// ekranı telefonda hiç açılamıyordu. İki ayrı kod yolu yazmak yerine tuş
    /// da düğme de burayı çağırır.
    /// </summary>
    public void Toggle()
    {
        if (_canvas == null) return;

        bool opening = !_canvas.enabled;

        if (opening)
        {
            var cam = FindFirstObjectByType<CameraController>();
            if (cam != null)
            {
                Vector3 shipPos = _loadout != null ? _loadout.transform.position : Vector3.zero;
                cam.ZoomToShip(shipPos, null);
            }
            _canvas.enabled = true;
            IsPaused        = true;
            SpeedController.Instance?.Pause();
        }
        else
        {
            _canvas.enabled = false;
            IsPaused        = false;
            FindFirstObjectByType<CameraController>()?.RestoreFromUpgrade();
            SpeedController.Instance?.Resume();
        }

        // Tarayıcı sayfasının düğmeleri (APK, tam ekran) upgrade ekranıyla
        // birlikte açılıp kapanır — oyun sırasında dövüş alanını örtüyorlardı.
        WebChrome.Refresh();
    }

    // =========================================================================
    // Public API
    // =========================================================================

    public void SetLoadout(ShipLoadout loadout) => _loadout = loadout;

    /// <summary>
    /// Oyuncu bir slota dokundu (<see cref="SlotVisual"/>). Ses yalnızca bu yolda:
    /// <see cref="OnSlotClicked"/> panel her yenilendiğinde de çağrılıyor ve
    /// her kurulum/yükseltmenin ardından ikinci bir ses çalardı.
    /// </summary>
    public void SlotPressed(int slotIndex)
    {
        bool empty = slotIndex != WeaponSlot &&
                     (_loadout == null || _loadout.IsSlotEmpty(slotIndex));
        Sfx.Ui(empty ? SfxId.UiSlotEmpty : SfxId.UiComponent);
        OnSlotClicked(slotIndex);
    }

    public void OnSlotClicked(int slotIndex)
    {
        Debug.Log($"[UpgradeUI] OnSlotClicked: slot={slotIndex}");

        // Farklı slot seçilince stat seçimini sıfırla
        if (slotIndex != _currentSlotIndex)
        {
            _selectedStatKey  = null;
            _selectedStatSlot = -1;
            _selectedCatalogDef = null;
            ClearBox(_rightNameText, _rightTypeText, _rightEnergyText, _rightCostText);
            if (_optionDescText != null) _optionDescText.text = "";
        }
        _currentSlotIndex = slotIndex;

        // Ana silah slotu asla boş sayılmaz: silah bir ShipComponentBase değil,
        // ayrı bir listede yaşıyor. IsSlotEmpty ona "boş" diyebilir.
        bool empty = slotIndex != WeaponSlot &&
                     (_loadout == null || _loadout.IsSlotEmpty(slotIndex));
        ComponentDefinition installed = empty ? null : _loadout.GetSlotDef(slotIndex);

        if (slotIndex == WeaponSlot)
        {
            var activeDef = _loadout?.GetWeaponDef(_loadout.GetActiveWeaponType());
            _popupTitle.text = activeDef != null
                ? Loc.T("upgrade.slotTitle.filled", WeaponSlot, ComponentCatalog.DisplayName(activeDef))
                : Loc.T("upgrade.slotTitle.mainWeapon", WeaponSlot);
            FillBox(_leftNameText, _leftTypeText, _leftEnergyText, _leftCostText,
                    activeDef ?? installed);
        }
        else
        {
            _popupTitle.text = empty
                ? Loc.T("upgrade.slotTitle.empty", slotIndex)
                : Loc.T("upgrade.slotTitle.filled", slotIndex, ComponentCatalog.DisplayName(installed));
            if (installed != null)
                FillBox(_leftNameText, _leftTypeText, _leftEnergyText, _leftCostText, installed);
            else
                ClearBox(_leftNameText, _leftTypeText, _leftEnergyText, _leftCostText);
        }

        foreach (Transform child in _popupContent.transform)
            Destroy(child.gameObject);

        if (empty)
            BuildEmptyContent(slotIndex);
        else
            BuildFilledContent(slotIndex, installed);

        // Sağ sütun istatistiklerini güncelle
        UpdateSlotInfoStats();
        UpdateCombatStats();
        UpdateCostDisplay(slotIndex);

        // Eğer aynı slotta stat seçiliyse açıklamayı yeniden göster
        if (!string.IsNullOrEmpty(_selectedStatKey) && _selectedStatSlot == slotIndex)
            ShowStatDescriptionInternal(_selectedStatKey);
    }

    /// <summary>Katalog hover — sağ paneli bileşen bilgisiyle doldurur.</summary>
    public void ShowDetail(ComponentDefinition def)
    {
        if (def == null) return;
        if (_optionDescText != null) _optionDescText.text = ComponentDescription(def);
        FillBox(_rightNameText, _rightTypeText, _rightEnergyText, _rightCostText, def);

        bool canAfford = ResourceInventory.Instance != null &&
                         ResourceInventory.Instance.Get(def.costResource) >= def.cost;
        _rightCostText.text  = $"{def.cost} {ResourceLabel(def.costResource)}";
        _rightCostText.color = canAfford
            ? new Color(0.3f, 0.9f, 0.45f, 1f)
            : new Color(1f, 0.25f, 0.25f, 1f);
    }

    /// <summary>Katalog hover çıkışı — stat seçiliyse temizleme.</summary>
    public void HideDetail()
    {
        if (!string.IsNullOrEmpty(_selectedStatKey)) return;
        if (_selectedCatalogDef != null) { ShowDetail(_selectedCatalogDef); return; }
        ClearBox(_rightNameText, _rightTypeText, _rightEnergyText, _rightCostText);
        if (_optionDescText != null) _optionDescText.text = "";
    }

    /// <summary>Katalog satırına tıklama — bilgi hover bitince de ekranda kalır.</summary>
    public void SelectCatalog(ComponentDefinition def)
    {
        if (def == null) return;
        _selectedStatKey    = null;
        _selectedStatSlot   = -1;
        _selectedCatalogDef = def;
        ShowDetail(def);
    }

    /// <summary>
    /// Komponentin ne işe yaradığı. Metin tablosunda <c>&lt;ad anahtarı&gt;.desc</c>;
    /// turret uzmanlaşmaları taban tipin açıklamasını kullanır (uzmanlaşma
    /// kurulu turretin kendi panelinde seçiliyor, katalogda yalnızca taban var).
    /// </summary>
    static string ComponentDescription(ComponentDefinition def)
    {
        string key = def.componentName + ".desc";
        return Loc.Has(key) ? Loc.T(key) : "";
    }

    /// <summary>Stat etiketine tıklandığında çağrılır (toggle davranışı).</summary>
    public void ShowStatDescription(string statKey, int slotIndex)
    {
        if (_selectedStatKey == statKey && _selectedStatSlot == slotIndex)
        {
            DeselectStat();
            return;
        }
        _selectedStatKey  = statKey;
        _selectedStatSlot = slotIndex;
        _selectedCatalogDef = null;
        ShowStatDescriptionInternal(statKey);
        UpdateSlotInfoStats();
        UpdateCostDisplay(_currentSlotIndex);
    }

    public void DeselectStat()
    {
        _selectedStatKey  = null;
        _selectedStatSlot = -1;
        _selectedCatalogDef = null;
        ClearBox(_rightNameText, _rightTypeText, _rightEnergyText, _rightCostText);
        if (_optionDescText != null) _optionDescText.text = "";
        UpdateSlotInfoStats();
        UpdateCostDisplay(_currentSlotIndex);
    }

    void ShowStatDescriptionInternal(string statKey)
    {
        _rightNameText.text = "";
        _rightTypeText.text = "";
        _rightEnergyText.text = "";
        _rightCostText.text = "";
        if (_optionDescText != null)
            _optionDescText.text = GetStatDescription(statKey);
    }

    // =========================================================================
    // Popup Content
    // =========================================================================

    void RefreshResourceDisplay() { /* Kaynak göstergesi kaldırıldı — EnergyBar HUD'da gösterilir */ }

    void InstallAndRefresh(ComponentDefinition def, int slotIndex)
    {
        if (_loadout == null) return;
        bool installed = _loadout.InstallComponent(def, slotIndex);
        Voice(installed, SfxId.UiInstall);
        if (installed)
        {
            // Kurulan şeyin katalog bilgisi artık geçersiz: slot dolu, panel
            // kurulu komponentin statlarını gösterecek.
            if (_selectedCatalogDef != null)
            {
                _selectedCatalogDef = null;
                ClearBox(_rightNameText, _rightTypeText, _rightEnergyText, _rightCostText);
                if (_optionDescText != null) _optionDescText.text = "";
            }
            OnSlotClicked(slotIndex);
        }
    }

    void BuildEmptyContent(int slotIndex)
    {
        foreach (var def in GetCatalogDefs(slotIndex))
        {
            var row = new GameObject("CatalogRow", typeof(RectTransform));
            row.transform.SetParent(_popupContent.transform, false);

            var rowH = row.AddComponent<HorizontalLayoutGroup>();
            rowH.spacing                = 8f;
            rowH.childForceExpandWidth  = false;
            rowH.childForceExpandHeight = true;
            rowH.childAlignment         = TextAnchor.MiddleLeft;

            var rowLE = row.AddComponent<LayoutElement>();
            rowLE.preferredHeight = 74f;
            rowLE.flexibleWidth   = 1f;

            var nameArea = new GameObject("NameArea", typeof(RectTransform));
            nameArea.transform.SetParent(row.transform, false);
            nameArea.AddComponent<Image>().color = Color.clear;

            var hover = nameArea.AddComponent<ComponentRowHover>();
            hover.def = def;

            var nameAreaLE = nameArea.AddComponent<LayoutElement>();
            nameAreaLE.flexibleWidth   = 1f;
            nameAreaLE.preferredHeight = 74f;

            var nameTxtGo = new GameObject("NameText", typeof(RectTransform));
            nameTxtGo.transform.SetParent(nameArea.transform, false);
            var nameTxt = nameTxtGo.AddComponent<Text>();
            nameTxt.text      = ComponentCatalog.DisplayName(def);
            nameTxt.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            nameTxt.fontSize  = 32;
            nameTxt.color     = Color.white;
            nameTxt.alignment = TextAnchor.MiddleLeft;
            var nRect = (RectTransform)nameTxtGo.transform;
            nRect.anchorMin = Vector2.zero;
            nRect.anchorMax = Vector2.one;
            nRect.sizeDelta = Vector2.zero;

            bool canAfford = ResourceInventory.Instance != null &&
                             ResourceInventory.Instance.Get(def.costResource) >= def.cost;

            var capturedDef  = def;
            var capturedSlot = slotIndex;
            var kurBtn = AddButton(row.transform, Loc.T("upgrade.install"), () => InstallAndRefresh(capturedDef, capturedSlot), 100f);

            if (!canAfford)
            {
                kurBtn.interactable = false;
                kurBtn.GetComponent<Image>().color = new Color(0.25f, 0.25f, 0.28f, 1f);
            }
        }
    }

    void BuildFilledContent(int slotIndex, ComponentDefinition def)
    {
        if (slotIndex == WeaponSlot)
        {
            BuildWeaponSwitchRows();
            BuildMainGunAimSection();
            BuildWeaponStatSection();
            return;
        }

        var installed = _loadout?.GetSlotComponent(slotIndex);

        var btnRow = CreateRow(_popupContent.transform);

        // Tier zinciri kaldırıldı — "Upgrade" butonu yok. Bir komponenti
        // güçlendirmenin tek yolu stat seviyeleridir.

        // Satışta ne geri döneceği görünür olmalı: stat yatırımı da iadeye dahil
        int refund = ShipLoadout.SellRefund(def, installed);
        AddButton(btnRow.transform, Loc.T("upgrade.sell", refund), () => SellAndRefresh(slotIndex), 130f);

        if (def.componentType == ComponentType.Hangar)
            BuildHangarStatSection(slotIndex, def);
        else
        {
            if (def.componentType == ComponentType.Turret)
            {
                BuildTurretSpecSection(slotIndex, def);
                BuildTurretAimSection(slotIndex);
            }
            BuildStatUpgradeSection(slotIndex, def);
        }
    }

    void BuildTurretSpecSection(int slotIndex, ComponentDefinition def)
    {
        MakeTextLabel(_popupContent.transform, Loc.T("upgrade.section.spec"), 20, TextAnchor.MiddleLeft);

        var currentSpec = def.turretSpecType;
        var availableSpecs = TurretSpecHelper.GetSpecsForBase(def.turretBaseType);

        // "Temel" (uzmanlaşmasız) butonu
        if (currentSpec != TurretSpecType.None)
        {
            int refund = Mathf.RoundToInt(def.specCost * 0.5f);
            var degradeRow = CreateRow(_popupContent.transform);
            var capturedSlot = slotIndex;
            var capturedDef  = def;
            AddButton(degradeRow.transform,
                Loc.T("upgrade.spec.base", refund),
                () =>
                {
                    // Uzmanlaşmasız hâl katalogda zaten var; burada elle yeniden
                    // kurulması gerekmiyor (kurulsaydı ikinci bir tanım kaynağı olurdu).
                    var bd = ComponentCatalog.TurretBaseOf(capturedDef.turretBaseType);
                    if (_loadout.SpecializeTurret(capturedSlot, TurretSpecType.None, bd))
                        OnSlotClicked(capturedSlot);
                }, 160f);
        }

        // Mevcut spec'ten farklı seçenekleri göster
        foreach (var spec in availableSpecs)
        {
            if (spec == currentSpec) continue;

            var specDef  = GetSpecDef(def, spec);
            bool canAfford = ResourceInventory.Instance != null &&
                             ResourceInventory.Instance.Get(specDef.specCostResource) >= specDef.specCost;

            // Mevcut spec yukarıda atlanıyor, yani buraya yalnızca seçilebilir
            // seçenekler düşer.
            string specName = TurretSpecHelper.GetSpecName(spec);
            string label    = specDef.specCost > 0
                ? Loc.T("upgrade.spec.option",     specName, specDef.specCost)
                : Loc.T("upgrade.spec.optionFree", specName);

            var capturedSpec = spec;
            var capturedDef  = specDef;
            var capturedSlot = slotIndex;

            var row = CreateRow(_popupContent.transform);
            var btn = AddButton(row.transform, label,
                () =>
                {
                    bool ok = _loadout.SpecializeTurret(capturedSlot, capturedSpec, capturedDef);
                    Voice(ok, SfxId.UiUpgrade);
                    if (ok) OnSlotClicked(capturedSlot);
                }, 200f);

            if (!canAfford)
            {
                btn.interactable = false;
                btn.GetComponent<Image>().color = new Color(0.25f, 0.25f, 0.28f, 1f);
            }
        }
    }

    // ── Nişan modu ────────────────────────────────────────────────────────────

    static readonly Color AimSelectedColor = new Color(0.10f, 0.55f, 0.20f, 1f);
    static readonly Color DisabledColor    = new Color(0.25f, 0.25f, 0.28f, 1f);

    /// <summary>
    /// Turretin nişan modu. Point Defence'te bölüm hiç yok (her zaman otomatik);
    /// füzelerde elle mod yok.
    /// </summary>
    void BuildTurretAimSection(int slotIndex)
    {
        if (!(_loadout?.GetSlotComponent(slotIndex) is TurretController tc)) return;
        if (tc.specType == TurretSpecType.PointDefence) return;

        BuildAimModeRows(tc.aimMode,
            m => FireControl.Allows(tc.specType, tc.baseType, m),
            m => { if (_loadout.SetTurretAimMode(slotIndex, m)) OnSlotClicked(slotIndex); },
            null);
    }

    /// <summary>
    /// Ana silahın nişan modu. Otomatik modlar bilgisayar ister — elle nişan
    /// oyunun temel eylemi, bedava otomatiğe dönmemeli.
    /// </summary>
    void BuildMainGunAimSection()
    {
        if (_loadout == null) return;
        bool online = ComputerComponent.IsOnline;
        BuildAimModeRows(_loadout.MainGunAimMode,
            m => m == AimMode.Manual || online,
            m => { _loadout.MainGunAimMode = m; OnSlotClicked(WeaponSlot); },
            online ? null : Loc.T("upgrade.aim.needComputer"));
    }

    void BuildAimModeRows(AimMode current, System.Func<AimMode, bool> allowed,
                          System.Action<AimMode> select, string note)
    {
        MakeTextLabel(_popupContent.transform, Loc.T("upgrade.section.aim"), 20, TextAnchor.MiddleLeft);

        var row = CreateRow(_popupContent.transform);
        foreach (var (mode, key, width) in new[]
        {
            (AimMode.Manual,   "upgrade.aim.manual",   120f),
            (AimMode.Assisted, "upgrade.aim.assisted", 200f),
            (AimMode.Auto,     "upgrade.aim.auto",     160f),
        })
        {
            if (!allowed(mode) && mode == AimMode.Manual) continue;   // füze: hiç gösterme

            var captured = mode;
            var btn = AddButton(row.transform, Loc.T(key), () => select(captured), width);
            if (!allowed(mode))
            {
                btn.interactable = false;
                btn.GetComponent<Image>().color = DisabledColor;
            }
            else if (mode == current)
                btn.GetComponent<Image>().color = AimSelectedColor;
        }

        if (note != null)
        {
            var n = MakeTextLabel(_popupContent.transform, note, 18, TextAnchor.MiddleLeft);
            n.color = new Color(1f, 0.60f, 0.2f, 1f);
        }

        // Anahtar kapalıyken seçim durur ama devrede değildir — oyuncu neden
        // "işe yaramadığını" görebilmeli; anahtar da buradan açılabilir.
        var toggleRow = CreateRow(_popupContent.transform);
        bool on = FireControl.CustomAiming;
        var tBtn = AddButton(toggleRow.transform,
            Loc.T(on ? "upgrade.aim.customOn" : "upgrade.aim.customOff"),
            () => { FireControl.CustomAiming = !FireControl.CustomAiming; OnSlotClicked(_currentSlotIndex); },
            340f);
        tBtn.GetComponent<Image>().color = on ? AimSelectedColor : new Color(0.35f, 0.30f, 0.18f, 1f);
    }

    void BuildStatUpgradeSection(int slotIndex, ComponentDefinition def)
    {
        var comp  = _loadout?.GetSlotComponent(slotIndex);
        var stats = ComponentCatalog.StatTracksFor(def.componentType, comp);
        if (stats == null || stats.Length == 0) return;

        MakeTextLabel(_popupContent.transform, Loc.T("upgrade.section.stat"), 20, TextAnchor.MiddleLeft);

        foreach (var (key, statLabel) in stats)
        {
            int curLevel = comp != null && comp.StatLevels.TryGetValue(key, out var lvl) ? lvl : 0;
            int maxLevel = comp != null ? comp.MaxLevel : ShipComponentBase.MaxStatLevel;
            bool maxed   = curLevel >= maxLevel;
            int cost     = maxed ? 0 : StatUpgradeCost(def, curLevel, key);
            bool canAfford = !maxed && ResourceInventory.Instance != null &&
                             ResourceInventory.Instance.Get(def.costResource) >= cost;

            // Enerji kapısı kaynaktan AYRI bir durumdur; ikisi aynı gri butonla
            // anlatılırsa oyuncu jeneratörü suçlamayı akıl edemez.
            float eDelta    = maxed || _loadout == null ? 0f : _loadout.StatUpgradeEnergyDelta(slotIndex, key);
            float eShort    = ShipLoadout.EnergyShortfall(eDelta);
            bool  hasEnergy = eShort <= 0f;

            bool isSelected = !maxed && _selectedStatKey == key && _selectedStatSlot == slotIndex;

            var row = CreateRow(_popupContent.transform);

            var lblGo = new GameObject("StatLabel", typeof(RectTransform));
            lblGo.transform.SetParent(row.transform, false);
            var lbl       = lblGo.AddComponent<Text>();
            lbl.text      = maxed
                ? Loc.T("upgrade.stat.maxed", statLabel, curLevel, maxLevel)
                : Loc.T("upgrade.stat.level", statLabel, curLevel, maxLevel, cost)
                  + (eDelta > 0.01f ? "  ⚡" + eDelta.ToString("0.#", Loc.Culture) : "");
            lbl.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            lbl.fontSize  = 24;
            lbl.color     = maxed       ? new Color(1f, 0.85f, 0.2f, 1f)   :
                            !hasEnergy  ? new Color(1f, 0.60f, 0.2f, 1f)   :
                            isSelected  ? new Color(0.5f, 1f, 0.6f, 1f)    :
                                          Color.white;
            lbl.alignment       = TextAnchor.MiddleLeft;
            lbl.raycastTarget   = true;
            var lblLE           = lblGo.AddComponent<LayoutElement>();
            lblLE.flexibleWidth   = 1f;
            lblLE.preferredHeight = 52f;

            if (!maxed)
            {
                var click       = lblGo.AddComponent<StatLabelClick>();
                click.statKey   = key;
                click.slotIndex = slotIndex;
            }

            if (!maxed)
            {
                var capturedKey  = key;
                var capturedCost = cost;
                var capturedDef  = def;
                var capturedSlot = slotIndex;
                var btn = AddButton(row.transform, "+", () => StatUpgradeAndRefresh(capturedSlot, capturedKey, capturedDef, capturedCost), 44f);
                if (!canAfford || !hasEnergy)
                {
                    btn.interactable = false;
                    btn.GetComponent<Image>().color = new Color(0.25f, 0.25f, 0.28f, 1f);
                }
            }

            if (!maxed && !hasEnergy)
            {
                var warn = MakeTextLabel(_popupContent.transform,
                    Loc.T("upgrade.energyShort", eShort), 18, TextAnchor.MiddleLeft);
                warn.color = new Color(1f, 0.60f, 0.2f, 1f);
            }
        }
    }

    void BuildWeaponStatSection()
    {
        var weaponTypes = new[]
        {
            (WeaponType.Laser,   Loc.T("upgrade.weapon.laser")),
            (WeaponType.Kinetic, Loc.T("upgrade.weapon.kinetic")),
            (WeaponType.Plasma,  Loc.T("upgrade.weapon.plasma")),
        };

        bool headerShown = false;
        foreach (var (type, typeLabel) in weaponTypes)
        {
            if (_loadout == null || !_loadout.IsWeaponTypeUnlocked(type)) continue;
            var curDef = _loadout.GetWeaponDef(type);
            if (curDef == null) continue;

            if (!headerShown)
            {
                MakeTextLabel(_popupContent.transform, Loc.T("upgrade.section.stat"), 20, TextAnchor.MiddleLeft);
                headerShown = true;
            }

            MakeTextLabel(_popupContent.transform, typeLabel, 22, TextAnchor.MiddleLeft);

            var capturedType = type;
            foreach (var (key, statLabel) in WeaponStatsFor(type))
            {
                int curLevel = _loadout.GetWeaponStatLevel(type, key);
                bool maxed   = curLevel >= ShipComponentBase.MaxStatLevel;
                int cost     = maxed ? 0 : StatUpgradeCost(curDef, curLevel, key);
                bool canAfford = !maxed && ResourceInventory.Instance != null &&
                                 ResourceInventory.Instance.Get(curDef.costResource) >= cost;

                bool isSelected = !maxed && _selectedStatKey == key && _selectedStatSlot == WeaponSlot;

                var row = CreateRow(_popupContent.transform);

                var lblGo = new GameObject("StatLabel", typeof(RectTransform));
                lblGo.transform.SetParent(row.transform, false);
                var lbl       = lblGo.AddComponent<Text>();
                lbl.text      = maxed
                    ? Loc.T("upgrade.stat.maxed", statLabel, curLevel, ShipComponentBase.MaxStatLevel)
                    : Loc.T("upgrade.stat.level", statLabel, curLevel, ShipComponentBase.MaxStatLevel, cost);
                lbl.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                lbl.fontSize  = 24;
                lbl.color     = maxed      ? new Color(1f, 0.85f, 0.2f, 1f) :
                                isSelected ? new Color(0.5f, 1f, 0.6f, 1f)  :
                                             Color.white;
                lbl.alignment     = TextAnchor.MiddleLeft;
                lbl.raycastTarget = true;
                var lblLE         = lblGo.AddComponent<LayoutElement>();
                lblLE.flexibleWidth   = 1f;
                lblLE.preferredHeight = 52f;

                if (!maxed)
                {
                    var click       = lblGo.AddComponent<StatLabelClick>();
                    click.statKey   = key;
                    click.slotIndex = WeaponSlot;
                }

                if (!maxed)
                {
                    var capturedKey  = key;
                    var capturedCost = cost;
                    var capturedDef  = curDef;
                    var btn = AddButton(row.transform, "+", () => WeaponStatUpgradeAndRefresh(capturedType, capturedKey, capturedDef, capturedCost), 44f);
                    if (!canAfford)
                    {
                        btn.interactable = false;
                        btn.GetComponent<Image>().color = new Color(0.25f, 0.25f, 0.28f, 1f);
                    }
                }
            }
        }
    }

    void BuildHangarStatSection(int slotIndex, ComponentDefinition def)
    {
        var hangar = _loadout?.GetSlotComponent(slotIndex) as HangarComponent;
        if (hangar == null) return;

        MakeTextLabel(_popupContent.transform, Loc.T("upgrade.section.hangar"), 20, TextAnchor.MiddleLeft);

        BuildHangarCountRow(slotIndex, def, hangar, "maxCollectors", Loc.T("upgrade.hangar.maxCollectors"), hangar.MaxCollectors);
        BuildHangarCountRow(slotIndex, def, hangar, "maxFighters",   Loc.T("upgrade.hangar.maxFighters"),   hangar.MaxFighters);

        MakeTextLabel(_popupContent.transform, Loc.T("upgrade.section.stat"), 20, TextAnchor.MiddleLeft);

        foreach (var (key, label) in new[]
        {
            ("productionSpeed", Loc.T("stat.hangar.productionSpeed")),
            ("maxHP",           Loc.T("stat.hangar.maxHP")),
            ("fireRate",        Loc.T("stat.hangar.fireRate")),
            ("salvageRate",     Loc.T("stat.hangar.salvageRate")),
            ("speed",           Loc.T("stat.hangar.speed")),
        })
        {
            int curLevel = hangar.StatLevels.TryGetValue(key, out var lvl) ? lvl : 0;
            bool maxed   = curLevel >= ShipComponentBase.MaxStatLevel;
            int cost     = maxed ? 0 : StatUpgradeCost(def, curLevel, key);
            bool canAfford = !maxed && ResourceInventory.Instance != null &&
                             ResourceInventory.Instance.Get(def.costResource) >= cost;

            bool isSelected = !maxed && _selectedStatKey == key && _selectedStatSlot == slotIndex;

            var row = CreateRow(_popupContent.transform);
            var lblGo = new GameObject("StatLabel", typeof(RectTransform));
            lblGo.transform.SetParent(row.transform, false);
            var lbl       = lblGo.AddComponent<Text>();
            lbl.text      = maxed
                ? Loc.T("upgrade.stat.maxed", label, curLevel, ShipComponentBase.MaxStatLevel)
                : Loc.T("upgrade.stat.level", label, curLevel, ShipComponentBase.MaxStatLevel, cost);
            lbl.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            lbl.fontSize  = 24;
            lbl.color     = maxed      ? new Color(1f, 0.85f, 0.2f, 1f) :
                            isSelected ? new Color(0.5f, 1f, 0.6f, 1f)  :
                                         Color.white;
            lbl.alignment     = TextAnchor.MiddleLeft;
            lbl.raycastTarget = true;
            var lblLE         = lblGo.AddComponent<LayoutElement>();
            lblLE.flexibleWidth   = 1f;
            lblLE.preferredHeight = 50f;

            if (!maxed)
            {
                var click       = lblGo.AddComponent<StatLabelClick>();
                click.statKey   = key;
                click.slotIndex = slotIndex;
            }

            if (!maxed)
            {
                var capturedKey  = key;
                var capturedCost = cost;
                var capturedDef  = def;
                var capturedSlot = slotIndex;
                var btn = AddButton(row.transform, "+", () => StatUpgradeAndRefresh(capturedSlot, capturedKey, capturedDef, capturedCost), 44f);
                if (!canAfford)
                {
                    btn.interactable = false;
                    btn.GetComponent<Image>().color = new Color(0.25f, 0.25f, 0.28f, 1f);
                }
            }
        }
    }

    void BuildHangarCountRow(int slotIndex, ComponentDefinition def, HangarComponent hangar, string key, string label, int currentCount)
    {
        int level  = hangar.GetStatLevel(key);
        bool maxed = level >= ShipComponentBase.MaxStatLevel;
        int cost   = maxed ? 0 : StatUpgradeCost(def, level, key);
        bool canAfford = !maxed && ResourceInventory.Instance != null &&
                         ResourceInventory.Instance.Get(def.costResource) >= cost;

        bool isSelected = !maxed && _selectedStatKey == key && _selectedStatSlot == slotIndex;

        var row = CreateRow(_popupContent.transform);
        var lblGo = new GameObject("StatLabel", typeof(RectTransform));
        lblGo.transform.SetParent(row.transform, false);
        var lbl       = lblGo.AddComponent<Text>();
        lbl.text      = maxed
            ? Loc.T("upgrade.count.maxed", label, currentCount)
            : Loc.T("upgrade.count.level", label, currentCount, cost);
        lbl.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        lbl.fontSize  = 24;
        lbl.color     = maxed      ? new Color(1f, 0.85f, 0.2f, 1f) :
                        isSelected ? new Color(0.5f, 1f, 0.6f, 1f)  :
                                     Color.white;
        lbl.alignment     = TextAnchor.MiddleLeft;
        lbl.raycastTarget = true;
        var lblLE         = lblGo.AddComponent<LayoutElement>();
        lblLE.flexibleWidth   = 1f;
        lblLE.preferredHeight = 34f;

        if (!maxed)
        {
            var click       = lblGo.AddComponent<StatLabelClick>();
            click.statKey   = key;
            click.slotIndex = slotIndex;
        }

        if (!maxed)
        {
            var capturedKey  = key;
            var capturedCost = cost;
            var capturedDef  = def;
            var capturedSlot = slotIndex;
            var btn = AddButton(row.transform, "+1", () => StatUpgradeAndRefresh(capturedSlot, capturedKey, capturedDef, capturedCost), 50f);
            if (!canAfford)
            {
                btn.interactable = false;
                btn.GetComponent<Image>().color = new Color(0.25f, 0.25f, 0.28f, 1f);
            }
        }
    }

    /// <summary>
    /// Stat fiyatı komponentin statCostBase'inden ve STATIN KENDİ çarpanından
    /// gelir. Anahtarın geçilmesi şart: zırh gibi ayrıcalıklı izler aynı
    /// komponentin diğer statlarıyla aynı fiyata satılmamalı.
    /// </summary>
    static int StatUpgradeCost(ComponentDefinition def, int currentLevel, string key = null)
        => ComponentCatalog.StatUpgradeCost(def, currentLevel, key);

    static (string key, string label)[] GetStatsForType(ComponentType type)
        => ComponentCatalog.StatTracks(type);

    void StatUpgradeAndRefresh(int slotIndex, string key, ComponentDefinition def, int cost)
    {
        if (_loadout == null) return;
        var comp = _loadout.GetSlotComponent(slotIndex);
        if (comp == null) return;

        // Enerji kapısı önce: kaynağı harcayıp enerjiye takılmak kötü bir sürpriz
        if (!ShipLoadout.HasEnergyHeadroom(_loadout.StatUpgradeEnergyDelta(slotIndex, key))) { Voice(SfxId.UiDeny); return; }

        if (!ResourceInventory.Instance.TrySpend(def.costResource, cost)) { Voice(SfxId.UiDeny); return; }
        comp.ApplyStatUpgrade(key);
        Voice(SfxId.UiUpgrade);

        // Yükseltme temposu: oyuncu gücünün gerçek eğrisi buradan çıkar.
        // Simülasyon "en ucuz statı al" varsayıyor; gerçek oyuncunun ne zaman
        // neyi aldığı ölçülmedi.
        BalanceLog.Event("upgrade")
                  .Str("komponent", comp.componentName)
                  .Str("iz",        key)
                  .Num("seviye",    comp.GetStatLevel(key))
                  .Num("maliyet",   cost)
                  .Str("kaynak",    def.costResource.ToString())
                  .End();

        OnSlotClicked(slotIndex);
    }

    void WeaponStatUpgradeAndRefresh(WeaponType type, string key, ComponentDefinition def, int cost)
    {
        if (_loadout == null) return;
        if (!ResourceInventory.Instance.TrySpend(def.costResource, cost)) { Voice(SfxId.UiDeny); return; }
        _loadout.ApplyWeaponStatUpgrade(type, key);
        Voice(SfxId.UiUpgrade);
        OnSlotClicked(WeaponSlot);
    }

    /// <summary>
    /// Bu silah tipinde satın alınmaya DEĞER statlar.
    ///
    /// Lazer sürekli ışındır: WeaponController.UpdateLaser fireRate'i hiç okumaz,
    /// sol tık basılı olduğu sürece yanar. "Ateş Hızı" satırı yine de listeleniyor
    /// ve satın alınabiliyordu — oyuncu hiçbir şey yapmayan bir yükseltmeye ödeme
    /// yapıyordu. Artık listelenmiyor.
    /// </summary>
    static (string key, string label)[] WeaponStatsFor(WeaponType type)
        => ComponentCatalog.WeaponStatTracks(type);

    void BuildWeaponSwitchRows()
    {
        MakeTextLabel(_popupContent.transform, Loc.T("upgrade.section.mainWeapon"), 24, TextAnchor.MiddleLeft);

        var weaponTypes = new[]
        {
            (WeaponType.Laser,   Loc.T("upgrade.weapon.laser")),
            (WeaponType.Kinetic, Loc.T("upgrade.weapon.kinetic")),
            (WeaponType.Plasma,  Loc.T("upgrade.weapon.plasma")),
        };

        foreach (var (type, label) in weaponTypes)
        {
            bool unlocked = _loadout != null && _loadout.IsWeaponTypeUnlocked(type);
            bool isActive = _loadout != null && _loadout.GetActiveWeaponType() == type;
            var capturedType = type;

            var row = CreateRow(_popupContent.transform);

            ComponentDefinition curDef = unlocked ? _loadout.GetWeaponDef(type)
                                                  : ShipLoadout.GetWeaponBase(type);
            var nameGo = new GameObject("WeaponLabel", typeof(RectTransform));
            nameGo.transform.SetParent(row.transform, false);
            var nameTxt = nameGo.AddComponent<Text>();
            nameTxt.text      = label;
            nameTxt.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            nameTxt.fontSize  = 28;
            nameTxt.color     = unlocked ? Color.white : new Color(0.5f, 0.5f, 0.5f, 1f);
            nameTxt.alignment = TextAnchor.MiddleLeft;
            var nameLE = nameGo.AddComponent<LayoutElement>();
            nameLE.flexibleWidth   = 1f;
            nameLE.preferredHeight = 58f;

            if (!unlocked)
            {
                ComponentDefinition unlockDef = ShipLoadout.GetWeaponBase(type);
                bool canAfford = ResourceInventory.Instance != null && unlockDef != null &&
                                 ResourceInventory.Instance.Get(unlockDef.costResource) >= unlockDef.cost;
                string costLabel = unlockDef != null
                                 ? Loc.T("upgrade.buy.cost", unlockDef.cost)
                                 : Loc.T("upgrade.buy");
                var buyBtn = AddButton(row.transform, costLabel, () => UnlockWeaponAndRefresh(capturedType), 80f);
                if (!canAfford)
                {
                    buyBtn.interactable = false;
                    buyBtn.GetComponent<Image>().color = new Color(0.25f, 0.25f, 0.28f, 1f);
                }
            }
            else
            {
                // Tier yok: bir silah tipi satın alındıktan sonra yalnızca stat
                // seviyeleriyle güçlenir. Buradaki tek karar hangisini kuşandığın.
                var selBtn = AddButton(row.transform, Loc.T("upgrade.select"), () => SwitchWeaponAndRefresh(capturedType), 60f);
                if (isActive)
                    selBtn.GetComponent<Image>().color = new Color(0.10f, 0.55f, 0.20f, 1f);
            }
        }
    }

    void UnlockWeaponAndRefresh(WeaponType type)
    {
        if (_loadout == null) return;
        bool bought = _loadout.UnlockWeaponType(type);
        Voice(bought, SfxId.UiInstall);   // yeni silah tipi = yeni komponent kurulumu
        if (bought)
            OnSlotClicked(WeaponSlot);
    }

    void SwitchWeaponAndRefresh(WeaponType type)
    {
        _loadout?.SwitchWeapon(type);
        OnSlotClicked(WeaponSlot);
    }

    void SellAndRefresh(int slotIndex)
    {
        if (_loadout == null) return;
        if (_loadout.SellComponent(slotIndex))
            OnSlotClicked(slotIndex);
    }

    // =========================================================================
    // Stat Açıklamaları ve Bileşen İstatistikleri
    // =========================================================================

    void UpdateSlotInfoStats()
    {
        if (_slotStatsText == null) return;
        _slotStatsText.text = _currentSlotIndex >= 0
            ? BuildComponentStatsText(_currentSlotIndex)
            : "";
    }

    void UpdateCostDisplay(int slotIndex)
    {
        if (_leftCostText == null) return;

        if (slotIndex < 0)
        {
            _leftCostText.text = "";
            if (_leftUpgradeCostText != null) _leftUpgradeCostText.text = "";
            return;
        }

        if (slotIndex == WeaponSlot)
        {
            UpdateWeaponCostDisplay();
            return;
        }

        var def  = _loadout?.GetSlotDef(slotIndex);
        var comp = _loadout?.GetSlotComponent(slotIndex);
        if (def == null)
        {
            _leftCostText.text = "";
            if (_leftUpgradeCostText != null) _leftUpgradeCostText.text = "";
            return;
        }

        // Toplam harcanan: kurulum + tüm stat upgrade maliyetleri
        int total = def.cost;
        if (comp != null)
            foreach (var kvp in comp.StatLevels)
                for (int i = 0; i < kvp.Value; i++)
                    total += StatUpgradeCost(def, i, kvp.Key);

        string resLabel = ResourceLabel(def.costResource);
        _leftCostText.text  = $"{total} {resLabel}";
        _leftCostText.color = new Color(0.3f, 0.9f, 0.45f, 1f);

        // Seçili stat upgrade masrafı
        if (_leftUpgradeCostText == null) return;
        if (!string.IsNullOrEmpty(_selectedStatKey) && _selectedStatSlot == slotIndex)
        {
            int curLevel = comp != null && comp.StatLevels.TryGetValue(_selectedStatKey, out var lvl) ? lvl : 0;
            if (curLevel < (comp != null ? comp.MaxLevel : ShipComponentBase.MaxStatLevel))
            {
                int upgCost    = StatUpgradeCost(def, curLevel, _selectedStatKey);
                bool canAfford = ResourceInventory.Instance != null &&
                                 ResourceInventory.Instance.Get(def.costResource) >= upgCost;
                _leftUpgradeCostText.text  = $"(+{upgCost} {resLabel})";
                _leftUpgradeCostText.color = canAfford
                    ? new Color(0.3f, 0.9f, 0.45f, 1f)
                    : new Color(1f, 0.25f, 0.25f, 1f);
            }
            else _leftUpgradeCostText.text = "";
        }
        else _leftUpgradeCostText.text = "";
    }

    void UpdateWeaponCostDisplay()
    {
        if (_loadout == null) return;
        var type   = _loadout.GetActiveWeaponType();
        var curDef = _loadout.GetWeaponDef(type);
        if (curDef == null) return;

        // Silahın kendi fiyatı + stat upgrade maliyetleri
        int total = curDef.cost;
        foreach (var (key, _) in WeaponStatsFor(type))
        {
            int level = _loadout.GetWeaponStatLevel(type, key);
            for (int i = 0; i < level; i++)
                total += StatUpgradeCost(curDef, i, key);
        }

        string resLabel = ResourceLabel(curDef.costResource);
        _leftCostText.text  = $"{total} {resLabel}";
        _leftCostText.color = new Color(0.3f, 0.9f, 0.45f, 1f);

        if (_leftUpgradeCostText == null) return;
        if (!string.IsNullOrEmpty(_selectedStatKey) && _selectedStatSlot == WeaponSlot)
        {
            int curLevel = _loadout.GetWeaponStatLevel(type, _selectedStatKey);
            if (curLevel < ShipComponentBase.MaxStatLevel)
            {
                int upgCost    = StatUpgradeCost(curDef, curLevel, _selectedStatKey);
                bool canAfford = ResourceInventory.Instance != null &&
                                 ResourceInventory.Instance.Get(curDef.costResource) >= upgCost;
                _leftUpgradeCostText.text  = $"(+{upgCost} {resLabel})";
                _leftUpgradeCostText.color = canAfford
                    ? new Color(0.3f, 0.9f, 0.45f, 1f)
                    : new Color(1f, 0.25f, 0.25f, 1f);
            }
            else _leftUpgradeCostText.text = "";
        }
        else _leftUpgradeCostText.text = "";
    }

    static string ResourceLabel(ResourceType res) =>
        res == ResourceType.EnergyCrystal ? Loc.T("resource.crystal") : Loc.T("resource.rawMaterial");

    string BuildComponentStatsText(int slotIndex)
    {
        if (slotIndex == WeaponSlot) return BuildWeaponStatsText();

        var def  = _loadout?.GetSlotDef(slotIndex);
        var comp = _loadout?.GetSlotComponent(slotIndex);
        if (def == null || comp == null) return "";

        var sb = new StringBuilder();

        switch (def.componentType)
        {
            case ComponentType.Turret:
            {
                var tc = comp as TurretController;
                if (tc == null) break;
                float dmg = tc.damage    * tc.GetMultiplier("damage");
                float sps = tc.GetMultiplier("fireRate") / tc.fireRate;
                float eng = tc.energyPerShot;

                if (tc.specType == TurretSpecType.Laser)
                {
                    // Lazer: döngünün yarısı yanar — ortalama DPS = ışın DPS × görev oranı
                    float beamDps = tc.LaserBeamDps;
                    sb.AppendLine(DeltaLine(Loc.T("detail.beamDamage"), dmg, "damage", false));
                    sb.AppendLine(Loc.T("detail.burn", tc.LaserBurnTime, tc.EffectiveFireInterval));
                    sb.AppendLine(Loc.T("detail.effectiveDps", beamDps * TurretController.LaserDutyCycle));
                    sb.AppendLine(Loc.T("detail.energyPerShot", eng));
                }
                else
                {
                    sb.AppendLine(DeltaLine(Loc.T("detail.damage"),      dmg, "damage",   false));
                    sb.AppendLine(DeltaLine(Loc.T("detail.shotsPerSec"), sps, "fireRate", false));
                    sb.AppendLine(Loc.T("detail.energyPerShot", eng));
                    if (tc.magazineSize > 0)
                    {
                        sb.AppendLine(Loc.T("detail.magazine", tc.magazineSize));
                        sb.AppendLine(Loc.T("detail.reload",   tc.reloadTime));
                    }
                }
                break;
            }
            case ComponentType.RepairUnit:
            {
                var ru = comp as RepairUnitComponent;
                if (ru == null) break;
                float rate = ru.repairRate * ru.GetMultiplier("repairRate");
                sb.AppendLine(DeltaLine(Loc.T("detail.repairPerSec"), rate, "repairRate", false));
                sb.AppendLine(Loc.T("detail.repairEnergy", ru.energyPerRepair));

                // Zırh toplamsal (seviye × 0.5), çarpımsal değil — sonraki değer açıkça verilir
                if (ru.CanTakePlating)
                    sb.AppendLine(DeltaLine(Loc.T("detail.plating"), ru.Plating,
                                            RepairUnitComponent.PlatingKey, false,
                                            ru.Plating + RepairUnitComponent.PlatingPerLevel));
                else
                    sb.AppendLine(Loc.T("detail.platingElsewhere", RepairUnitComponent.HullPlating));

                var ship = _loadout != null ? _loadout.GetComponent<PlayerShip>() : null;
                if (ship != null)
                {
                    // Önizleme açıkça hesaplanır: bonus Sv0'da 0, "mevcut × adım"
                    // kalıbı ilk seviyeyi +0 gösterirdi
                    int armorLvl = ru.GetStatLevel(RepairUnitComponent.ArmorKey);
                    sb.AppendLine(DeltaLine(Loc.T("detail.armorBonus"), ru.HullBonus(ship.baseMaxHullHP),
                                            RepairUnitComponent.ArmorKey, false,
                                            RepairUnitComponent.HullBonusAt(ship.baseMaxHullHP, armorLvl + 1)));
                    sb.AppendLine(Loc.T("detail.shipHp", ship.currentHullHP, ship.maxHullHP));
                }
                break;
            }
            case ComponentType.Generator:
            {
                var gen = comp as GeneratorComponent;
                if (gen == null) break;
                float prod = gen.productionAmount * gen.GetMultiplier(GeneratorComponent.ProductionKey);
                sb.AppendLine(DeltaLine(Loc.T("detail.productionPerSec"), prod, GeneratorComponent.ProductionKey, false));
                sb.AppendLine(DeltaLine(Loc.T("detail.bufferBonus"), gen.CapacitorBonus,
                                        GeneratorComponent.CapacitorKey, false,
                                        GeneratorComponent.CapacitorBonusAt(
                                            gen.GetStatLevel(GeneratorComponent.CapacitorKey) + 1)));
                if (EnergyBus.Instance != null)
                    sb.AppendLine(Loc.T("detail.maxEnergy", EnergyBus.Instance.maxEnergy));
                break;
            }
            case ComponentType.Shield:
            {
                var sg = comp as ShieldGeneratorComponent;
                if (sg == null) break;
                float maxS     = sg.maxShield    * sg.GetMultiplier("maxShield");
                float recharge = sg.rechargeRate * sg.GetMultiplier("rechargeRate");
                sb.AppendLine(DeltaLine(Loc.T("detail.maxShield"),       maxS,     "maxShield",    false));
                sb.AppendLine(DeltaLine(Loc.T("detail.rechargePerSec"), recharge, "rechargeRate", false));
                break;
            }
            case ComponentType.Storage:
            {
                var st = comp as StorageComponent;
                if (st == null) break;
                sb.AppendLine(DeltaLine(Loc.T("detail.metalCapacity"),   st.EffMetalCapacity,
                                        StorageComponent.CapacityKey, false));
                sb.AppendLine(DeltaLine(Loc.T("detail.crystalCapacity"), st.EffCrystalCapacity,
                                        StorageComponent.CapacityKey, false));
                break;
            }
            case ComponentType.Computer:
            {
                // Değerler FireControl'den okunur — bilgisayarın kendisi değil,
                // gemideki ÇALIŞAN bilgisayar belirler (yıkıksa bilgisayarsız değerler).
                sb.AppendLine(DeltaLineAbs(Loc.T("detail.lead"),
                    FireControl.Lead * 100f, ComputerComponent.LeadKey,
                    BalanceConfig.Instance.aimLeadPerLevel * 100f, "%"));
                sb.AppendLine(Loc.T("detail.spread", FireControl.SpreadDeg));
                sb.AppendLine(Loc.T("detail.guidance", FireControl.GuidanceMultiplier));
                break;
            }
            case ComponentType.Hangar:
            {
                var hc = comp as HangarComponent;
                if (hc == null) break;
                sb.AppendLine(Loc.T("detail.maxCollectors", hc.MaxCollectors));
                sb.AppendLine(Loc.T("detail.maxFighters",   hc.MaxFighters));
                float eff = hc.EffProductionTime;
                sb.AppendLine(Loc.T("detail.productionTime", eff));
                sb.AppendLine(Loc.T("detail.shipSpeed", hc.EffShipSpeed));
                break;
            }
        }

        return sb.ToString().TrimEnd();
    }

    string BuildWeaponStatsText()
    {
        if (_loadout == null) return "";
        var type = _loadout.GetActiveWeaponType();
        var def  = _loadout.GetWeaponDef(type);
        if (def == null) return "";

        // WeaponController'dan güncel değerleri al (stat upgrade uygulanmış)
        var wc = _loadout.GetComponentInChildren<WeaponController>();
        if (wc == null)
        {
            return Loc.T("detail.weaponDamage", def.weaponDamage) + "\n"
                 + Loc.T("detail.fireInterval", def.weaponFireRate);
        }

        var sb = new StringBuilder();
        sb.AppendLine(Loc.T("detail.weaponDamage", wc.damage));
        sb.AppendLine(Loc.T("detail.fireInterval", wc.fireRate));
        if (wc.energyCostPerShot > 0f)
            sb.AppendLine(Loc.T("detail.weapon.energyPerShot", wc.energyCostPerShot));
        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Seçili stat bu satırla eşleşiyorsa delta değeri ekler.
    /// isDecreasing=true → upgrade azaltıcı (enerji verimi gibi).
    /// </summary>
    /// <param name="explicitNext">
    /// Bir sonraki seviyedeki DEĞER. Adımı statStep'ten farklı olan izler
    /// (kapasitör) bunu verir; verilmezse delta genel adımdan hesaplanır.
    /// </param>
    /// <summary>Toplamsal adımlı izler için (öngörü): seçiliyse "+adım" ekler.</summary>
    string DeltaLineAbs(string label, float current, string statKey, float step, string unit)
    {
        string valStr = current.ToString("0.#", Loc.Culture) + unit;
        if (_selectedStatKey != statKey || _selectedStatSlot != _currentSlotIndex)
            return $"{label}: {valStr}";
        return $"{label}: {valStr}  (+{step.ToString("0.#", Loc.Culture)}{unit})";
    }

    string DeltaLine(string label, float current, string statKey, bool isDecreasing,
                     float? explicitNext = null)
    {
        // "Etiket: değer" kalıbı dilden bağımsız; çevrilen yalnızca etiket.
        // Sayı biçimi aktif dilin kültürüyle yazılır (Almanca'da ondalık virgül).
        string valStr = current.ToString("0.##", Loc.Culture);
        if (_selectedStatKey != statKey || _selectedStatSlot != _currentSlotIndex)
            return $"{label}: {valStr}";

        if (explicitNext.HasValue)
            return $"{label}: {valStr}  (+{(explicitNext.Value - current).ToString("0.##", Loc.Culture)})";

        float step = BalanceConfig.Instance.statStep;
        float delta;
        string sign;
        if (!isDecreasing) { delta = current * (step - 1f);      sign = "+"; }
        else               { delta = current * (1f - 1f / step); sign = "-"; }

        return $"{label}: {valStr}  ({sign}{delta.ToString("0.##", Loc.Culture)})";
    }

    /// <summary>
    /// Stat açıklamaları. Çarpan metni BalanceConfig'ten okunur — sabit "×1.5"
    /// yazılsaydı denge ayarı değiştiğinde UI yalan söylerdi.
    /// </summary>
    /// <summary>
    /// Açıklaması olan stat izleri. Metinler <c>statdesc.&lt;iz&gt;</c> anahtarlarında
    /// durur; bu liste hangi izin açıklaması olduğunu söyler ve bilinmeyen bir
    /// iz için (eskiden olduğu gibi) izin kendi adının dönmesini sağlar.
    /// </summary>
    static readonly string[] StatDescKeys =
    {
        "damage", "fireRate", "armor", "capacity", "repairRate", "plating",
        "production", "capacitor", "rechargeRate", "maxShield", "productionSpeed",
        "maxHP", "salvageRate", "speed", "maxCollectors", "maxFighters",
        "lead", "precision", "guidance",
    };

    static string GetStatDescription(string key)
    {
        if (System.Array.IndexOf(StatDescKeys, key) < 0) return key;

        // Ortak cümleler her açıklamaya {0}/{1}/{2} olarak geçilir; kullanmayan
        // metin onları görmezden gelir (string.Format fazla argümana aldırmaz).
        var    cfg  = BalanceConfig.Instance;
        string up   = Loc.T("statdesc.up",     cfg.statStep);
        string down = Loc.T("statdesc.down",   cfg.statStep);
        string nrg  = Loc.T("statdesc.energy", cfg.energyGrowth);

        return Loc.T("statdesc." + key, up, down, nrg,
                     (cfg.capacitorStatStep - 1f) * 100f);
    }

    // =========================================================================
    // Hardcoded Catalog
    // =========================================================================

    static ComponentDefinition[] _weaponDefs;

    /// <summary>
    /// Boş bir slota kurulabilecekler. Bilgisayar gemide tektir — kuruluysa
    /// listede hiç görünmez (gri bir satır "neden alamıyorum" diye sorardı).
    /// </summary>
    ComponentDefinition[] GetCatalogDefs(int slotIndex)
    {
        var all = ComponentCatalog.Purchasable;
        if (_loadout == null || !_loadout.HasComputer) return all;
        return System.Array.FindAll(all, d => d.componentType != ComponentType.Computer);
    }

    /// <summary>Turret uzmanlaşma tanımı — veri ComponentCatalog'da tutulur.</summary>
    static ComponentDefinition GetSpecDef(ComponentDefinition baseDef, TurretSpecType spec)
        => ComponentCatalog.TurretSpec(baseDef, spec);

    static string TypeLabel(ComponentType type)
    {
        switch (type)
        {
            case ComponentType.Shield:     return Loc.T("componentType.shield");
            case ComponentType.RepairUnit: return Loc.T("componentType.repairUnit");
            case ComponentType.Generator:  return Loc.T("componentType.generator");
            case ComponentType.Weapon:     return Loc.T("componentType.weapon");
            case ComponentType.Turret:     return Loc.T("componentType.turret");
            case ComponentType.Hangar:     return Loc.T("componentType.hangar");
            case ComponentType.Storage:    return Loc.T("componentType.storage");
            case ComponentType.Computer:   return Loc.T("componentType.computer");
            default:                       return type.ToString();
        }
    }

    // =========================================================================
    // Canvas / Panel Builder
    // =========================================================================

    void BuildCanvas()
    {
        _canvas              = gameObject.AddComponent<Canvas>();
        _canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 20;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        HudLayout.SetupScaler(scaler);

        gameObject.AddComponent<GraphicRaycaster>();

        BuildGeneralPanel();
        BuildSlotInfoPanel();
        BuildStatsPanel();
        BuildHoverDetailPanel();
        BuildListPanel();
        BuildCloseButton();
        BuildMenuButton();
        BuildCameraToggle();
        BuildSoundToggle();
        SafeArea.Apply(gameObject);
    }

    /// <summary>
    /// Kapatma düğmesi — Android'de Tab yok. Panellerin DIŞINDA, sağ üst köşede:
    /// üst şerit slot bilgisi panelinin bittiği yer (%95) ile ekran kenarı
    /// arasındaki boşluk zaten boş duruyordu.
    /// </summary>
    void BuildCloseButton()
    {
        var go = new GameObject("CloseBtn", typeof(RectTransform));
        go.transform.SetParent(transform, false);

        var img = go.AddComponent<Image>();
        img.color = new Color(0.55f, 0.16f, 0.16f, 1f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => Sfx.Ui(SfxId.UiMenu));
        btn.onClick.AddListener(Toggle);

        // Oyundaki YÜKSELT düğmesiyle AYNI dikdörtgen (bkz. HudLayout)
        HudLayout.PlaceTopRightButton((RectTransform)go.transform);

        AttachLabel(go.transform, Loc.T("upgrade.close"), 26);
    }

    /// <summary>Üst şeridin altından başlayan paneller: barların altında kalır.</summary>
    static void BelowBars(RectTransform r) => TopAt(r, HudLayout.BarHeight + 6f);

    /// <summary>
    /// Panelin üst kenarını ekranın tepesinden PİKSEL cinsinden verir. Oranla
    /// verilseydi (eski 0.95) en-boy oranı değişince üst şeritle çakışırdı:
    /// şerit piksel ölçülü, paneller oranlı.
    /// </summary>
    static void TopAt(RectTransform r, float pixelsFromTop)
    {
        r.anchorMax = new Vector2(r.anchorMax.x, 1f);
        r.offsetMin = Vector2.zero;
        r.offsetMax = new Vector2(0f, -pixelsFromTop);
    }

    /// <summary>
    /// ANA MENÜ — oyunu bırakıp açılış menüsüne döner. Sol GENEL şeridinin
    /// dibinde, kenardan içeride. Eskiden KAPAT'ın solundaydı; KAPAT büyüyüp
    /// barlardan kalın olunca oradaki bir düğme ya kristal barın ucunu örtecek
    /// ya da opsiyon panelini aşağı itecekti. Şeridin altı boştu.
    /// Rengi kasten sönük; KAPAT kırmızısıyla yarışmamalı, asıl düğme o.
    ///
    /// Dünya olduğu gibi kaydedilir (bkz. WorldSave) ve DEVAM ET tam bu ana
    /// döner. Onay istemez: kaybedilecek bir ilerleme yok. (Tam kayıttan önce
    /// kampanyada level ortası kaydedilemiyordu ve düğme bir onay istiyordu.)
    /// </summary>
    void BuildMenuButton()
    {
        var go = new GameObject("MenuBtn", typeof(RectTransform));
        go.transform.SetParent(transform, false);

        var img = go.AddComponent<Image>();
        img.color = new Color(0.20f, 0.24f, 0.32f, 1f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => Sfx.Ui(SfxId.UiMenu));
        btn.onClick.AddListener(OnMenuPressed);

        var r = (RectTransform)go.transform;
        r.anchorMin        = new Vector2(0.008f, 0f);
        r.anchorMax        = new Vector2(0.102f, 0f);
        r.pivot            = new Vector2(0.5f, 0f);
        r.sizeDelta        = new Vector2(0f, 60f);
        r.anchoredPosition = new Vector2(0f, 18f);

        AttachLabel(go.transform, Loc.T("upgrade.mainMenu"), 22);
    }

    // ── Otomatik kamera anahtarı ──────────────────────────────────────────────
    // ANA MENÜ'nün hemen üstünde, sol şeridin dibinde. Bir oyun ayarı ama
    // ayrı bir ayarlar ekranı yok; upgrade ekranı zaten oyunun duraklatılıp
    // düzenlendiği yer (nişan anahtarı da burada).

    Text  _cameraToggleLabel;
    Image _cameraToggleBg;

    static readonly Color CameraAutoColor   = new Color(0.10f, 0.55f, 0.20f, 1f);
    static readonly Color CameraManualColor = new Color(0.20f, 0.24f, 0.32f, 1f);

    void BuildCameraToggle()
    {
        var go = new GameObject("CameraToggleBtn", typeof(RectTransform));
        go.transform.SetParent(transform, false);

        _cameraToggleBg = go.AddComponent<Image>();

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = _cameraToggleBg;
        btn.onClick.AddListener(() =>
        {
            Sfx.Ui(SfxId.UiMenu);
            CameraController.AutoCamera = !CameraController.AutoCamera;
            RefreshCameraToggle();
        });

        var r = (RectTransform)go.transform;
        r.anchorMin        = new Vector2(0.008f, 0f);
        r.anchorMax        = new Vector2(0.102f, 0f);
        r.pivot            = new Vector2(0.5f, 0f);
        r.sizeDelta        = new Vector2(0f, 60f);
        r.anchoredPosition = new Vector2(0f, 18f + 60f + 10f);   // ANA MENÜ'nün üstü

        _cameraToggleLabel = AttachLabel(go.transform, "", 19);
        RefreshCameraToggle();
    }

    /// <summary>Etiket ve renk anahtardan okunur — dil menüden de değişebilir.</summary>
    void RefreshCameraToggle()
    {
        if (_cameraToggleLabel == null) return;
        bool on = CameraController.AutoCamera;
        string want = Loc.T(on ? "upgrade.camera.auto" : "upgrade.camera.manual");
        if (_cameraToggleLabel.text != want) _cameraToggleLabel.text = want;
        _cameraToggleBg.color = on ? CameraAutoColor : CameraManualColor;
    }

    // ── Ses düzeyi ────────────────────────────────────────────────────────────
    // Kamera anahtarının üstünde, aynı boyda. Tek düğme düzeyleri sırayla
    // gezer: 100 → 75 → 50 → 25 → KAPALI → 100 (Sfx.Steps). Kaydırıcı yerine
    // düğme: telefonda parmakla isabet ettirilir ve diğer anahtarlarla aynı dili
    // konuşur. Değişince sesi YENİ düzeyde çalar — oyuncu ne seçtiğini duyar.

    Text  _soundToggleLabel;
    Image _soundToggleBg;

    static readonly Color SoundOffColor = new Color(0.40f, 0.16f, 0.16f, 1f);

    void BuildSoundToggle()
    {
        var go = new GameObject("SoundToggleBtn", typeof(RectTransform));
        go.transform.SetParent(transform, false);

        _soundToggleBg = go.AddComponent<Image>();

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = _soundToggleBg;
        btn.onClick.AddListener(() =>
        {
            Sfx.CycleVolume();
            Sfx.Ui(SfxId.UiMenu);
            RefreshSoundToggle();
        });

        var r = (RectTransform)go.transform;
        r.anchorMin        = new Vector2(0.008f, 0f);
        r.anchorMax        = new Vector2(0.102f, 0f);
        r.pivot            = new Vector2(0.5f, 0f);
        r.sizeDelta        = new Vector2(0f, 60f);
        r.anchoredPosition = new Vector2(0f, 18f + 2f * (60f + 10f));   // kamera anahtarının üstü

        _soundToggleLabel = AttachLabel(go.transform, "", 19);
        RefreshSoundToggle();
    }

    void RefreshSoundToggle()
    {
        if (_soundToggleLabel == null) return;
        _soundToggleLabel.text = SoundLabel();
        _soundToggleBg.color   = Sfx.Muted ? SoundOffColor : CameraManualColor;
    }

    /// <summary>
    /// Etiket metni. strings.txt'e taşınacak (anahtarlar upgrade.sound.on /
    /// upgrade.sound.off): eklendiği oturumda dosya başka bir işin commit
    /// edilmemiş değişikliklerini taşıyordu ve ona dokunulmadı.
    /// </summary>
    static string SoundLabel()
    {
        if (Sfx.Muted)
            return Loc.Language switch { Lang.Tr => "SES\nKAPALI", Lang.De => "TON\nAUS", _ => "SOUND\nOFF" };
        string head = Loc.Language switch { Lang.Tr => "SES", Lang.De => "TON", _ => "SOUND" };
        return $"{head}\n%{Mathf.RoundToInt(Sfx.Volume * 100f)}";
    }

    void OnMenuPressed()
    {
        var gm = FindFirstObjectByType<GameManager>();
        if (gm != null) gm.ReturnToMenu();
    }

    // Sol şerit — tam yükseklik, dar
    // Üst %5 boş bırakılır: EnergyBar HUD görünür kalsın
    void BuildGeneralPanel()
    {
        _generalPanel = new GameObject("GeneralPanel", typeof(RectTransform));
        _generalPanel.transform.SetParent(transform, false);
        _generalPanel.AddComponent<Image>().color = new Color(0.10f, 0.06f, 0.13f, 0.95f);

        var r = (RectTransform)_generalPanel.transform;
        r.anchorMin        = new Vector2(0f, 0f);
        r.anchorMax        = new Vector2(0.11f, 1f);
        BelowBars(r);

        var vl = _generalPanel.AddComponent<VerticalLayoutGroup>();
        vl.padding                = new RectOffset(10, 10, 12, 12);
        vl.spacing                = 8f;
        vl.childForceExpandWidth  = true;
        vl.childForceExpandHeight = false;

        var headerTxt = MakeLabel(_generalPanel.transform, Loc.T("upgrade.panel.general"), 36, FontStyle.Bold);
        headerTxt.color = new Color(0.4f, 0.3f, 0.55f, 1f);

        (_hpFill,     _hpStatText)     = MakeStatBox(_generalPanel.transform, "HP",
            new Color(0.12f, 0.22f, 0.12f, 0.88f), new Color(0.25f, 0.72f, 0.30f, 1f));
        (_shieldFill, _shieldStatText) = MakeStatBox(_generalPanel.transform, "Shield",
            new Color(0.10f, 0.14f, 0.26f, 0.88f), new Color(0.25f, 0.55f, 0.90f, 1f));
        (_energyFill, _energyStatText) = MakeStatBox(_generalPanel.transform, "Energy",
            new Color(0.22f, 0.14f, 0.04f, 0.88f), new Color(0.95f, 0.65f, 0.10f, 1f));
        // Ham madde ve kristal göstergeleri kaldırıldı — EnergyBar HUD'da mevcut
    }

    // Sol üst — kurulu bileşen bilgisi (genişletildi, 2 sütun)
    void BuildSlotInfoPanel()
    {
        _slotInfoPanel = new GameObject("SlotInfoPanel", typeof(RectTransform));
        _slotInfoPanel.transform.SetParent(transform, false);
        _slotInfoPanel.AddComponent<Image>().color = new Color(0.05f, 0.10f, 0.18f, 0.95f);
        _slotInfoPanel.AddComponent<DeselectOnClick>();

        var r = (RectTransform)_slotInfoPanel.transform;
        r.anchorMin        = new Vector2(0.115f, 0.67f);
        r.anchorMax        = new Vector2(0.57f,  1f);
        BelowBars(r);

        var outerVL = _slotInfoPanel.AddComponent<VerticalLayoutGroup>();
        outerVL.padding                = new RectOffset(14, 14, 12, 12);
        outerVL.spacing                = 8f;
        outerVL.childForceExpandWidth  = true;
        outerVL.childForceExpandHeight = false;

        // Başlık
        var headerTxt = MakeLabel(_slotInfoPanel.transform, Loc.T("upgrade.panel.slot"), 36, FontStyle.Bold);
        headerTxt.color = new Color(0.29f, 0.47f, 0.67f, 1f);

        // İçerik alanı — iki sütun yan yana
        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(_slotInfoPanel.transform, false);
        var contentLE = contentGo.AddComponent<LayoutElement>();
        contentLE.flexibleWidth   = 1f;
        contentLE.preferredHeight = 220f;

        var hLayout = contentGo.AddComponent<HorizontalLayoutGroup>();
        hLayout.spacing                = 14f;
        hLayout.childForceExpandWidth  = true;
        hLayout.childForceExpandHeight = true;

        // Sol sütun — temel bilgi
        var leftCol = new GameObject("LeftCol", typeof(RectTransform));
        leftCol.transform.SetParent(contentGo.transform, false);
        var leftVL = leftCol.AddComponent<VerticalLayoutGroup>();
        leftVL.spacing                = 6f;
        leftVL.childForceExpandWidth  = true;
        leftVL.childForceExpandHeight = false;
        leftCol.AddComponent<LayoutElement>().flexibleWidth = 1f;

        _leftNameText = MakeLabel(leftCol.transform, "", 36, FontStyle.Bold);
        _leftTypeText = MakeLabel(leftCol.transform, "", 26, FontStyle.Normal);
        _leftTypeText.color = new Color(0.3f, 0.75f, 0.9f, 1f);
        _leftEnergyText = MakeLabel(leftCol.transform, "", 24, FontStyle.Normal);
        _leftEnergyText.color = new Color(1f, 0.85f, 0.2f, 1f);
        _leftCostText = MakeLabel(leftCol.transform, "", 22, FontStyle.Normal);
        _leftCostText.color = new Color(0.3f, 0.9f, 0.45f, 1f);
        _leftUpgradeCostText = MakeLabel(leftCol.transform, "", 22, FontStyle.Normal);
        _leftUpgradeCostText.color = new Color(1f, 0.25f, 0.25f, 1f);

        // Sağ sütun — bileşen istatistikleri
        var rightCol = new GameObject("RightCol", typeof(RectTransform));
        rightCol.transform.SetParent(contentGo.transform, false);
        var rightVL = rightCol.AddComponent<VerticalLayoutGroup>();
        rightVL.spacing                = 4f;
        rightVL.childForceExpandWidth  = true;
        rightVL.childForceExpandHeight = false;
        var rightLE = rightCol.AddComponent<LayoutElement>();
        rightLE.flexibleWidth = 1f;
        rightLE.minWidth      = 220f;

        var statsGo = new GameObject("StatsText", typeof(RectTransform));
        statsGo.transform.SetParent(rightCol.transform, false);
        _slotStatsText                   = statsGo.AddComponent<Text>();
        _slotStatsText.font              = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _slotStatsText.fontSize          = 22;
        _slotStatsText.color             = new Color(0.85f, 0.95f, 1f, 1f);
        _slotStatsText.alignment         = TextAnchor.UpperLeft;
        _slotStatsText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _slotStatsText.verticalOverflow   = VerticalWrapMode.Overflow;
        var statsLE = statsGo.AddComponent<LayoutElement>();
        statsLE.flexibleWidth   = 1f;
        statsLE.preferredHeight = 220f;
    }

    // ── İstatistik paneli ─────────────────────────────────────────────────────
    //
    // Slot bilgisi ile opsiyon detayı arasındaki boşlukta. Seçili komponentin
    // oyun içi sayaçları (bkz. ComponentStats): ne kadar vurdu, ne kadar emdi,
    // ne kadar üretti. İki metin üst üste: etiketler sola, değerler sağa
    // yaslı — dar panelde "etiket: değer" satırları kırılıyordu.

    private GameObject    _statsPanel;
    private Text          _statsLabels, _statsValues;
    private float         _statsRefreshTimer;
    readonly StringBuilder _rowLabels = new(), _rowValues = new();

    void BuildStatsPanel()
    {
        _statsPanel = new GameObject("StatsPanel", typeof(RectTransform));
        _statsPanel.transform.SetParent(transform, false);
        _statsPanel.AddComponent<Image>().color = new Color(0.07f, 0.06f, 0.16f, 0.95f);
        _statsPanel.AddComponent<DeselectOnClick>();

        var r = (RectTransform)_statsPanel.transform;
        r.anchorMin        = new Vector2(0.575f, 0.67f);
        r.anchorMax        = new Vector2(0.78f,  1f);
        BelowBars(r);

        var vl = _statsPanel.AddComponent<VerticalLayoutGroup>();
        vl.padding                = new RectOffset(14, 14, 12, 12);
        vl.spacing                = 8f;
        vl.childForceExpandWidth  = true;
        vl.childForceExpandHeight = false;

        var headerTxt = MakeLabel(_statsPanel.transform, Loc.T("upgrade.panel.stats"), 36, FontStyle.Bold);
        headerTxt.color = new Color(0.55f, 0.45f, 0.80f, 1f);

        var body = new GameObject("Body", typeof(RectTransform));
        body.transform.SetParent(_statsPanel.transform, false);
        var le = body.AddComponent<LayoutElement>();
        le.flexibleWidth   = 1f;
        le.preferredHeight = 220f;

        _statsLabels = StatsColumn(body.transform, TextAnchor.UpperLeft,  new Color(0.75f, 0.78f, 0.95f, 1f));
        _statsValues = StatsColumn(body.transform, TextAnchor.UpperRight, Color.white);

        _statsPanel.SetActive(false);
    }

    static Text StatsColumn(Transform parent, TextAnchor align, Color color)
    {
        var go = new GameObject("Col", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;

        var t = go.AddComponent<Text>();
        t.font               = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize           = 21;
        t.color              = color;
        t.alignment          = align;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;   // iki sütun aynı satırda kalmalı
        t.verticalOverflow   = VerticalWrapMode.Overflow;
        return t;
    }

    void UpdateCombatStats()
    {
        if (_statsPanel == null) return;
        bool show = FillCombatRows(_currentSlotIndex);
        _statsPanel.SetActive(show);
        if (!show) return;
        _statsLabels.text = _rowLabels.ToString();
        _statsValues.text = _rowValues.ToString();
    }

    bool FillCombatRows(int slot)
    {
        _rowLabels.Clear();
        _rowValues.Clear();
        if (slot < 0 || _loadout == null) return false;

        if (slot == WeaponSlot)
        {
            WeaponRows(_loadout.WeaponStats(_loadout.GetActiveWeaponType()), showMunitions: false);
            return true;
        }

        var comp = _loadout.GetSlotComponent(slot);
        if (comp == null) return false;
        var s = comp.Stats;

        switch (comp)
        {
            case TurretController tc:
                WeaponRows(s, showMunitions: tc.specType == TurretSpecType.PointDefence);
                break;

            case HangarComponent:
                WeaponRows(s, showMunitions: false);
                Row("stats.fighterDamageTaken", Num(s.damageTaken));
                Row("stats.fightersLost",       Num(s.fightersLost));
                // Toplayıcılar da hangardan çıkıyor; sayaç geminin toplamı (depo paneliyle aynı)
                var invH = ResourceInventory.Instance;
                Row("stats.collectorsLost",     Num(invH != null ? invH.collectorsLost : 0));
                break;

            case ShieldGeneratorComponent:
                Row("stats.absorbed", Num(s.absorbed));
                Row("stats.refilled", Num(s.refilled));
                break;

            case RepairUnitComponent:
                var ship = _loadout.GetComponent<PlayerShip>();
                Row("stats.hullDamage",    Num(ship != null ? ship.hullDamageTaken : 0f));
                Row("stats.repairedHull",  Num(s.repairedHull));
                Row("stats.repairedParts", Num(s.repairedParts));
                break;

            case GeneratorComponent:
                Row("stats.produced", Num(s.produced));
                break;

            case StorageComponent:
                // Geminin toplamı — hangi depoya indiği ayrılmıyor, her depo aynısını gösterir
                var inv = ResourceInventory.Instance;
                Row("stats.collectedMetal",   Num(inv != null ? inv.collectedMetal   : 0f));
                Row("stats.collectedCrystal", Num(inv != null ? inv.collectedCrystal : 0f));
                Row("stats.lostMetal",        Num(inv != null ? inv.lostMetal        : 0f));
                Row("stats.lostCrystal",      Num(inv != null ? inv.lostCrystal      : 0f));
                Row("stats.burnedMetal",      Num(inv != null ? inv.burnedMetal      : 0f));
                Row("stats.burnedCrystal",    Num(inv != null ? inv.burnedCrystal    : 0f));
                Row("stats.collectorsLost",   Num(inv != null ? inv.collectorsLost   : 0));
                Row("stats.cargoLostMetal",   Num(inv != null ? inv.cargoLostMetal   : 0f));
                Row("stats.cargoLostCrystal", Num(inv != null ? inv.cargoLostCrystal : 0f));
                break;

            default:
                return false;
        }
        return true;
    }

    void WeaponRows(ComponentStats s, bool showMunitions)
    {
        Row("stats.damage",   Num(s.damage));
        Row("stats.accuracy", s.Accuracy < 0f
            ? "—"
            : Loc.T("stats.percent", (s.Accuracy * 100f).ToString("0", Loc.Culture)));
        Row("stats.dps",      s.engagedTime > 0.5f ? s.Dps.ToString("0.0", Loc.Culture) : "—");
        Row("stats.engaged",  Duration(s.engagedTime));
        Row("stats.kills",    Num(s.kills));
        if (showMunitions || s.munitions > 0)
            Row("stats.munitions", Num(s.munitions));
    }

    void Row(string key, string value)
    {
        _rowLabels.Append(Loc.T(key)).Append('\n');
        _rowValues.Append(value).Append('\n');
    }

    static string Num(float v) => v.ToString("N0", Loc.Culture);

    static string Duration(float seconds)
    {
        int t = Mathf.FloorToInt(seconds);
        return t >= 3600 ? $"{t / 3600}:{t / 60 % 60:00}:{t % 60:00}" : $"{t / 60}:{t % 60:00}";
    }

    // Sağ üst — hover/tap ile seçilen opsiyon detayı
    void BuildHoverDetailPanel()
    {
        _hoverDetailPanel = new GameObject("HoverDetailPanel", typeof(RectTransform));
        _hoverDetailPanel.transform.SetParent(transform, false);
        _hoverDetailPanel.AddComponent<Image>().color = new Color(0.04f, 0.12f, 0.05f, 0.95f);
        _hoverDetailPanel.AddComponent<DeselectOnClick>();

        var r = (RectTransform)_hoverDetailPanel.transform;
        // KAPAT'ın altından başlar — düğme bu sütunun üstünde duruyor
        r.anchorMin        = new Vector2(0.785f, 0.67f);
        r.anchorMax        = new Vector2(0.995f, 1f);
        TopAt(r, HudLayout.TopButtonBottom + 8f);

        var vl = _hoverDetailPanel.AddComponent<VerticalLayoutGroup>();
        vl.padding                = new RectOffset(16, 16, 12, 12);
        vl.spacing                = 10f;
        vl.childForceExpandWidth  = true;
        vl.childForceExpandHeight = false;

        var headerTxt = MakeLabel(_hoverDetailPanel.transform, Loc.T("upgrade.panel.option"), 36, FontStyle.Bold);
        headerTxt.color = new Color(0.29f, 0.60f, 0.29f, 1f);

        // Bileşen bilgisi alanı (katalog hover için)
        _rightNameText = MakeLabel(_hoverDetailPanel.transform, "", 36, FontStyle.Bold);
        _rightTypeText = MakeLabel(_hoverDetailPanel.transform, "", 26, FontStyle.Normal);
        _rightTypeText.color = new Color(0.3f, 0.75f, 0.9f, 1f);
        _rightEnergyText = MakeLabel(_hoverDetailPanel.transform, "", 24, FontStyle.Normal);
        _rightEnergyText.color = new Color(1f, 0.85f, 0.2f, 1f);
        _rightCostText = MakeLabel(_hoverDetailPanel.transform, "", 24, FontStyle.Normal);
        _rightCostText.color = new Color(0.3f, 0.9f, 0.45f, 1f);

        // Stat açıklama alanı (stat label click için)
        var descGo = new GameObject("OptionDesc", typeof(RectTransform));
        descGo.transform.SetParent(_hoverDetailPanel.transform, false);
        _optionDescText                   = descGo.AddComponent<Text>();
        _optionDescText.font              = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _optionDescText.fontSize          = 22;
        _optionDescText.color             = new Color(0.85f, 0.98f, 0.85f, 1f);
        _optionDescText.alignment         = TextAnchor.UpperLeft;
        _optionDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _optionDescText.verticalOverflow   = VerticalWrapMode.Overflow;
        var descLE = descGo.AddComponent<LayoutElement>();
        descLE.flexibleWidth   = 1f;
        descLE.preferredHeight = 160f;
    }

    // Sağ alt — bileşen listesi
    void BuildListPanel()
    {
        _listPanel = new GameObject("ListPanel", typeof(RectTransform));
        _listPanel.transform.SetParent(transform, false);
        _listPanel.AddComponent<Image>().color = new Color(0.04f, 0.04f, 0.08f, 0.95f);
        _listPanel.AddComponent<DeselectOnClick>();

        var r = (RectTransform)_listPanel.transform;
        r.anchorMin        = new Vector2(0.785f, 0.025f);
        r.anchorMax        = new Vector2(0.995f, 0.545f);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta        = Vector2.zero;

        var titleGo = new GameObject("Title", typeof(RectTransform));
        titleGo.transform.SetParent(_listPanel.transform, false);
        _popupTitle           = titleGo.AddComponent<Text>();
        _popupTitle.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _popupTitle.fontSize  = 34;
        _popupTitle.fontStyle = FontStyle.Bold;
        _popupTitle.color     = Color.white;
        _popupTitle.alignment = TextAnchor.MiddleCenter;
        var titleRect = (RectTransform)titleGo.transform;
        titleRect.anchorMin        = new Vector2(0f, 0.88f);
        titleRect.anchorMax        = new Vector2(1f, 1f);
        titleRect.anchoredPosition = Vector2.zero;
        titleRect.sizeDelta        = Vector2.zero;

        _popupContent = new GameObject("Content", typeof(RectTransform));
        _popupContent.transform.SetParent(_listPanel.transform, false);
        var contentRect = (RectTransform)_popupContent.transform;
        contentRect.anchorMin        = new Vector2(0f, 0f);
        contentRect.anchorMax        = new Vector2(1f, 0.86f);
        contentRect.pivot            = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta        = Vector2.zero;

        var vLayout = _popupContent.AddComponent<VerticalLayoutGroup>();
        vLayout.spacing                = 6f;
        vLayout.padding                = new RectOffset(12, 12, 8, 8);
        vLayout.childAlignment         = TextAnchor.UpperLeft;
        vLayout.childForceExpandWidth  = true;
        vLayout.childForceExpandHeight = false;
    }

    // =========================================================================
    // Detail Helpers
    // =========================================================================

    /// <summary>
    /// Tier satırı kaldırıldı; yeri boş bırakılmak yerine ENERJİ yüküne verildi.
    /// Enerji her yükseltme kararının gerçek kapısı — kaynak kadar sık bakılan
    /// sayı o, tier ise artık yok.
    /// </summary>
    static void FillBox(Text n, Text ty, Text ti, Text c, ComponentDefinition def)
    {
        if (def == null) return;
        n.text  = ComponentCatalog.DisplayName(def);
        ty.text = TypeLabel(def.componentType);
        ti.text = def.baseEnergyCost > 0f ? Loc.T("upgrade.baseEnergy", def.baseEnergyCost) : "";
        // Maliyet UpdateCostDisplay() tarafından ayrıca set edilir
        if (c != null) c.text = "";
    }

    static void ClearBox(Text n, Text ty, Text ti, Text c)
    {
        if (n == null) return;
        n.text = ty.text = ti.text = c.text = "";
    }

    // =========================================================================
    // UI Helpers
    // =========================================================================

    static GameObject CreateRow(Transform parent)
    {
        var go = new GameObject("Row", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var h = go.AddComponent<HorizontalLayoutGroup>();
        h.spacing                = 8f;
        h.childForceExpandWidth  = false;
        h.childForceExpandHeight = false;
        h.childAlignment         = TextAnchor.MiddleLeft;

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = 58f;
        le.flexibleWidth   = 1f;

        return go;
    }

    static Text MakeTextLabel(Transform parent, string text, int fontSize, TextAnchor alignment)
    {
        var go = new GameObject("Label", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var t = go.AddComponent<Text>();
        t.text      = text;
        t.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize  = fontSize;
        t.color     = Color.white;
        t.alignment = alignment;

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = fontSize + 8f;
        le.flexibleWidth   = 1f;

        return t;
    }

    // ── Arayüz sesleri ───────────────────────────────────────────────────────
    // Panel düğmelerinin hepsi AddButton'dan geçer ve varsayılan olarak
    // "komponent seçimi" sesini çalar. Sonucu olan işlemler (kurulum,
    // yükseltme, uzmanlaşma, silah satın alma, yetmeyen kaynak) kendi sesini
    // Voice ile çalar ve varsayılanı bastırır — aynı tıklamada iki ses olmaz,
    // ve sesi sonuç belirler: basılan düğme değil, olan şey.

    static bool s_clickVoiced;

    static void Voice(SfxId id)
    {
        Sfx.Ui(id);
        s_clickVoiced = true;
    }

    /// <summary>Başarı ya da ret sesi — "yetmedi" sessiz geçmesin.</summary>
    static void Voice(bool ok, SfxId onSuccess) => Voice(ok ? onSuccess : SfxId.UiDeny);

    static Button AddButton(Transform parent, string label, UnityAction onClick, float width = 80f)
    {
        var go = new GameObject($"Btn_{label}", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var img = go.AddComponent<Image>();
        img.color = new Color(0.18f, 0.38f, 0.75f, 1f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() =>
        {
            s_clickVoiced = false;
            onClick();
            if (!s_clickVoiced) Sfx.Ui(SfxId.UiComponent);
        });

        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth  = width;
        le.preferredHeight = 62f;

        AttachLabel(go.transform, label, 28);
        return btn;
    }

    /// <summary>
    /// <paramref name="id"/> yalnızca nesne adıdır — kutunun ekranda görünen
    /// başlığı her karede <see cref="UpdateStatBox"/>'tan gelir.
    /// </summary>
    static (RectTransform fill, Text txt) MakeStatBox(Transform parent, string id, Color bgColor, Color fillColor)
    {
        var boxGo = new GameObject(id + "Box", typeof(RectTransform));
        boxGo.transform.SetParent(parent, false);
        boxGo.AddComponent<Image>().color = bgColor;
        var boxLE           = boxGo.AddComponent<LayoutElement>();
        boxLE.preferredHeight = 62f;
        boxLE.flexibleWidth   = 1f;

        var fillGo = new GameObject("Fill", typeof(RectTransform));
        fillGo.transform.SetParent(boxGo.transform, false);
        fillGo.AddComponent<Image>().color = fillColor;
        var fillRT              = (RectTransform)fillGo.transform;
        fillRT.anchorMin        = new Vector2(0f, 0f);
        fillRT.anchorMax        = new Vector2(0f, 1f);
        fillRT.pivot            = new Vector2(0f, 0.5f);
        fillRT.anchoredPosition = Vector2.zero;
        fillRT.sizeDelta        = Vector2.zero;

        var txtGo = new GameObject("Txt", typeof(RectTransform));
        txtGo.transform.SetParent(boxGo.transform, false);
        var txt       = txtGo.AddComponent<Text>();
        txt.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize  = 18;
        txt.fontStyle = FontStyle.Bold;
        txt.color     = new Color(1f, 1f, 1f, 0.95f);
        txt.alignment = TextAnchor.MiddleLeft;
        var txtRT              = (RectTransform)txtGo.transform;
        txtRT.anchorMin        = Vector2.zero;
        txtRT.anchorMax        = Vector2.one;
        txtRT.anchoredPosition = new Vector2(6f, 0f);
        txtRT.sizeDelta        = new Vector2(-6f, 0f);

        return (fillRT, txt);
    }

    void UpdateStatBoxes()
    {
        var ps = _loadout != null ? _loadout.GetComponent<PlayerShip>() : null;

        // HP: tüm RepairUnit bileşenlerinin toplam tamir hızı
        float totalRepairRate = 0f;
        if (_loadout != null)
        {
            foreach (var ru in _loadout.GetComponentsInChildren<RepairUnitComponent>())
            {
                if (ru.IsOperational)
                    totalRepairRate += ru.repairRate * ru.GetMultiplier("repairRate");
            }
        }
        float hullHP  = ps != null ? ps.currentHullHP : 0f;
        float maxHull = ps != null ? ps.maxHullHP      : 1f;
        UpdateStatBox(_hpFill, _hpStatText, hullHP, maxHull, Loc.T("upgrade.box.hp"),
            totalRepairRate > 0f ? "+" + totalRepairRate.ToString("0.#", Loc.Culture) + "/s" : "");

        // Kalkan: tüm ShieldGenerator toplamı
        float totalShield = 0f, totalMaxShield = 0f, totalRecharge = 0f;
        if (_loadout != null)
        {
            foreach (var sg in _loadout.GetComponentsInChildren<ShieldGeneratorComponent>())
            {
                if (!sg.IsOperational) continue;
                totalShield    += sg.currentShield;
                totalMaxShield += sg.maxShield     * sg.GetMultiplier("maxShield");
                totalRecharge  += sg.rechargeRate  * sg.GetMultiplier("rechargeRate");
            }
        }
        UpdateStatBox(_shieldFill, _shieldStatText,
            totalShield, Mathf.Max(1f, totalMaxShield), Loc.T("upgrade.box.shield"),
            totalMaxShield > 0f
                ? (totalRecharge > 0f ? "+" + totalRecharge.ToString("0.#", Loc.Culture) + "/s" : "")
                : Loc.T("upgrade.box.none"));

        // Enerji
        float eCur = 0f, eMax = 1f, eProd = 0f;
        if (EnergyBus.Instance != null)
        {
            eCur  = EnergyBus.Instance.currentEnergy;
            eMax  = EnergyBus.Instance.maxEnergy;
            eProd = EnergyBus.Instance.TotalProduction;
        }
        UpdateStatBox(_energyFill, _energyStatText, eCur, eMax, Loc.T("upgrade.box.energy"),
            eProd > 0f ? "+" + eProd.ToString("0.#", Loc.Culture) + "/s" : "");
    }

    static void UpdateStatBox(RectTransform fill, Text lbl, float cur, float max, string name, string rate)
    {
        float ratio  = max > 0f ? Mathf.Clamp01(cur / max) : 0f;
        fill.anchorMax = new Vector2(ratio, 1f);
        fill.sizeDelta = Vector2.zero;
        string rateStr = string.IsNullOrEmpty(rate) ? "" : $"  ({rate})";
        lbl.text = $"{name}  {cur.ToString("0", Loc.Culture)}/{max.ToString("0", Loc.Culture)}{rateStr}";
    }

    static Text MakeLabel(Transform parent, string text, int fontSize, FontStyle style)
    {
        var go = new GameObject("Txt", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var t = go.AddComponent<Text>();
        t.text      = text;
        t.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize  = fontSize;
        t.fontStyle = style;
        t.color     = Color.white;
        t.alignment = TextAnchor.UpperLeft;

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = fontSize + 10f;
        le.flexibleWidth   = 1f;

        return t;
    }

    static Text AttachLabel(Transform parent, string text, int fontSize)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var t = go.AddComponent<Text>();
        t.text      = text;
        t.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize  = fontSize;
        t.color     = Color.white;
        t.alignment = TextAnchor.MiddleCenter;

        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;

        return t;
    }
}

// =============================================================================
// Yardımcı MonoBehaviour'lar
// =============================================================================

/// <summary>Katalog satırı hover → sağ paneli bileşen bilgisiyle doldurur.</summary>
[RequireComponent(typeof(Image))]
public class ComponentRowHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public ComponentDefinition def;

    public void OnPointerEnter(PointerEventData _) => UpgradeUI.Instance?.ShowDetail(def);
    public void OnPointerExit(PointerEventData _)  => UpgradeUI.Instance?.HideDetail();
    public void OnPointerClick(PointerEventData _)
    {
        Sfx.Ui(SfxId.UiComponent);
        UpgradeUI.Instance?.SelectCatalog(def);
    }
}

/// <summary>Stat upgrade etiketine tıklanınca açıklama gösterir (toggle).</summary>
public class StatLabelClick : MonoBehaviour, IPointerClickHandler
{
    public string statKey;
    public int    slotIndex;

    public void OnPointerClick(PointerEventData eventData)
    {
        Sfx.Ui(SfxId.UiComponent);
        UpgradeUI.Instance?.ShowStatDescription(statKey, slotIndex);
    }
}

/// <summary>Panel arka planına tıklanınca stat seçimini temizler.</summary>
public class DeselectOnClick : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
        UpgradeUI.Instance?.DeselectStat();
    }
}
