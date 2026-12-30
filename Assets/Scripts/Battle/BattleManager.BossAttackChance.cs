using System.Collections;
using UnityEngine;

public partial class BattleManager
{
    // =====================================================
    // Boss Attack Chance
    // =====================================================

    private BossBattleController attackChanceBoss;

    private bool isAttackChanceSequenceLocked;


    public bool IsBossAttackChanceActive =>
        attackChanceBoss != null &&
        attackChanceBoss.IsAttackChanceActive;


    public int BossAttackChanceRemainingTurns =>
        attackChanceBoss != null
            ? attackChanceBoss.RemainingAttackChanceTurns
            : 0;


    // =====================================================
    // Attack Chance 시작
    // =====================================================

    internal bool TryBeginBossAttackChance(
        BossBattleController boss)
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            !IsBossBattleStage ||
            isBattleEnded ||
            isActionAnimating ||
            isResolvingTurnEnd ||
            isResolvingBossSlamCapture ||
            isPlayerDeploymentPhase ||
            isBattleIntroActive ||
            isBattleAnnouncementPlaying ||
            Pushing ||
            !CanUseManualCameraDrag ||
            currentTurn != BattleTurn.Player ||
            attackChanceBoss != null ||
            isAttackChanceSequenceLocked ||
            boss == null ||
            !boss.IsInitialized ||
            pieceManager == null ||
            boardManager == null ||
            !pieceManager.IsGridReadyFor(boardManager))
        {
            Debug.LogWarning(
                "[AttackChance] 전투 상태를 확인하세요.",
                this
            );

            return false;
        }

        if (GetAliveBossSummonCount() > 0)
        {
            Debug.LogWarning(
                "[AttackChance] 기존 소환 기물이 남아 있습니다.",
                this
            );

            return false;
        }


        attackChanceBoss = boss;

        isAttackChanceSequenceLocked = true;

        isActionAnimating = true;

        CancelItemTargeting();

        ClearHighlights();

        selectedPiece = null;

        pendingActionTile = null;

        pendingAttackTargetPiece = null;

        if (battleUIController != null)
        {
            battleUIController.HideActionButtons();
        }

        RefreshTypeIconVisuals();

        return true;
    }


    // =====================================================
    // Start 애니메이션 완료
    // =====================================================

    internal void FinishBossAttackChanceStart(
        BossBattleController boss)
    {
        if (attackChanceBoss != boss)
        {
            return;
        }

        isAttackChanceSequenceLocked = false;

        isActionAnimating = false;
    }


    // =====================================================
    // 플레이어 턴 종료 처리
    // =====================================================

    private bool TryProcessBossAttackChanceTurn()
    {
        if (attackChanceBoss == null ||
            !attackChanceBoss.IsAttackChanceActive ||
            currentTurn != BattleTurn.Enemy ||
            isBattleEnded)
        {
            return false;
        }


        bool finished =
            attackChanceBoss.ConsumeAttackChanceTurn();


        // 카운트가 남아 있다면 일반 전투 진행

        if (!finished)
        {
            // 상대 기물이 없는 경우
            // 적 턴을 정상 종료하고 플레이어 턴으로 복귀

            if (pieceManager != null &&
                !pieceManager.HasAnyPiece(PieceTeam.Enemy))
            {
                EndTurn();

                return true;
            }

            // 상대 기물이 남아 있으면 기존 AI 사용

            return false;
        }


        // 카운트가 0이라면 보스 행동 시작

        isAttackChanceSequenceLocked = true;

        isActionAnimating = true;

        StartCoroutine(
            ResolveBossAttackChanceEnd(
                attackChanceBoss
            )
        );

        return true;
    }


    // =====================================================
    // Attack Chance End 및 보스 복귀
    // =====================================================

    private IEnumerator ResolveBossAttackChanceEnd(
        BossBattleController boss)
    {
        // 실행 당시의 실제 보스 인스턴스 기억

        var owner =
            boss != null
                ? boss.BossInstance
                : null;

        bool completed = false;

        try
        {
            if (boss != null &&
                boss.IsInitialized &&
                !isBattleEnded)
            {
                // 공통 End 및 보스 전용 행동 완료 대기

                yield return
                    boss.PlayAttackChanceReturnRoutine();
            }
        }
        finally
        {
            // 동일한 보스 인스턴스인 경우에만
            // 현재 전투 상태를 정리한다.

            if (boss != null &&
                owner != null &&
                boss.BossInstance == owner &&
                attackChanceBoss == boss)
            {
                boss.ResetAttackChanceState();

                completed = true;

                attackChanceBoss = null;

                isAttackChanceSequenceLocked = false;

                isActionAnimating = false;
            }
        }


        // 기존 보스가 제거되거나 교체된 경우
        // 이전 코루틴이 임의로 턴을 종료하지 않는다.

        if (completed &&
            !isBattleEnded &&
            currentTurn == BattleTurn.Enemy &&
            !isAttackChanceSequenceLocked &&
            isActiveAndEnabled)
        {
            EndTurn();
        }
    }


    // =====================================================
    // 보스 제거 및 취소
    // =====================================================

    internal void CancelBossAttackChance(
        BossBattleController boss)
    {
        if (attackChanceBoss != boss)
        {
            return;
        }

        if (isAttackChanceSequenceLocked)
        {
            isActionAnimating = false;
        }

        attackChanceBoss = null;

        isAttackChanceSequenceLocked = false;
    }
}
