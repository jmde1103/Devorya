using UnityEngine;
using Spine.Unity;

public partial class BattleManager
{
    // =====================================================
    // Boss Visibility
    // =====================================================

    [Header("Boss Visibility")]

    [SerializeField]
    private bool enableBossVisibility = true;

    [SerializeField]
    private BossBattleController visibilityBossController;

    [Header("Boss Sorting")]

    [SerializeField]
    private bool enableBossSorting = true;

    [SerializeField]
    private int bossSortingOffset = 1;

    // <변경부분>
    // 2x2 이상 대형 보스 전용 정렬 보정값.
    // 최전방과 동일한 깊이의 외부 기물이
    // 보스보다 앞에 표시되도록 설정한다.
    [SerializeField]
    [InspectorName("대형 보스 정렬 보정값")]
    private int largeBossSortingOffset = -1;

    [Header("Boss Occlusion")]

    [SerializeField]
    private bool enableBossOcclusion = true;

    [SerializeField, Range(0f, 1f)]
    private float bossHoverAlpha = 0.35f;

    [SerializeField, Range(0f, 1f)]
    private float bossSelectedAlpha = 0.25f;

    [SerializeField, Range(0f, 1f)]
    private float bossMovePreviewAlpha = 0.50f;

    [SerializeField, Range(0f, 1f)]
    private float bossTargetHoverAlpha = 0.25f;

    [Header("Boss Fade")]

    [SerializeField, Min(0.001f)]
    private float bossFadeOutDuration = 0.08f;

    [SerializeField, Min(0.001f)]
    private float bossFadeInDuration = 0.15f;

    [SerializeField, Min(0f)]
    private float bossFadeRestoreDelay = 0.10f;

    [Header("Boss Occlusion Area")]

    [SerializeField, Range(0.1f, 1.5f)]
    private float bossOcclusionWidth = 0.95f;

    [SerializeField, Range(0.1f, 1.5f)]
    private float bossOcclusionHeight = 0.95f;

    [SerializeField]
    private Vector2 bossOcclusionOffset =
        Vector2.zero;

    [SerializeField, Min(0f)]
    private float bossPieceCheckHeight = 0.20f;


    private SkeletonAnimation visibilitySkeleton;

    private MeshRenderer visibilityRenderer;

    private float originalBossAlpha = 1f;

    private int originalBossSortingOrder;

    private float currentBossAlpha = 1f;

    private float lastBossOcclusionTime =
        float.NegativeInfinity;

    private bool hasBossSortingOverride;

    private bool hasBossAlphaOverride;


    // =====================================================
    // Boss Move Visibility
    // =====================================================

    // <변경부분>
    // 플레이어 기물이 보스 뒤로 이동하는 동안
    // 기존 반투명 상태를 유지한다.
    private bool holdBossMoveAlpha;

    // <변경부분>
    // 기물 착지 및 정렬 완료 이후
    // 보스 불투명도를 부드럽게 복원한다.
    private bool releaseBossMoveAlpha;

    // <변경부분>
    // 이동을 시작할 때 유지할 불투명도
    private float moveAlpha;


    // =====================================================
    // Enemy AI Boss Move Visibility
    // =====================================================

    // <변경부분>
    // AI 기물의 출발지 또는 목적지가
    // 보스에게 가려지는 경우 이동 및 공격 연출이
    // 완료될 때까지 보스의 반투명 상태를 유지한다.

