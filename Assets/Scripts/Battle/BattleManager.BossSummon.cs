using System.Collections.Generic;
using UnityEngine;


// =====================================================
// PieceManager 확장
// =====================================================

public partial class PieceManager
{
    internal int GetBossSummonCapacity()
    {
        return Mathf.Max(
            0,
            GetMaxPieceCount(PieceTeam.Enemy) -
            GetPieceCount(PieceTeam.Enemy)
        );
    }
}


// =====================================================
// BattleManager 확장
// =====================================================

public partial class BattleManager
{
    // 현재 보스가 소환한 기물 목록

    private readonly List<Piece> bossSummonedPieces =
        new List<Piece>();


    // =====================================================
    // Boss Summon Appearance
    // =====================================================

    [Header("Boss Summon Appearance")]

    [SerializeField, Min(0.01f)]
    [InspectorName("소환 페이드인 시간")]
    private float bossSummonFadeDuration = 0.30f;


    // 기존 기물 가림 처리의 Alpha 제어 구조 재사용

    private readonly Dictionary<Piece, BodyFade>
        summonFades = new Dictionary<Piece, BodyFade>();

    private readonly List<Piece> completedSummonFades =
        new List<Piece>();


    // =====================================================
    // 소환 등장 연출
    // =====================================================

    private void PlayBossSummonAppearance(Piece piece)
    {
        if (piece == null ||
            !piece.isActiveAndEnabled)
        {
            return;
        }

        PieceVisualController visual =
            piece.GetComponent<PieceVisualController>();

        PieceSpineAnimationController animator =
            visual != null
                ? visual.CurrentSpineAnimationController
                : null;

        if (animator == null)
        {
            animator =
                piece.GetComponentInChildren<
                    PieceSpineAnimationController>();
        }


        // Born 애니메이션이 존재하면 우선 재생

        if (animator != null &&
            animator.TryPlaySummonBorn())
        {
            return;
        }


        // Born이 없으면 페이드인 실행

        Spine.Unity.SkeletonAnimation anim = null;

        Renderer body =
            visual != null
                ? visual.GetFadeBody(out anim)
                : piece.GetComponent<SpriteRenderer>();

        if (body == null)
        {
            return;
        }

        var skeleton =
            anim != null
                ? anim.Skeleton
                : null;

        if (skeleton == null &&
            !(body is SpriteRenderer))
        {
            return;
        }


        // 원래 색상 및 알파값 보존

        BodyFade fade = new BodyFade
        {
            body = body,
            spine = skeleton,
            elapsed = 0f
        };

        fade.original = fade.Alpha;

        // 최초 프레임 완전 투명

        fade.Alpha = 0f;
        fade.written = 0f;

        fade.icon.Apply(
            piece.CursorTypeIcon,
            0f
        );

        fade.boxIcon.Apply(
            piece.TypeIconLayoutBackground,
            0f
        );

        summonFades[piece] = fade;
    }


    // =====================================================
    // 소환 페이드인 갱신
    // =====================================================

    private void TickBossSummonFades()
    {
        if (summonFades.Count == 0)
        {
            return;
        }

        completedSummonFades.Clear();

        foreach (var pair in summonFades)
        {
            Piece piece = pair.Key;

            BodyFade fade = pair.Value;

            if (piece == null ||
                !piece.isActiveAndEnabled ||
                fade.body == null ||
                !fade.body.gameObject.activeInHierarchy ||
                isBattleEnded)
            {
                fade.Restore();

                completedSummonFades.Add(piece);

                continue;
            }


            fade.elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                fade.elapsed /
                Mathf.Max(
                    0.01f,
                    bossSummonFadeDuration
                )
            );


            // 자연스러운 가속 및 감속

            float alpha =
                Mathf.SmoothStep(0f, 1f, t);


            // 본체

            fade.Alpha =
                fade.original * alpha;

            fade.written =
                fade.Alpha;


            // 기물 아이콘 및 배경

            fade.icon.Apply(
                piece.CursorTypeIcon,
                alpha
            );

            fade.boxIcon.Apply(
                piece.TypeIconLayoutBackground,
                alpha
            );


            if (t >= 1f)
            {
                fade.Restore();

                completedSummonFades.Add(piece);
            }
        }


