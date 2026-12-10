using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ses efektlerinin çalıcısı. Kendini ilk istekte kurar (sahnede durmaz),
/// sahne yeniden yüklense de yaşar. Kurallar:
///
/// - **Kare başına birleştirme.** Aynı karede aynı sesten n istek gelirse TEK
///   ses çalar, biraz daha gür (1 + 0.3·log2 n, en fazla ×1.6). Lv95 cümbüşünde
///   aynı karede ölen yirmi Swarm yirmi patlama değil bir gür patlamadır.
/// - **Gerçek zamanlı aralık ve kopya tavanı** (<see cref="SfxDef.MinInterval"/>,
///   <see cref="SfxDef.MaxVoices"/>). Oyun hızı 10x'te olaylar on kat sıklaşır
///   ama sınırlar duvar saatiyle ölçüldüğü için ses yoğunluğu aynı kalır. Perde
///   hızla değişmez: 10x'te de patlama patlama gibi duyulur.
/// - **24 kaynaklık havuz, öncelikle çalma.** Havuz doluysa önceliği en düşük
///   (eşitse en eski) ses susar; yeni ses ondan da önemsizse hiç çalmaz.
/// - **Ekran dışı çalmaz** (<see cref="SfxDef.Anywhere"/> hariç; onlar
///   <see cref="SfxDef.OffscreenGain"/> düzeyinde, uzaklaştıkça daha da kısık
///   çalar). Kamera uzaklaştıkça dünya sesleri kısılır.
/// - **Konum:** ses ekranın ortasından kenarına doğru %70'e iner, sağ-sol
///   kanalı ekrandaki X'ten gelir. Döngüler de buna her kare uyar.
/// - **Kalabalık kısması:** aynı anda çalan dünya sesi arttıkça her biri
///   kısılır, toplam gürlük patlamaz.
/// - Oyun duraklayınca döngüler durur; arayüz sesleri her zaman çalar.
///
/// Konumsal ses (3D) yok: oyun 2D, kaynaklar 2D ve pan elle verilir.
/// </summary>
public class SfxManager : MonoBehaviour
{
    const int   PoolSize      = 24;
    const float LoopFadeIn    = 0.05f;
    const float LoopFadeOut   = 0.08f;
    const float ViewMargin    = 0.08f;   // ekran kenarından bu kadar dışarısı hâlâ "görünür"
    const float PanWidth      = 1.2f;
    const float MaxPan        = 0.7f;
    const float FarZoomVolume = 0.55f;   // en uzak kadrajda dünya seslerinin düzeyi
    const float EdgeVolume    = 0.70f;   // ekran kenarında, ortaya göre
    const float OffscreenFalloff = 1.0f; // ekran dışında, kenardan her yarım ekran için ×1/(1+f)
    const int   CrowdFree     = 6;       // bu sayıya kadar kısma yok

    static SfxManager _instance;
    static bool       _disabled;

    // ── Kurulum ───────────────────────────────────────────────────────────────

    /// <summary>Yöneticiyi döndürür, yoksa kurar. Simülasyonda ve batchmode'da null.</summary>
    public static SfxManager Get()
    {
        if (_instance != null) return _instance;
        if (_disabled) return null;
        if (Application.isBatchMode || SimRuntime.Active) { _disabled = true; return null; }

        var go = new GameObject("Sfx");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<SfxManager>();
        return _instance;
    }

    struct Voice
    {
        public AudioSource Src;
        public int   Id;        // -1 = boş
        public int   Priority;
        public float Started;   // gerçek zaman
        public bool  Ui;
    }

    struct Pending
    {
        public int     Count;
        public Vector2 Pos;
        public float   Size;
        public float   Gain;    // çağıranın ses çarpanı — aynı karedeki isteklerin en yükseği
        public float   Pan;
        public float   Dist;    // ekran merkezine uzaklık — en yakın istek temsil eder
        public float   PosGain; // konumdan gelen kısma (en yakın isteğin)
        public bool    Ui;
    }

    Voice[]        _voices;
    AudioClip[][]  _clips;
    int[]          _lastVariant;
    float[]        _lastPlayed;
    Pending[]      _pending;
    readonly List<int>     _dirty = new();
    readonly List<SfxLoop> _loops = new();
    Camera _cam;

    void Awake()
    {
        int n = SfxTable.Count;
        _clips       = new AudioClip[n][];
        _lastVariant = new int[n];
        _lastPlayed  = new float[n];
        _pending     = new Pending[n];

        var tmp = new List<AudioClip>(8);
        for (int i = 0; i < n; i++)
        {
            tmp.Clear();
            string file = SfxTable.Get((SfxId)i).File;
            for (int v = 0; v < 16; v++)
            {
                var c = Resources.Load<AudioClip>($"Sfx/{file}_{v}");
                if (c == null) break;
                tmp.Add(c);
            }
            if (tmp.Count == 0) Debug.LogWarning($"[Sfx] Ses dosyası yok: Resources/Sfx/{file}_0");
            _clips[i]       = tmp.ToArray();
            _lastVariant[i] = -1;
            _lastPlayed[i]  = -999f;
        }

        _voices = new Voice[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake  = false;
            src.spatialBlend = 0f;
            src.loop         = false;
            _voices[i] = new Voice { Src = src, Id = -1 };
        }
    }

