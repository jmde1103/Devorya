using System.Collections;
using UnityEngine;

// <변경부분>
// 보스 전용 월드 좌표 이동 컨트롤러.
//
// 보스는 일반 기물의 이동 규칙을 사용하지 않는다.
//
// 수직 도약 높이 및 몸체 변형은 Spine이 담당하고,
// Unity에서는 실제 지면 좌표 이동을 담당한다.
//
// Takeoff / Apex / Impact 이벤트를 기준으로
// 실제 좌표 이동을 Spine 애니메이션과 동기화한다.
//
// 착지 슬로우 모션 및 화면 흔들림은
// BossLandingFeedbackController에 요청한다.

[DisallowMultipleComponent]
public class BossMovementController : MonoBehaviour
{
    // =====================================================
    // References
    // =====================================================

    [Header("References")]

    // 실제 월드 좌표가 이동하는 보스 Root.
    [SerializeField]
    private Transform movementRoot;

    // 보스 Spine 애니메이션 컨트롤러.
    [SerializeField]
    private BossSpineAnimationController animationController;

    // <변경부분>
    // 보스 착지 슬로우 모션 및 화면 흔들림 컨트롤러.
    [SerializeField]
    private BossLandingFeedbackController landingFeedbackController;


    // =====================================================
    // Spine Jump Settings
    // =====================================================

    [Header("Spine Jump Settings")]

    // Move Start / Move End에 공통으로 적용되는
    // 전체 점프 애니메이션의 재생 속도.
    //
    // 개별 상승 및 하강 속도 배율과 곱하여 사용한다.

    [Min(0.01f)]
    [SerializeField]
    private float spineJumpPlaybackSpeed = 1f;


    // Move Start 애니메이션의 개별 재생 속도 배율.
    //
    // 1이면 원래 속도.
    // 1보다 크면 빠르게 재생하고,
    // 1보다 작으면 느리게 재생한다.

    [Min(0.01f)]
    [SerializeField]
    private float ascentSpeedMultiplier = 1.2f;


    // Move End 애니메이션의 개별 재생 속도 배율.
    //
    // 1이면 원래 속도.
    // 1보다 크면 빠르게 재생하고,
    // 1보다 작으면 느리게 재생한다.

    [Min(0.01f)]
    [SerializeField]
    private float descentSpeedMultiplier = 0.8f;


    // Move Start에서 Move End로 전환할 때
    // 적용되는 Spine 애니메이션 보간 시간.
    //
    // 단위는 초이며, 0이면 즉시 전환한다.

    [Min(0f)]
    [SerializeField]
    private float jumpMixDuration = 0.05f;


    // Move Start의 마지막 공중 자세를
    // 추가로 유지하는 시간.
    //
    // 설정한 시간이 지나면 Move End를 재생한다.
    //
    // 0이면 대기하지 않는다.

    [Min(0f)]
    [SerializeField]
    private float apexHoldDuration = 0f;


    // <변경부분>
    // 전체 이동 거리에서 Apex Event가 위치하는 비율.
    //
    // 0.5 = 이동 거리의 정중앙.
    // 0.7 = 이동 거리의 70% 지점.

    [Range(0.01f, 0.99f)]
    [SerializeField]
    private float apexPositionRatio = 0.7f;


    // =====================================================
    // Spine Event Settings
    // =====================================================

    [Header("Spine Event Settings")]

    // 실제 도약 시작 시점의 Spine Event 이름.

    [SerializeField]
    private string takeoffEventName = "Takeoff";


    // <변경부분>
    // 실제 최고점에 도달하는 Spine Event 이름.
    //
    // Move Start / Move End 양쪽에서 검색한다.

    [SerializeField]
    private string apexEventName = "Apex";


    // 실제 지면 충돌 시점의 Spine Event 이름.

    [SerializeField]
    private string landingEventName = "Impact";


    // Takeoff Event가 누락되어 있을 때 사용할
    // Move Start 기준 정규화 시간.

    [Range(0f, 1f)]
    [SerializeField]
    private float fallbackTakeoffNormalizedTime = 0.5f;


    // Impact Event가 누락되어 있을 때 사용할
    // Move End 기준 정규화 시간.

    [Range(0f, 1f)]
    [SerializeField]
    private float fallbackLandingNormalizedTime = 0.5f;


