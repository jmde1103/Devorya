using System.Collections;
using Spine;
using Spine.Unity;
using UnityEngine;

// <변경부분>
// 보스 Spine Visual 전용 애니메이션 컨트롤러.
//
// 실제 보스 이동, 타일 점유, 체력, 전투 판정은
// 별도의 보스 시스템에서 관리한다.
//
// 이 컴포넌트는 Spine 애니메이션 재생만 담당한다.

public enum BossAnimationKey
{
    Idle = 0,

    MoveStart = 1,
    MoveEnd = 8,

    SlamStart = 9,
    SlamEnd = 10,

    AttackChanceStart = 11,
    AttackChanceIdle = 12,
    AttackChanceEnd = 13,

    Hit = 14,

    Action1 = 15,
    Action2 = 16,
    Action3 = 17,
    Action4 = 18
}

[DisallowMultipleComponent]
public class BossSpineAnimationController : MonoBehaviour
{
    // =====================================================
    // Spine
    // =====================================================

    [Header("Spine")]

    [SerializeField]
    private SkeletonAnimation skeletonAnimation;

    [SerializeField]
    private bool playIdleOnEnable = true;


    // =====================================================
    // Basic Animation
    // =====================================================

    [Header("Basic Animation")]

    [SpineAnimation]
    [SerializeField]
    private string idleAnimation = "Idle";

    [SpineAnimation]
    [SerializeField]
    private string hitAnimation = "Hit";


    // =====================================================
    // Boss Hit Slow Motion
    // =====================================================

    [Header("Boss Hit Slow Motion")]

    [SerializeField]
    private bool enableBossHitSlowMotion = true;

    [Tooltip("피격 직후 Hit 애니메이션 재생 속도")]
    [SerializeField, Range(0.01f, 1f)]
    private float bossHitSlowScale = 0.2f;

    [Tooltip("피격 슬로우 유지 시간")]
    [SerializeField, Min(0f)]
    private float bossHitSlowDuration = 0.12f;

    [Tooltip("정상 재생 속도로 복귀하는 시간")]
    [SerializeField, Min(0f)]
    private float bossHitRecoveryDuration = 0.12f;


    // =====================================================
    // Movement Animation
    // =====================================================

    // <변경부분>
    // 모든 보스가 공통으로 사용하는
    // Spine Jump 이동 애니메이션.

    [Header("Movement Animation")]

    [SpineAnimation]
    [SerializeField]
    private string moveStartAnimation = "Move Start";

    [SpineAnimation]
    [SerializeField]
    private string moveEndAnimation = "Move End";


    // =====================================================
    // Slam Animation
    // =====================================================

    [Header("Slam Animation")]

    [SpineAnimation]
    [SerializeField]
    private string slamStartAnimation = "Slam_Start";

    [SpineAnimation]
    [SerializeField]
    private string slamEndAnimation = "Slam_End";


    // =====================================================
    // Attack Chance Animation
    // =====================================================

    [Header("Attack Chance Animation")]

    [SpineAnimation]
    [SerializeField]
    private string attackChanceStartAnimation =
        "Attack Chance_Start";

    [SpineAnimation]
    [SerializeField]
    private string attackChanceIdleAnimation =
        "Attack Chance_Idle";

    [SpineAnimation]
    [SerializeField]
    private string attackChanceEndAnimation =
        "Attack Chance_End";


    // =====================================================
    // Custom Action Animation
    // =====================================================

    [Header("Custom Action Animation")]

    // <변경부분>
    // Action1~4는 보스마다 다른 용도로 사용한다.
    // 애니메이션이 없거나 비어 있어도 정상 진행한다.

    [SpineAnimation]
    [SerializeField]
    private string action1Animation = "Action1";

    [SpineAnimation]
    [SerializeField]
    private string action2Animation = "Action2";

    [SpineAnimation]
    [SerializeField]
    private string action3Animation = "Action3";

    [SpineAnimation]
    [SerializeField]
    private string action4Animation = "Action4";


    // =====================================================
    // Animation Test
    // =====================================================

    [Header("Animation Test")]

    [SerializeField]
    private BossAnimationKey testAnimation =
        BossAnimationKey.Idle;


    // =====================================================
    // Runtime
    // =====================================================

    // <변경부분>
    // 이전 애니메이션의 Coroutine이 뒤늦게 종료되어
    // 새 애니메이션을 덮어쓰지 않도록 관리한다.
    private int animationVersion;