        foreach (Piece piece in completedSummonFades)
        {
            summonFades.Remove(piece);
        }
    }


    private void ClearBossSummonFades()
    {
        foreach (var fade in summonFades.Values)
        {
            fade.Restore();
        }

        summonFades.Clear();

        completedSummonFades.Clear();
    }


    // =====================================================
    // 소환 기물 생존 확인
    // =====================================================

    public int GetAliveBossSummonCount()
    {
        if (pieceManager == null ||
            boardManager == null ||
            !pieceManager.IsGridReadyFor(boardManager))
        {
            return 0;
        }

        for (int i = bossSummonedPieces.Count - 1;
             i >= 0;
             i--)
        {
            Piece piece = bossSummonedPieces[i];

            if (piece == null ||
                piece.Team != PieceTeam.Enemy ||
                pieceManager.GetPieceAt(
                    piece.X,
                    piece.Y
                ) != piece)
            {
                bossSummonedPieces.RemoveAt(i);
            }
        }

        return bossSummonedPieces.Count;
    }


    // =====================================================
    // 소환 그룹 초기화
    // =====================================================

    // =====================================================
    // 연출용 개별 기물 소환
    // =====================================================

    internal bool SpawnPlannedBossPiece(
        BossBattleController boss,
        PieceData data,
        Vector2Int position)
    {
        if (isBattleEnded ||
            !isActiveAndEnabled ||
            boss == null ||
            !boss.IsInitialized ||
            attackChanceBoss != boss ||
            !boss.IsAttackChanceReturning ||
            !isAttackChanceSequenceLocked ||
            data == null ||
            pieceManager == null ||
            boardManager == null ||
            !pieceManager.IsGridReadyFor(boardManager) ||
            boardManager.GetTile(
                position.x,
                position.y
            ) == null ||
            boss.IsBossOccupied(position) ||
            !pieceManager.IsEmpty(
                position.x,
                position.y
            ) ||
            pieceManager.GetBossSummonCapacity() <= 0)
        {
            return false;
        }


        Piece spawned =
            pieceManager.SpawnPieceFromData(
                data,
                PieceTeam.Enemy,
                position.x,
                position.y,
                data.canMove
            );

        if (spawned == null)
        {
            return false;
        }

        bossSummonedPieces.Add(spawned);


        // <변경부분>
        // 진행 중인 타일 웨이브에 새 기물을 등록한다.
        // Born 및 FadeIn 이전에 처리한다.

        if (boss.SummonTileImpactWave != null)
        {
            boss.SummonTileImpactWave
                .RegisterSpawnedPieceDuringWave(
                    spawned
                );
        }


        // <변경부분>
        // 구체 착지로 생성된 소환 기물 등록

        RegisterBossReturnPiece(spawned);


        RefreshTypeIconVisuals();

        PlayBossSummonAppearance(spawned);

        Debug.Log(
            $"[BossSummon] 구체 착지 소환 | {position}",
            this
        );

        return true;
    }


    internal bool IsBossSummonAppearancePlaying
    {
        get
        {
            if (summonFades.Count > 0)
            {
                return true;
            }

            foreach (Piece piece in bossSummonedPieces)
            {
                if (piece == null ||
                    !piece.isActiveAndEnabled)
                {
                    continue;
                }

                var animator =
                    piece.GetComponentInChildren<
                        PieceSpineAnimationController>();

                if (animator != null &&
                    animator.IsSummonBornPlaying)
                {
                    return true;
                }
            }

            return false;
        }
    }


    internal void ClearBossSummonGroup()
    {
        // <변경부분>
        // 소환 도중 보스가 제거되는 경우
        // 진행 중인 페이드 상태 복구

        ClearBossSummonFades();

        bossSummonedPieces.Clear();


        // <변경부분>
        // 보스 제거 및 소환 그룹 초기화 시
        // 자동 복귀 상태도 함께 정리한다.

        ResetBossReturnFlow();
    }


    // =====================================================
    // 보스 기물 소환
    // =====================================================

    internal bool TrySummonBossPieces(
        BossBattleController boss,
        BossSummonData data,
        System.Action<PieceData, Vector2Int, Tile>
            onPlanned = null)
    {
        // <변경부분>
        // 현재 실행 중인 보스 패턴만
        // 전투 행동 잠금 상태에서 소환 계획 생성 허용

        bool isPatternSummon =
            onPlanned != null &&
            boss != null &&
            attackChanceBoss == boss &&
            boss.IsAttackChanceReturning &&
            isAttackChanceSequenceLocked;

        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            !IsBossBattleStage ||
            isBattleEnded ||
            (isActionAnimating && !isPatternSummon) ||
            (onPlanned != null && !isPatternSummon) ||
            isResolvingTurnEnd ||
            isResolvingBossSlamCapture ||
            isBattleIntroActive ||
            Pushing ||
            boss == null ||
            !boss.IsInitialized ||
            data == null ||
            boardManager == null ||
            pieceManager == null ||
            !pieceManager.IsGridReadyFor(boardManager))
        {
            Debug.LogWarning(
                "[BossSummon] 현재 소환할 수 없는 상태입니다.",
                this
            );

            return false;
        }


        // 이전 소환 그룹 중복 생성 방지

        if (GetAliveBossSummonCount() > 0)
        {
            Debug.LogWarning(
                "[BossSummon] 기존 소환 기물이 남아 있습니다.",
                this
            );

            return false;
        }


        // <변경부분>
        // 새로운 보스 소환 사이클 초기화

        ResetBossReturnFlow();


        // -------------------------------------------------
        // 소환 가능 타일 수집
        // -------------------------------------------------

        List<Vector2Int> availableTiles =
            new List<Vector2Int>();

        for (int y = 0; y < boardManager.Height; y++)
        {
            for (int x = 0; x < boardManager.Width; x++)
            {
                Vector2Int position =
                    new Vector2Int(x, y);

                if (!data.useEntireBoard &&
                    !data.summonArea.Contains(position))
                {
                    continue;
                }

                if (boardManager.GetTile(x, y) == null ||
                    boss.IsBossOccupied(position) ||
                    !pieceManager.IsEmpty(x, y))
                {
                    continue;
                }

                availableTiles.Add(position);
            }
        }


        // -------------------------------------------------
        // 최대 소환 가능 수량 계산
        // -------------------------------------------------

        int capacity = Mathf.Min(
            availableTiles.Count,
            pieceManager.GetBossSummonCapacity()
        );

        if (capacity <= 0)
        {
            Debug.LogWarning(
                "[BossSummon] 소환 가능한 빈칸이 없거나 " +
                "적군 기물 수 제한에 도달했습니다.",
                this
            );

            return false;
        }


        // -------------------------------------------------
        // 고정 소환 목록 구성
        // -------------------------------------------------

        List<PieceData> summonPlan =
            new List<PieceData>();

        bool hasKing =
            pieceManager.HasKing(PieceTeam.Enemy);

        if (data.fixedPieces != null)
        {
            foreach (PieceData fixedPiece in data.fixedPieces)
            {
                if (fixedPiece == null)
                {
                    Debug.LogWarning(
                        "[BossSummon] 고정 소환 데이터가 비어 있습니다.",
                        this
                    );

                    return false;
                }

                if (fixedPiece.pieceType == PieceType.King)
                {
                    if (hasKing)
                    {
                        Debug.LogWarning(
                            "[BossSummon] 적군 King 중복 소환 차단",
                            this
                        );

                        return false;
                    }

                    hasKing = true;
                }

                summonPlan.Add(fixedPiece);
            }
        }


        // 고정 소환 기물이 모두 들어갈 수 없으면
        // 일부만 생성하지 않고 소환을 취소한다.

        if (summonPlan.Count > capacity)
        {
            Debug.LogWarning(
                "[BossSummon] 고정 소환 기물을 배치할 공간이 부족합니다.",
                this
            );

            return false;
        }


        // -------------------------------------------------
        // 랜덤 소환 목록 구성
        // -------------------------------------------------

        int randomAmount = Mathf.Min(
            Mathf.Max(0, data.randomCount),
            capacity - summonPlan.Count
        );

        for (int i = 0; i < randomAmount; i++)
        {
            PieceData randomPiece =
                data.PickRandomPiece();

            if (randomPiece == null)
            {
                Debug.LogWarning(
                    "[BossSummon] 랜덤 소환 목록을 확인하세요.",
                    this
                );

                return false;
            }

            // King은 고정 소환 목록에서만 관리한다.

            if (randomPiece.pieceType == PieceType.King)
            {
                Debug.LogWarning(
                    "[BossSummon] King은 고정 소환 목록에 등록하세요.",
                    this
                );

                return false;
            }

            summonPlan.Add(randomPiece);
        }

        if (summonPlan.Count == 0)
        {
            return false;
        }


        // -------------------------------------------------
        // <변경부분>
        // 지정 위치 우선 예약
        // -------------------------------------------------

        int fixedCount =
            data.fixedPieces != null
                ? data.fixedPieces.Length
                : 0;

        List<Vector2Int?> plannedPositions =
            new List<Vector2Int?>();

        List<PieceData> validPlan =
            new List<PieceData>();


        for (int i = 0; i < summonPlan.Count; i++)
        {
            bool isFixedPiece = i < fixedCount;

            int slotIndex =
                isFixedPiece
                    ? i
                    : i - fixedCount;


            BossSummonData.SummonPosition setting =
                data.GetSummonPosition(
                    isFixedPiece,
                    slotIndex
                );


            // 지정 위치 사용

            if (setting.mode ==
                BossSummonData.SummonPositionMode.Fixed)
            {
                Vector2Int requested =
                    setting.position;


                // 보스 점유, 기존 기물, 허용 영역,
                // 다른 소환 기물 예약 여부 검사

                if (!availableTiles.Remove(requested))
                {
                    Debug.LogWarning(
                        $"[BossSummon] 지정 위치 사용 불가 | " +
                        $"Slot: {slotIndex + 1} | " +
                        $"Position: {requested}",
                        this
                    );


                    // 필수 고정 기물이 생성되지 못하면
                    // 전체 소환 취소

                    if (isFixedPiece)
                    {
                        return false;
                    }


                    // 랜덤 기물은 해당 순번만 생략

                    continue;
                }


                plannedPositions.Add(requested);
            }
            else
            {
                // 랜덤 위치는 지정 좌표 예약 이후 결정

                plannedPositions.Add(null);
            }


            validPlan.Add(summonPlan[i]);
        }


        if (validPlan.Count == 0)
        {
            return false;
        }


        summonPlan = validPlan;


        // -------------------------------------------------
        // 랜덤 위치 결정
        // -------------------------------------------------

        for (int i = 0; i < plannedPositions.Count; i++)
        {
            if (plannedPositions[i].HasValue)
            {
                continue;
            }

            if (availableTiles.Count == 0)
            {
                return false;
            }

            int index = Random.Range(
                0,
                availableTiles.Count
            );

            plannedPositions[i] =
                availableTiles[index];

            availableTiles.RemoveAt(index);
        }


        // -------------------------------------------------
        // <변경부분>
        // 전용 연출을 사용하는 보스는
        // 기물과 소환 위치만 먼저 전달한다.
        // -------------------------------------------------

        if (onPlanned != null)
        {
            for (int i = 0; i < summonPlan.Count; i++)
            {
                Vector2Int position =
                    plannedPositions[i].Value;

                Tile tile =
                    boardManager.GetTile(
                        position.x,
                        position.y
                    );

                onPlanned.Invoke(
                    summonPlan[i],
                    position,
                    tile
                );
            }

            Debug.Log(
                $"[BossSummon] 연출용 소환 계획 완료 | " +
                $"{summonPlan.Count}개",
                this
            );

            return true;
        }


        // -------------------------------------------------
        // 실제 소환 실행
        // -------------------------------------------------

        for (int i = 0; i < summonPlan.Count; i++)
        {
            PieceData pieceData =
                summonPlan[i];

            Vector2Int position =
                plannedPositions[i].Value;


            Piece spawnedPiece =
                pieceManager.SpawnPieceFromData(
                    pieceData,
                    PieceTeam.Enemy,
                    position.x,
                    position.y,
                    pieceData.canMove
                );

            if (spawnedPiece == null)
            {
                Debug.LogWarning(
                    $"[BossSummon] 기물 생성 실패 | " +
                    $"Position: {position}",
                    this
                );

                break;
            }

            bossSummonedPieces.Add(spawnedPiece);


            // <변경부분>
            // 일반 소환에서도 웨이브 진행 상태를 반영한다.

            if (boss.SummonTileImpactWave != null)
            {
                boss.SummonTileImpactWave
                    .RegisterSpawnedPieceDuringWave(
                        spawnedPiece
                    );
            }


            // <변경부분>
            // 일반 소환 기물 등록

            RegisterBossReturnPiece(spawnedPiece);
        }


        RefreshTypeIconVisuals();


        // <변경부분>
        // 기물 생성 및 아이콘 설정 완료 후
        // Born 또는 페이드인 연출 실행

        foreach (Piece spawned in bossSummonedPieces)
        {
            PlayBossSummonAppearance(spawned);
        }


        Debug.Log(
            $"[BossSummon] 소환 결과 | " +
            $"계획: {summonPlan.Count} | " +
            $"생성: {bossSummonedPieces.Count}",
            this
        );

        return bossSummonedPieces.Count ==
            summonPlan.Count;
    }
}