    // =====================================================
    // Landing Settings
    // =====================================================

    // <변경부분>
    // 일반 이동 전용 착지 연출 설정.
    // Slam의 착지 설정과 독립적으로 관리한다.

    [SerializeField]
    private BossLandingFeedbackController.Settings landingSettings =
        new BossLandingFeedbackController.Settings
        {
            useLandingSlowMotion = true,

            slowMotionLeadTime = 0.05f,

            slowMotionTimeScale = 0.65f,

            slowMotionDuration = 0.18f,

            useLandingScreenShake = true,

            shakeStrength = 0.08f,

            shakeDuration = 0.15f
        };


    // =====================================================
    // Movement Test
    // =====================================================

    // <변경부분> 한 보스에 한 개를 생성해 이동과 Slam이 공유한다.
    [Header("Jump Dust")]
    [SerializeField] private BossJumpDust jumpDustPrefab;
    [SerializeField, Min(0f)] private float takeoffDustScale = 1f;
    [SerializeField, Min(0f)] private float landingDustScale = 1f;

    internal BossJumpDust JumpDust { get; private set; }


    // =====================================================
    // Move Ground Wave
    // =====================================================

    // <변경부분>
    // 일반 이동의 도약 및 착지 Wave를 독립적으로 관리한다.
    //
    // 동적 생성 보스는 BossBattleController에서
    // Scene의 Wave Controller 및 점유 크기를 전달받는다.

    [Header("Move Ground Wave")]

    [SerializeField]
    private BattleTileImpactWave tileImpactWave;

    // Scene에 직접 배치한 보스의 테스트 점유 크기.

    [SerializeField]
    private Vector2Int testWaveOccupancySize =
        new Vector2Int(3, 3);


    // =====================================================
    // Move Takeoff Wave
    // =====================================================

    [Header("Move Takeoff Wave")]

    [SerializeField]
    private BossGroundWaveSettings moveTakeoffWave =
        new BossGroundWaveSettings
        {
            enableWave = true,

            waveHeight = 0.15f,

            waveInterval = 0.04f,

            bounceDuration = 0.30f,

            maximumWaveRange = 1f,

            distanceFalloff = 0.80f,

            minimumStrength = 0.30f,

            affectOccupiedTiles = true,

            affectPieces = true,

            affectBackgroundTiles = true,

            useUnscaledTime = false
        };


    // =====================================================
    // Move Impact Wave
    // =====================================================

    [Header("Move Impact Wave")]

    [SerializeField]
    private BossGroundWaveSettings moveImpactWave =
        new BossGroundWaveSettings
        {
            enableWave = true,

            waveHeight = 0.25f,

            waveInterval = 0.045f,

            bounceDuration = 0.40f,

            maximumWaveRange = 2f,

            distanceFalloff = 0.85f,

            minimumStrength = 0.35f,

            affectOccupiedTiles = false,

            affectPieces = true,

            affectBackgroundTiles = true,

            useUnscaledTime = false,

            // <변경부분>
            // 일반 이동 착지 전용 반동 Curve.

            bounceCurve =
                new AnimationCurve(
                    new Keyframe(0f, 0f),
                    new Keyframe(0.15f, 1f),
                    new Keyframe(0.47f, 0f),
                    new Keyframe(0.60f, -0.12f),
                    new Keyframe(0.76f, 0.20f),
                    new Keyframe(0.90f, -0.04f),
                    new Keyframe(1f, 0f)
                )
        };


    [Header("Movement Test")]

    // 보스 전투 시스템 구현 전에도
    // 씬에 배치한 목표 위치로 이동 테스트가 가능하다.

    [SerializeField]
    private Transform testTarget;


    // =====================================================
    // Runtime
    // =====================================================

    private bool isMoving;

    // <변경부분>
    // 일반 이동과 Slam이 같은 이동 권한을 사용한다.
    private BossSlamController slamOwner;

    private BossLandingFeedbackController lastSlamFeedback;


    // =====================================================
    // Move Wave Runtime
    // =====================================================

    // <변경부분>
    // BossBattleData에서 전달받은 실제 보스 점유 크기.

    private Vector2Int runtimeWaveOccupancySize;

    // 현재 이동에서 사용 중인 Wave Controller.

    private BattleTileImpactWave activeMoveWave;