    public SkeletonAnimation SkeletonAnimation =>
        skeletonAnimation;


    private void Awake()
    {
        ResolveSkeletonAnimation();
    }

    private void OnEnable()
    {
        if (playIdleOnEnable)
        {
            PlayIdle();
        }
    }

    private void OnDisable()
    {
        animationVersion++;
    }


    // =====================================================
    // Skeleton
    // =====================================================

    private bool ResolveSkeletonAnimation()
    {
        // <변경부분>
        // Inspector 연결이 없다면 현재 오브젝트 및
        // 자식 오브젝트에서 SkeletonAnimation을 검색한다.
        if (skeletonAnimation == null)
        {
            skeletonAnimation =
                GetComponentInChildren<SkeletonAnimation>(
                    true
                );
        }

        if (skeletonAnimation == null)
        {
            return false;
        }

        skeletonAnimation.Initialize(false);

        return
            skeletonAnimation.Skeleton != null &&
            skeletonAnimation.Skeleton.Data != null &&
            skeletonAnimation.AnimationState != null;
    }


    // =====================================================
    // Animation Name
    // =====================================================

    public string GetAnimationName(
        BossAnimationKey animationKey)
    {
        switch (animationKey)
        {
            case BossAnimationKey.Idle:
                return idleAnimation;

            case BossAnimationKey.Hit:
                return hitAnimation;

            case BossAnimationKey.MoveStart:
                return moveStartAnimation;

            case BossAnimationKey.MoveEnd:
                return moveEndAnimation;

            case BossAnimationKey.SlamStart:
                return slamStartAnimation;

            case BossAnimationKey.SlamEnd:
                return slamEndAnimation;

            case BossAnimationKey.AttackChanceStart:
                return attackChanceStartAnimation;

            case BossAnimationKey.AttackChanceIdle:
                return attackChanceIdleAnimation;

            case BossAnimationKey.AttackChanceEnd:
                return attackChanceEndAnimation;

            case BossAnimationKey.Action1:
                return action1Animation;

            case BossAnimationKey.Action2:
                return action2Animation;

            case BossAnimationKey.Action3:
                return action3Animation;

            case BossAnimationKey.Action4:
                return action4Animation;

            default:
                return string.Empty;
        }
    }


    // =====================================================
    // Animation Validation
    // =====================================================

    public bool HasAnimation(
        BossAnimationKey animationKey)
    {
        if (!ResolveSkeletonAnimation())
        {
            return false;
        }

        string animationName =
            GetAnimationName(animationKey);

        if (string.IsNullOrWhiteSpace(animationName))
        {
            return false;
        }

        // <변경부분>
        // 실제 SkeletonData에 존재하는 애니메이션만
        // 재생할 수 있도록 사전에 검사한다.
        return
            skeletonAnimation
                .Skeleton
                .Data
                .FindAnimation(animationName) != null;
    }

    private bool IsOptionalAction(
    BossAnimationKey animationKey)
    {
        return
            animationKey == BossAnimationKey.Action1 ||
            animationKey == BossAnimationKey.Action2 ||
            animationKey == BossAnimationKey.Action3 ||
            animationKey == BossAnimationKey.Action4;
    }


    // =====================================================
    // Animation Event Timing
    // =====================================================

    // <변경부분>
    // 지정된 Spine 애니메이션의 전체 길이와
    // Event가 삽입된 실제 타임라인 시간을 가져온다.
    //
    // Event의 Integer / Float / String 값은 사용하지 않는다.
    //
    // Event가 존재하지 않는 경우 eventTime은 -1을 반환하며,
    // 호출하는 컨트롤러에서 대체 시간을 결정한다.

