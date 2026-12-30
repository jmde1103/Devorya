using UnityEngine;

// <변경부분>
// 보스 Slam의 지면 이동과 착지 연출만 담당한다.
//
// 수직 도약 및 낙하는 Spine이 담당한다.
// Unity에서는 그림자가 이동하는 지면 좌표를 관리한다.
//
// 피해, 타일 점유, 기물 제거 등의 전투 판정은
// 별도의 보스 전투 시스템에서 처리한다.

[DisallowMultipleComponent]
[RequireComponent(typeof(BossMovementController))]
public class BossSlamController : MonoBehaviour
{
    // =====================================================
    // References
    // =====================================================

    [Header("References")]

    // <변경부분>
    // 비어 있으면 일반 이동의 착지 실행 컴포넌트를 사용한다.
    // 착지 연출 설정은 Slam 전용 설정을 사용한다.

    [SerializeField]
    private BossLandingFeedbackController slamLandingFeedbackController;


    // =====================================================
    // Slam Settings
    // =====================================================

    [Header("Slam Settings")]

    // 수직 도약 애니메이션 재생 속도

    [SerializeField, Min(0.01f)]
    private float slamStartPlaybackSpeed = 1f;

    // 수직 낙하 애니메이션 재생 속도

    [SerializeField, Min(0.01f)]
    private float slamEndPlaybackSpeed = 1f;

    // 보스가 사라진 후 그림자가 이동하는 시간

    [SerializeField, Min(0f)]
    private float shadowTravelDuration = 0.35f;

    // Slam Start와 Slam End 사이의 Mix 시간

    [SerializeField, Min(0f)]
    private float slamMixDuration = 0f;


    // =====================================================
    // Spine Event Settings
    // =====================================================

    [Header("Spine Event Settings")]

    [SerializeField]
    private string landingEventName = "Impact";

    // Impact 이벤트가 없을 때만 사용한다.
    // 현재 Jellu Boss의 실제 지면 도달 예상 비율은 0.4다.

    [SerializeField, Range(0f, 1f)]
    private float fallbackLandingNormalizedTime = 0.4f;


    // =====================================================
    // Landing Settings
    // =====================================================

    // <변경부분>
    // Slam 전용 착지 연출 설정.
    // 일반 이동보다 강한 충격을 기본값으로 사용한다.

    [SerializeField]
    private BossLandingFeedbackController.Settings landingSettings =
        new BossLandingFeedbackController.Settings
        {
            useLandingSlowMotion = true,

            slowMotionLeadTime = 0.08f,

            slowMotionTimeScale = 0.4f,

            slowMotionDuration = 0.3f,

            useLandingScreenShake = true,

            shakeStrength = 0.18f,

            shakeDuration = 0.22f
        };


    // =====================================================
    // Slam Test
    // =====================================================

    // <변경부분> 일반 이동과 별도로 조절한다. 0이면 해당 먼지만 끈다.
    [Header("Slam Dust")]
    [SerializeField] private string takeoffEventName = "Takeoff";
    [SerializeField, Range(0f, 1f)] private float fallbackTakeoffNormalizedTime = 0.7333333f;
    [SerializeField, Min(0f)] private float takeoffDustScale = 1.15f;
    [SerializeField, Min(0f)] private float landingDustScale = 1.35f;


    // =====================================================
    // Tile Impact Wave
    // =====================================================

    [Header("Tile Impact Wave")]

    [SerializeField]
    private BattleTileImpactWave tileImpactWave;


    // =====================================================
    // Slam Takeoff Wave
    // =====================================================

    // <변경부분>
    // Slam 도약 시점에 발생하는 약한 지면 반동.
    //
    // 착지 Impact 설정과 독립적으로 관리한다.
    // 실제 보스 점유 영역과 주변 한 칸에 적용한다.

    [Header("Slam Takeoff Wave")]

    [SerializeField]
    private BossGroundWaveSettings slamTakeoffWave =
        new BossGroundWaveSettings
        {
            enableWave = true,

            waveHeight = 0.20f,

            waveInterval = 0.05f,

            bounceDuration = 0.35f,

            maximumWaveRange = 1f,

            distanceFalloff = 0.80f,

            minimumStrength = 0.30f,

            affectOccupiedTiles = true,

            affectPieces = true,

            affectBackgroundTiles = true,

            useUnscaledTime = false
        };