    private Vector2Int activeMoveWaveSize;

    private int activeMoveWaveVersion;


    // =====================================================
    // Boss Battle Reference
    // =====================================================

    // <변경부분>
    // 실제 보스의 논리 점유 상태를 관리하는 Controller.
    //
    // Scene에서 독립적으로 테스트하는 보스는
    // 해당 참조가 없어도 기존 이동 연출을 사용할 수 있다.

    private BossBattleController bossBattleController;

    internal BossBattleController BattleController =>
        bossBattleController;


    public void ConfigureBossBattleController(
        BossBattleController controller)
    {
        bossBattleController = controller;
    }


    // <변경부분>
    // 동적으로 생성된 보스에게 Scene의 Wave Controller와
    // 실제 보스 점유 크기를 전달한다.

    public void ConfigureTileImpactWave(
        BattleTileImpactWave wave,
        Vector2Int occupancySize)
    {
        tileImpactWave = wave;

        runtimeWaveOccupancySize =
            occupancySize;
    }


    // <변경부분>
    // 현재 이동에서 사용할 Wave 정보를 준비한다.
    //
    // 이전 일반 이동의 남은 반동이 있다면 먼저 정리한다.

    private void PrepareMoveWave()
    {
        StopMoveWave();

        activeMoveWave =
            tileImpactWave;

        activeMoveWaveSize =
            runtimeWaveOccupancySize.x > 0 &&
            runtimeWaveOccupancySize.y > 0
                ? runtimeWaveOccupancySize
                : testWaveOccupancySize;
    }


    // <변경부분>
    // 현재 일반 이동이 실행한 Wave만 종료한다.
    //
    // 다른 보스 및 Slam의 Wave는 실행 번호로 보호한다.

    private void StopMoveWave()
    {
        if (activeMoveWave != null &&
            activeMoveWaveVersion != 0)
        {
            activeMoveWave.StopAndRestore(
                activeMoveWaveVersion
            );
        }

        activeMoveWave = null;

        activeMoveWaveSize = default;

        activeMoveWaveVersion = 0;
    }


    // <변경부분>
    // 일반 Move의 렌더링 정렬 전용 목적지.
    // 실제 논리 점유 및 Capture에는 영향을 주지 않는다.
    private Vector3? moveSortingTarget;

    // 일반 Move 진행 중에만 목적지를 제공한다.
    // Slam은 BossSlamController에서 별도로 관리한다.
    internal Vector3? MoveSortingTarget =>
        isMoving
            ? moveSortingTarget
            : null;


    public bool IsMoving =>
        isMoving || slamOwner != null;

    public Transform MovementRoot =>
        movementRoot;

    internal Transform TestTarget =>
        testTarget;

    internal BossSpineAnimationController AnimationController =>
        animationController;

    internal BossLandingFeedbackController LandingFeedback =>
        landingFeedbackController;


    // <변경부분>
    // 일반 이동과 Slam의 중복 실행을 방지한다.
    internal bool TryReserveSlam(
        BossSlamController owner)
    {
        if (!isActiveAndEnabled ||
            IsMoving ||
            owner == null ||
            owner.gameObject != gameObject ||
            !owner.isActiveAndEnabled ||
            !ResolveReferences() ||
            !animationController.isActiveAndEnabled ||
            !movementRoot.gameObject.activeInHierarchy)
            return false;

        slamOwner = owner;

        return true;
    }


    // <변경부분>
    // 이동 권한을 획득한 Slam만 잠금을 해제할 수 있다.
    internal void ReleaseSlam(
        BossSlamController owner,
        BossLandingFeedbackController remainingFeedback)
    {
        if (slamOwner != owner)
            return;

        slamOwner = null;

        if (remainingFeedback != null)
        {
            lastSlamFeedback = remainingFeedback;
        }
    }


    // <변경부분>
    // 이전 일반 이동 및 Slam에서 남은 착지 연출을 정리한다.
    internal void ResetLandingEffects()
    {
        if (JumpDust != null)
        {
            JumpDust.StopDust();
        }

        if (lastSlamFeedback != null &&
            lastSlamFeedback != landingFeedbackController)
        {
            lastSlamFeedback.CancelLandingFeedback();
        }

        lastSlamFeedback = null;

        if (landingFeedbackController != null)
        {
            landingFeedbackController.CancelLandingFeedback();
        }
    }


