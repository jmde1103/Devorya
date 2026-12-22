using UnityEngine;

// A single effect owns its atlas frames and restores only clocks it changed.
[RequireComponent(typeof(SpriteRenderer))]
public sealed class PixelHitEffect : MonoBehaviour
{
    [SerializeField, InspectorName("타격 시트")] Texture2D sheet;
    [SerializeField, InspectorName("초당 프레임"), Range(20, 60)] int fps = 50;
    [SerializeField, InspectorName("슬로우 배율"), Range(.05f, 1f)] float slowScale = .25f;
    [SerializeField, InspectorName("슬로우 시간"), Min(0)] float slowSeconds = .09f;
    [SerializeField, InspectorName("연속 타격 간격"), Min(0)] float spacing = .12f;
    [SerializeField, InspectorName("최대 연속 타격 시간"), Min(0)] float sequenceLimit = .42f;
    [SerializeField, InspectorName("발사 시간"), Min(.15f)] float launchSeconds = .42f;
    internal float Gap(int count) => Mathf.Min(spacing, sequenceLimit / Mathf.Max(1, count-1));

    static readonly System.Random Variants = new System.Random();
    SpriteRenderer view;
    Sprite frame;
    int row, last = -1;
    float age, stopAt, baseFixed, writtenFixed, writtenScale;
    bool started, ownsClock, attempted;
    BossSlamCaptureFeedback.Flight flight;

    internal static PixelHitEffect Load(bool slam)
    {
        var asset = Resources.Load<GameObject>(slam ? "DevoryaHit112" : "DevoryaHit64");
        var fx = asset ? asset.GetComponent<PixelHitEffect>() : null;
        if (fx && fx.sheet && fx.sheet.width == (slam ? 1792 : 1024) &&
            fx.sheet.height == (slam ? 560 : 320)) return fx;
        Debug.LogWarning("[PixelHit] Missing prefab or invalid sheet. Check texture import size.");
        return null;
    }

    internal bool HoldingImpact => ownsClock && Time.timeScale > 0f && age < stopAt;

    public static PixelHitEffect Strike(Piece target, Vector3 point, bool slow)
    {
        try
        {
            var asset = Load(false);
            if (!asset || !target) return null;
            var fx = Instantiate(asset, point, Quaternion.identity, target.transform.parent);
            fx.transform.localScale = asset.transform.localScale;
            fx.gameObject.layer = target.gameObject.layer;
            fx.Begin(Variants.Next(5), 0, slow && Mathf.Approximately(Time.timeScale, 1f), 0, null);
            return fx;
        }
        catch (System.Exception ex) { Debug.LogException(ex); return null; }
    }

    internal void Begin(int variant, float delay, bool slow, float extra,
        BossSlamCaptureFeedback.Flight copy)
    {
        flight = copy;
        view = GetComponent<SpriteRenderer>();
        row = variant;
        age = -delay;
        stopAt = slow && slowSeconds > 0 ? slowSeconds + extra : 0;
        started = true;
        Tick();
    }

    void Start()
    {
        if (!started) Begin(Variants.Next(5), 0, false, 0, null);
    }

    void Update()
    {
        if (!started) return;
        if (ownsClock && !Mathf.Approximately(Time.timeScale, writtenScale)) ReleaseClock();
        if (Time.timeScale <= 0f) return;
        age += Time.unscaledDeltaTime;
        Tick();
    }

    void Tick()
    {
        if (!view || !sheet) { Destroy(gameObject); return; }
        // Landing feedback has priority. Never overwrite another time owner.
        if (!attempted && age >= 0 && age < stopAt && slowScale < 1f &&
            Mathf.Approximately(Time.timeScale, 1f))
        {
            attempted = ownsClock = true;
            writtenScale = Mathf.Clamp(slowScale, .05f, 1f);
            baseFixed = Time.fixedDeltaTime;
            writtenFixed = baseFixed * writtenScale;
            Time.timeScale = writtenScale;
            Time.fixedDeltaTime = writtenFixed;
        }
        if (age >= stopAt) ReleaseClock();

        int index = 4 + Mathf.FloorToInt(age * Mathf.Max(1, fps));
        view.enabled = index >= 0 && index < 16;
        if (view.enabled && index != last)
        {
            int cell = sheet.width / 16;
            var rect = new Rect(index * cell, (4-row) * cell, cell, cell);
            var next = Sprite.Create(sheet, rect, new Vector2(.5f,.5f), 64f, 0, SpriteMeshType.FullRect);
            view.sprite = next;
            if (frame) Destroy(frame);
            frame = next;
            last = index;
        }

        bool flying = flight != null && flight.Animate(age, Mathf.Max(.15f, launchSeconds));
        if (index >= 16 && !flying && age >= stopAt) Destroy(gameObject);
    }

    void ReleaseClock()
    {
        if (!ownsClock) return;
        ownsClock = false;
        if (Mathf.Approximately(Time.timeScale, writtenScale)) Time.timeScale = 1f;
        if (Mathf.Approximately(Time.fixedDeltaTime, writtenFixed)) Time.fixedDeltaTime = baseFixed;
    }

    void OnDisable()
    {
        ReleaseClock();
        if (started) Destroy(gameObject);
    }

    void OnDestroy()
    {
        ReleaseClock();
        if (frame) Destroy(frame);
        flight?.Dispose();
    }
}
