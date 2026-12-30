using UnityEngine;

public partial class BattleManager
{
    // =====================================================
    // Boss Automatic Return Runtime
    // =====================================================

    // 현재 소환 사이클에 실제 기물이 생성되었는지 확인

    private bool bossReturnGroupStarted;


    // 현재 소환 그룹의 King 캡처 여부

    private bool bossReturnKingCaptured;


    // 중복 복귀 예약 방지

    private bool bossReturnRequested;


    // 확정된 복귀 목표 좌표

    private Vector2Int bossReturnTargetTile;


    // =====================================================
    // Boss Return Reset
    // =====================================================

    private void ResetBossReturnFlow()
    {
        bossReturnGroupStarted = false;

        bossReturnKingCaptured = false;

        bossReturnRequested = false;

        bossReturnTargetTile = Vector2Int.zero;
    }


    // =====================================================
    // Boss Summon Registration
    // =====================================================

    private void RegisterBossReturnPiece(
        Piece piece)
    {
        if (piece == null ||
            piece.Team != PieceTeam.Enemy)
        {
            return;
        }


        // 첫 번째 소환 성공 시에만
        // 새로운 소환 사이클을 활성화한다.

        bossReturnGroupStarted = true;
    }


    // =====================================================
    // Boss King Capture
    // =====================================================

    private void NotifyBossReturnPieceCaptured(
        Piece capturedPiece)
    {
        if (!IsBossBattleStage ||
            !bossReturnGroupStarted ||
            bossReturnRequested ||
            capturedPiece == null ||
            capturedPiece.Team != PieceTeam.Enemy ||
            capturedPiece.PieceType != PieceType.King)
        {
            return;
        }


        // 현재 보스가 직접 소환한 기물인지 확인한다.
        // 일반 전투 기물과 구분한다.

        if (!bossSummonedPieces.Contains(capturedPiece))
        {
            return;
        }


        bossReturnKingCaptured = true;
    }


    // =====================================================
    // Boss Return Target Selection
    // =====================================================

    private Vector2Int SelectBossReturnTarget(
        BossBattleData data,
        int aliveCount)
    {
        // 지정 위치 사용 또는 생존 기물 없음

        if (data.returnTargetMode ==
                BossBattleData.BossReturnTargetMode
                    .FixedBoardPosition ||
            aliveCount <= 0)
        {
            return data.returnBoardTile;
        }


        // 기존에 정리된 생존 기물 리스트 재사용
        // 새로운 리스트를 생성하지 않는다.

        int index =
            Random.Range(
                0,
                aliveCount
            );

        Piece target =
            bossSummonedPieces[index];


        if (target == null)
        {
            return data.returnBoardTile;
        }


        return new Vector2Int(
            target.X,
            target.Y
        );
    }


    // =====================================================
    // Boss Automatic Return Check
    // =====================================================

    private void CheckAutomaticBossReturn()
    {
        // 기본 전투 상태 검사

        if (!IsBossBattleStage ||
            isBattleEnded ||
            isPlayerDeploymentPhase ||
            isBattleIntroActive ||
            isBattleAnnouncementPlaying ||
            isAttackChanceSequenceLocked ||
            isResolvingBossSlamCapture ||
            Pushing ||
            !bossReturnGroupStarted ||
            bossReturnRequested)
        {
            return;
        }


        // 기존 BattleManager의 보스 참조 재사용

        BossBattleController boss =
            ZoomBoss;


        if (boss == null ||
            !boss.IsInitialized ||
            boss.IsBossDefeated ||
            boss.IsAttackChanceActive ||
            boss.IsAttackChanceReturning ||
            boss.BlocksManualZoom)
        {
            return;
        }


        BossBattleData data =
            boss.ActiveBossData;


        if (data == null ||
            !data.enableAutomaticReturn)
        {
            return;
        }


        // 보드 및 기물 배열 초기화 확인

        if (pieceManager == null ||
            boardManager == null ||
            !pieceManager.IsGridReadyFor(boardManager))
        {
            return;
        }


        // 기존 소환 기물 등장 연출 중에는 검사하지 않는다.

        if (IsBossSummonAppearancePlaying)
        {
            return;
        }


        // 기존 생존 기물 검사 함수 재사용
        // 제거되었거나 다른 진영으로 변경된 기물을 정리한다.

        int aliveCount =
            GetAliveBossSummonCount();


        bool kingCondition =
            data.returnOnKingCaptured &&
            bossReturnKingCaptured;


        bool remainingCondition =
            data.returnOnRemainingPieces &&
            aliveCount <=
            Mathf.Max(
                0,
                data.remainingPieceCount
            );


        if (!kingCondition &&
            !remainingCondition)
        {
            return;
        }


        // 복귀 위치 결정

        Vector2Int target =
            SelectBossReturnTarget(
                data,
                aliveCount
            );


        // 보드 범위 확인

        if (target.x < 0 ||
            target.y < 0 ||
            target.x >= boardManager.Width ||
            target.y >= boardManager.Height)
        {
            Debug.LogWarning(
                $"[BossFlow] 복귀 위치 범위 오류 | {target}",
                this
            );

            return;
        }


        // 복귀 요청 등록
        // 같은 사이클에서 한 번만 실행한다.

        bossReturnTargetTile = target;

        bossReturnRequested = true;


        if (data.showAutomaticReturnLog)
        {
            string reason =
                kingCondition
                    ? "소환 King 캡처"
                    : "잔존 기물 수 조건";


            Debug.Log(
                $"[BossFlow] 자동 복귀 조건 충족 | " +
                $"Reason: {reason} | " +
                $"Alive: {aliveCount} | " +
                $"Mode: {data.returnTargetMode} | " +
                $"Target: {bossReturnTargetTile}",
                this
            );
        }


    }