    private void Reset()
    {
        movementRoot = transform;

        animationController =
            GetComponentInChildren<
                BossSpineAnimationController
            >(true);

        landingFeedbackController =
            GetComponentInChildren<
                BossLandingFeedbackController
            >(true);
    }

    private void Awake()
    {
        ResolveReferences();

        // <변경부분> 기존에 직접 연결한 자식이 있으면 중복 생성하지 않는다.
        JumpDust = GetComponentInChildren<BossJumpDust>(true);
        if (JumpDust == null && jumpDustPrefab != null)
        {
            JumpDust = Instantiate(jumpDustPrefab, transform, false);
        }

        if (JumpDust != null)
        {
            JumpDust.UseControllerTiming();
        }
    }

    private void OnDisable()
    {
        CancelMovement();
    }


    // =====================================================
    // References
    // =====================================================

    private bool ResolveReferences()
    {
        if (movementRoot == null)
        {
            movementRoot = transform;
        }

        if (animationController == null)
        {
            animationController =
                GetComponentInChildren<
                    BossSpineAnimationController
                >(true);
        }

        // <변경부분>
        // 착지 연출 컨트롤러는 선택적으로 사용한다.
        //
        // 연결되지 않아도 일반 이동 자체는 정상 진행한다.

        if (landingFeedbackController == null)
        {
            landingFeedbackController =
                GetComponentInChildren<
                    BossLandingFeedbackController
                >(true);
        }

        return
            movementRoot != null &&
            animationController != null;
    }


    // =====================================================
    // Movement Request
    // =====================================================

    public bool TryMoveTo(Vector3 targetPosition)
    {
        if (!isActiveAndEnabled)
        {
            return false;
        }

        // 이동 중 중복 명령을 실행하지 않는다.

        if (IsMoving)
        {
            return false;
        }

        if (!ResolveReferences() ||
            !animationController.isActiveAndEnabled)
        {
            Debug.LogWarning(
                "[BossMovement] 보스 참조가 올바르지 않습니다.",
                this
            );

            return false;
        }

        // 2D 필드 이동 시 기존 Z 좌표를 유지한다.

        targetPosition.z =
            movementRoot.position.z;

        if (Vector3.Distance(
                movementRoot.position,
                targetPosition
            ) <= 0.001f)
        {
            return false;
        }

        // <변경부분>
        // 모든 보스는 Spine Jump 이동 방식을 사용한다.

        return TryStartSpineJumpMovement(
            targetPosition
        );
    }


    // =====================================================
    // Spine Jump Movement
    // =====================================================

