using UnityEngine;

/// <summary>
/// Sahte oyuncunun BOOST kararı. Pilot nişan alır, alışverişçi satın alır,
/// bu sınıf yalnızca boost düğmesine basar — gerçek oyuncunun bastığı
/// <see cref="BoostController.Toggle"/> yolundan, yani mod geçişleri
/// insan oturumlarıyla aynı <c>boost</c> olayını yazar.
///
/// Uzun süre sahte oyuncu boost'a HİÇ basmıyordu. Oysa boost hasarı ×2 ile
/// ×1/3 arasında, kalkan şarjını ×3 ile 0 arasında oynatıyor: ölçülen her
/// TTK ve hayatta kalma sayısı, oyunda var olan bir aracı hiç kullanmayan
/// bir oyuncuya aitti.
///
/// POLİTİKA — iki eşikli (histerezis), çünkü tek eşik kalkan tam sınırdayken
/// her değerlendirmede modu açıp kapatırdı:
///
///   Kalkan oranı &lt; 0.35           → KALKAN boost'u (dolarken ateş zayıf)
///   Kalkan boost açık, oran ≥ 0.85  → kapat
///   Oran ≥ 0.95 ve sahada ≥ 4 düşman (ya da boss) → SİLAH boost'u
///   Silah boost açık, oran &lt; 0.60 ya da saha boş → kapat
///
/// Bu bir TAHMİN, ölçülmüş bir insan politikası değil — insan oturumlarında
/// boost olayı var ama nasıl kullanıldığı henüz ölçülmedi. Ölçüm için
/// <c>--boost yok</c> eski davranışı (hiç basmamak) verir; ikisi yan yana
/// koşulup boost'un kendisinin ne kadar oynattığı ölçülebilir.
///
/// Lazerle SİLAH boost'u kullanılmaz: lazer enerjisini ×3 yakar ve
/// jeneratörü yetmeyen bir sahte oyuncuda silahı susturup ölçümü bozardı.
/// </summary>
public class SimBooster : MonoBehaviour
{
    const float EvalInterval      = 0.5f;
    const float ShieldBoostOn     = 0.35f;
    const float ShieldBoostOff    = 0.85f;
    const float WeaponBoostOn     = 0.95f;
    const float WeaponBoostOff    = 0.60f;
    const int   WeaponBoostCrowd  = 4;

    WeaponController _weapon;
    float _nextEval;

    void Update()
    {
        if (!SimRuntime.Config.useBoost) return;
        if (UpgradeUI.IsPaused) return;
        if (Time.time < _nextEval) return;
        _nextEval = Time.time + EvalInterval;

        if (_weapon == null) _weapon = FindFirstObjectByType<WeaponController>();

        float max = ShieldGeneratorComponent.GetTotalMaxShield();
        if (max <= 0f)
        {
            // Kalkan yoksa ne kalkan boost'unun ne silah boost'unun (kalkan
            // şarjını durdurur, ama durduracak şarj yok) bir anlamı var.
            SetMode(BoostMode.None);
            return;
        }

        float ratio = ShieldGeneratorComponent.GetTotalShield() / max;
        var   mode  = BoostController.Mode;

        switch (mode)
        {
            case BoostMode.Shield:
                if (ratio >= ShieldBoostOff) SetMode(BoostMode.None);
                return;

            case BoostMode.Weapon:
                if (ratio < ShieldBoostOn)       SetMode(BoostMode.Shield);
                else if (ratio < WeaponBoostOff) SetMode(BoostMode.None);
                else if (!Crowded())             SetMode(BoostMode.None);
                return;

            default:
                if (ratio < ShieldBoostOn) { SetMode(BoostMode.Shield); return; }
                if (ratio >= WeaponBoostOn && CanWeaponBoost() && Crowded())
                    SetMode(BoostMode.Weapon);
                return;
        }
    }

    bool CanWeaponBoost() => _weapon != null && _weapon.weaponType != WeaponType.Laser;

    static bool Crowded()
    {
        if (FindFirstObjectByType<BossShip>() != null) return true;
        return FindObjectsByType<EnemyBot>(FindObjectsSortMode.None).Length >= WeaponBoostCrowd;
    }

    /// <summary>Toggle bir anahtar: istenen moda geçmek için gerekiyorsa basar.</summary>
    static void SetMode(BoostMode target)
    {
        if (BoostController.Mode == target) return;
        // None'a dönmek = açık olan moda tekrar basmak.
        BoostController.Toggle(target == BoostMode.None ? BoostController.Mode : target);
    }
}