    public bool TryGetAnimationTiming(
        BossAnimationKey animationKey,
        string eventName,
        out float duration,
        out float eventTime)
    {
        duration = 0f;
        eventTime = -1f;

        if (!HasAnimation(animationKey))
        {
            return false;
        }

        string animationName =
            GetAnimationName(animationKey);

        Spine.Animation animation =
            skeletonAnimation
                .Skeleton
                .Data
                .FindAnimation(animationName);

        if (animation == null ||
            animation.Duration <= 0f)
        {
            return false;
        }

        duration = animation.Duration;

        if (string.IsNullOrWhiteSpace(eventName))
        {
            return true;
        }

        var timelines = animation.Timelines;

        for (int i = 0; i < timelines.Count; i++)
        {
            EventTimeline eventTimeline =
                timelines.Items[i] as EventTimeline;

            if (eventTimeline == null)
            {
                continue;
            }

            Spine.Event[] events =
                eventTimeline.Events;

            for (int j = 0; j < events.Length; j++)
            {
                Spine.Event spineEvent = events[j];

                if (spineEvent == null ||
                    spineEvent.Data == null)
                {
                    continue;
                }

                if (spineEvent.Data.Name != eventName)
                {
                    continue;
                }

                // 동일한 이름의 Event가 여러 개라면
                // 가장 먼저 발생하는 Event를 사용한다.

                if (eventTime < 0f ||
                    spineEvent.Time < eventTime)
                {
                    eventTime = spineEvent.Time;
                }
            }
        }

        return true;
    }


    // =====================================================
    // Animation Playback
    // =====================================================

    private TrackEntry PlayAnimationInternal(
        BossAnimationKey animationKey,
        bool loop)
    {
        if (!isActiveAndEnabled)
        {
            return null;
        }

        if (!HasAnimation(animationKey))
        {
            // <변경부분>
            // 선택형 Action이 존재하지 않는 경우
            // 오류 없이 해당 애니메이션만 생략한다.
            if (!IsOptionalAction(animationKey))
            {
                Debug.LogWarning(
                    $"[BossAnimation] 애니메이션을 찾을 수 없습니다: " +
                    $"{animationKey}",
                    this
                );
            }

            return null;
        }

        animationVersion++;

        return skeletonAnimation.AnimationState.SetAnimation(
            0,
            GetAnimationName(animationKey),
            loop
        );
    }


    // =====================================================
    // Loop Animation
    // =====================================================

    public bool PlayLoop(
        BossAnimationKey animationKey)
    {
        return
            PlayAnimationInternal(
                animationKey,
                true
            ) != null;
    }


    // <변경부분> Slam 전용 트랙과 그림자 이동 구간
    private TrackEntry slamStartTrack;
    private TrackEntry slamEndTrack;
    private float travelTrackTime;

    public bool TryPlaySlamSequence(
        float rise, float fall, float travel, float mix,
        out int version)
    {
        version = -1;

        if (!isActiveAndEnabled ||
            !HasAnimation(BossAnimationKey.SlamStart) ||
            !HasAnimation(BossAnimationKey.SlamEnd) ||
            !skeletonAnimation.isActiveAndEnabled ||
            slamStartAnimation == slamEndAnimation)
            return false;

        var state = skeletonAnimation.AnimationState;

        int expected = unchecked(animationVersion + 1);

        var start = PlayAnimationInternal(
            BossAnimationKey.SlamStart,
            false
        );

        if (start == null ||
            animationVersion != expected ||
            state.GetTrack(0) != start)
            return false;

        // <변경부분>
        // Slam Start의 수직 도약 속도
        start.TimeScale = Mathf.Max(0.01f, rise);

        // <변경부분>
        // Slam Start의 마지막 자세를 유지하면서
        // 그림자가 이동할 시간을 확보한다.
        travelTrackTime =
            Mathf.Max(0f, travel) * start.TimeScale;

        float delay =
            start.Animation.Duration + travelTrackTime;

        var end = state.AddAnimation(
            0,
            slamEndAnimation,
            false,
            delay
        );

        // <변경부분>
        // 낙하 속도와 전환 시간을 개별 적용한다.
        end.TimeScale = Mathf.Max(0.01f, fall);
        end.MixDuration = Mathf.Max(0f, mix);

        slamStartTrack = start;
        slamEndTrack = end;

        version = animationVersion;

        return true;
    }

    // <변경부분>
    // 현재 Slam의 그림자 이동 진행률과
    // 낙하 애니메이션 재생 시간을 조회한다.
    public bool TryGetSlamPlaybackTime(
        int version,
        out float progress,
        out float landingTime)
    {
        return TryGetSlamPlaybackTime(version, out progress, out landingTime, out _);
    }