    private bool TryStartSpineJumpMovement(
        Vector3 targetPosition)
    {
        // -------------------------------------------------
        // 1. Move Start의 Takeoff 시간 조회
        // -------------------------------------------------

        if (!animationController.TryGetAnimationTiming(
                BossAnimationKey.MoveStart,
                takeoffEventName,
                out float startDuration,
                out float takeoffTime))
        {
            Debug.LogWarning(
                "[BossMovement] Move Start의 " +
                "애니메이션 정보를 가져올 수 없습니다.",
                this
            );

            return false;
        }


        // -------------------------------------------------
        // 2. Move End의 Impact 시간 조회
        // -------------------------------------------------

        if (!animationController.TryGetAnimationTiming(
                BossAnimationKey.MoveEnd,
                landingEventName,
                out float endDuration,
                out float landingTime))
        {
            Debug.LogWarning(
                "[BossMovement] Move End의 " +
                "애니메이션 정보를 가져올 수 없습니다.",
                this
            );

            return false;
        }


        // -------------------------------------------------
        // 3. Event 누락 대응
        // -------------------------------------------------

        // Spine Event가 없는 보스도 이동할 수 있도록
        // Inspector에 설정된 대체 시간을 사용한다.

        if (takeoffTime < 0f)
        {
            takeoffTime =
                startDuration *
                fallbackTakeoffNormalizedTime;

            Debug.LogWarning(
                $"[BossMovement] {takeoffEventName} Event가 " +
                "없어 대체 도약 시간을 사용합니다.",
                this
            );
        }

        if (landingTime < 0f)
        {
            landingTime =
                endDuration *
                fallbackLandingNormalizedTime;

            Debug.LogWarning(
                $"[BossMovement] {landingEventName} Event가 " +
                "없어 대체 착지 시간을 사용합니다.",
                this
            );
        }

        takeoffTime =
            Mathf.Clamp(
                takeoffTime,
                0f,
                startDuration
            );

        landingTime =
            Mathf.Clamp(
                landingTime,
                0f,
                endDuration
            );


        // -------------------------------------------------
        // 4. 전체 공중 이동 타임라인 계산
        // -------------------------------------------------

        // <변경부분>
        // Move Start와 Move End를 하나의 연속된
        // 애니메이션 타임라인으로 취급한다.
        //
        // Move End의 Impact 시간에 Move Start의
        // 전체 길이를 더하여 최종 착지 시간을 계산한다.

        float impactTimelineTime =
            startDuration + landingTime;

        float flightDuration =
            impactTimelineTime - takeoffTime;

        if (flightDuration <= 0.0001f)
        {
            Debug.LogWarning(
                "[BossMovement] Spine Jump의 " +
                "유효한 공중 이동 시간이 없습니다.",
                this
            );

            return false;
        }


        // -------------------------------------------------
        // 5. Apex Event 시간 조회
        // -------------------------------------------------

        float apexTimelineTime =
            ResolveApexTimelineTime(
                startDuration,
                takeoffTime,
                impactTimelineTime
            );


        // -------------------------------------------------
        // 6. Move Start / Move End 재생
        // -------------------------------------------------

        Vector3 startPosition =
            movementRoot.position;

        isMoving = true;

        if (!animationController.TryPlaySpineJumpSequence(
                spineJumpPlaybackSpeed,
                ascentSpeedMultiplier,
                descentSpeedMultiplier,
                jumpMixDuration,
                apexHoldDuration,
                out int requestVersion))
        {
            isMoving = false;

            return false;
        }

        // <변경부분>
        // 이전 이동에서 실행한 착지 연출 상태를 정리한다.
        // 새로운 이동에서는 슬로우와 Shake를 다시 실행한다.

        ResetLandingEffects();


        // <변경부분>
        // 현재 이동에서 사용할 Wave Controller와
        // 보스 점유 크기를 준비한다.

        PrepareMoveWave();

        // <변경부분>
        // Move Start 애니메이션 시작 시점부터
        // 착지 예정 위치를 렌더링에 사용할 수 있도록 저장한다.
        moveSortingTarget = targetPosition;


        // -------------------------------------------------
        // 7. 실제 좌표 이동 시작
        // -------------------------------------------------

        StartCoroutine(
            SpineJumpMovementRoutine(
                startPosition,
                targetPosition,
                requestVersion,
                startDuration,
                endDuration,
                takeoffTime,
                apexTimelineTime,
                landingTime,
                impactTimelineTime
            )
        );

        return true;
    }


    // =====================================================
    // Apex Event
    // =====================================================

    // <변경부분>
    // Apex Event를 Move Start / Move End 양쪽에서 찾는다.
    //
    // Takeoff와 Impact 사이에 존재하는
    // 유효한 Apex Event만 사용한다.
    //
    // 양쪽에 모두 존재한다면 먼저 발생하는 Event를 사용한다.

    private float ResolveApexTimelineTime(
        float startDuration,
        float takeoffTime,
        float impactTimelineTime)
    {
        if (animationController.TryGetAnimationTiming(
                BossAnimationKey.MoveStart,
                apexEventName,
                out _,
                out float startApexTime))
        {
            if (startApexTime >= 0f &&
                IsValidApexTime(
                    startApexTime,
                    takeoffTime,
                    impactTimelineTime))
            {
                return startApexTime;
            }
        }

        if (animationController.TryGetAnimationTiming(
                BossAnimationKey.MoveEnd,
                apexEventName,
                out _,
                out float endApexTime))
        {
            float combinedApexTime =
                startDuration + endApexTime;

            if (endApexTime >= 0f &&
                IsValidApexTime(
                    combinedApexTime,
                    takeoffTime,
                    impactTimelineTime))
            {
                return combinedApexTime;
            }
        }

        // Apex Event가 없거나 유효하지 않으면
        // 기존 방식인 Move Start 종료 시점을 사용한다.

        Debug.LogWarning(
            $"[BossMovement] 유효한 {apexEventName} Event가 " +
            "없어 대체 최고점 시간을 사용합니다.",
            this
        );

        if (IsValidApexTime(
                startDuration,
                takeoffTime,
                impactTimelineTime))
        {
            return startDuration;
        }

        // Move Start 종료 지점도 유효하지 않으면
        // 전체 공중 이동 타임라인의 중앙을 사용한다.

        return Mathf.Lerp(
            takeoffTime,
            impactTimelineTime,
            0.5f
        );
    }

