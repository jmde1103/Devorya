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
    [SerializeField, InspectorName("히트스톱 시간 (초)"), Range(0f,.12f)]
    float hitStopSeconds = .05f;

    // One local clock per attack. All copies see the same impact frame regardless of Update order.
    internal sealed class ContactClock
    {
        readonly Spine.Unity.SkeletonAnimation actor;
        readonly float gap, duration;
        readonly int count;
        Spine.TrackEntry frozen;
        float savedSpeed, remaining;
        int next = 1, frameIndex, users;
        internal float Elapsed { get; private set; }
        internal bool Stopped => remaining > 0f;

        internal ContactClock(Spine.Unity.SkeletonAnimation actor, int count, float gap, float seconds)
        {
            this.actor = actor;
            this.count = count;
            this.gap = gap;
            duration = Mathf.Clamp(seconds, 0f, .12f);
            frameIndex = Time.frameCount;
        }

        internal void Join()
        {
            if (++users == 1) Freeze();
        }

        void Freeze()
        {
            remaining = duration;
            if (!Stopped || !actor || !actor.isActiveAndEnabled) return;
            var state = actor.AnimationState?.GetTrack(0);
            if (state == null || state.TimeScale <= 0f) return;
            savedSpeed = state.TimeScale;
            frozen = state;
            state.TimeScale = 0f;
        }

        void Resume()
        {
            if (frozen != null && actor && actor.AnimationState?.GetTrack(0) == frozen && frozen.TimeScale == 0f)
                frozen.TimeScale = savedSpeed;
            frozen = null;
            remaining = 0f;
        }

        internal void Leave()
        {
            if (--users == 0) Resume();
        }

        internal void Advance()
        {
            if (frameIndex == Time.frameCount) return;
            frameIndex = Time.frameCount;
            float dt = Time.unscaledDeltaTime;
            if (Stopped)
            {
                remaining -= dt;
                if (Stopped) return;
                dt = -remaining;
                Resume();
            }
            Elapsed += dt;
            if (gap > 0f && next < count && Elapsed >= next * gap)
            {
                Elapsed = next * gap;
                next++;
                Freeze();
            }
        }
    }

    ContactClock contact;
    float offset;
    internal bool InHitStop => contact != null && contact.Stopped;
    internal ContactClock NewClock(Spine.Unity.SkeletonAnimation actor, int count, float gap)
    {
        // Cap the extra freeze time for a full 3x3 slam.
        return new ContactClock(actor, count, gap, Mathf.Min(hitStopSeconds, .24f / Mathf.Max(1, count)));
    }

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

    internal bool HoldingImpact => InHitStop || (ownsClock && age < stopAt);

    public static PixelHitEffect Strike(Piece target, Vector3 point, bool slow)
    {
        try
        {
            var asset = Load(false);
            if (!asset || !target) return null;
            var fx = Instantiate(asset, point, Quaternion.identity, target.transform.parent);
            fx.transform.localScale = asset.transform.localScale;
            fx.gameObject.layer = target.gameObject.layer;
            var visual = target.GetComponent<PieceVisualController>();
            Spine.Unity.SkeletonAnimation actor = null;
            if (visual) visual.GetFadeBody(out actor);
            bool standard = slow && Mathf.Approximately(Time.timeScale, 1f);
            fx.Begin(Variants.Next(5), 0, standard, 0, null,
                standard ? fx.NewClock(actor, 1, 0f) : null);
            return fx;
        }
        catch (System.Exception ex) { Debug.LogException(ex); return null; }
    }

    internal void Begin(int variant, float delay, bool slow, float extra,
        BossSlamCaptureFeedback.Flight copy, ContactClock clock = null)
    {
        contact = clock;
        offset = delay;
        contact?.Join();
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
        if (contact != null)
        {
            contact.Advance();
            age = contact.Elapsed - offset;
        }
        else age += Time.unscaledDeltaTime;
        Tick();
    }

    void Tick()
    {
        if (!view || !sheet) { Destroy(gameObject); return; }
        // Landing feedback has priority. Never overwrite another time owner.
        if (!InHitStop && !attempted && age >= 0 && age < stopAt && slowScale < 1f &&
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

    void LateUpdate()
    {
        flight?.SyncDepth();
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
        contact?.Leave();
        contact = null;
        ReleaseClock();
        if (started) Destroy(gameObject);
    }

    void OnDestroy()
    {
        contact?.Leave();
        contact = null;
        ReleaseClock();
        if (frame) Destroy(frame);
        flight?.Dispose();
    }
}
