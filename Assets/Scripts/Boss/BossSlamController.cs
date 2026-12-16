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

    [Header("Slam Test")]

    // 비어 있으면 일반 이동의 Test Target을 사용한다.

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

    private int version;

    public bool IsSlamming { get; private set; }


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
                    null,
                    out _,
                    out _) ||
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
                out float time))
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

        root.position =
            t >= 1f
                ? to
                : Vector3.Lerp(from, to, t);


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

        if (feedback != null)
        {
            // <변경부분>
            // Slam 전용 착지 연출 설정을 전달한다.

            feedback.UpdateLandingFeedback(
                version,
                time,
                impact,
                landingSettings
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

        // 일반 이동과 공유하는 이동 잠금을 해제한다.

        if (move != null)
        {
            move.ReleaseSlam(
                this,
                completed ? feedback : null
            );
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

    [ContextMenu("Cancel Test Slam")]
    private void CancelTestSlam()
    {
        CancelSlam();
    }
}