    private bool IsValidApexTime(
        float apexTime,
        float takeoffTime,
        float impactTime)
    {
        return
            apexTime > takeoffTime + 0.0001f &&
            apexTime < impactTime - 0.0001f;
    }


    // =====================================================
    // Spine Jump Movement Routine
    // =====================================================

    private IEnumerator SpineJumpMovementRoutine(
        Vector3 startPosition,
        Vector3 targetPosition,
        int requestVersion,
        float startDuration,
        float endDuration,
        float takeoffTime,
        float apexTimelineTime,
        float landingTime,
        float impactTimelineTime)
    {
        // 별도의 Time.deltaTime 누적 시간을 사용하지 않는다.
        //
        // 현재 재생 중인 Spine의 실제 애니메이션
        // 시간을 기준으로 이동 진행률을 계산한다.
        //
        // Spine 재생 속도가 변경되거나
        // 슬로우 모션이 적용되어도 동기화를 유지한다.

        // <변경부분> 코루틴마다 한 번. 속도 변경 및 프레임 건너뛰기 대응.
        bool takeoffPlayed = false;
        bool landingPlayed = false;

        float apexRatio =
            Mathf.Clamp(
                apexPositionRatio,
                0.01f,
                0.99f
            );

        float ascentDuration =
            apexTimelineTime - takeoffTime;

        float descentDuration =
            impactTimelineTime - apexTimelineTime;

        while (
            isMoving &&
            movementRoot != null &&
            animationController != null)
        {
            if (!animationController
                    .TryGetSpineJumpPlaybackTime(
                        requestVersion,
                        out bool isLandingAnimation,
                        out float animationTime))
            {
                // 다른 애니메이션으로 교체된 경우
                // 기존 점프를 중단한다.
                //
                // 새로운 애니메이션을 Idle로 덮어쓰지 않는다.

                break;
            }


            // ---------------------------------------------
            // 1. 전체 애니메이션 진행 시간
            // ---------------------------------------------

            float timelineTime;

            if (!isLandingAnimation)
            {
                timelineTime =
                    Mathf.Clamp(
                        animationTime,
                        0f,
                        startDuration
                    );
            }
            else
            {
                timelineTime =
                    startDuration +
                    Mathf.Clamp(
                        animationTime,
                        0f,
                        endDuration
                    );
            }


            // ---------------------------------------------
            // 2. 실제 좌표 이동 진행률
            // ---------------------------------------------

            if (!takeoffPlayed && timelineTime >= takeoffTime)
            {
                takeoffPlayed = true;


                // <변경부분>
                // 일반 이동의 실제 도약 시점에
                // 기존 타일 점유를 해제한다.
                //
                // 타일 반동이 시작되기 전에
                // 다음 착지 예정 영역을 계산한다.

                if (bossBattleController != null)
                {
                    bossBattleController.NotifyBossTakeoff(
                        this,
                        targetPosition
                    );
                }


                if (JumpDust != null)
                {
                    JumpDust.PlayTakeoff(startPosition, takeoffDustScale);
                }


                // <변경부분>
                // 일반 이동의 Takeoff 이벤트와 동일한 시점에
                // 출발 위치를 기준으로 지면 Wave를 실행한다.
                //
                // 이미 착지 시점까지 진행된 경우에는
                // 불필요한 도약 Wave를 생략한다.

                if (activeMoveWave != null &&
                    moveTakeoffWave != null &&
                    moveTakeoffWave.enableWave &&
                    timelineTime < impactTimelineTime)
                {
                    if (activeMoveWave.TryPlayTakeoffWave(
                            startPosition,
                            activeMoveWaveSize,
                            moveTakeoffWave,
                            out int takeoffWaveVersion))
                    {
                        activeMoveWaveVersion =
                            takeoffWaveVersion;

                        Debug.Log(
                            $"[BossMovement] Takeoff Wave 실행 | " +
                            $"Position: {startPosition} | " +
                            $"Size: {activeMoveWaveSize} | " +
                            $"Version: {activeMoveWaveVersion}",
                            this
                        );
                    }
                }
            }

            float moveProgress;

            if (timelineTime <= takeoffTime)
            {
                // Takeoff 이전에는 이동하지 않는다.

                moveProgress = 0f;
            }
            else if (timelineTime >= impactTimelineTime)
            {
                // Impact 이후에는 목적지 위치를 유지한다.

                moveProgress = 1f;
            }
            else if (timelineTime <= apexTimelineTime)
            {
                // Takeoff부터 Apex까지
                // 설정된 최고점 위치로 이동한다.

                float ascentProgress =
                    Mathf.Clamp01(
                        (timelineTime - takeoffTime) /
                        ascentDuration
                    );

                moveProgress =
                    ascentProgress * apexRatio;
            }
            else
            {
                // Apex부터 Impact까지
                // 남은 이동 거리를 진행한다.

                float descentProgress =
                    Mathf.Clamp01(
                        (timelineTime - apexTimelineTime) /
                        descentDuration
                    );

                moveProgress =
                    apexRatio +
                    descentProgress * (1f - apexRatio);
            }


            // ---------------------------------------------
            // 3. 실제 월드 좌표 적용
            // ---------------------------------------------

            // 수직 도약 높이는 Spine이 담당한다.
            //
            // Unity Root는 실제 지면 좌표만 이동한다.

            movementRoot.position =
                Vector3.Lerp(
                    startPosition,
                    targetPosition,
                    moveProgress
                );


            // ---------------------------------------------
            // 4. Impact 시점
            // ---------------------------------------------

            if (isLandingAnimation &&
                animationTime >= landingTime)
            {
                // 착지 순간 목적지 좌표를 확정한다.
                //
                // 이후 착지 반동 구간에서는
                // 추가 이동을 하지 않는다.

                movementRoot.position =
      targetPosition;

                if (!landingPlayed)
                {
                    landingPlayed = true;

                    // <변경부분>
                    // 실제 착지 이후부터는 등록된 점유 영역을
                    // 렌더링 정렬 기준으로 사용한다.
                    moveSortingTarget = null;


                    // <변경부분>
                    // 실제 착지 시점에 새로운 점유 영역을 확정한다.
                    //
                    // 보드 외부에 착지하면 점유하지 않는다.

                    if (bossBattleController != null)
                    {
                        bossBattleController.NotifyBossLanding(
                            this
                        );
                    }

                    if (JumpDust != null)
                    {
                        JumpDust.PlayLanding(targetPosition, landingDustScale);
                    }


                    // <변경부분>
                    // 일반 이동의 실제 Impact 시점에
                    // 최종 착지 위치를 기준으로 Wave를 실행한다.
                    //
                    // 현재 이동에서 발생한 Takeoff Wave가
                    // 남아 있다면 복구한 후 Impact로 교체한다.

                    if (activeMoveWave != null)
                    {
                        int takeoffWaveVersion =
                            activeMoveWaveVersion;

                        if (moveImpactWave != null &&
                            moveImpactWave.enableWave)
                        {
                            bool impactStarted =
                                activeMoveWave
                                    .TryPlayWorldImpactAfterTakeoff(
                                        targetPosition,
                                        activeMoveWaveSize,
                                        moveImpactWave,
                                        takeoffWaveVersion,
                                        out int impactWaveVersion
                                    );

                            if (impactStarted)
                            {
                                activeMoveWaveVersion =
                                    impactWaveVersion;

                                Debug.Log(
                                    $"[BossMovement] Impact Wave 실행 | " +
                                    $"Position: {targetPosition} | " +
                                    $"Size: {activeMoveWaveSize} | " +
                                    $"Version: {activeMoveWaveVersion}",
                                    this
                                );
                            }
                            else
                            {
                                // 착지 Wave 실행에 실패한 경우
                                // 현재 도약의 남은 반동만 정리한다.

                                StopMoveWave();

                                Debug.LogWarning(
                                    "[BossMovement] Impact Wave 실행 실패",
                                    this
                                );
                            }
                        }
                        else
                        {
                            // 착지 Wave를 사용하지 않는 경우에도
                            // 남아 있는 도약 Wave를 정리한다.

                            StopMoveWave();
                        }
                    }
                }
            }


            // ---------------------------------------------
            // 5. 착지 슬로우 모션 / 화면 흔들림
            // ---------------------------------------------

            // <변경부분>
            // Move End 구간에서 착지 연출 타이밍을 전달한다.
            //
            // 슬로우 모션의 시작 시점과 Impact 판정은
            // BossLandingFeedbackController가 관리한다.
            //
            // 같은 이동에서 연출이 중복되지 않도록
            // requestVersion을 함께 전달한다.

            if (isLandingAnimation &&
                landingFeedbackController != null)
            {
                // <변경부분>
                // 일반 이동 전용 착지 연출 설정을 전달한다.

                landingFeedbackController.UpdateLandingFeedback(
                    requestVersion,
                    animationTime,
                    landingTime,
                    landingSettings
                );
            }


            // ---------------------------------------------
            // 6. Move End 종료
            // ---------------------------------------------

            if (isLandingAnimation &&
                animationTime >= endDuration)
            {
                movementRoot.position =
                    targetPosition;

                animationController.PlayIdle();

                isMoving = false;

                // 정상적으로 착지한 경우에는
                // 남은 슬로우 모션 지속 시간을 유지한다.
                //
                // Feedback Controller가 설정한 시간이 지나면
                // 자동으로 원래 시간 배율로 복원한다.

                yield break;
            }

            yield return null;
        }


        // ---------------------------------------------
        // 비정상 종료 및 애니메이션 교체
        // ---------------------------------------------

        // 이동 중 다른 애니메이션으로 교체되거나
        // 기존 참조가 사라진 경우 착지 연출도 정리한다.

        if (landingFeedbackController != null)
        {
            landingFeedbackController.CancelLandingFeedback();
        }

        if (JumpDust != null)
        {
            JumpDust.StopDust();
        }


        // <변경부분>
        // 비정상 종료된 일반 이동에서 발생한
        // 타일 및 기물의 반동을 복구한다.

        StopMoveWave();

        isMoving = false;


        // <변경부분>
        // 애니메이션 교체 등으로 이동이 중단되면
        // 현재 지면 위치를 기준으로 점유 정보를 복구한다.

        if (bossBattleController != null)
        {
            bossBattleController.NotifyBossMovementInterrupted(
                this
            );
        }
    }


