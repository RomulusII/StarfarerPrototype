using System;

/// <summary>
/// Düşman tarafı hasar atfı: oyuncuya gelen hasarı HANGİ geminin verdiği.
/// Oyuncu tarafındaki <see cref="DamageSource"/>'un eşi.
///
/// Tehdit formülünün ikinci terimi — "o geminin oyuncuya verdiği hasar" —
/// bunsuz ölçülemiyordu: <c>player_damage</c> hasarı yazıyor ama kimden
/// geldiğini yazmıyordu. Mermi, bomba ve ışın doğduğu geminin tipini ve
/// tier'ını taşır; hasarı uygularken bu kapsamı açar, oyuncu tarafındaki
/// olay (<c>player_damage</c>, <c>component_damage</c>) onu okur.
///
/// Kapsam iç içe açılabilir ve kapanınca öncekine döner. Tek iş parçacığı —
/// bütün hasar ana döngüde uygulanıyor.
/// </summary>
public static class EnemyDamageSource
{
    /// <summary>Asteroit çarpması — bir düşman değil ama oyuncuya hasar veriyor.</summary>
    public const string Asteroid = "asteroit";

    public static string Tip  { get; private set; }
    public static int    Tier { get; private set; }

    /// <summary>Kapsam yokken yazılan değer — atıfsız bir hasar yolu kaldıysa log'da görünsün.</summary>
    public static string TipOrUnknown => string.IsNullOrEmpty(Tip) ? "?" : Tip;

    public static Scope From(string tip, int tier)
    {
        var s = new Scope(Tip, Tier);
        Tip  = tip;
        Tier = tier;
        return s;
    }

    /// <summary>Boss'un tip adı — normal tiplerle çakışmasın diye önekli.</summary>
    public static string BossTip(BossShipData data) =>
        data != null ? "boss:" + data.name : "boss";

    public readonly struct Scope : IDisposable
    {
        readonly string _prevTip;
        readonly int    _prevTier;
        public Scope(string tip, int tier) { _prevTip = tip; _prevTier = tier; }
        public void Dispose() { Tip = _prevTip; Tier = _prevTier; }
    }
}