    // <변경부분> 기존 호출 규약을 유지하고 도약 클립의 재생 시간을 함께 제공한다.
    internal bool TryGetSlamPlaybackTime(
        int version,
        out float progress,
        out float landingTime,
        out float startTime)
    {
        startTime = -1f;
        progress = 0f;
        landingTime = -1f;

        if (version != animationVersion ||
            !isActiveAndEnabled ||
            skeletonAnimation == null ||
            !skeletonAnimation.isActiveAndEnabled ||
            skeletonAnimation.AnimationState == null)
            return false;

        var track =
            skeletonAnimation.AnimationState.GetTrack(0);

        if (track == null || track.Animation == null)
            return false;

        // Slam End가 시작되면 지면 이동은 완료한다.
        if (track == slamEndTrack &&
            track.Animation.Name == slamEndAnimation)
        {
            progress = 1f;
            landingTime = track.AnimationTime;

            return true;
        }

        // 다른 애니메이션으로 교체되었거나
        // 예약된 Slam End가 사라졌다면 중단한다.
        if (track != slamStartTrack ||
            track.Next != slamEndTrack ||
            track.Animation.Name != slamStartAnimation)
            return false;

        // 마지막 자세를 유지하는 동안에도
        // TrackTime은 계속 증가한다.
        startTime = track.AnimationTime;

        float elapsed =
            track.TrackTime - track.Animation.Duration;

        if (elapsed >= 0f)
        {
            progress = travelTrackTime > 0f
                ? Mathf.Clamp01(elapsed / travelTrackTime)
                : 1f;
        }

        return true;
    }


    // =====================================================
    // Spine Jump Animation
    // =====================================================

    // <변경부분>
    // 모든 보스가 공통으로 사용하는 이동 애니메이션.
    //
    // Move Start와 Move End를 하나의 연속된
    // Spine Animation Sequence로 재생한다.
    //
    // 중간에 Idle 애니메이션을 재생하지 않는다.

    public bool TryPlaySpineJumpSequence(
       float playbackSpeed,
       float ascentSpeedMultiplier,
       float descentSpeedMultiplier,
       float jumpMixDuration,
       float apexHoldDuration,
       out int requestVersion)
    {
        requestVersion = -1;

        if (!HasAnimation(
                BossAnimationKey.MoveStart) ||
            !HasAnimation(
                BossAnimationKey.MoveEnd))
        {
            Debug.LogWarning(
                "[BossAnimation] Spine Jump에 필요한 " +
                "Move Start / Move End가 없습니다.",
                this
            );

            return false;
        }

        string startAnimationName =
            GetAnimationName(
                BossAnimationKey.MoveStart
            );

        string endAnimationName =
            GetAnimationName(
                BossAnimationKey.MoveEnd
            );

        if (startAnimationName == endAnimationName)
        {
            Debug.LogWarning(
                "[BossAnimation] Move Start와 Move End는 " +
                "서로 다른 애니메이션이어야 합니다.",
                this
            );

            return false;
        }

        // -------------------------------------------------
        // 전체 및 개별 애니메이션 재생 속도 계산
        // -------------------------------------------------

        // <변경부분>
        // 전체 점프 재생 속도에 상승 및 하강
        // 개별 속도 배율을 곱하여 최종 속도를 계산한다.

        float speed =
            Mathf.Max(0.01f, playbackSpeed);

        float ascentSpeed =
            Mathf.Max(
                0.01f,
                speed *
                Mathf.Max(0.01f, ascentSpeedMultiplier)
            );

        float descentSpeed =
            Mathf.Max(
                0.01f,
                speed *
                Mathf.Max(0.01f, descentSpeedMultiplier)
            );


        // -------------------------------------------------
        // Move Start 재생
        // -------------------------------------------------

        TrackEntry startTrack =
            PlayAnimationInternal(
                BossAnimationKey.MoveStart,
                false
            );

        if (startTrack == null)
        {
            return false;
        }

        // <변경부분>
        // 상승 애니메이션에 개별 재생 속도를 적용한다.

        startTrack.TimeScale = ascentSpeed;

        float startDuration =
            startTrack.Animation.Duration;


        // -------------------------------------------------
        // 최고점 추가 체공 시간 계산
        // -------------------------------------------------

        // <변경부분>
        // 최고점 추가 체공 시간을 Move Start의
        // 실제 Track 시간으로 변환한다.
        //
        // 전체 재생 속도 및 상승 속도가 변경되어도
        // 설정된 추가 체공 시간을 유지한다.

        float holdDuration =
            Mathf.Max(0f, apexHoldDuration);

        float holdTrackDuration =
            holdDuration * ascentSpeed;

        float endAnimationDelay =
            startDuration + holdTrackDuration;


        // -------------------------------------------------
        // Move End 예약 재생
        // -------------------------------------------------

        // <변경부분>
        // Move Start가 종료된 후 마지막 공중 자세를
        // 설정된 체공 시간 동안 유지한다.
        //
        // 체공 시간이 종료되면 Move End를 재생한다.
        //
        // 애니메이션 보간을 위해 Move Start의
        // 종료 시점을 앞당기지 않는다.

        TrackEntry endTrack =
            skeletonAnimation
                .AnimationState
                .AddAnimation(
                    0,
                    endAnimationName,
                    false,
                    endAnimationDelay
                );

        // <변경부분>
        // 하강 애니메이션에 개별 재생 속도를 적용한다.

        endTrack.TimeScale = descentSpeed;


        // -------------------------------------------------
        // 상승 → 하강 애니메이션 보간
        // -------------------------------------------------

        // <변경부분>
        // Move Start의 마지막 자세와 Move End의
        // 시작 자세 사이에 Spine Mix를 적용한다.
        //
        // 0이면 즉시 전환하며,
        // 값이 클수록 부드럽게 연결된다.
        //
        // Idle → Move Start 및 다른 애니메이션의
        // 기존 Mix 설정에는 영향을 주지 않는다.

        endTrack.MixDuration =
            Mathf.Max(0f, jumpMixDuration);


        requestVersion = animationVersion;

        return true;
    }