    // ── İstek ─────────────────────────────────────────────────────────────────

    internal void Request(SfxId id, Vector2 pos, float size, bool ui, float gain)
    {
        int i = (int)id;
        var def = SfxTable.Get(id);

        float pan = 0f, dist = 0f, posGain = 1f;
        if (!ui)
        {
            if (!Cam()) return;
            if (!Place(pos, def, out pan, out dist, out posGain)) return;
        }

        ref var p = ref _pending[i];
        if (p.Count == 0)
        {
            _dirty.Add(i);
            p.Pos = pos; p.Size = size; p.Gain = gain; p.Pan = pan; p.Dist = dist; p.PosGain = posGain; p.Ui = ui;
        }
        else
        {
            if (size > p.Size) p.Size = size;
            if (gain > p.Gain) p.Gain = gain;
            if (dist < p.Dist) { p.Pos = pos; p.Pan = pan; p.Dist = dist; p.PosGain = posGain; }
        }
        p.Count++;
    }

    /// <summary>
    /// Dünyadaki noktanın sağ-sol kanalı ve düzeyi. Uzaklık ekranın ortasından
    /// kenarına 0 → 1 (kare ölçü: köşe de kenar sayılır), dışarısı 1'in üstü.
    /// Uyarı sesleri (oyuncunun kendi gemisinin durumu) konumdan kısılmaz.
    /// false = çalınmaz (ekran dışı ve <see cref="SfxDef.Anywhere"/> değil).
    /// </summary>
    bool Place(Vector2 pos, in SfxDef def, out float pan, out float dist, out float gain)
    {
        Vector3 vp = _cam.WorldToViewportPoint(pos);
        bool visible = vp.x > -ViewMargin && vp.x < 1f + ViewMargin &&
                       vp.y > -ViewMargin && vp.y < 1f + ViewMargin;
        pan  = Mathf.Clamp((vp.x - 0.5f) * PanWidth, -MaxPan, MaxPan);
        dist = Mathf.Max(Mathf.Abs(vp.x - 0.5f), Mathf.Abs(vp.y - 0.5f)) * 2f;
        gain = 1f;
        if (!visible && !def.Anywhere) return false;
        if (def.Bus == SfxBus.Alert) return true;

        gain = Mathf.Lerp(1f, EdgeVolume, Mathf.Clamp01(dist));
        if (!visible) gain *= def.OffscreenGain / (1f + OffscreenFalloff * (dist - 1f));
        return true;
    }

    internal SfxLoop StartLoop(SfxId id, GameObject host)
    {
        var clips = _clips[(int)id];
        if (clips.Length == 0) return null;

        // Kopya tavanı döngülerde de geçerli: dört lazer turreti aynı anda
        // yanınca dört kaynak üst üste binip gürlüğü katlamasın.
        int same = 0;
        foreach (var l in _loops) if (l.Id == id && l.Host != null) same++;
        if (same >= SfxTable.Get(id).MaxVoices) return null;

        var src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake  = false;
        src.spatialBlend = 0f;
        src.loop         = true;
        src.clip         = clips[0];
        src.volume       = 0f;
        src.Play();

        var loop = new SfxLoop { Id = id, Host = host, Source = src, Fade = 0f };
        _loops.Add(loop);
        return loop;
    }

    // ── Kare sonu ─────────────────────────────────────────────────────────────

    void LateUpdate()
    {
        float now = Time.unscaledTime;
        float master = Sfx.Volume;

        if (_dirty.Count > 0)
        {
            int crowd = CountWorldVoices();
            foreach (int i in _dirty)
            {
                var p = _pending[i];
                _pending[i] = default;
                if (master > 0f) Flush((SfxId)i, p, now, master, ref crowd);
            }
            _dirty.Clear();
        }

        UpdateLoops(master);
    }