    private void BeginEnemyBossMoveFade(
        Piece actor,
        Tile destination)
    {
        // AI 진영의 실제 행동만 처리한다.
        if (actor == null ||
            actor.Team != PieceTeam.Enemy ||
            currentTurn != BattleTurn.Enemy ||
            battleAIManager == null ||
            !battleAIManager.IsEnemyControlledByAI() ||
            !IsBossBattleStage ||
            !enableBossVisibility ||
            !enableBossOcclusion ||
            visibilityBossController == null ||
            !visibilityBossController.HasBoardOccupancy ||
            visibilityRenderer == null ||
            visibilitySkeleton == null ||
            visibilitySkeleton.Skeleton == null)
        {
            return;
        }

        RectInt area =
            visibilityBossController.OccupiedArea;

        // 출발 위치와 도착 위치를 모두 검사한다.
        // 기물의 실제 정렬 순서와 보스 외형을 함께 고려한다.
        if (!IsTileBehindBoss(
                actor.CurrentTile,
                area,
                true) &&
            !IsTileBehindBoss(
                destination,
                area,
                true))
        {
            return;
        }

        // <변경부분>
        // 이동 연출용 레이어가 올라가기 전에
        // 보스 불투명도를 원래 알파의 50%로 적용한다.

        moveAlpha = 0.5f;

        holdBossMoveAlpha = true;

        releaseBossMoveAlpha = false;

        // 이동 첫 프레임부터 50%를 유지한다.
        bossFadeStart = moveAlpha;

        bossFadeTarget = moveAlpha;

        bossFadeElapsed = 0f;

        // 기존 Spine 알파 처리 함수를 재사용한다.
        UpdateBossAlpha(moveAlpha);
    }


    // <변경부분>
    // 보스에게 가려지는 목적지로 이동하는 경우
    // 이동 시작 전 반투명 상태를 유지한다.
    private void BeginBossMoveFade(
        Piece actor,
        Tile tile)
    {
        if (actor != selectedPiece ||
            actor.Team != PieceTeam.Player ||
            !enableBossVisibility ||
            visibilityBossController == null ||
            !visibilityBossController.HasBoardOccupancy ||
            visibilityRenderer == null ||
            !enableBossOcclusion)
        {
            return;
        }

        RectInt area =
            visibilityBossController.OccupiedArea;

        // 보스에게 가려지는 목적지인지 확인한다.
        if (!IsTileBehindBoss(
                tile,
                area,
                false))
        {
            return;
        }

        // 현재 적용된 투명도를 유지한다.
        // 빠르게 이동을 확정한 경우에도
        // 목적지 확인에 필요한 투명도를 확보한다.
        moveAlpha =
            Mathf.Min(
                currentBossAlpha,
                bossMovePreviewAlpha,
                bossTargetHoverAlpha
            );

        holdBossMoveAlpha = true;
        releaseBossMoveAlpha = false;
    }


    // <변경부분>
    // 기물 이동 애니메이션과 화면 정렬이
    // 모두 완료된 시점부터 복원을 시작한다.
    private void EndBossMoveFade()
    {
        if (!holdBossMoveAlpha)
        {
            return;
        }

        holdBossMoveAlpha = false;

        releaseBossMoveAlpha =
            hasBossAlphaOverride;

        // 착지 완료 시점을 복원 대기의 시작점으로 사용한다.
        lastBossOcclusionTime =
            Time.unscaledTime;
    }


    // =====================================================
    // Update
    // =====================================================

    private void LateUpdate()
    {
        // 기존 보스 렌더링 및 반투명 처리
        UpdateBossVisibility();

        // <변경부분>
        // 일반 전투 및 보스 전투의
        // 일반 기물 가림 처리
        TickPieceFades();
    }


