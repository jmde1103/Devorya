using System.Collections;
using UnityEngine;


// =====================================================
// 보스별 Attack Chance 패턴 인터페이스
// =====================================================

public interface IBossAttackChancePattern
{
    // 해당 보스의 패턴 실행 가능 여부
    bool CanStart(BossBattleController boss);

    // Attack Chance End 이후 전용 행동
    IEnumerator PlayAfterEnd(BossBattleController boss);
}


// =====================================================
// BossBattleController - Attack Chance
// =====================================================

public partial class BossBattleController
{
    private MonoBehaviour chancePattern;

    private System.Action chanceTakeoff;

    // 이전 실행의 코루틴이 새로운 보스에
    // 영향을 주지 않도록 실행 버전 관리

    private int chanceVersion;


    // =====================================================
    // Attack Chance 테스트
    // =====================================================

    [ContextMenu("Boss Test/Start Attack Chance")]
    private void TestStartAttackChance()
    {
        TryStartAttackChance();
    }


    // =====================================================
    // Attack Chance 시작
    // =====================================================

    public bool TryStartAttackChance()
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            !IsInitialized ||
            isAttackChanceActive ||
            isAttackChanceReturning ||
            battleManager == null ||
            movementController == null ||
            movementController.IsMoving ||
            animationController == null ||
            !animationController.isActiveAndEnabled ||
            !HasBoardOccupancy ||
            pendingLandingNeedsRefresh ||
            (tileImpactWave != null &&
             tileImpactWave.IsPlaying))
        {
            Debug.LogWarning(
                "[AttackChance] 현재 시작할 수 없는 상태입니다.",
                this
            );

            return false;
        }


        // 공통 필수 애니메이션 확인

        var a = animationController;

        if (!a.HasAnimation(
                BossAnimationKey.AttackChanceStart) ||
            !a.HasAnimation(
                BossAnimationKey.AttackChanceIdle) ||
            (playAttackChanceEnd &&
             !a.HasAnimation(
                 BossAnimationKey.AttackChanceEnd)))
        {
            Debug.LogWarning(
                "[AttackChance] 필수 애니메이션 누락",
                this
            );

            return false;
        }


        // -------------------------------------------------
        // 현재 생성된 보스 프리팹의 전용 패턴 검색
        // -------------------------------------------------

        MonoBehaviour selected = null;

        foreach (var component in
                 bossInstance.GetComponentsInChildren<
                     MonoBehaviour>())
        {
            if (!(component is IBossAttackChancePattern) ||
                !component.isActiveAndEnabled)
            {
                continue;
            }

            if (selected != null)
            {
                Debug.LogError(
                    "[AttackChance] 활성 패턴이 중복되어 있습니다.",
                    this
                );

                return false;
            }

            selected = component;
        }


        // 전용 패턴이 없는 기존 보스는
        // 기존 배경 복귀 점프를 사용한다.

        bool ready =
            selected == null
                ? CanJumpHome()
                : ((IBossAttackChancePattern)selected)
                    .CanStart(this);

        if (!ready ||
            !battleManager.TryBeginBossAttackChance(this))
        {
            return false;
        }


        chancePattern = selected;

        remainingAttackChanceTurns =
            Mathf.Max(1, attackChanceTurns);

        isAttackChanceActive = true;

        isAttackChanceReturning = false;

        attackChanceTakeoffHandled = false;

        chanceTakeoff = null;


        Debug.Log(
            $"[AttackChance] 패턴 등록 | " +
            $"{(selected != null ? selected.GetType().Name : "Default")}",
            this
        );


        StartCoroutine(
            PlayAttackChanceStartRoutine(
                ++chanceVersion
            )
        );

        return true;
    }


    // =====================================================
    // Attack Chance Start → Idle
    // =====================================================

    private IEnumerator PlayAttackChanceStartRoutine(
        int version)
    {
        yield return animationController.PlayOnceRoutine(
            BossAnimationKey.AttackChanceStart,
            BossAnimationKey.AttackChanceIdle
        );

        if (version != chanceVersion ||
            !IsInitialized ||
            !isAttackChanceActive ||
            battleManager == null)
        {
            yield break;
        }


        // 시작 연출 잠금만 해제한다.
        // Attack Chance 등록은 유지한다.

        battleManager.FinishBossAttackChanceStart(this);

        Debug.Log(
            $"[AttackChance] 시작 완료 | " +
            $"남은 턴: {remainingAttackChanceTurns}",
            this
        );
    }


    // =====================================================
    // 턴 카운트 감소
    // =====================================================

    internal bool ConsumeAttackChanceTurn()
    {
        if (!isAttackChanceActive ||
            isAttackChanceReturning ||
            !IsInitialized)
        {
            return false;
        }

        remainingAttackChanceTurns =
            Mathf.Max(
                0,
                remainingAttackChanceTurns - 1
            );

        Debug.Log(
            $"[AttackChance] 남은 턴: " +
            $"{remainingAttackChanceTurns}",
            this
        );

        return remainingAttackChanceTurns == 0;
    }


    // =====================================================
    // Attack Chance End → 보스 전용 패턴
    // =====================================================

    internal IEnumerator PlayAttackChanceReturnRoutine()
    {
        int version = chanceVersion;

        isAttackChanceReturning = true;

        attackChanceTakeoffHandled = false;


        // 일반 Idle을 중간에 재생하지 않는다.

        if (playAttackChanceEnd)
        {
            var end =
                animationController.PlayOnceRoutine(
                    BossAnimationKey.AttackChanceEnd
                );

            bool applied = false;

            while (version == chanceVersion &&
                   IsInitialized &&
                   end.MoveNext())
            {
                if (!applied)
                {
                    var spine =
                        animationController.SkeletonAnimation;

                    var track =
                        spine == null
                            ? null
                            : spine.AnimationState?.GetTrack(0);

                    if (track != null)
                    {
                        track.TimeScale =
                            Mathf.Max(
                                0.01f,
                                attackChanceEndPlaybackSpeed
                            );

                        applied = true;
                    }
                }

                yield return end.Current;
            }
        }


        if (version != chanceVersion ||
            !IsInitialized ||
            !isAttackChanceActive)
        {
            yield break;
        }


        // -------------------------------------------------
        // 보스별 전용 패턴 실행
        // -------------------------------------------------

        IEnumerator action =
            chancePattern != null &&
            chancePattern.isActiveAndEnabled
                ? ((IBossAttackChancePattern)chancePattern)
                    .PlayAfterEnd(this)
                : JumpHome(null);


        // 전용 행동이 끝날 때까지 전투 턴 유지

        while (version == chanceVersion &&
               action != null &&
               action.MoveNext())
        {
            yield return action.Current;
        }
    }


    // =====================================================
    // 배경 복귀 위치 계산
    // =====================================================

    private Vector3 GetAttackChanceReturnPosition()
    {
        if (attackChanceReturnPoint != null)
        {
            return attackChanceReturnPoint.position;
        }

        // 현재 확대 / 축소 배율 적용

        return bossVisualRoot.TransformPoint(
            initialBossGroundLocal
        );
    }


    // =====================================================
    // 배경 복귀 가능 여부
    // =====================================================

    internal bool CanJumpHome()
    {
        if (boardManager == null ||
            activeBossData == null ||
            animationController == null ||
            !animationController.HasAnimation(
                BossAnimationKey.MoveStart) ||
            !animationController.HasAnimation(
                BossAnimationKey.MoveEnd) ||
            !BossBoardPositionUtility.TryResolveWorldArea(
                boardManager,
                GetAttackChanceReturnPosition(),
                activeBossData.occupancySize,
                out RectInt area) ||
            new RectInt(
                0,
                0,
                boardManager.Width,
                boardManager.Height
            ).Overlaps(area))
        {
            Debug.LogWarning(
                "[AttackChance] 이동 애니메이션 또는 복귀 위치 확인",
                this
            );

            return false;
        }

        return true;
    }


    // =====================================================
    // 공통 배경 복귀 점프
    // =====================================================

    internal IEnumerator JumpHome(
        System.Action onTakeoff)
    {
        int version = chanceVersion;

        chanceTakeoff = onTakeoff;


        if (!CanJumpHome() ||
            movementController == null ||
            !movementController.TryMoveTo(
                GetAttackChanceReturnPosition()))
        {
            chanceTakeoff = null;

            if (animationController != null)
            {
                animationController.PlayIdle();
            }

            Debug.LogWarning(
                "[AttackChance] 배경 복귀 실패",
                this
            );

            yield break;
        }


        // End → Move Start 애니메이션 보간

        var spine =
            animationController.SkeletonAnimation;

        var track =
            spine == null
                ? null
                : spine.AnimationState?.GetTrack(0);

        if (track != null)
        {
            track.MixDuration =
                Mathf.Max(
                    0f,
                    attackChanceMoveMix
                );
        }


        // 공통 이동 완료 대기

        while (version == chanceVersion &&
               IsInitialized &&
               movementController != null &&
               movementController.IsMoving)
        {
            yield return null;
        }


        if (version == chanceVersion &&
            IsInitialized)
        {
            Debug.Log(
                "[AttackChance] 복귀 이동 종료",
                this
            );
        }
    }


    // =====================================================
    // Attack Chance 초기화
    // =====================================================

    internal void ResetAttackChanceState()
    {
        chanceVersion++;

        chancePattern = null;

        chanceTakeoff = null;

        remainingAttackChanceTurns = 0;

        isAttackChanceActive = false;

        isAttackChanceReturning = false;

        attackChanceTakeoffHandled = false;
    }
}
