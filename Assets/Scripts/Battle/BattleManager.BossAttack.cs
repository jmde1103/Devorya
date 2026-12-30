using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class BattleManager
{
    [Header("Boss Attack Settings")]

    [Tooltip("보스 공격 후 다음 플레이어 턴 행동불가 적용")]
    [SerializeField]
    private bool enableBossAttackRecovery = true;


    [Header("Boss Attack Impact")]

    [Tooltip("보스 몸체 중심 기준 타격 위치 보정")]
    [SerializeField]
    private Vector2 bossImpactOffset = Vector2.zero;


    // =====================================================
    // Boss Attack Camera
    // =====================================================

    [Header("Boss Attack Camera")]

    [SerializeField]
    private bool enableBossAttackCamera = true;

    [Tooltip("보스 공격 시 목표 확대 배율")]
    [SerializeField, Min(0.01f)]
    private float bossAttackZoomScale = 1.65f;

    [Tooltip("보스 중심으로 이동 및 확대하는 시간")]
    [SerializeField, Min(0f)]
    private float bossAttackZoomDuration = 0.2f;

    [Tooltip("공격 종료 후 원래 카메라로 복귀하는 시간")]
    [SerializeField, Min(0f)]
    private float bossAttackRestoreDuration = 0.3f;

    [Tooltip("확대 완료 후 공격 시작 전 대기시간")]
    [SerializeField, Min(0f)]
    private float bossAttackZoomHold = 0.03f;

    [Tooltip("공격 종료 후 카메라 복귀 전 대기시간")]
    [SerializeField, Min(0f)]
    private float bossAttackRestoreHold = 0.08f;

    [Tooltip("보스 중심 기준 카메라 위치 보정")]
    [SerializeField]
    private Vector2 bossAttackCameraOffset =
        Vector2.zero;


    // =====================================================
    // Boss Attack
    // =====================================================

    // =====================================================
    // 모든 플레이어 기물 행동불가 검사
    // =====================================================

    private bool AreAllPlayerPiecesActionDisabled()
    {
        if (boardManager == null ||
            pieceManager == null)
        {
            return false;
        }

        bool foundPlayerPiece = false;

        for (int x = 0; x < boardManager.Width; x++)
        {
            for (int y = 0; y < boardManager.Height; y++)
            {
                Piece piece =
                    pieceManager.GetPieceAt(x, y);

                if (piece == null ||
                    piece.Team != PieceTeam.Player ||
                    !piece.CanMove)
                {
                    continue;
                }

                foundPlayerPiece = true;

                if (!piece.HasStatusEffect(
                        StatusEffectType.ActionDisabled))
                {
                    return false;
                }
            }
        }

        return foundPlayerPiece;
    }


    // =====================================================
    // Boss Attack Target
    // =====================================================

    private bool CanTargetBoss(Piece piece)
    {
        if (!IsBossBattleStage ||
            isBattleEnded ||
            isPlayerDeploymentPhase ||
            isAttackChanceSequenceLocked ||
            currentTurn != BattleTurn.Player ||
            attackChanceBoss == null ||
            !attackChanceBoss.CanReceiveAttackChanceHit ||
            piece == null ||
            piece.Team != PieceTeam.Player ||
            !piece.CanMoveThisTurn ||
            !piece.CanAttackThisTurn ||
            itemMovePiece != null ||
            quickStepBonusPiece != null ||
            boardManager == null ||
            pieceManager == null)
        {
            return false;
        }

        if (chanceAttackBonusPiece != null &&
            chanceAttackBonusPiece != piece)
        {
            return false;
        }

        return pieceManager.GetPieceAt(
            piece.X,
            piece.Y
        ) == piece;
    }


    // =====================================================
    // Boss Attack Position
    // =====================================================

    private bool CanAttackBossPosition(
        Piece piece,
        Vector2Int target)
    {
        if (!CanTargetBoss(piece))
        {
            return false;
        }

        if (target.x < 0 ||
            target.y < 0 ||
            target.x >= boardManager.Width ||
            target.y >= boardManager.Height)
        {
            return false;
        }

        if (!attackChanceBoss.IsBossOccupied(target))
        {
            return false;
        }

        // 실제 기물이 겹쳐 있는 비정상 상태에서는
        // 보스 공격을 실행하지 않는다.

        if (pieceManager.GetPieceAt(
                target.x,
                target.y) != null)
        {
            return false;
        }

        int dx = target.x - piece.X;
        int dy = target.y - piece.Y;

        int absX = Mathf.Abs(dx);
        int absY = Mathf.Abs(dy);

        if (absX == 0 && absY == 0)
        {
            return false;
        }

        // 실제 기물 종류뿐 아니라
        // 임시 이동 타입 변경까지 반영한다.

        PieceType moveType =
            piece.GetCurrentMoveType();

        switch (moveType)
        {
            case PieceType.Pawn:

                // 플레이어 폰 전방 대각선 공격

                return absX == 1 && dy == 1;


            case PieceType.Knight:

                // 중간 장애물을 무시하는 L자 공격

                return
                    (absX == 1 && absY == 2) ||
                    (absX == 2 && absY == 1);


            case PieceType.King:

                return absX <= 1 && absY <= 1;


            case PieceType.Rook:

                if (dx != 0 && dy != 0)
                {
                    return false;
                }

                break;


            case PieceType.Bishop:

                if (absX != absY)
                {
                    return false;
                }

                break;


            case PieceType.Queen:

                if (dx != 0 &&
                    dy != 0 &&
                    absX != absY)
                {
                    return false;
                }

                break;


            default:

                return false;
        }


        // =================================================
        // 직선 및 대각선 공격 경로 검사
        // =================================================

        int stepX = System.Math.Sign(dx);
        int stepY = System.Math.Sign(dy);

        int checkX = piece.X + stepX;
        int checkY = piece.Y + stepY;

        while (checkX != target.x ||
               checkY != target.y)
        {
            Vector2Int checkPosition =
                new Vector2Int(
                    checkX,
                    checkY
                );

            // 보스 영역 내부를 관통하는 공격 방지

            if (attackChanceBoss.IsBossOccupied(
                    checkPosition))
            {
                return false;
            }

            // 아군 및 적군을 관통하는 공격 방지

            if (pieceManager.GetPieceAt(
                    checkX,
                    checkY) != null)
            {
                return false;
            }

            checkX += stepX;
            checkY += stepY;
        }

        return true;
    }


    // =====================================================
    // 공격 가능 타일 추가
    // =====================================================

    private void AddBossAttackPositions(
        Piece piece,
        List<Vector2Int> positions)
    {
        if (positions == null ||
            !CanTargetBoss(piece))
        {
            return;
        }

        RectInt area =
            attackChanceBoss.OccupiedArea;

        foreach (Vector2Int position in
                 area.allPositionsWithin)
        {
            if (CanAttackBossPosition(
                    piece,
                    position) &&
                !positions.Contains(position))
            {
                positions.Add(position);
            }
        }
    }


    // =====================================================
    // 보스만 공격 가능한 상황도 행동 가능으로 처리
    // =====================================================

    private bool HasBossAttackPosition(Piece piece)
    {
        if (!CanTargetBoss(piece))
        {
            return false;
        }

        RectInt area =
            attackChanceBoss.OccupiedArea;

        foreach (Vector2Int position in
                 area.allPositionsWithin)
        {
            if (CanAttackBossPosition(
                    piece,
                    position))
            {
                return true;
            }
        }

        return false;
    }


    // =====================================================
    // Boss Attack Routine
    // =====================================================

    private IEnumerator ExecuteBossAttackRoutine(
        Piece attacker,
        Tile targetTile)
    {
        if (isActionAnimating ||
            attacker == null ||
            targetTile == null)
        {
            yield break;
        }

        Vector2Int targetPosition =
            new Vector2Int(
                targetTile.X,
                targetTile.Y
            );

        if (!CanAttackBossPosition(
                attacker,
                targetPosition))
        {
            yield break;
        }

        BossBattleController boss =
            attackChanceBoss;

        GameObject bossInstanceAtStart =
            boss.BossInstance;

        isActionAnimating = true;

        bool damageApplied = false;

        Coroutine hitRoutine = null;


        // =================================================
        // Boss Camera Runtime
        // =================================================

        PixelCameraController attackCamera =
            pixelCameraController;

        Transform attackCameraAnchor = null;

        Vector3 savedCameraPosition =
            Vector3.zero;

        float savedCameraScale = 1f;

        bool savedCameraInputLock = false;

        bool cameraStarted = false;

        bool cameraRestored = false;


        try
        {
            // 보스 공격에서는 흡수 사용 불가

            ClearFieldAbsorbOpportunity();

            pendingActionTile = null;
            pendingAttackTargetPiece = null;

            ClearHighlights();

            if (battleUIController != null)
            {
                battleUIController.HideActionButtons();
            }

            RefreshTypeIconVisuals();


            // 기존 보스 가림 처리 유지

            BeginBossMoveFade(
                attacker,
                targetTile
            );


            // 실제 기물의 논리 좌표는 변경하지 않는다.
            // 클릭한 타일은 공격 가능 여부 판정에만 사용한다.

            // 기존 보스 공격 타격 중심 계산 복구

            Vector3 impactPosition =
                targetTile.transform.position;

            var bossAnimation =
                boss.AnimationController;

            if (boss.MovementController != null &&
                boss.MovementController.MovementRoot != null)
            {
                impactPosition =
                    boss.MovementController
                        .MovementRoot.position;
            }


            // 보스 Spine 몸체의 실제 렌더링 중심

            if (bossAnimation != null &&
                bossAnimation.SkeletonAnimation != null)
            {
                MeshRenderer bodyRenderer =
                    bossAnimation.SkeletonAnimation
                        .GetComponent<MeshRenderer>();

                if (bodyRenderer != null &&
                    bodyRenderer.bounds.size.sqrMagnitude >
                        0.0001f)
                {
                    Vector3 center =
                        bodyRenderer.bounds.center;

                    impactPosition.x = center.x;
                    impactPosition.y = center.y;
                }
            }


            // 기존 Inspector 타격 위치 보정 유지

            impactPosition +=
                targetTile.transform.TransformVector(
                    new Vector3(
                        bossImpactOffset.x,
                        bossImpactOffset.y,
                        0f
                    )
                );


            // =============================================
            // Boss Attack Camera
            // =============================================

            if (enableBossAttackCamera &&
                attackCamera != null &&
                attackCamera.isActiveAndEnabled &&
                attackCamera.WorldRoot != null &&
                !attackCamera.IsEventCameraShotPlaying &&
                !attackCamera.IsManualCameraInputLocked &&
                bossInstanceAtStart.transform.IsChildOf(
                    attackCamera.WorldRoot) &&
                attacker.transform.IsChildOf(
                    attackCamera.WorldRoot) &&
                targetTile.transform.IsChildOf(
                    attackCamera.WorldRoot))
            {
                // 기존 카메라 위치 및 확대 배율 저장

                savedCameraPosition =
                    attackCamera.transform.position;

                savedCameraScale =
                    attackCamera.CurrentWorldScale;

                savedCameraInputLock =
                    attackCamera.IsManualCameraInputLocked;


            // <변경부분>
            // 기존 타격 위치를 WorldRoot 좌표계에 고정한다.
            // 확대 및 축소 시 보스와 동일하게 좌표가 변환된다.

            attackCameraAnchor =
                new GameObject(
                    "BossAttackCameraAnchor"
                ).transform;


            // WorldRoot의 자식으로 연결

            attackCameraAnchor.SetParent(
                attackCamera.WorldRoot,
                false
            );


            // 계산이 완료된 실제 보스 타격 좌표 적용
            // Unity가 자동으로 로컬 좌표로 변환한다.

            attackCameraAnchor.position =
                impactPosition;


            // 이미 많이 확대된 상태에서는
            // 공격 시작 시 강제로 축소하지 않는다.

            float targetZoom =
                    Mathf.Max(
                        savedCameraScale,
                        bossAttackZoomScale
                    );

                cameraStarted = true;

                attackCamera.SetManualCameraInputLocked(
                    true
                );


                // 기존 Event Camera Shot 재사용
                // 보스 공격에서는 시간 배율을 변경하지 않는다.

                attackCamera.StartEventCameraShot(
                    attackCameraAnchor,
                    bossAttackCameraOffset,
                    targetZoom,
                    bossAttackZoomDuration
                );


                // 확대 및 카메라 이동 완료 대기

                while (attackCamera != null &&
                       attackCamera.isActiveAndEnabled &&
                       attackCamera.IsEventCameraShotPlaying &&
                       !isBattleEnded)
                {
                    yield return null;
                }


                // 확대 직후 짧은 대기

                if (bossAttackZoomHold > 0f)
                {
                    yield return new WaitForSecondsRealtime(
                        bossAttackZoomHold
                    );
                }


                // 확대 중 전투나 보스 상태가 변경된 경우 취소

                if (isBattleEnded ||
                    attacker == null ||
                    targetTile == null ||
                    boss == null ||
                    boss != attackChanceBoss ||
                    boss.BossInstance != bossInstanceAtStart ||
                    attackCamera == null ||
                    !attackCamera.isActiveAndEnabled ||
                    attackCameraAnchor == null ||
                    !CanAttackBossPosition(
                        attacker,
                        targetPosition))
                {
                    yield break;
                }


            // <변경부분>
            // 카메라 확대가 완료된 후
            // WorldRoot 스케일이 반영된 타격 좌표를 읽는다.

            impactPosition =
                attackCameraAnchor.position;
        }


            // =============================================
            // 실제 충돌 순간 호출
            // =============================================

            void OnBossImpact()
            {
                if (damageApplied ||
                    isBattleEnded ||
                    attacker == null ||
                    boss == null ||
                    boss != attackChanceBoss ||
                    boss.BossInstance != bossInstanceAtStart ||
                    !boss.IsBossOccupied(targetPosition))
                {
                    return;
                }

                if (!boss.TryReceiveAttackChanceHit())
                {
                    return;
                }

                damageApplied = true;


                // <변경부분>
                // 실제 충돌 순간 보스 피격 플래시 실행

                SpineHitFlash hitFlash =
                    boss.BossInstance
                        .GetComponentInChildren<SpineHitFlash>();

                if (hitFlash != null)
                {
                    hitFlash.PlayFlash();
                }


                // 보스 피격 애니메이션과
                // 공격 기물 반동을 동시에 진행한다.

                var animation = boss.AnimationController;

                if (animation != null &&
                    animation.isActiveAndEnabled &&
                    animation.HasAnimation(
                        BossAnimationKey.Hit))
                {
                    hitRoutine = StartCoroutine(
                        animation.PlayHitRoutine(true)
                    );
                }
            }


            // =============================================
            // 기존 Defence 공격 반동 재사용
            // =============================================

            yield return
                pieceManager.PlayPieceBlockedAttackMoveAnimation(
                    attacker,
                    impactPosition,
                    null,
                    OnBossImpact,
                    true
                );


            // 공격자 반동이 먼저 끝나더라도
            // 보스 Hit 완료까지 기다린다.

            if (hitRoutine != null)
            {
                yield return hitRoutine;
            }


            // =============================================
            // Boss Attack Camera Restore
            // =============================================

            if (cameraStarted &&
                attackCamera != null &&
                attackCamera.isActiveAndEnabled &&
                attackCameraAnchor != null)
            {
                // 타격 종료 후 짧은 여운

                if (bossAttackRestoreHold > 0f)
                {
                    yield return new WaitForSecondsRealtime(
                        bossAttackRestoreHold
                    );
                }

                if (attackCamera != null &&
                    attackCamera.isActiveAndEnabled &&
                    attackCameraAnchor != null)
                {
                    // 기존 카메라 위치는 고정 월드 좌표다.
                    // 확대 배율에 영향을 받지 않도록
                    // WorldRoot에서 분리한다.

                    attackCameraAnchor.SetParent(
                        null,
                        true
                    );

                    attackCameraAnchor.position =
                        savedCameraPosition;


                    attackCamera.StartEventCameraShot(
                        attackCameraAnchor,
                        Vector2.zero,
                        savedCameraScale,
                        bossAttackRestoreDuration
                    );


                    while (attackCamera != null &&
                           attackCamera.isActiveAndEnabled &&
                           attackCamera.IsEventCameraShotPlaying)
                    {
                        yield return null;
                    }

                    if (attackCamera != null &&
                        attackCamera.isActiveAndEnabled)
                    {
                        cameraRestored = true;
                    }
                }
            }
        }
        finally
        {
            // =============================================
            // 연출 중단 및 예외 복구
            // =============================================

            if (cameraStarted &&
                attackCamera != null)
            {
                if (!cameraRestored &&
                    attackCameraAnchor != null)
                {
                    attackCameraAnchor.SetParent(
                        null,
                        true
                    );

                    attackCameraAnchor.position =
                        savedCameraPosition;

                    // 중단된 경우 즉시 원래 배율로 복귀

                    attackCamera.StartEventCameraShot(
                        attackCameraAnchor,
                        Vector2.zero,
                        savedCameraScale,
                        0f
                    );
                }

                attackCamera.SetManualCameraInputLocked(
                    savedCameraInputLock
                );
            }

            if (attackCameraAnchor != null)
            {
                Destroy(
                    attackCameraAnchor.gameObject
                );
            }

            EndBossMoveFade();

            isActionAnimating = false;
        }


        if (isBattleEnded ||
            boss == null ||
            boss != attackChanceBoss ||
            boss.BossInstance != bossInstanceAtStart)
        {
            yield break;
        }


        // 충돌 콜백이 실행되지 않았다면
        // 피해와 턴을 소비하지 않는다.

        if (!damageApplied)
        {
            Debug.LogWarning(
                "[BossAttack] 충돌 판정 실패"
            );

            if (attacker != null)
            {
                SelectPiece(attacker);
            }

            yield break;
        }


        // =============================================
        // 공격 종료 처리
        // =============================================

        chanceAttackBonusPiece = null;
        chanceAttackContinuousCount = 0;

        ClearQuickStepBonus();

        selectedPiece = null;

        RefreshTypeIconVisuals();


        // =============================================
        // 보스 격파
        // =============================================

        if (boss.IsBossDefeated)
        {
            Debug.Log(
                "[BossAttack] 보스 격파"
            );

            boss.ResetAttackChanceState();

            CancelBossAttackChance(boss);

            EndBattle(BattleResult.Win);

            yield break;
        }


        // =============================================
        // 보스 공격 후 행동불가
        // =============================================

        if (enableBossAttackRecovery &&
            attacker != null)
        {
            attacker.ApplyBossAttackRecovery();

            Debug.Log(
                $"[BossAttack] {attacker.PieceType} " +
                $"다음 플레이어 턴 행동불가"
            );
        }


        // 기존 이벤트 진행 중 턴 유지 규칙

        if (eventSequenceController != null &&
            eventSequenceController
                .ShouldHoldBattleTurnForSequence)
        {
            yield break;
        }


        // 기존 턴 종료 처리 재사용
        // Attack Chance 카운트는 기존 시스템에서 감소

        EndTurn();
    }
}