    private void UpdateBossVisibility()
    {
        if (!enableBossVisibility ||
            !IsBossBattleStage ||
            visibilityBossController == null ||
            !visibilityBossController.IsInitialized)
        {
            RestoreBossVisibility();

            return;
        }

        // <변경부분>
        // 실제 타일 점유와 렌더링 정렬 영역을 분리한다.
        RectInt area = default;

        BossSlamController slam =
        visibilityBossController.SlamController;

        // Slam 시작 직후부터 Impact 직전까지
        // 착지 예정 영역을 렌더링에 우선 적용한다.
        bool preview =
            slam != null &&
            slam.TryGetSlamSortingArea(
                boardManager,
                out area
            );

        // <변경부분>
        // 일반 Move도 애니메이션이 시작되는 순간부터
        // 착지 예정 영역을 렌더링에 적용한다.
        if (!preview)
        {
            preview =
                visibilityBossController
                    .TryGetMoveSortingArea(
                        out area
                    );
        }

        // <변경부분>
        // 보드 외부 이동 및 착지 영역의
        // 렌더링 정렬 정보를 적용한다.
        //
        // 논리 점유가 없는 경우에도
        // 보스와 일반 기물의 깊이 관계를 유지한다.

        if (!preview &&
            !visibilityBossController.HasBoardOccupancy &&
            visibilityBossController.VisualLandingArea
                is RectInt visualArea)
        {
            area = visualArea;

            preview = true;
        }


        // Move 및 Slam 예정 영역이 없는 경우
        // 기존 실제 점유 영역을 사용한다.
        if (!preview)
        {
            if (!visibilityBossController.HasBoardOccupancy)
            {
                RestoreBossVisibility();

                return;
            }

            area =
                visibilityBossController.OccupiedArea;
        }

        BossSpineAnimationController animationController =
            visibilityBossController.AnimationController;

        if (animationController == null)
        {
            RestoreBossVisibility();

            return;
        }

        SkeletonAnimation skeleton =
            animationController.SkeletonAnimation;

        if (skeleton == null ||
            skeleton.Skeleton == null ||
            !skeleton.isActiveAndEnabled)
        {
            RestoreBossVisibility();

            return;
        }

        // 보스가 새로 생성되면 기존 참조를 정리한다.
        if (visibilitySkeleton != skeleton)
        {
            RestoreBossVisibility();

            visibilitySkeleton = skeleton;

            visibilityRenderer =
                skeleton.GetComponent<MeshRenderer>();

            // <변경부분>
            // Spine GetColor를 통해 기존 알파값을 저장한다.
            originalBossAlpha =
                skeleton.Skeleton.GetColor().a;

            currentBossAlpha = 1f;

            if (visibilityRenderer != null)
            {
                originalBossSortingOrder =
                    visibilityRenderer.sortingOrder;
            }
        }

        if (visibilityRenderer == null)
        {
            return;
        }

        // <변경부분>
        // Move, Slam 예정 영역 또는 실제 점유 영역을 기준으로
        // 보스의 렌더링 순서를 갱신한다.
        UpdateBossSorting(area);

        // <변경부분>
        // 일반 Move 및 Slam 연출 중에는
        // 보스 본체를 선명하게 유지한다.
        //
        // 투명도만 복원하고 정렬값은 유지한다.
        if (preview)
        {
            RestoreBossAlpha();

            return;
        }

        // <변경부분>
        // 플레이어 기물이 보스 뒤로 이동하는 동안에는
        // 일반적인 행동 연출 차단보다
        // 이동 중 반투명 유지 처리를 우선한다.
        if (holdBossMoveAlpha &&
            isActionAnimating &&
            enableBossOcclusion &&
            !isBattleEnded)
        {
            UpdateBossAlpha(moveAlpha);

            return;
        }

        // <변경부분>
        // 행동이 중단되었거나 종료된 경우에도
        // 이동 중 반투명 유지 상태를 정리한다.
        EndBossMoveFade();

        // <변경부분>
        // 정렬 완료 이후 후속 행동 또는 턴 전환 중에도
        // 즉시 불투명해지지 않도록 기존 Fade를 사용한다.
        if (releaseBossMoveAlpha &&
            enableBossOcclusion &&
            !isBattleEnded)
        {
            if (!CanApplyBossOcclusion())
            {
                UpdateBossAlpha(1f);

                return;
            }

            // 다시 플레이어 입력이 가능한 상태라면
            // 현재 선택 및 호버 조건으로 자연스럽게 연결한다.
            releaseBossMoveAlpha = false;
        }

        if (!CanApplyBossOcclusion())
        {
            RestoreBossAlpha();

            return;
        }

        float targetAlpha =
            CalculateBossTargetAlpha(area);

        UpdateBossAlpha(targetAlpha);
    }


    // =====================================================
    // Sorting
    // =====================================================