    // =====================================================
    // Boss Automatic Slam
    // =====================================================

    // 자동 복귀 슬램 진행 여부
    // 일반 행동 잠금과 분리하여
    // 기존 Slam Capture 및 Push 실행을 허용한다.

    private bool automaticBossSlamRunning;


    private bool TryStartAutomaticBossSlam()
    {
        // 중복 실행 방지

        if (automaticBossSlamRunning)
        {
            return true;
        }


        if (bossReturnRequested ||
            isActionAnimating ||
            isResolvingTurnEnd ||
            !isActiveAndEnabled ||
            currentTurn != BattleTurn.Enemy)
        {
            return false;
        }


        // 이벤트 시퀀스에서 전투 턴을
        // 보류하고 있는 경우 실행하지 않는다.

        if (eventSequenceController != null &&
            eventSequenceController
                .ShouldHoldBattleTurnForSequence)
        {
            return false;
        }


        BossBattleController boss =
            ZoomBoss;


        if (boss == null ||
            !boss.isActiveAndEnabled ||
            !boss.IsInitialized ||
            boss.BossInstance == null)
        {
            return false;
        }


        BossSlamController slam =
            boss.SlamController;


        if (slam == null ||
            !slam.isActiveAndEnabled ||
            slam.IsSlamming)
        {
            return false;
        }


        // STEP 1에서 구현한 기존 복귀 조건 검사 재사용

        CheckAutomaticBossReturn();


        if (!bossReturnRequested)
        {
            return false;
        }


        GameObject owner =
            boss.BossInstance;


        // 기존 Board Slam 기능 재사용
        // 보스 점유 크기와 보드 가장자리 위치 보정도
        // 기존 Slam Controller에서 처리한다.

        if (!slam.TrySlamToBoardTile(
                bossReturnTargetTile))
        {
            // 시작 실패 시 다음 턴에 재검사할 수 있도록 복구

            bossReturnRequested = false;

            Debug.LogWarning(
                $"[BossFlow] 자동 슬램 시작 실패 | " +
                $"Target: {bossReturnTargetTile}",
                this
            );

            return false;
        }


        automaticBossSlamRunning = true;


        if (boss.ActiveBossData != null &&
            boss.ActiveBossData.showAutomaticReturnLog)
        {
            Debug.Log(
                $"[BossFlow] 자동 슬램 시작 | " +
                $"Target: {bossReturnTargetTile}",
                this
            );
        }


        StartCoroutine(
            WaitForAutomaticBossSlam(
                boss,
                owner,
                slam
            )
        );

        return true;
    }


    // =====================================================
    // Boss Automatic Slam Completion
    // =====================================================

    private System.Collections.IEnumerator
        WaitForAutomaticBossSlam(
            BossBattleController boss,
            GameObject owner,
            BossSlamController slam)
    {
        try
        {
            yield return null;


            // 슬램 애니메이션과 착지 후속 처리가
            // 모두 끝날 때까지 기다린다.

            while (isActiveAndEnabled &&
                   !isBattleEnded &&
                   currentTurn == BattleTurn.Enemy &&
                   boss != null &&
                   boss == ZoomBoss &&
                   boss.isActiveAndEnabled &&
                   owner != null &&
                   boss.BossInstance == owner &&
                   slam != null &&
                   slam.isActiveAndEnabled)
            {
                bool waiting =
                    slam.IsSlamming ||
                    boss.BlocksManualZoom ||
                    isResolvingBossSlamCapture ||
                    IsBossSlamCinematicPlaying ||
                    Pushing;


                if (!waiting)
                {
                    break;
                }


                yield return null;
            }
        }
        finally
        {
            automaticBossSlamRunning = false;
        }


        // 전투 종료 또는 턴 변경 시
        // 기존 전투 흐름을 그대로 유지한다.

        if (!isActiveAndEnabled ||
            isBattleEnded ||
            currentTurn != BattleTurn.Enemy)
        {
            yield break;
        }


        // 보스가 교체되거나 제거된 경우
        // 이전 보스의 연출이 새 턴에 개입하지 않도록 한다.

        if (boss == null ||
            boss != ZoomBoss ||
            owner == null ||
            boss.BossInstance != owner)
        {
            yield break;
        }


        // 슬램 취소 또는 착지 점유 실패 시
        // 다음 Enemy 턴에 복귀를 재시도한다.

        if (slam == null ||
            !slam.isActiveAndEnabled ||
            !boss.isActiveAndEnabled ||
            !boss.HasBoardOccupancy)
        {
            bossReturnRequested = false;

            Debug.LogWarning(
                "[BossFlow] 자동 슬램 착지 미완료. " +
                "다음 턴에 복귀 조건을 재검사합니다.",
                this
            );
        }
        else
        {
            if (boss.ActiveBossData != null &&
                boss.ActiveBossData.showAutomaticReturnLog)
            {
                Debug.Log(
                    "[BossFlow] 자동 슬램 및 착지 연출 완료",
                    this
                );
            }


            // STEP 3
            // 보스별 잔존 소환 기물 흡수 및 회복 연출 연결 예정


            // STEP 4
            // Attack Chance 자동 진입 연결 예정
        }


        // 기존 턴 종료 시스템 재사용
        // 상태이상, 쿨타임, 에너지, 턴 카운트 유지

        EndTurn();
    }
}
