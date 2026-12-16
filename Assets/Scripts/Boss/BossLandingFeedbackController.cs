using UnityEngine;

// <변경부분>
// 보스 착지 시 발생하는 충격 연출을 관리한다.
//
// 실제 이동 및 애니메이션 재생에는 관여하지 않으며,
// BossMovementController에서 전달하는 착지 타이밍에
// 맞춰 슬로우 모션과 화면 흔들림을 실행한다.
//
// 이후 Slam 착지 연출에서도 재사용할 수 있다.

[DisallowMultipleComponent]
public class BossLandingFeedbackController : MonoBehaviour
{
    // =====================================================
    // Landing Feedback Settings
    // =====================================================

    // <변경부분>
    // 일반 이동과 Slam에서 각각 독립적으로 보관하는
    // 착지 연출 설정 데이터.

    [System.Serializable]
    public struct Settings
    {
        [Header("Landing Slow Motion")]

        public bool useLandingSlowMotion;

        // Impact 이전에 슬로우 모션을 시작할 시간.
        // Spine 애니메이션 타임라인 기준 초 단위.

        [Min(0f)]
        public float slowMotionLeadTime;

        // 전체 게임에 적용되는 시간 배율.
        // 1이면 정상 속도.

        [Range(0.05f, 1f)]
        public float slowMotionTimeScale;

        // 슬로우 모션의 실제 지속 시간.
        // Time Scale의 영향을 받지 않는다.

        [Min(0f)]
        public float slowMotionDuration;


        [Header("Landing Screen Shake")]

        public bool useLandingScreenShake;

        [Min(0f)]
        public float shakeStrength;

        [Min(0f)]
        public float shakeDuration;
    }


    // =====================================================
    // Legacy Serialized Settings
    // =====================================================

    // <변경부분>
    // 기존 Scene / Prefab의 직렬화 데이터와
    // 기존 UpdateLandingFeedback 호출 호환성을 유지한다.
    //
    // 새로운 연출 설정은 Movement와 Slam에서 관리하므로
    // 이 필드들은 Inspector에 표시하지 않는다.

    [SerializeField, HideInInspector]
    private bool useLandingSlowMotion = true;

    [SerializeField, HideInInspector]
    private float slowMotionLeadTime = 0.05f;

    [SerializeField, HideInInspector]
    private float slowMotionTimeScale = 0.65f;

    [SerializeField, HideInInspector]
    private float slowMotionDuration = 0.18f;

    [SerializeField, HideInInspector]
    private bool useLandingScreenShake = true;

    [SerializeField, HideInInspector]
    private float shakeStrength = 0.08f;

    [SerializeField, HideInInspector]
    private float shakeDuration = 0.15f;


    // =====================================================
    // Runtime
    // =====================================================

    private int activeRequestVersion = -1;

    private bool slowMotionTriggered;
    private bool impactTriggered;

    private bool isSlowMotionActive;

    private float originalTimeScale;
    private float originalFixedDeltaTime;

    private float appliedTimeScale;
    private float appliedFixedDeltaTime;

    private float slowMotionEndTime;


    private void Update()
    {
        if (!isSlowMotionActive)
        {
            return;
        }

        if (Time.unscaledTime >= slowMotionEndTime)
        {
            RestoreSlowMotion();
        }
    }

    private void OnDisable()
    {
        CancelLandingFeedback();
    }


    // =====================================================
    // Landing Timing
    // =====================================================

    // <변경부분>
    // 기존 호출 방식과의 호환성을 유지한다.

    public void UpdateLandingFeedback(
        int requestVersion,
        float animationTime,
        float impactTime)
    {
        UpdateLandingFeedback(
            requestVersion,
            animationTime,
            impactTime,
            new Settings
            {
                useLandingSlowMotion =
                    this.useLandingSlowMotion,

                slowMotionLeadTime =
                    this.slowMotionLeadTime,

                slowMotionTimeScale =
                    this.slowMotionTimeScale,

                slowMotionDuration =
                    this.slowMotionDuration,

                useLandingScreenShake =
                    this.useLandingScreenShake,

                shakeStrength =
                    this.shakeStrength,

                shakeDuration =
                    this.shakeDuration
            }
        );
    }


    // <변경부분>
    // 일반 이동과 Slam은 각각 자신이 보유한
    // 착지 연출 설정을 전달한다.

    public void UpdateLandingFeedback(
        int requestVersion,
        float animationTime,
        float impactTime,
        Settings settings)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        // 새로운 이동 요청에서는 연출 실행 상태를 초기화한다.

        if (activeRequestVersion != requestVersion)
        {
            CancelLandingFeedback();

            activeRequestVersion = requestVersion;
        }