    private void UpdateBossSorting(
        RectInt area)
    {
        if (!enableBossSorting)
        {
            if (hasBossSortingOverride)
            {
                visibilityRenderer.sortingOrder =
                    originalBossSortingOrder;

                hasBossSortingOverride = false;
            }

            return;
        }

        // <변경부분>
        // 보스가 점유한 영역에서 가장 앞쪽에 있는
        // 타일을 기준으로 보스의 깊이를 계산한다.

        int frontSortingOrder =
            PieceManager.GetBattlePieceSortingOrder(
                area.xMin,
                area.yMin
            );

        // <변경부분>
        // 가로와 세로가 모두 2칸 이상인 대형 보스 판정.
        bool isLargeBoss =
            area.width > 1 &&
            area.height > 1;

        // <변경부분>
        // 대형 보스는 최전방과 동일한 깊이에 있는
        // 외부 기물보다 뒤에 렌더링한다.
        //
        // 기존 일반 이동 및 Slam 착지 예정 영역에도
        // 동일한 정렬 기준을 적용한다.

        int targetSortingOrder =
            frontSortingOrder +
            (isLargeBoss
                ? largeBossSortingOffset
                : bossSortingOffset);

        if (visibilityRenderer.sortingOrder !=
            targetSortingOrder)
        {
            visibilityRenderer.sortingOrder =
                targetSortingOrder;
        }

        hasBossSortingOverride = true;
    }


    // =====================================================
    // Occlusion Conditions
    // =====================================================

    private bool CanApplyBossOcclusion()
    {
        if (!enableBossOcclusion ||
            boardManager == null ||
            pieceManager == null ||
            !pieceManager.IsGridReadyFor(boardManager) ||
            isBattleEnded ||
            isBattleIntroActive ||
            isBattleAnnouncementPlaying ||
            isActionAnimating ||
            isResolvingTurnEnd)
        {
            return false;
        }

        if (!isPlayerDeploymentPhase &&
            currentTurn != BattleTurn.Player)
        {
            return false;
        }

        if (visibilityBossController.MovementController != null &&
            visibilityBossController.MovementController.IsMoving)
        {
            return false;
        }

        if (visibilityBossController.SlamController != null &&
            visibilityBossController.SlamController.IsSlamming)
        {
            return false;
        }

        if (eventSequenceController != null &&
            eventSequenceController
                .IsDialogueBlockingBattleInput)
        {
            return false;
        }

        return true;
    }


    // =====================================================
    // Target Alpha
    // =====================================================

    private float CalculateBossTargetAlpha(
        RectInt area)
    {
        float targetAlpha = 1f;

        // <변경부분>
        // 일반 기물 및 보스의 호버 판정 결과를 공유한다.
        Tile hoverTile =
            ReadHoverTile();

        Piece activePiece =
            isPlayerDeploymentPhase
                ? selectedDeploymentPiece
                : selectedPiece;


        // -------------------------------------------------
        // 선택한 아군 기물이 보스에게 가려지는 경우
        // -------------------------------------------------

        if (activePiece != null &&
            activePiece.Team == PieceTeam.Player &&
            activePiece.CurrentTile != null &&
            IsTileBehindBoss(
                activePiece.CurrentTile,
                area,
                true))
        {
            targetAlpha =
                Mathf.Min(
                    targetAlpha,
                    bossSelectedAlpha
                );
        }


        // -------------------------------------------------
        // 이동 및 공격 가능 타일이 가려지는 경우
        // -------------------------------------------------

        if (activePiece != null &&
            activePiece.Team == PieceTeam.Player)
        {
            // <변경부분>
            // Attack Chance 동안 실제 보스 공격이
            // 가능한 상태인지 한 번만 확인한다.

            bool canPreviewBossAttack =
                attackChanceBoss != null &&
                attackChanceBoss == visibilityBossController &&
                attackChanceBoss.IsAttackChanceActive &&
                !attackChanceBoss.IsAttackChanceReturning &&
                CanTargetBoss(activePiece);


            for (int i = 0;
                 i < selectableTiles.Count;
                 i++)
            {
                Tile tile = selectableTiles[i];

                if (tile == null)
                {
                    continue;
                }


                // <변경부분>
                // 기존 선택 가능 목록에 포함된
                // 보스 점유 타일은 공격 대상 타일로 처리한다.

                bool isBossAttackTile =
                    canPreviewBossAttack &&
                    area.Contains(
                        new Vector2Int(
                            tile.X,
                            tile.Y
                        )
                    );


                // 일반 이동 및 공격 타일은
                // 기존 가림 판정을 그대로 사용한다.
                //
                // 보스 직접 공격 타일은 점유 영역 내부라도
                // 반투명 대상으로 포함한다.

                if (!isBossAttackTile &&
                    !IsTileBehindBoss(
                        tile,
                        area,
                        false))
                {
                    continue;
                }


                // 이동 또는 공격 가능 타일 미리보기

                targetAlpha =
                    Mathf.Min(
                        targetAlpha,
                        bossMovePreviewAlpha
                    );


                // 실제 마우스 및 터치 호버 타일

                if (tile == hoverTile)
                {
                    targetAlpha =
                        Mathf.Min(
                            targetAlpha,
                            bossTargetHoverAlpha
                        );
                }
            }
        }


        // -------------------------------------------------
        // 마우스 또는 터치 위치의 모든 진영 기물
        // -------------------------------------------------

        if (hoverTile != null &&
            boardManager.GetTile(
                hoverTile.X,
                hoverTile.Y) == hoverTile)
        {
            Piece hoverPiece =
                pieceManager.GetPieceAt(
                    hoverTile.X,
                    hoverTile.Y
                );

            // <변경부분>
            // Player / Enemy / Neutral 진영에 관계없이
            // 보스 뒤편에 있는 기물을 확인할 수 있도록 한다.
            if (hoverPiece != null &&
                IsTileBehindBoss(
                    hoverTile,
                    area,
                    true))
            {
                targetAlpha =
                    Mathf.Min(
                        targetAlpha,

                        // <변경부분>
                        // 공격 가능한 기물 위에서는
                        // 기존 목적지 호버 투명도를 적용한다.
                        activePiece != null &&
                        activePiece.Team == PieceTeam.Player &&
                        selectableTiles.Contains(hoverTile)
                            ? bossTargetHoverAlpha
                            : bossHoverAlpha
                    );
            }
        }

        return targetAlpha;
    }