    // <변경부분>
    // Slam End 전용 착지 충격파.
    // 배틀 타일 및 배경 타일 공통 적용.

    [Header("Slam Impact Wave")]

    [SerializeField]
    private BossGroundWaveSettings slamImpactWave =
        new BossGroundWaveSettings
        {
            enableWave = true,

            waveHeight = 0.55f,

            waveInterval = 0.065f,

            bounceDuration = 0.55f,

            maximumWaveRange = 6f,

            distanceFalloff = 0.85f,

            minimumStrength = 0.35f,

            affectOccupiedTiles = false,

            affectPieces = true,

            affectBackgroundTiles = true,

            useUnscaledTime = false
        };


    [Header("Slam Board Test")]

    [SerializeField]
    private Vector2Int testBoardTile =
        new Vector2Int(2, 5);

    // Scene에 직접 배치한 보스의 테스트 크기.
    //
    // BossBattleController에서 생성한 보스는
    // 실제 BossBattleData의 크기를 사용한다.

    [SerializeField]
    private Vector2Int testOccupancySize =
        new Vector2Int(3, 3);


    [Header("Slam Test")]

    [SerializeField]
    private Transform testTarget;


    // =====================================================
    // Runtime
    // =====================================================

    private BossMovementController move;

    private BossSpineAnimationController anim;

    private BossLandingFeedbackController feedback;

    private Transform root;

    private Vector3 from, to;

    private float duration, impact;
    private float takeoff;
    private bool takeoffPlayed, landingPlayed;

    private int version;


    // <변경부분>
    // BossBattleData에서 전달받은 실제 점유 크기.

    private Vector2Int runtimeOccupancySize;

    private BattleTileImpactWave activeImpactWave;

    private RectInt activeImpactArea;

    private bool hasActiveImpactArea;

    private int activeWaveVersion;

    // <변경부분> 보드 및 자유 좌표 Slam의
    // 실제 웨이브 점유 영역 크기 계산

    private Vector2Int ActiveSlamWaveSize =>
        hasActiveImpactArea
            ? activeImpactArea.size
            : (runtimeOccupancySize.x > 0 &&
               runtimeOccupancySize.y > 0
                ? runtimeOccupancySize
                : testOccupancySize);


    // <변경부분>
    // Board Picker에서 실제 Slam 점유 크기 조회

#if UNITY_EDITOR
    public Vector2Int SlamPickerSize =>
        runtimeOccupancySize.x > 0 &&
        runtimeOccupancySize.y > 0
            ? runtimeOccupancySize
            : testOccupancySize;
#endif


    public bool IsSlamming { get; private set; }


    // =====================================================
    // Slam Sorting Preview
    // =====================================================

    // <변경부분>
    // 자유 좌표 Slam의 렌더링 전용 착지 예정 영역.
    // 실제 타일 점유 및 Capture 판정에는 사용하지 않는다.
    private RectInt? slamSortingArea;


    // <변경부분>
    // 실제 Takeoff 이후부터 Impact 직전까지
    // 착지 예정 위치를 기준으로 화면 정렬 영역을 제공한다.
    //
    // Slam Start 준비 동작에서는 기존 위치의
    // 렌더링 순서를 유지한다.
    //
    // 실제 이륙 시 도약 먼지, 타일 Wave,
    // 기존 점유 해제와 함께 착지 정렬을 적용한다.
    public bool TryGetSlamSortingArea(
        BoardManager board,
        out RectInt area)
    {
        area = default;

        if (!IsSlamming ||
            !takeoffPlayed ||
            landingPlayed ||
            board == null)
        {
            return false;
        }

        // Board Slam은 기존에 계산된 보정 영역을 사용한다.
        if (hasActiveImpactArea)
        {
            area = activeImpactArea;
        }

        else
        {
            // Wave 진행 중에는 움직이는 타일을 기준으로
            // 좌표를 잘못 계산하는 것을 방지한다.
            if ((tileImpactWave != null &&
                 tileImpactWave.IsPlaying) ||
                !BossBoardPositionUtility.TryResolveWorldArea(
                    board,
                    to,
                    runtimeOccupancySize,
                    out area))
            {
                return false;
            }

            slamSortingArea = area;
        }

        // 보드 내부에 완전히 들어오는 영역만 허용한다.
        return
            area.width > 0 &&
            area.height > 0 &&
            area.xMin >= 0 &&
            area.yMin >= 0 &&
            area.xMax <= board.Width &&
            area.yMax <= board.Height;
    }