    // =====================================================
    // Spine Jump Playback State
    // =====================================================

    // <변경부분>
    // 현재 재생 중인 Spine Jump 애니메이션의
    // 실제 타임라인 시간을 가져온다.
    //
    // 새로운 애니메이션 요청으로 기존 점프가
    // 중단된 경우 false를 반환한다.

    public bool TryGetSpineJumpPlaybackTime(
        int requestVersion,
        out bool isLandingAnimation,
        out float animationTime)
    {
        isLandingAnimation = false;
        animationTime = 0f;

        if (requestVersion != animationVersion ||
            !isActiveAndEnabled ||
            skeletonAnimation == null ||
            !skeletonAnimation.isActiveAndEnabled ||
            skeletonAnimation.AnimationState == null)
        {
            return false;
        }

        TrackEntry currentTrack =
            skeletonAnimation
                .AnimationState
                .GetTrack(0);

        if (currentTrack == null ||
            currentTrack.Animation == null)
        {
            return false;
        }

        string currentAnimationName =
            currentTrack.Animation.Name;

        string startAnimationName =
            GetAnimationName(
                BossAnimationKey.MoveStart
            );

        string endAnimationName =
            GetAnimationName(
                BossAnimationKey.MoveEnd
            );

        if (currentAnimationName == startAnimationName)
        {
            isLandingAnimation = false;
        }
        else if (
            currentAnimationName == endAnimationName)
        {
            isLandingAnimation = true;
        }
        else
        {
            return false;
        }

        animationTime =
            currentTrack.AnimationTime;

        return true;
    }


    // =====================================================
    // One Shot Animation
    // =====================================================