    // =====================================================
    // Occlusion Area
    // =====================================================

    private bool IsTileBehindBoss(
        Tile tile,
        RectInt area,
        bool checkPiece)
    {
        if (tile == null ||
            visibilityRenderer == null)
        {
            return false;
        }

        Vector2Int gridPosition =
            new Vector2Int(
                tile.X,
                tile.Y
            );

        // 보스가 실제로 점유하는 칸은
        // 가림 해제 대상으로 사용하지 않는다.
        if (area.Contains(gridPosition))
        {
            return false;
        }

        // 보스보다 앞에 그려지는 기물은
        // 보스에게 가려진 것으로 처리하지 않는다.
        if (checkPiece)
        {
            int pieceOrder =
                PieceManager.GetBattlePieceSortingOrder(
                    tile.X,
                    tile.Y
                );

            if (pieceOrder >
                visibilityRenderer.sortingOrder)
            {
                return false;
            }
        }

        Bounds bounds =
            visibilityRenderer.bounds;

        Vector2 center =
            new Vector2(
                bounds.center.x,
                bounds.center.y
            ) +
            bossOcclusionOffset;

        float radiusX =
            bounds.extents.x *
            bossOcclusionWidth;

        float radiusY =
            bounds.extents.y *
            bossOcclusionHeight;

        if (radiusX <= 0.0001f ||
            radiusY <= 0.0001f)
        {
            return false;
        }

        Vector2 position =
            tile.transform.position;

        if (checkPiece)
        {
            position.y +=
                bossPieceCheckHeight;
        }

        // <변경부분>
        // 젤루의 둥근 외형에 맞춰
        // 사각형 Bounds 내부를 타원형으로 판정한다.

        float dx =
            (position.x - center.x) /
            radiusX;

        float dy =
            (position.y - center.y) /
            radiusY;

        return dx * dx + dy * dy <= 1f;
    }


    // =====================================================
    // Fade
    // =====================================================

    // <변경부분>
    // 부드러운 Ease In-Out 방식의 투명도 전환을 위한
    // 시작값, 목표값, 진행 시간을 저장한다.

    private float bossFadeStart = 1f;

    private float bossFadeTarget = 1f;

    private float bossFadeElapsed;