    void Flush(SfxId id, Pending p, float now, float master, ref int crowd)
    {
        int i = (int)id;
        var def = SfxTable.Get(id);
        var clips = _clips[i];
        if (clips.Length == 0) return;
        if (now - _lastPlayed[i] < def.MinInterval) return;

        int slot = PickVoice(i, def, now);
        if (slot < 0) return;

        // Varyant: bir önceki çalınan hariç rastgele
        int v = 0;
        if (clips.Length > 1)
        {
            int last = _lastVariant[i];
            if (last < 0) v = Sfx.Rng.Next(clips.Length);
            else { v = Sfx.Rng.Next(clips.Length - 1); if (v >= last) v++; }
        }
        _lastVariant[i] = v;
        _lastPlayed[i]  = now;

        float size  = Mathf.Clamp(p.Size, 0.3f, 3f);
        float vol   = def.Volume * master * Mathf.Clamp01(p.Gain);
        vol *= Mathf.Min(1.6f, 1f + 0.3f * Mathf.Log(p.Count, 2f));
        vol *= Mathf.Clamp(0.6f + 0.4f * size, 0.5f, 1.4f);

        if (!p.Ui)
        {
            vol *= p.PosGain;
            vol *= Mathf.Lerp(1f, FarZoomVolume, CameraController.ZoomOrani);
            if (def.Priority < 90 && crowd > CrowdFree)
                vol *= Mathf.Sqrt((float)CrowdFree / crowd);
        }

        float pitch = 1f + ((float)Sfx.Rng.NextDouble() * 2f - 1f) * def.PitchJitter;
        pitch *= Mathf.Clamp(Mathf.Pow(size, -0.2f), 0.8f, 1.2f);

        ref var voice = ref _voices[slot];
        var src = voice.Src;
        src.Stop();
        src.clip      = clips[v];
        src.volume    = Mathf.Clamp01(vol);
        src.pitch     = pitch;
        src.panStereo = p.Ui ? 0f : p.Pan;
        src.priority  = 128 - def.Priority;   // Unity: 0 en önemli
        src.Play();

        voice.Id       = i;
        voice.Priority = def.Priority;
        voice.Started  = now;
        voice.Ui       = p.Ui;
        if (!p.Ui) crowd++;
    }

    /// <summary>
    /// Kopya tavanı dolmuşsa aynı sesin en eskisi; değilse boş kaynak; o da
    /// yoksa kendisinden önemsiz en düşük öncelikli ses. -1 = çalınmaz.
    /// </summary>
    int PickVoice(int id, SfxDef def, float now)
    {
        int same = 0, oldestSame = -1, free = -1, victim = -1;
        for (int k = 0; k < _voices.Length; k++)
        {
            ref var v = ref _voices[k];
            if (v.Id >= 0 && !v.Src.isPlaying) v.Id = -1;
            if (v.Id < 0) { if (free < 0) free = k; continue; }

            if (v.Id == id)
            {
                same++;
                if (oldestSame < 0 || v.Started < _voices[oldestSame].Started) oldestSame = k;
            }
            if (v.Priority <= def.Priority &&
                (victim < 0 || v.Priority < _voices[victim].Priority ||
                 (v.Priority == _voices[victim].Priority && v.Started < _voices[victim].Started)))
                victim = k;
        }
        if (same >= def.MaxVoices) return oldestSame;
        if (free >= 0) return free;
        return victim;
    }

    int CountWorldVoices()
    {
        int n = 0;
        foreach (var v in _voices)
            if (v.Id >= 0 && !v.Ui && v.Src.isPlaying) n++;
        return n;
    }

    // ── Döngüler ──────────────────────────────────────────────────────────────

    void UpdateLoops(float master)
    {
        float dt = Time.unscaledDeltaTime;
        bool paused = Time.timeScale <= 0f;

        for (int k = _loops.Count - 1; k >= 0; k--)
        {
            var l = _loops[k];
            bool alive = l.Host != null && l.Host.activeInHierarchy;

            l.Fade = alive
                ? Mathf.MoveTowards(l.Fade, 1f, dt / LoopFadeIn)
                : Mathf.MoveTowards(l.Fade, 0f, dt / LoopFadeOut);

            if (!alive && l.Fade <= 0f)
            {
                l.Released = true;
                Destroy(l.Source);
                _loops.RemoveAt(k);
                continue;
            }

            var def = SfxTable.Get(l.Id);
            // Konum her kare: kamera kayınca ya da gemi dönünce kanal ve düzey izler.
            // Host gittiyse son değerler kalır (solma sürerken).
            if (alive && Cam())
            {
                l.PosGain = Place(l.Host.transform.position, def, out float pan, out _, out float g) ? g : 0f;
                l.PosGain *= Mathf.Lerp(1f, FarZoomVolume, CameraController.ZoomOrani);
                l.Source.panStereo = pan;
            }
            l.Source.volume = Mathf.Clamp01(def.Volume * l.Volume * master * l.Fade * l.PosGain);
            l.Source.pitch  = Mathf.Max(0.05f, l.Pitch);   // WebGL yalnızca pozitif perde çalar

            if (paused && l.Source.isPlaying)        l.Source.Pause();
            else if (!paused && !l.Source.isPlaying) l.Source.UnPause();
        }
    }

    bool Cam()
    {
        if (_cam == null) _cam = Camera.main;
        return _cam != null;
    }
}
