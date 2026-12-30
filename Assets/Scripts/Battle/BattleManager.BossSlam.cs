using System.Collections.Generic;
using UnityEngine;

// <변경부분>
// 보스 Slam 착지에 의한 기물 Capture 처리.
//
// 기존 BattleManager의 사망 스택, 퇴화,
// UI 및 승패 검사 기능을 재사용한다.
//
// 일반 기물의 이동 및 공격 행동과는 별도로 실행한다.

public partial class BattleManager
{
    // =====================================================
    // Boss Slam Capture Snapshot
    // =====================================================

    // 여러 기물이 동시에 제거되는 경우를 위해
    // 제거 전에 필요한 정보를 모두 저장한다.

    private sealed class BossSlamCaptureSnapshot
    {
        public Piece piece;

        public PieceTeam team;

        public PieceType pieceType;

        public int x;

        public int y;

        public Vector3 worldPosition;

        public bool triggerDegeneration;

        public List<GeneralSkillRuntimeData> inheritedTraits;
    }


    // =====================================================
    // Boss Slam Runtime
    // =====================================================
    // 사망 효과 처리 중 중복 Capture 요청 방지.

    private bool isResolvingBossSlamCapture;


    // =====================================================
    // Boss Slam Impact Cinematic
    // =====================================================

    [Header("Boss Slam Impact Cinematic")]

    [SerializeField]
    private bool enableBossSlamCamera = true;

    [SerializeField]
    private bool enableBossSlamGlobalSlow = true;


    [Tooltip(
        "슬램 확대 중심을 보스 몸체 중심에서 " +
        "착지 지점 방향으로 이동시키는 비율입니다. " +
        "0은 몸체 중심, 1은 착지 지점입니다."
    )]
    [SerializeField, Range(0f, 1f)]
    private float bossSlamFocusGroundRatio = 0.4f;


    private PixelHitEffect bossSlamSlowEffect;


    private bool IsBossSlamCinematicPlaying =>
        (pixelCameraController != null &&
         pixelCameraController.IsBossSlamCameraPlaying) ||

        (bossSlamSlowEffect != null &&
         bossSlamSlowEffect.IsBossSlowPlaying);


    internal bool PlayBossSlamImpactCinematic(
        BossBattleController boss,
        Vector3 landingPosition,
        BossLandingFeedbackController.Settings shake)
    {
        if (boss == null ||
            !boss.IsInitialized ||
            isBattleEnded ||
            IsBossSlamCinematicPlaying)
        {
            return false;
        }


        // 기존 보스 공격 전체 슬로우 설정 재사용

        bossSlamSlowEffect =
            enableBossSlamGlobalSlow
                ? PixelHitEffect.PlayBossSlamSlow()
                : null;


        if (!enableBossSlamCamera ||
            pixelCameraController == null)
        {
            return false;
        }


        // 기존 Boss Attack과 동일한
        // WorldRoot 소속 검사

        Transform world =
            pixelCameraController.WorldRoot;

        BossMovementController movement =
            boss.MovementController;


        if (world == null ||
            boss.BossInstance == null ||
            movement == null ||
            movement.MovementRoot == null ||
            !boss.BossInstance.transform.IsChildOf(world) ||
            !movement.MovementRoot.IsChildOf(world))
        {
            Debug.LogWarning(
                "[BossSlamCamera] 보스 또는 MovementRoot의 " +
                "WorldRoot 연결 상태를 확인하세요.",
                this
            );

            return false;
        }


        Vector3 focusPosition =
            landingPosition;


        // 보스 공격과 동일하게 Spine 몸체의 중심 사용

        var animation =
            boss.AnimationController;


        if (animation != null &&
            animation.SkeletonAnimation != null)
        {
            MeshRenderer body =
                animation.SkeletonAnimation
                    .GetComponent<MeshRenderer>();

            if (body != null &&
                body.bounds.size.sqrMagnitude > 0.0001f)
            {
                Vector3 bodyCenter =
                    body.bounds.center;


                // 좌우 중심은 기존 보스 몸체 중심 유지

                focusPosition.x =
                    bodyCenter.x;


                // <변경부분>
                // 슬램 착지 충격 지점이 잘 보이도록
                // 몸체 중심에서 실제 지면 방향으로
                // 카메라 포커스를 하향 보정한다.
                //
                // 보스 크기 및 기존 확대 배율에
                // 따라 자동으로 보정된다.

                focusPosition.y =
                    Mathf.Lerp(
                        bodyCenter.y,
                        landingPosition.y,
                        bossSlamFocusGroundRatio
                    );
            }
        }


        // 기존 Boss Attack Camera의 실제 설정값 공유

        return pixelCameraController.PlayBossSlamCamera(
            focusPosition,
            bossAttackCameraOffset,
            bossAttackZoomScale,
            bossAttackZoomDuration,
            bossAttackZoomHold,
            bossAttackRestoreHold,
            bossAttackRestoreDuration,
            bossSlamSlowEffect,
            shake
        );
    }


