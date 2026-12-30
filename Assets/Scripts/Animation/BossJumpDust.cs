using UnityEngine;
using UnityEngine.SceneManagement;
using Spine.Unity;

// DEVORYA | Jellu jump dust. Can also be played at an explicit ground position.
// Standalone Spine listener or explicit controller timing, never both.
[DisallowMultipleComponent]
[DefaultExecutionOrder(500)]
public sealed class BossJumpDust : MonoBehaviour
{
    [Header("Spine | normal jump only")]
    [SerializeField] bool listenToSpine = true;
    [SerializeField] BossSpineAnimationController animationSource;
    [SerializeField] Transform groundRoot;
    [SerializeField] Renderer sortingSource;
    [SerializeField] string takeoffEvent = "Takeoff";
    [SerializeField] string impactEvent = "Impact";
    [SerializeField] bool emitTakeoff = true;
    [SerializeField] bool emitLanding = true;

    [Header("Appearance | white preserves the baked sand palette")]
    [SerializeField] Color tint = Color.white;
    [SerializeField, Min(0.01f)] float takeoffSize = 1f;
    [SerializeField, Min(0.01f)] float landingSize = 1f;
    [SerializeField, Min(0.01f)] float speed = 1f;
    [SerializeField] Vector2 groundOffset;
    [SerializeField, Min(1)] int sortingGap = 1;

    [Header("Point-filtered sheets | 8 columns, 256 x 176 per cell")]
    [SerializeField] Texture2D takeoffBack;
    [SerializeField] Texture2D takeoffFront;
    [SerializeField] Texture2D landingBack;
    [SerializeField] Texture2D landingFront;
    [SerializeField] Material spriteUnlit;
    const float FramesPerSecond = 60f;
    const int W = 256, H = 176, Columns = 8, Ppu = 64;

    sealed class Burst
    {
        public Transform anchor;
        public readonly SpriteRenderer[] layers = new SpriteRenderer[2];
        public Sprite[,] frames;
        public double start;
        public int last = -1;
        public bool playing;
    }

    Burst takeoff, landing;
    Spine.AnimationState state;
    SkeletonAnimation skeleton;
    bool pendingLanding, lifted, landed;
    Vector3 origin;
    Transform Ground => groundRoot != null ? groundRoot : transform;

    void Awake()
    {
        if (animationSource == null)
            animationSource = GetComponentInParent<BossSpineAnimationController>();
        var move = GetComponentInParent<BossMovementController>();
        if (groundRoot == null && move != null) groundRoot = move.MovementRoot;
        if (groundRoot == null && animationSource != null) groundRoot = animationSource.transform;
        if (sortingSource == null && animationSource != null)
            sortingSource = animationSource.GetComponent<MeshRenderer>();
        if (!Valid(takeoffBack,40) || !Valid(takeoffFront,40) ||
            !Valid(landingBack,48) || !Valid(landingFront,48))
        {
            Debug.LogError("BossJumpDust: check sheet sizes, max size 2048 and NPOT None.", this);
            enabled = false;
            return;
        }
        takeoff = Build("Takeoff", takeoffBack, takeoffFront, 40);
        landing = Build("Landing", landingBack, landingFront, 48);
    }

    static bool Valid(Texture2D tex, int n) =>
        tex != null && tex.width == W * Columns && tex.height == H * (n / Columns);

    Burst Build(string label, Texture2D back, Texture2D front, int count)
    {
        var burst = new Burst { frames = new Sprite[2,count] };
        var anchor = new GameObject("Boss dust | " + label);
        if (gameObject.scene.IsValid() && anchor.scene != gameObject.scene && gameObject.scene.isLoaded)
            SceneManager.MoveGameObjectToScene(anchor,gameObject.scene);
        burst.anchor = anchor.transform;
        for (int l = 0; l < 2; ++l)
        {
            var go = new GameObject(l == 0 ? "Back" : "Front");
            go.transform.SetParent(burst.anchor, false);
            go.layer = sortingSource != null ? sortingSource.gameObject.layer : gameObject.layer;
            var sr = go.AddComponent<SpriteRenderer>();
            burst.layers[l] = sr;
            if (spriteUnlit != null) sr.sharedMaterial = spriteUnlit;
            var tex = l == 0 ? back : front;
            for (int i = 0; i < count; ++i)
            {
                var rect = new Rect(i % Columns * W, tex.height - (1 + i / Columns) * H, W, H);
                burst.frames[l,i] = Sprite.Create(tex,rect,new Vector2(.5f,.5f),Ppu,0,SpriteMeshType.FullRect);
            }
        }
        anchor.SetActive(false);
        return burst;
    }