    public IEnumerator PlayOnceRoutine(
        BossAnimationKey animationKey,
        BossAnimationKey? returnLoop = null)
    {
        TrackEntry trackEntry =
            PlayAnimationInternal(
                animationKey,
                false
            );

        // <변경부분>
        // 애니메이션이 없으면 대기하지 않고 종료한다.
        if (trackEntry == null)
        {
            yield break;
        }

        int requestVersion = animationVersion;


        // =================================================
        // Boss Hit Slow Motion
        // =================================================

        bool applyHitSlow =
            enableBossHitSlowMotion &&
            animationKey == BossAnimationKey.Hit &&
            returnLoop == BossAnimationKey.AttackChanceIdle;

        float originalTrackSpeed =
            trackEntry.TimeScale;

        float hitSlowElapsed = 0f;

        float slowScale =
            Mathf.Clamp(
                bossHitSlowScale,
                0.01f,
                1f
            );

        float holdDuration =
            Mathf.Max(0f, bossHitSlowDuration);

        float recoveryDuration =
            Mathf.Max(0f, bossHitRecoveryDuration);

        if (applyHitSlow)
        {
            trackEntry.TimeScale =
                originalTrackSpeed * slowScale;
        }


        // <변경부분>
        // 고정된 Wait 시간 대신 실제 Spine의
        // 애니메이션 진행 상태를 확인한다.
        //
        // Spine 4.3 GetTrack 사용

        while (
            requestVersion == animationVersion &&
            isActiveAndEnabled &&
            skeletonAnimation != null &&
            skeletonAnimation.isActiveAndEnabled &&
            skeletonAnimation.AnimationState != null &&
            skeletonAnimation.AnimationState.GetTrack(0) ==
                trackEntry
        )
        {
            if (trackEntry.TrackTime >=
                trackEntry.Animation.Duration)
            {
                if (applyHitSlow)
                {
                    trackEntry.TimeScale =
                        originalTrackSpeed;
                }

                break;
            }


            // =============================================
            // 피격 애니메이션 전용 슬로우 처리
            // =============================================

            if (applyHitSlow)
            {
                if (hitSlowElapsed < holdDuration)
                {
                    trackEntry.TimeScale =
                        originalTrackSpeed * slowScale;
                }
                else if (
                    recoveryDuration > 0f &&
                    hitSlowElapsed <
                        holdDuration + recoveryDuration)
                {
                    float t =
                        Mathf.Clamp01(
                            (hitSlowElapsed - holdDuration) /
                            recoveryDuration
                        );

                    float speed =
                        Mathf.SmoothStep(
                            slowScale,
                            1f,
                            t
                        );

                    trackEntry.TimeScale =
                        originalTrackSpeed * speed;
                }
                else
                {
                    trackEntry.TimeScale =
                        originalTrackSpeed;

                    applyHitSlow = false;
                }
            }

            yield return null;

            // 기존 전투 슬로우의 영향을 받지 않고
            // 실제 시간을 기준으로 감속 시간을 관리한다.
            // 게임이 완전히 일시정지된 경우에는 유지한다.

            if (applyHitSlow &&
                Time.timeScale > 0f)
            {
                hitSlowElapsed +=
                    Time.unscaledDeltaTime;
            }
        }

        // <변경부분>
        // 대기 중 새로운 애니메이션이 재생되었거나
        // 기존 트랙이 교체되면 이전 복귀 처리를 실행하지 않는다.
        //
        // Spine 4.3 GetTrack API 사용.
        if (requestVersion != animationVersion ||
            !isActiveAndEnabled ||
            skeletonAnimation == null ||
            !skeletonAnimation.isActiveAndEnabled ||
            skeletonAnimation.AnimationState == null ||
            skeletonAnimation.AnimationState.GetTrack(0) !=
                trackEntry)
        {
            yield break;
        }

        // 복귀 애니메이션이 지정된 경우에만 전환한다.
        // 지정되지 않으면 마지막 포즈를 유지한다.
        if (returnLoop.HasValue)
        {
            if (returnLoop.Value ==
                BossAnimationKey.AttackChanceIdle)
            {
                PlayIdle(true);
            }
            else
            {
                PlayLoop(returnLoop.Value);
            }
        }
    }


    // =====================================================
    // Idle
    // =====================================================

    public void PlayIdle(
        bool attackChance = false)
    {
        // <변경부분>
        // 일반 대기 상태와 공격 가능 상태를 구분한다.
        if (attackChance)
        {
            if (PlayLoop(
                    BossAnimationKey.AttackChanceIdle))
            {
                return;
            }
        }

        PlayLoop(BossAnimationKey.Idle);
    }


    // =====================================================
    // Hit Animation
    // =====================================================

    public IEnumerator PlayHitRoutine(
        bool attackChance)
    {
        // <변경부분>
        // 피격 후 현재 보스의 상태에 맞는
        // Idle 애니메이션으로 복귀한다.
        yield return PlayOnceRoutine(
            BossAnimationKey.Hit,
            attackChance
                ? BossAnimationKey.AttackChanceIdle
                : BossAnimationKey.Idle
        );
    }


    // =====================================================
    // Animation Test
    // =====================================================

    // <변경부분>
    // 보스전 시스템이 아직 구현되지 않은 상태에서도
    // Prefab의 개별 Spine 애니메이션을 테스트할 수 있다.
    [ContextMenu("Play Selected Test Animation")]
    private void PlaySelectedTestAnimation()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "[BossAnimation] Play Mode에서 테스트하세요.",
                this
            );

            return;
        }

        bool loop =
    testAnimation == BossAnimationKey.Idle ||
    testAnimation == BossAnimationKey.AttackChanceIdle;

        PlayAnimationInternal(
            testAnimation,
            loop
        );
    }

    [ContextMenu("Return To Idle")]
    private void TestReturnToIdle()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        PlayIdle();
    }
}