    // =====================================================
    // Boss Slam Capture
    // =====================================================

    public bool TryResolveBossSlamCapture(
        BossBattleController bossController,
        RectInt impactArea,
        out int capturedCount)
    {
        capturedCount = 0;

        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            isBattleEnded ||
            isResolvingBossSlamCapture)
        {
            return false;
        }

        // 일반 전투에서는 실행하지 않는다.

        if (!IsBossBattleStage)
        {
            Debug.LogWarning(
                "[BossSlamCapture] 보스 전투가 아닙니다.",
                this
            );

            return false;
        }

        if (bossController == null ||
            !bossController.HasBoardOccupancy ||
            boardManager == null ||
            pieceManager == null ||
            !pieceManager.IsGridReadyFor(boardManager))
        {
            Debug.LogWarning(
                "[BossSlamCapture] 보스 또는 보드 정보가 " +
                "준비되지 않았습니다.",
                this
            );

            return false;
        }

        // 실제 등록된 보스 점유 영역과 일치해야 한다.

        if (!bossController.OccupiedArea.Equals(impactArea) ||
            !BossBoardOccupancy.IsValidArea(
                boardManager,
                impactArea))
        {
            Debug.LogWarning(
                "[BossSlamCapture] 착지 영역이 유효하지 않습니다.",
                this
            );

            return false;
        }

        // 일반 기물의 공격 및 이동 연출 중에는
        // 기물 배열을 동시에 변경하지 않는다.

        if (isActionAnimating ||
            isResolvingTurnEnd)
        {
            Debug.LogWarning(
                "[BossSlamCapture] 일반 전투 행동 또는 " +
                "턴 종료 처리 중입니다.",
                this
            );

            return false;
        }

        isResolvingBossSlamCapture = true;