    void OnEnable()
    {
        origin = Ground.position;
        lifted = landed = pendingLanding = false;
        Bind();
    }

    // Movement and Slam share a single player and supply the resolved timeline.
    bool drivenByController;

    internal void UseControllerTiming()
    {
        drivenByController = true;
        Unbind();
        StopDust();
    }

    internal void StopDust()
    {
        pendingLanding = false;
        Hide(takeoff);
        Hide(landing);
    }

    void Bind()
    {
        if (drivenByController) return;
        skeleton = animationSource != null ? animationSource.SkeletonAnimation : null;
        var next = listenToSpine && skeleton != null ? skeleton.AnimationState : null;
        if (state == next) return;
        Unbind();
        state = next;
        if (state == null) return;
        state.Start += OnTrackStart;
        state.Event += OnSpineEvent;
    }

    void Unbind()
    {
        if (state == null) return;
        state.Start -= OnTrackStart;
        state.Event -= OnSpineEvent;
        state = null;
    }

    void OnTrackStart(Spine.TrackEntry track)
    {
        if (track.TrackIndex != 0 || track.Animation == null || animationSource == null) return;
        if (track.Animation.Name == animationSource.GetAnimationName(BossAnimationKey.MoveStart))
        {
            origin = Ground.position;
            lifted = landed = pendingLanding = false;
        }
        if (track.Animation.Name == animationSource.GetAnimationName(BossAnimationKey.MoveEnd))
            landed = false;
    }

    void OnSpineEvent(Spine.TrackEntry track, Spine.Event e)
    {
        if (!listenToSpine || track.TrackIndex != 0 || track.Animation == null ||
            animationSource == null || state == null || state.GetTrack(0) != track) return;
        string clip = track.Animation.Name;
        if (!lifted && e.Data.Name == takeoffEvent &&
            clip == animationSource.GetAnimationName(BossAnimationKey.MoveStart))
        {
            lifted = true;
            if (emitTakeoff) PlayTakeoff(origin);
        }
        if (!landed && e.Data.Name == impactEvent &&
            clip == animationSource.GetAnimationName(BossAnimationKey.MoveEnd))
        {
            landed = true;
            pendingLanding = emitLanding;
        }
    }

    void LateUpdate()
    {
        Bind();
        // The movement coroutine has resolved this frame's ground position.
        if (pendingLanding)
        {
            pendingLanding = false;
            PlayLanding(Ground.position);
        }
        Tick(takeoff);
        Tick(landing);
    }

    public void PlayTakeoff(Vector3 worldPosition) => PlayTakeoff(worldPosition, 1f);
    public void PlayLanding(Vector3 worldPosition) => PlayLanding(worldPosition, 1f);

    public void PlayTakeoff(Vector3 worldPosition, float scale)
    {
        if (emitTakeoff && scale > 0f) Play(takeoff, worldPosition, takeoffSize * scale);
    }

    public void PlayLanding(Vector3 worldPosition, float scale)
    {
        if (emitLanding && scale > 0f)
        {
            Play(
                landing,
                worldPosition,
                landingSize * scale
            );
        }
    }


    // =====================================================
    // Boss Slam Landing Dust
    // Pixel Camera WorldRoot 확대 좌표 보정
    // =====================================================

    public void PlaySlamLanding(
        Vector3 worldPosition,
        float scale,
        Transform worldRoot)
    {
        if (!emitLanding ||
            scale <= 0f)
        {
            return;
        }


        Play(
            landing,
            worldPosition,
            landingSize * scale,
            worldRoot
        );
    }