    // =====================================================
    // Board Impact Configuration
    // =====================================================

    // <변경부분>
    // 동적으로 생성된 보스에게
    // Scene 충격파 Controller와 실제 점유 크기를 전달한다.

    public void ConfigureTileImpactWave(
        BattleTileImpactWave wave,
        Vector2Int occupancySize)
    {
        tileImpactWave = wave;

        runtimeOccupancySize = occupancySize;
    }


    // =====================================================
    // Board Slam Request
    // =====================================================

    // <변경부분>
    // 지정된 타일을 기준으로 보스 전체 영역을 보정하고
    // 실제 점유 영역의 중앙에 Slam을 실행한다.

    public bool TrySlamToBoardTile(
        Vector2Int requestedTile)
    {
        if (IsSlamming ||
            tileImpactWave == null)
        {
            return false;
        }

        Vector2Int occupancySize =
            runtimeOccupancySize.x > 0 &&
            runtimeOccupancySize.y > 0
                ? runtimeOccupancySize
                : testOccupancySize;

        if (!tileImpactWave.TryResolveTarget(
                requestedTile,
                occupancySize,
                out RectInt occupiedArea,
                out Vector3 worldCenter))
        {
            return false;
        }

        if (!TrySlamTo(worldCenter))
        {
            return false;
        }

        activeImpactWave =
            tileImpactWave;

        activeImpactArea =
            occupiedArea;

        hasActiveImpactArea = true;

        Debug.Log(
            $"[BossSlam] Board Slam | " +
            $"Requested: {requestedTile} | " +
            $"Area: {occupiedArea} | " +
            $"Center: " +
            $"{BossBoardPositionUtility.GetGridCenter(occupiedArea)}",
            this
        );

        return true;
    }


    // =====================================================
    // Slam Request
    // =====================================================

    public bool TrySlamTo(Vector3 targetPosition)
    {
        if (!isActiveAndEnabled || IsSlamming)
        {
            return false;
        }

        // <변경부분>
        // 같은 GameObject의 Movement만 사용한다.

        move = GetComponent<BossMovementController>();

        if (move == null || !move.TryReserveSlam(this))
        {
            return false;
        }

        bool started = false;

        try
        {
            root = move.MovementRoot;

            anim = move.AnimationController;

            from = root.position;

            to = targetPosition;

            // 기존 Z 좌표를 유지한다.
            to.z = from.z;


            // ---------------------------------------------
            // 1. Slam 애니메이션 길이 및 착지 시간 조회
            // ---------------------------------------------

            if (!anim.TryGetAnimationTiming(
                    BossAnimationKey.SlamStart,
                    takeoffEventName,
                    out float startDuration,
                    out takeoff) ||
                !anim.TryGetAnimationTiming(
                    BossAnimationKey.SlamEnd,
                    landingEventName,
                    out duration,
                    out impact))
            {
                Debug.LogWarning(
                    "[BossSlam] Slam_Start / Slam_End를 확인하세요.",
                    this
                );

                return false;
            }

            // Impact 이벤트가 없으면 대체 시간을 사용한다.

            if (takeoff < 0f)
            {
                takeoff = startDuration * Mathf.Clamp01(fallbackTakeoffNormalizedTime);
            }

            if (impact < 0f)
            {
                impact =
                    duration *
                    Mathf.Clamp01(fallbackLandingNormalizedTime);
            }


            // ---------------------------------------------
            // 2. Slam Start / Slam End 연속 재생
            // ---------------------------------------------

            if (!anim.TryPlaySlamSequence(
                    slamStartPlaybackSpeed,
                    slamEndPlaybackSpeed,
                    shadowTravelDuration,
                    slamMixDuration,
                    out version))
            {
                return false;
            }

            // 애니메이션 시작 과정에서 비활성화된 경우 보호

            if (!isActiveAndEnabled ||
                move == null ||
                !move.isActiveAndEnabled)
            {
                if (anim != null &&
                    anim.TryGetSlamPlaybackTime(
                        version,
                        out _,
                        out _))
                {
                    anim.PlayIdle();
                }

                return false;
            }


            // ---------------------------------------------
            // 3. 착지 연출 초기화
            // ---------------------------------------------

            move.ResetLandingEffects();

            feedback =
                slamLandingFeedbackController != null
                    ? slamLandingFeedbackController
                    : move.LandingFeedback;

            if (feedback != null &&
                feedback != move.LandingFeedback)
            {
                feedback.CancelLandingFeedback();
            }


            // ---------------------------------------------
            // 4. Slam 이동 시작
            // ---------------------------------------------

            // <변경부분>
            // 일반 좌표 Slam에서도 웨이브를 사용할 수 있도록
            // 현재 연결된 Wave Controller를 유지한다.
            //
            // Board Slam인 경우 TrySlamToBoardTile에서
            // 새로운 점유 영역을 전달한다.

            activeImpactWave = tileImpactWave;

            activeImpactArea = default;

            hasActiveImpactArea = false;

            activeWaveVersion = 0;


            // <변경부분>
            // 이전 Slam의 렌더링 예정 영역을 초기화한다.
            slamSortingArea = null;

            takeoffPlayed = false;
            landingPlayed = false;
            IsSlamming = true;

            started = true;

            return true;
        }
        finally
        {
            // 시작 실패 시 공통 이동 잠금을 반드시 해제한다.

            if (!started && move != null)
            {
                move.ReleaseSlam(this, null);
            }
        }
    }