    // =====================================================
    // Cancel Movement
    // =====================================================

    public void CancelMovement()
    {
        // <변경부분>
        // 이동이 이미 종료되었더라도 남아 있는
        // 슬로우 모션을 즉시 복구할 수 있도록 한다.

        if (slamOwner != null)
        {
            slamOwner.CancelSlam();
        }

        ResetLandingEffects();


        // <변경부분>
        // 이동 취소 및 오브젝트 비활성화 시
        // 현재 일반 이동에서 시작한 Wave를 복구한다.

        StopMoveWave();


        if (!isMoving)
        {
            return;
        }

        StopAllCoroutines();

        isMoving = false;


        // <변경부분>
        // 수동 이동 취소 시 실제 정지 위치를 기준으로
        // 논리 점유 정보를 다시 계산한다.

        if (bossBattleController != null)
        {
            bossBattleController.NotifyBossMovementInterrupted(
                this
            );
        }


        // 이동을 중단해도 이전 위치로 강제 복귀하지 않는다.
        // 현재 위치에서 기본 Idle 상태로 돌아간다.

        if (animationController != null &&
            animationController.isActiveAndEnabled)
        {
            animationController.PlayIdle();
        }
    }


    // =====================================================
    // Movement Test
    // =====================================================

    [ContextMenu("Move To Test Target")]
    private void MoveToTestTarget()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "[BossMovement] Play Mode에서 테스트하세요.",
                this
            );

            return;
        }

        if (testTarget == null)
        {
            Debug.LogWarning(
                "[BossMovement] Test Target이 없습니다.",
                this
            );

            return;
        }

        TryMoveTo(
            testTarget.position
        );
    }

    [ContextMenu("Cancel Test Movement")]
    private void CancelTestMovement()
    {
        CancelMovement();
    }
}