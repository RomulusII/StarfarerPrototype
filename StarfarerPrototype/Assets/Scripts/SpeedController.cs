using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Oyun hızını yönetir (duraklat / 1x / 3x / 10x).
/// Time.timeScale'i doğrudan ayarlar — tüm deltaTime tabanlı sistemler otomatik ölçeklenir.
///
/// İKİ AYRI DURAKLATMA var ve karıştırılmamalı:
///   - Sistem duraklatması (<see cref="Pause"/> / <see cref="Resume"/>): upgrade
///     ekranı, açılış menüsü, Game Over. Ekran kapanınca kendiliğinden biter.
///   - Oyuncunun duraklatması (<see cref="TogglePause"/>, HUD'daki ❚❚ düğmesi
///     ve P tuşu): oyuncu kaldırana kadar sürer. Upgrade ekranı açılıp
///     kapanınca oyun DURAKLI kalır — oyuncunun "dur" dediği an, başka bir
///     ekran kapandı diye kendiliğinden akmaya başlamamalı.
/// </summary>
public class SpeedController : MonoBehaviour
{
    public static SpeedController Instance { get; private set; }

    static readonly float[] Speeds = { 1f, 3f, 10f };

    int  _speedIndex = 0;
    bool _paused     = false;
    bool _userPaused = false;

    public float CurrentSpeed => Speeds[_speedIndex];

    /// <summary>Oyuncu HUD'dan duraklattı mı. Girdi kilidi bunu okur (bkz. PointerInput.Locked).</summary>
    public static bool UserPaused => Instance != null && Instance._userPaused;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        // Upgrade ekranı / menü açıkken P bir şey yapmaz: orada oyun zaten durmuş.
        var kb = Keyboard.current;
        if (kb != null && kb.pKey.wasPressedThisFrame && !_paused) { Sfx.Ui(SfxId.UiMenu); TogglePause(); }
    }

    // ── API ───────────────────────────────────────────────────────────────────

    /// <summary>Hız seçmek duraklatmayı da kaldırır — "1x"e basan oyuncu oyunun akmasını ister.</summary>
    public void SetSpeed(int index)
    {
        if (GameManager.IsGameOver) return;
        _speedIndex = Mathf.Clamp(index, 0, Speeds.Length - 1);
        _userPaused = false;
        if (!_paused) Apply();
        RefreshButtons();
    }

    /// <summary>Oyuncunun duraklatması — HUD düğmesi ve P tuşu.</summary>
    public void TogglePause()
    {
        if (GameManager.IsGameOver) return;
        _userPaused = !_userPaused;
        if (!_paused) Apply();
        RefreshButtons();
    }

    /// Pause başlarken çağır (UpgradeUI / GameOver)
    public void Pause()
    {
        _paused         = true;
        Time.timeScale  = 0f;
    }

    /// Pause biterken çağır
    public void Resume()
    {
        _paused = false;
        Apply();
    }

    /// Restart sonrası hızı 1x'e sıfırla
    public void Reset()
    {
        _speedIndex    = 0;
        _paused        = false;
        _userPaused    = false;
        Time.timeScale = 1f;
        RefreshButtons();
    }

    void Apply() => Time.timeScale = _userPaused ? 0f : Speeds[_speedIndex];

    // ── HUD butonları ─────────────────────────────────────────────────────────

    Button   _pauseButton;
    Button[] _buttons;

    static readonly Color ColOn    = new Color(0.20f, 0.65f, 0.30f);
    static readonly Color ColOff   = new Color(0.15f, 0.18f, 0.22f);
    static readonly Color ColPause = new Color(0.80f, 0.55f, 0.12f);

    public void RegisterButtons(Button pause, Button[] speeds)
    {
        _pauseButton = pause;
        _buttons     = speeds;
        RefreshButtons();
    }

    void RefreshButtons()
    {
        if (_buttons == null) return;

        // Duraklıyken hiçbir hız yanmaz: yanan düğme "şu an olan" şeyi gösterir.
        for (int i = 0; i < _buttons.Length; i++)
        {
            var img = _buttons[i].GetComponent<Image>();
            if (img != null) img.color = !_userPaused && i == _speedIndex ? ColOn : ColOff;
        }

        if (_pauseButton != null)
        {
            var img = _pauseButton.GetComponent<Image>();
            if (img != null) img.color = _userPaused ? ColPause : ColOff;
        }
    }
}