        // -------------------------------------------------
        // 착지 직전 슬로우 모션
        // -------------------------------------------------

        // <변경부분>
        // 현재 이동에서 전달받은 설정을 사용한다.

        float slowMotionStartTime =
            Mathf.Max(
                0f,
                impactTime -
                Mathf.Max(0f, settings.slowMotionLeadTime)
            );

        if (!slowMotionTriggered &&
            animationTime >= slowMotionStartTime)
        {
            slowMotionTriggered = true;

            if (settings.useLandingSlowMotion)
            {
                StartSlowMotion(
                    settings.slowMotionDuration,
                    settings.slowMotionTimeScale
                );
            }
        }


        // -------------------------------------------------
        // Impact 화면 흔들림
        // -------------------------------------------------

        if (!impactTriggered &&
            animationTime >= impactTime)
        {
            impactTriggered = true;

            if (settings.useLandingScreenShake)
            {
                PlayLandingScreenShake(
                    settings.shakeStrength,
                    settings.shakeDuration
                );
            }
        }
    }


    // =====================================================
    // Slow Motion
    // =====================================================

    // <변경부분>
    // 현재 이동에 설정된 지속 시간과 시간 배율을 사용한다.

    private void StartSlowMotion(
        float slowMotionDuration,
        float slowMotionTimeScale)
    {
        if (slowMotionDuration <= 0f ||
            slowMotionTimeScale >= 1f)
        {
            return;
        }

        // 다른 시네마틱이나 일시정지가 이미
        // Time Scale을 제어하고 있다면 덮어쓰지 않는다.

        if (!Mathf.Approximately(
                Time.timeScale,
                1f))
        {
            return;
        }

        originalTimeScale =
            Time.timeScale;

        originalFixedDeltaTime =
            Time.fixedDeltaTime;

        appliedTimeScale =
            originalTimeScale *
            Mathf.Clamp(
                slowMotionTimeScale,
                0.05f,
                1f
            );

        appliedFixedDeltaTime =
            originalFixedDeltaTime *
            (appliedTimeScale / originalTimeScale);

        Time.timeScale =
            appliedTimeScale;

        Time.fixedDeltaTime =
            appliedFixedDeltaTime;

        slowMotionEndTime =
            Time.unscaledTime +
            slowMotionDuration;

        isSlowMotionActive = true;
    }


    // =====================================================
    // Restore Slow Motion
    // =====================================================

    private void RestoreSlowMotion()
    {
        if (!isSlowMotionActive)
        {
            return;
        }

        // 다른 시스템에서 Time Scale을 변경했다면
        // 해당 시스템의 시간 배율을 덮어쓰지 않는다.

        if (Mathf.Approximately(
                Time.timeScale,
                appliedTimeScale))
        {
            Time.timeScale =
                originalTimeScale;
        }

        if (Mathf.Approximately(
                Time.fixedDeltaTime,
                appliedFixedDeltaTime))
        {
            Time.fixedDeltaTime =
                originalFixedDeltaTime;
        }

        isSlowMotionActive = false;
    }


    // =====================================================
    // Screen Shake
    // =====================================================

    // <변경부분>
    // 현재 이동에 설정된 화면 흔들림 강도와
    // 지속 시간을 사용한다.

    private void PlayLandingScreenShake(
        float shakeStrength,
        float shakeDuration)
    {
        if (shakeStrength <= 0f ||
            shakeDuration <= 0f)
        {
            return;
        }

        // BattleScene에서는 기존 Battle Event의
        // 화면 흔들림 기능을 사용한다.

        EventSequenceController battleEventController =
            FindFirstObjectByType<
                EventSequenceController
            >();

        if (battleEventController != null &&
            battleEventController.isActiveAndEnabled)
        {
            battleEventController.PlayExternalScreenShake(
                shakeDuration,
                shakeStrength
            );

            return;
        }

        // EventScene 테스트 환경에서는 기존
        // EventScene의 화면 흔들림 기능을 사용한다.

        EventSceneSequenceController eventSceneController =
            FindFirstObjectByType<
                EventSceneSequenceController
            >();

        if (eventSceneController != null &&
            eventSceneController.isActiveAndEnabled)
        {
            eventSceneController.PlayExternalScreenShake(
                shakeDuration,
                shakeStrength
            );

            return;
        }

        Debug.LogWarning(
            "[BossLandingFeedback] " +
            "사용 가능한 Screen Shake Controller가 없습니다.",
            this
        );
    }


    // =====================================================
    // Cancel Landing Feedback
    // =====================================================

    public void CancelLandingFeedback()
    {
        RestoreSlowMotion();

        activeRequestVersion = -1;

        slowMotionTriggered = false;
        impactTriggered = false;
    }
}