    [ContextMenu("Preview Takeoff (Play Mode)")]
    void TestTakeoff() { if (Application.isPlaying) PlayTakeoff(Ground.position); }
    [ContextMenu("Preview Landing (Play Mode)")]
    void TestLanding() { if (Application.isPlaying) PlayLanding(Ground.position); }

    void Play(
        Burst b,
        Vector3 pos,
        float size,
        Transform worldRoot = null)
    {
        if (!isActiveAndEnabled ||
            b == null ||
            b.anchor == null)
        {
            return;
        }


        // 기존 먼지의 실제 표시 배율 계산

        Vector3 sourceScale =
            transform.lossyScale;


        Vector3 originalWorldScale =
            new Vector3(
                Mathf.Abs(sourceScale.x) * size,
                Mathf.Abs(sourceScale.y) * size,
                1f
            );


        // 기존 Inspector Ground Offset 유지

        Vector3 targetWorldPosition =
            pos + (Vector3)groundOffset;


        // =============================================
        // Slam Dust WorldRoot Zoom Compensation
        // =============================================

        if (worldRoot != null)
        {
            // 보스 자체에 종속시키지 않고
            // 배틀 타일과 동일한 WorldRoot에 연결한다.

            b.anchor.SetParent(
                worldRoot,
                false
            );


            // 실제 착지 월드 좌표를
            // WorldRoot의 로컬 좌표로 변환한다.

            b.anchor.localPosition =
                worldRoot.InverseTransformPoint(
                    targetWorldPosition
                );


            // 기존 lossyScale에 포함된 확대 배율이
            // 부모 Transform을 통해 중복 적용되지 않도록 보정한다.

            Vector3 parentScale =
                worldRoot.lossyScale;


            b.anchor.localScale =
                new Vector3(
                    originalWorldScale.x /
                    Mathf.Max(
                        0.0001f,
                        Mathf.Abs(parentScale.x)
                    ),

                    originalWorldScale.y /
                    Mathf.Max(
                        0.0001f,
                        Mathf.Abs(parentScale.y)
                    ),

                    1f
                );


            b.anchor.localRotation =
                Quaternion.identity;
        }
        else
        {
            // 일반 Move 및 EventScene 기존 재생 방식.
            // 이전 슬램에서 사용한 부모 연결도 정리한다.

            b.anchor.SetParent(
                null,
                false
            );

            b.anchor.position =
                targetWorldPosition;

            b.anchor.rotation =
                Quaternion.identity;

            b.anchor.localScale =
                originalWorldScale;
        }
        int order = sortingSource != null ? sortingSource.sortingOrder : 0;
        int id = sortingSource != null ? sortingSource.sortingLayerID : SortingLayer.NameToID("Piece");
        for (int l = 0; l < 2; ++l)
        {
            b.layers[l].sortingLayerID = id;
            b.layers[l].sortingOrder = Mathf.Clamp(order + (2*l-1)*sortingGap,-32768,32767);
            b.layers[l].color = tint;
        }
        b.start = Time.timeAsDouble;
        b.last = -1;
        b.playing = true;
        b.anchor.gameObject.SetActive(true);
        Tick(b);
    }

    void Tick(Burst b)
    {
        if (b == null || !b.playing || b.anchor == null) return;
        int i = (int)((Time.timeAsDouble - b.start) * FramesPerSecond * Mathf.Max(.01f,speed) + .00001);
        if (i == b.last) return;
        if (i >= b.frames.GetLength(1)) { Hide(b); return; }
        b.last = i;
        for (int l = 0; l < 2; ++l) b.layers[l].sprite = b.frames[l,i];
    }

    static void Hide(Burst b)
    {
        if (b == null) return;
        b.playing = false;
        if (b.anchor != null) b.anchor.gameObject.SetActive(false);
    }

    void OnDisable()
    {
        Unbind();
        StopDust();
    }

    static void Release(Burst b)
    {
        if (b == null) return;
        if (b.anchor != null) Destroy(b.anchor.gameObject);
        foreach (var sprite in b.frames) if (sprite != null) Destroy(sprite);
    }

    void OnDestroy()
    {
        Unbind();
        Release(takeoff);
        Release(landing);
    }
}