    private void UpdateBossAlpha(
        float targetAlpha)
    {
        if (visibilitySkeleton == null ||
            visibilitySkeleton.Skeleton == null)
        {
            return;
        }

        if (targetAlpha < 0.999f)
        {
            if (!hasBossAlphaOverride)
            {
                // <변경부분>
                // 반투명 처리 직전의 알파값을 저장한다.
                originalBossAlpha =
                    visibilitySkeleton.Skeleton.GetColor().a;

                currentBossAlpha = 1f;
            }

            lastBossOcclusionTime =
                Time.unscaledTime;

            hasBossAlphaOverride = true;
        }
        else
        {
            if (!hasBossAlphaOverride)
            {
                return;
            }

            // 타일 경계에서 반복적으로 깜빡이지 않도록
            // 원래 불투명도로 돌아가는 시간을 지연한다.
            if (Time.unscaledTime -
                lastBossOcclusionTime <
                bossFadeRestoreDelay)
            {
                return;
            }
        }

        // <변경부분>
        // 목표 투명도가 변경되는 순간
        // 현재 표시 중인 투명도에서 새 페이드를 시작한다.
        //
        // 전환 도중 마우스를 다른 곳으로 이동하거나
        // 다시 호버해도 투명도가 순간적으로 튀지 않는다.

        if (bossFadeTarget != targetAlpha)
        {
            bossFadeStart =
                currentBossAlpha;

            bossFadeTarget =
                targetAlpha;

            bossFadeElapsed = 0f;
        }

        // <변경부분>
        // 반투명 전환과 불투명 복원의 시간을
        // 각각 독립적으로 적용한다.

        float duration =
            bossFadeTarget < bossFadeStart
                ? bossFadeOutDuration
                : bossFadeInDuration;

        bossFadeElapsed +=
            Time.unscaledDeltaTime;

        float t =
            Mathf.Clamp01(
                bossFadeElapsed /
                Mathf.Max(0.001f, duration)
            );

        // <변경부분>
        // 시작과 끝이 부드러운 Ease In-Out 보간
        currentBossAlpha =
            Mathf.SmoothStep(
                bossFadeStart,
                bossFadeTarget,
                t
            );

        // <변경부분>
        // 기존 Spine RGB 색상을 유지하고
        // 알파값만 변경한다.
        var color =
            visibilitySkeleton.Skeleton.GetColor();

        color.a =
            originalBossAlpha *
            currentBossAlpha;

        visibilitySkeleton.Skeleton.SetColor(
     color
 );

        // <변경부분>
        // 페이드 진행 시간이 완전히 끝난 후
        // 원래 보스 외형으로 복원한다.
        if (t >= 1f &&
            targetAlpha >= 0.999f)
        {
            RestoreBossAlpha();
        }
    }


    // =====================================================
    // Restore
    // =====================================================

    private void RestoreBossAlpha()
    {
        if (hasBossAlphaOverride &&
        visibilitySkeleton != null &&
        visibilitySkeleton.Skeleton != null)
        {
            // <변경부분>
            // 기존 RGB 색상을 유지하면서
            // 저장해 둔 원래 알파값을 복원한다.
            var color =
                visibilitySkeleton.Skeleton.GetColor();

            color.a =
                originalBossAlpha;

            visibilitySkeleton.Skeleton.SetColor(
                color
            );
        }

        hasBossAlphaOverride = false;

        // <변경부분>
        // 이전 페이드 진행 상태를 초기화한다.
        bossFadeStart = 1f;
        bossFadeTarget = 1f;
        bossFadeElapsed = 0f;

        // <변경부분>
        // 보스 제거, 전투 종료, 비활성화 시
        // 이동 중 투명도 유지 상태도 함께 초기화한다.
        holdBossMoveAlpha = false;
        releaseBossMoveAlpha = false;

        currentBossAlpha = 1f;

        lastBossOcclusionTime =
            float.NegativeInfinity;
    }


    private void RestoreBossVisibility()
    {
        RestoreBossAlpha();

        if (hasBossSortingOverride &&
            visibilityRenderer != null)
        {
            visibilityRenderer.sortingOrder =
                originalBossSortingOrder;
        }

        hasBossSortingOverride = false;

        visibilitySkeleton = null;

        visibilityRenderer = null;
    }
}