    // =====================================================
    // Slam Movement
    // =====================================================

    private void LateUpdate()
    {
        if (!IsSlamming)
        {
            return;
        }

        // <변경부분>
        // 오브젝트 비활성화, 참조 유실,
        // 외부 애니메이션 교체 여부를 확인한다.

        if (move == null ||
            !move.isActiveAndEnabled ||
            root == null ||
            !root.gameObject.activeInHierarchy ||
            anim == null ||
            !anim.TryGetSlamPlaybackTime(
                version,
                out float t,
                out float time,
                out float startTime))
        {
            CancelSlam();

            return;
        }


        // ---------------------------------------------
        // 1. 지면 좌표 이동
        // ---------------------------------------------

        // Slam Start 재생 중에는 출발 좌표 유지.
        // Slam Start 종료 후에는 그림자 이동.
        // Slam End 시작 시에는 목표 좌표 확정.
        //
        // 실제 Impact 이후에는 WorldRoot 확대를 추종한다.
        // 확대 이전의 월드 좌표를 다시 강제하지 않는다.

        if (!landingPlayed)
        {
            root.position =
                t >= 1f || time >= impact
                    ? to
                    : Vector3.Lerp(from, to, t);
        }


        // <변경부분> 첫 갱신에서 이미 낙하 중이어도 출발점은 고정한다.
        if (!takeoffPlayed && (startTime >= takeoff || time >= 0f))
        {
            takeoffPlayed = true;


            // <변경부분>
            // Slam 도약 시 기존 논리 점유를 해제한다.
            //
            // Board Slam의 경우 이미 계산된
            // 정확한 착지 점유 영역을 전달한다.
            //
            // 자유 좌표 Slam은 월드 목적지를 사용한다.

            if (move.BattleController != null)
            {
                RectInt? landingArea =
                    hasActiveImpactArea
                        ? activeImpactArea
                        : (RectInt?)null;

                move.BattleController.NotifyBossTakeoff(
                    move,
                    to,
                    landingArea
                );
            }


            if (move.JumpDust != null)
            {
                // 도약 먼지는 기존 출발 위치에서 재생한다.

                move.JumpDust.PlayTakeoff(
                    from,
                    takeoffDustScale
                );
            }


            // <변경부분>
            // 기존 도약 먼지와 동일한 Takeoff 시점에
            // 출발 위치를 기준으로 지면 Wave를 실행한다.
            //
            // 현재 이동 중인 Root 위치 대신
            // Slam 시작 당시의 출발 위치를 사용한다.
            //
            // 이미 Impact 시점에 도달한 경우에는
            // 불필요한 도약 Wave를 생략한다.

            // <변경부분> 배틀 타일 외부에서도
            // 실제 도약 위치를 기준으로 웨이브 실행

            if (activeImpactWave != null &&
                slamTakeoffWave != null &&
                slamTakeoffWave.enableWave &&
                time < impact)
            {
                Vector2Int occupancySize =
                    ActiveSlamWaveSize;

                if (activeImpactWave.TryPlayTakeoffWave(
                        from,
                        occupancySize,
                        slamTakeoffWave,
                        out int takeoffWaveVersion))
                {
                    activeWaveVersion =
                        takeoffWaveVersion;

                    Debug.Log(
                        $"[BossSlam] Takeoff Wave 실행 | " +
                        $"Position: {from} | " +
                        $"Size: {occupancySize} | " +
                        $"Version: {activeWaveVersion}",
                        this
                    );
                }
            }
        }

        // 아직 Slam End가 시작되지 않았다.

        if (time < 0f)
        {
            return;
        }


        // ---------------------------------------------
        // 2. 착지 연출
        // ---------------------------------------------

        // 좌표 확정 후 Impact 처리.
        // 마지막 프레임도 먼저 검사한다.

        bool cameraStarted = false;

        if (!landingPlayed && time >= impact)
        {
            landingPlayed = true;


            // <변경부분>
            // Slam의 실제 Impact 시점에
            // 보스의 새로운 논리 점유 영역을 등록하고
            // 착지 영역 내부 기물을 Capture 처리한다.
            //
            // 이후 주변 기물 밀어내기 판정도
            // 이 착지 처리 시점을 기준으로 연결한다.

            if (move.BattleController != null)
            {
                BossBattleController boss =
                    move.BattleController;

                BattleManager battle =
                    boss.SummonBattleManager;


                // <변경부분>
                // 실제 Slam Impact 순간에
                // 전체 슬로우 및 카메라 확대 실행.
                //
                // Capture 개별 히트 슬로우보다 먼저 실행한다.

                if (battle != null)
                {
                    cameraStarted =
                        battle.PlayBossSlamImpactCinematic(
                            boss,
                            to,
                            landingSettings
                        );
                }


                // 기존 착지 점유, Capture, Push 유지

                boss.NotifyBossSlamLanding(
                    move
                );
            }


            if (move.JumpDust != null)
            {
                // <변경부분>
                // 실제 Impact 시점에 WorldRoot를 참조한다.

                Transform dustWorldRoot = null;


                if (move.BattleController != null &&
                    move.BattleController.SummonBattleManager != null)
                {
                    dustWorldRoot =
                        move.BattleController
                            .SummonBattleManager
                            .BossEffectWorldRoot;
                }


                // 실제 착지 지점에서 먼지 재생.
                // 이후 WorldRoot 확대 및 축소를 함께 추종한다.

                move.JumpDust.PlaySlamLanding(
                    to,
                    landingDustScale,
                    dustWorldRoot
                );
            }

            // <변경부분>
            // 실제 착지 먼지와 동일한 Impact 시점에
            // 보스 점유 영역 기반 충격파를 실행한다.
            //
            // 현재 Slam에서 발생한 Takeoff Wave가 남아 있다면
            // 먼저 원래 위치로 복구한 후 Impact를 실행한다.
            //
            // Takeoff Wave가 없거나 이미 종료된 경우에도
            // 기존 Slam Impact를 정상적으로 실행한다.

            // <변경부분>
            // Slam End 전용 착지 웨이브.
            //
            // 배틀 타일 지정 및 자유 좌표 Slam 모두
            // 실제 착지 월드 위치를 기준으로 실행한다.
            //
            // 기존 Takeoff Wave가 남아 있는 경우
            // 먼저 복구한 후 착지 충격파를 실행한다.

            if (activeImpactWave != null &&
                slamImpactWave != null &&
                slamImpactWave.enableWave)
            {
                int takeoffWaveVersion =
                    activeWaveVersion;

                bool impactStarted =
                    activeImpactWave.TryPlayWorldImpactAfterTakeoff(
                        to,
                        ActiveSlamWaveSize,
                        slamImpactWave,
                        takeoffWaveVersion,
                        out int impactWaveVersion
                    );

                if (impactStarted)
                {
                    activeWaveVersion =
                        impactWaveVersion;

                    Debug.Log(
                        $"[BossSlam] Impact Wave 실행 | " +
                        $"Position: {to} | " +
                        $"Size: {ActiveSlamWaveSize} | " +
                        $"Version: {activeWaveVersion}",
                        this
                    );
                }
                else
                {
                    // <변경부분>
                    // 착지 Wave 시작에 실패해도
                    // 현재 Slam의 도약 반동이 남지 않도록 정리한다.

                    if (takeoffWaveVersion != 0)
                    {
                        activeImpactWave.StopAndRestore(
                            takeoffWaveVersion
                        );
                    }

                    activeWaveVersion = 0;

                    Debug.LogWarning(
                        "[BossSlam] Impact Wave 실행 실패",
                        this
                    );
                }
            }
        }

        if (feedback != null)
        {
            // <변경부분>
            // Slam 전용 착지 연출 설정을 전달한다.

            // <변경부분>
            // 보스 전투에서는 Impact 전용 전체 슬로우 사용.
            // 기존 Landing Screen Shake는 그대로 유지한다.

            // Settings는 struct이므로
            // 원본 Inspector 설정을 유지한 채 복사하여 사용한다.

            var settings = landingSettings;


            if (move.BattleController != null &&
                move.BattleController.SummonBattleManager != null)
            {
                settings.useLandingSlowMotion = false;
            }


            // 슬램 확대가 시작된 경우에는
            // 확대 기준점에서 화면 흔들림을 처리한다.
            //
            // 기존 EventSequence의 Camera Transform 흔들림은
            // 동일한 Impact에서 중복 실행하지 않는다.

            if (cameraStarted)
            {
                settings.useLandingScreenShake = false;
            }


            feedback.UpdateLandingFeedback(
                version,
                time,
                impact,
                settings
            );
        }


        // ---------------------------------------------
        // 3. Slam 종료
        // ---------------------------------------------

        if (time >= duration)
        {
            FinishSlam(true);
        }
    }