        try
        {
            // ---------------------------------------------
            // 1. 착지 대상 전체 수집
            // ---------------------------------------------

            List<BossSlamCaptureSnapshot> targets =
                new List<BossSlamCaptureSnapshot>();

            HashSet<Piece> collectedPieces =
                new HashSet<Piece>();

            for (int y = impactArea.yMin;
                 y < impactArea.yMax;
                 y++)
            {
                for (int x = impactArea.xMin;
                     x < impactArea.xMax;
                     x++)
                {
                    Piece piece =
                        pieceManager.GetPieceAt(x, y);

                    if (piece == null)
                    {
                        continue;
                    }

                    // 배열과 실제 기물 좌표가 다르면
                    // 잘못된 타일의 기물을 제거하지 않는다.

                    if (piece.X != x ||
                        piece.Y != y ||
                        piece.CurrentTile !=
                        boardManager.GetTile(x, y))
                    {
                        Debug.LogWarning(
                            $"[BossSlamCapture] 기물 좌표 불일치 | " +
                            $"Tile: ({x}, {y})",
                            this
                        );

                        return false;
                    }

                    if (!collectedPieces.Add(piece))
                    {
                        Debug.LogWarning(
                            "[BossSlamCapture] 중복 기물 참조 발견",
                            this
                        );

                        return false;
                    }

                    bool triggerDegeneration =
                        piece.HasStatusEffect(
                            StatusEffectType.Degeneration
                        );

                    List<GeneralSkillRuntimeData> traits =
                        triggerDegeneration
                            ? PlayerPieceRuntimeData
                                .FromPiece(piece)
                                .generalSkills
                            : null;

                    targets.Add(
                        new BossSlamCaptureSnapshot
                        {
                            piece = piece,

                            team = piece.Team,

                            pieceType = piece.PieceType,

                            x = x,

                            y = y,

                            worldPosition =
                                piece.transform.position,

                            triggerDegeneration =
                                triggerDegeneration,

                            inheritedTraits =
                                traits
                        }
                    );
                }
            }

            // ---------------------------------------------
            // 2. 선택 및 이동 가능 영역 정리
            // ---------------------------------------------

            // 보스의 새로운 점유로 인해
            // 기존 이동 가능 후보가 달라질 수 있다.

            ClearFieldAbsorbOpportunity();

            CancelItemTargeting();

            if (selectedPiece != null &&
                selectedPiece != selectedDeploymentPiece &&
                !collectedPieces.Contains(selectedPiece))
            {
                pieceManager.PlayPieceDeselectAnimation(
                    selectedPiece
                );
            }

            if (selectedDeploymentPiece != null &&
                collectedPieces.Contains(
                    selectedDeploymentPiece))
            {
                selectedDeploymentPiece = null;
            }

            ClearDeploymentSelection();

            pendingAttackTargetPiece = null;

            aiTypeIconFocusPiece = null;

            if (battleUIController != null)
            {
                battleUIController.HideActionButtons();
            }

            // 제거되는 기물이 추가 행동 대상인 경우
            // 이전 추가 행동 참조를 정리한다.

            if (chanceAttackBonusPiece != null &&
                collectedPieces.Contains(
                    chanceAttackBonusPiece))
            {
                chanceAttackBonusPiece = null;

                chanceAttackContinuousCount = 0;
            }


            // ---------------------------------------------
            // 3. 착지 영역 기물 일괄 제거
            // ---------------------------------------------

            if (targets.Count > 0)
            {
                try
                {
                    var cornerA = boardManager.GetTile(impactArea.xMin, impactArea.yMin);
                    var cornerB = boardManager.GetTile(impactArea.xMax - 1, impactArea.yMax - 1);
                    var victims = new List<Piece>(targets.Count);
                    foreach (var snapshot in targets) victims.Add(snapshot.piece);
                    BossSlamCaptureFeedback.Play(victims,
                        (cornerA.transform.position + cornerB.transform.position) * 0.5f, bossController);
                }
                catch (System.Exception error)
                {
                    Debug.LogException(error);
                }
            }

            for (int i = 0; i < targets.Count; i++)
            {
                BossSlamCaptureSnapshot target =
                    targets[i];

                Debug.Log(
                    $"[BossSlamCapture] Capture | " +
                    $"Team: {target.team} | " +
                    $"Type: {target.pieceType} | " +
                    $"Tile: ({target.x}, {target.y})",
                    this
                );

                // 기존 PieceManager의 제거 경로를 사용한다.
                // 기물 배열 정리 및 실제 오브젝트 제거.

                pieceManager.RemovePiece(
                    target.piece
                );

                capturedCount++;
            }


            // ---------------------------------------------
            // 4. 사망 스택 처리
            // ---------------------------------------------

            for (int i = 0; i < targets.Count; i++)
            {
                AddDeathStackForUniqueSkill(
                    targets[i].team
                );
            }


            // ---------------------------------------------
            // 5. 퇴화 특성 처리
            // ---------------------------------------------

            // 전체 기물이 제거된 이후 처리한다.
            //
            // 새로 생성된 젤루가 같은 Slam에서
            // 다시 제거되는 것을 방지한다.

            for (int i = 0; i < targets.Count; i++)
            {
                BossSlamCaptureSnapshot target =
                    targets[i];

                if (!target.triggerDegeneration)
                {
                    continue;
                }

                TryTriggerDegenerationOnDeath(
                    target.triggerDegeneration,
                    target.team,
                    target.pieceType,
                    target.x,
                    target.y,
                    target.worldPosition,
                    target.inheritedTraits,
                    impactArea
                );
            }


            // ---------------------------------------------
            // 6. UI 및 승패 판정
            // ---------------------------------------------

            RefreshTypeIconVisuals();

            Debug.Log(
                $"[BossSlamCapture] 처리 완료 | " +
                $"Area: {impactArea} | " +
                $"Captured: {capturedCount}",
                this
            );

            // 전체 기물을 제거한 후 한 번만 승패를 검사한다.
            // 초기 배치 단계에서는 일반 승패 검사를 보류한다.

            if (!isPlayerDeploymentPhase &&
                !isBattleIntroActive)
            {
                CheckBattleEnd();
            }

            return true;
        }
        finally
        {
            isResolvingBossSlamCapture = false;
        }
    }
}