    // =====================================================
    // Finish Slam
    // =====================================================

    private void FinishSlam(bool completed)
    {
        if (!IsSlamming)
        {
            return;
        }

        IsSlamming = false;

        // <변경부분>
        // 정상 종료에서는 충격파의 남은 반동을 유지한다.
        //
        // 비정상 종료 시 현재 Slam에서 시작한
        // 충격파만 종료하고 위치를 복구한다.

        if (!completed &&
            activeImpactWave != null &&
            activeWaveVersion != 0)
        {
            activeImpactWave.StopAndRestore(
                activeWaveVersion
            );
        }

        activeImpactWave = null;

        activeImpactArea = default;

        hasActiveImpactArea = false;

        activeWaveVersion = 0;


        // 일반 이동과 공유하는 이동 잠금을 해제한다.

        if (move != null)
        {
            if (!completed && move.JumpDust != null)
            {
                move.JumpDust.StopDust();
            }

            move.ReleaseSlam(
                this,
                completed ? feedback : null
            );


            // <변경부분>
            // Slam이 비정상 종료된 경우
            // Wave 및 이동 잠금 정리 후
            // 현재 지면 좌표의 점유 상태를 복구한다.

            if (!completed &&
                move.BattleController != null)
            {
                move.BattleController
                    .NotifyBossMovementInterrupted(
                        move
                    );
            }
        }

        // 정상 착지에서는 남은 슬로우 시간을 유지한다.
        // 취소 및 비정상 종료에서는 즉시 복구한다.

        if (!completed && feedback != null)
        {
            feedback.CancelLandingFeedback();
        }

        // Hit 등 다른 애니메이션으로 교체된 경우
        // Idle 애니메이션으로 덮어쓰지 않는다.

        if (anim != null &&
            anim.TryGetSlamPlaybackTime(
                version,
                out _,
                out _))
        {
            anim.PlayIdle();
        }
    }


    // =====================================================
    // Cancel Slam
    // =====================================================

    public void CancelSlam()
    {
        FinishSlam(false);
    }

    private void OnDisable()
    {
        CancelSlam();
    }


    // =====================================================
    // Test
    // =====================================================

    [ContextMenu("Slam To Test Target")]
    private void SlamToTestTarget()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        // Slam 전용 Target이 없다면
        // 기존 일반 이동용 Test Target을 사용한다.

        var target =
            testTarget != null
                ? testTarget
                : GetComponent<BossMovementController>().TestTarget;

        if (target == null)
        {
            Debug.LogWarning(
                "[BossSlam] Test Target을 연결하세요.",
                this
            );

            return;
        }

        TrySlamTo(target.position);
    }


    // <변경부분>
    // 보스 크기에 맞게 위치를 자동 보정하는
    // 보드 좌표 기반 Slam 테스트.

    [ContextMenu("Slam To Test Board Tile")]
    private void SlamToTestBoardTile()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        TrySlamToBoardTile(
            testBoardTile
        );
    }


    [ContextMenu("Cancel Test Slam")]
    private void CancelTestSlam()
    {
        CancelSlam();
    }
}
