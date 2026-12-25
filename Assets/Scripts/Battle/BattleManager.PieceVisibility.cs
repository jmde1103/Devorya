using UnityEngine;
using Spine.Unity;
using System.Collections.Generic;

public partial class BattleManager
{
    // =====================================================
    // Piece Visibility
    // =====================================================

    [Header("Piece Visibility")]

    [SerializeField]
    private bool enablePieceFade = true;

    [SerializeField, Range(0f, 1f)]
    private float pieceHoverAlpha = 0.45f;

    [SerializeField, Range(0f, 1f)]
    private float pieceSelectAlpha = 0.35f;

    [SerializeField, Range(0f, 1f)]
    private float pieceTileAlpha = 0.60f;


    [Header("Piece Visibility Fade")]

    [SerializeField, Min(0f)]
    private float pieceFadeOut = 0.12f;

    [SerializeField, Min(0f)]
    private float pieceFadeIn = 0.20f;

    [SerializeField, Min(0f)]
    private float pieceRestoreDelay = 0.08f;


    [Header("Piece Occlusion Area")]

    [SerializeField, Range(0.3f, 1f)]
    private float pieceBodyWidth = 0.85f;


    // =====================================================
    // Runtime
    // =====================================================

    [SerializeField, Range(0f, 1f)] private float cursorNeighborAlpha = 0.55f;
    [SerializeField, Range(0f, 1f)] private float cursorCoverAlpha = 0.35f;

    // 플레이어 기물 이동 중 유지할 목적지와 기물
    private Tile pieceMoveGoal;

    private Piece pieceMoveActor;


    // 보스와 일반 기물이 동일한 호버 정보를 공유한다.
    private int hoverFrame = -1;

    private Tile frameTile;


    private Tile ReadHoverTile()
    {
        if (hoverFrame != Time.frameCount)
        {
            hoverFrame = Time.frameCount;

            frameTile =
                pixelCameraController != null
                    ? pixelCameraController.GetBattleHoverTile()
                    : null;
        }

        return frameTile;
    }


    // =====================================================
    // Piece Fade State
    // =====================================================

    // <변경부분>
    // 반투명 처리가 필요한 기물별로
    // 독립적인 Fade 상태를 관리한다.

    // Track icon and box independently. Preserve external selection and absorb changes.
    private struct CursorIconFade
    {
        private SpriteRenderer renderer;
        private float original, written;

        public void Restore()
        {
            if (renderer && Mathf.Approximately(renderer.color.a, written))
            {
                var c = renderer.color;
                c.a = original;
                renderer.color = c;
            }
            renderer = null;
        }

        public void Apply(SpriteRenderer target, float factor)
        {
            if (renderer != target) Restore();
            if (!target || !target.enabled || !target.gameObject.activeInHierarchy)
            {
                Restore();
                return;
            }
            Color c = target.color;
            if (!renderer || !Mathf.Approximately(c.a, written)) original = c.a;
            renderer = target;
            written = c.a = original * factor;
            target.color = c;
        }
    }

    private sealed class BodyFade
    {
        public CursorIconFade icon, boxIcon;
        public Renderer body;

        public Spine.Skeleton spine;

        public int seen;

        public float factor = 1f;

        public float from = 1f;

        public float goal = 1f;

        public float elapsed;

        public float lastCovered;

        public float original;

        public float written;


        // Sprite 및 Spine 알파값을 동일한 방식으로 처리한다.
        public float Alpha
        {
            get
            {
                return spine != null
                    ? spine.GetColor().a
                    : ((SpriteRenderer)body).color.a;
            }

            set
            {
                var c =
                    spine != null
                        ? spine.GetColor()
                        : ((SpriteRenderer)body).color;

                // 기존 RGB 색상은 유지한다.
                c.a = value;

                if (spine != null)
                {
                    spine.SetColor(c);
                }
                else
                {
                    ((SpriteRenderer)body).color = c;
                }
            }
        }


        // 외부 연출에서 변경한 알파값을 덮어쓰지 않도록
        // 마지막으로 적용한 값과 일치할 때만 복원한다.
        public void Restore()
        {
            icon.Restore();
            boxIcon.Restore();
            if (body != null &&
                Mathf.Approximately(
                    Alpha,
                    written))
            {
                Alpha = original;
            }
        }
    }


    private readonly Dictionary<Piece, BodyFade> fades =
        new Dictionary<Piece, BodyFade>();

    private readonly List<Piece> staleFades =
        new List<Piece>();


    // =====================================================
    // Reset
    // =====================================================

    private void ClearPieceFades()
    {
        foreach (var f in fades.Values)
        {
            f.Restore();
        }

        fades.Clear();

        pieceMoveGoal = null;
        pieceMoveActor = null;

        hoverFrame = -1;
    }


    // =====================================================
    // Main Update
    // =====================================================

    private void TickPieceFades()
    {
        // <변경부분>
        // 보스 소환 페이드인은 일반 가림 설정과
        // 독립적으로 갱신한다.

        TickBossSummonFades();


        // 전투 종료 및 등장 연출 중에는
        // 모든 기물을 원래 상태로 복원한다.

        if (!enablePieceFade ||
            pieceManager == null ||
            !pieceManager.IsGridReadyFor(boardManager) ||
            isBattleEnded ||
            isBattleIntroActive ||
            isBattleAnnouncementPlaying ||
            (eventSequenceController != null &&
             eventSequenceController.IsDialogueBlockingBattleInput))
        {
            ClearPieceFades();

            return;
        }

        // 플레이어 기물 이동 중인지 확인한다.
        bool moving =
            isActionAnimating &&
            pieceMoveGoal != null &&
            pieceMoveActor != null;

        // 플레이어가 일반적인 조작을 할 수 있는 상태
        bool input =
            !isActionAnimating &&
            !isResolvingTurnEnd &&
            (isPlayerDeploymentPhase ||
             currentTurn == BattleTurn.Player);

        if (!moving &&
            !input &&
            fades.Count == 0)
        {
            return;
        }


        // 현재 선택한 기물
        Piece selected =
            moving
                ? pieceMoveActor
                : input
                    ? (isPlayerDeploymentPhase
                        ? selectedDeploymentPiece
                        : selectedPiece)
                    : null;


        // 현재 마우스가 위치한 타일
        Tile hover =
            input
                ? CursorTarget()
                : null;


        // 현재 마우스가 위치한 기물
        Piece focus =
            hover != null &&
            boardManager.GetTile(
                hover.X,
                hover.Y) == hover
                ? pieceManager.GetPieceAt(
                    hover.X,
                    hover.Y)
                : null;


        // <변경부분>
        // 진영에 관계없이 모든 기물을
        // 가림 해제 대상으로 사용한다.
        //
        // Player / Enemy / Neutral 모두 허용한다.

        // 이동 또는 공격 가능 타일 위의 기물이라면
        // 기존 이동 가능 타일의 투명도를 유지한다.
        bool hoverActionTile =
            focus != null &&
            selected != null &&
            selected.Team == PieceTeam.Player &&
            selectableTiles.Contains(hover);


        // 처리할 대상이 없는 경우 추가 검사를 생략한다.
        if (!moving &&
            hover == null &&
            selected == null &&
            fades.Count == 0)
        {
            return;
        }


        // =================================================
        // 현재 보드의 모든 기물 검사
        // =================================================

        for (int x = 0;
             x < boardManager.Width;
             x++)
        {
            for (int y = 0;
                 y < boardManager.Height;
                 y++)
            {
                Piece p =
     pieceManager.GetPieceAt(
         x,
         y
     );

                // <변경부분>
                // 빈 타일, 선택 기물, 호버 기물,
                // 비활성 기물 및 소환 페이드인 중인 기물은
                // 일반 가림 처리 대상에서 제외한다.

                if (p == null ||
                    p == selected ||
                    p == focus ||
                    !p.isActiveAndEnabled ||
                    summonFades.ContainsKey(p))
                {
                    continue;
                }


                // 현재 기물의 실제 외형을 조회한다.
                var visual =
                    p.GetComponent<PieceVisualController>();

                SkeletonAnimation anim = null;

                Renderer body =
                    visual != null
                        ? visual.GetFadeBody(out anim)
                        : p.GetComponent<SpriteRenderer>();

                if (body == null ||
                    !body.enabled ||
                    !body.gameObject.activeInHierarchy)
                {
                    continue;
                }

                var skeleton =
                    anim != null
                        ? anim.Skeleton
                        : null;

                if (skeleton == null &&
                    !(body is SpriteRenderer))
                {
                    continue;
                }


                // 실제 외형의 영역을 기준으로 가림 검사
                Bounds box = body.bounds;

                var size = box.size;

                size.x *= pieceBodyWidth;

                box.size = size;


                float goal = 1f;


                // -----------------------------------------
                // 이동 중 목적지 가림
                // -----------------------------------------

                if (moving)
                {
                    if (Covers(
                            p,
                            box,
                            pieceMoveGoal,
                            false))
                    {
                        goal = pieceTileAlpha;
                    }
                }


                // -----------------------------------------
                // 일반 조작 상태
                // -----------------------------------------

                else if (input)
                {
                    // <변경부분>
                    // 뒤쪽 기물의 진영에 관계없이
                    // 앞에서 가리는 기물을 반투명 처리한다.
                    // <변경부분>
                    // <변경부분>
                    // 대각선을 포함한 주변 8칸 중
                    // 호버 대상보다 앞쪽에 위치한 기물만 허용한다.
                    bool isFrontNeighbor =
                        hover != null &&
                        Mathf.Abs(hover.X - p.X) <= 1 &&
                        Mathf.Abs(hover.Y - p.Y) <= 1 &&
                        p.X + p.Y < hover.X + hover.Y;

                    if (isFrontNeighbor &&
                        focus != null &&
                        Covers(
                            p,
                            box,
                            focus.CurrentTile,
                            true))
                    {
                        // 이동 및 공격 가능 타일은
                        // 호버 전후 투명도를 동일하게 유지한다.
                        goal =
                            hoverActionTile
                                ? pieceTileAlpha
                                : pieceHoverAlpha;
                        goal = Mathf.Min(goal, cursorCoverAlpha);
                    }


                    // <변경부분>
                    // 전방 인접 기물에 한해서만 커서 가림을 검사한다.
                    if (isFrontNeighbor)
                    {
                        goal = Mathf.Min(
                            goal,
                            cursorNeighborAlpha
                        );

                        if (tileCursor != null &&
                            (tileCursor.ObscuredBy(hover, body.bounds) ||
                             CursorIconCovers(hover, p.CursorTypeIcon) ||
                             CursorIconCovers(hover, p.TypeIconLayoutBackground)))
                        {
                            goal = Mathf.Min(
                                goal,
                                cursorCoverAlpha
                            );
                        }
                    }

                    if (selected != null &&
                        selected.Team == PieceTeam.Player)
                    {
                        if (Covers(
                                p,
                                box,
                                selected.CurrentTile,
                                true))
                        {
                            goal =
                                Mathf.Min(
                                    goal,
                                    pieceSelectAlpha
                                );
                        }


                        // 이동 및 공격 가능 타일 가림
                        foreach (Tile tile in selectableTiles)
                        {
                            if (Covers(
                                    p,
                                    box,
                                    tile,
                                    false))
                            {
                                goal =
                                    Mathf.Min(
                                        goal,
                                        pieceTileAlpha
                                    );

                                break;
                            }
                        }
                    }
                }


                // 현재 기물의 Fade 처리
                FadeOne(
                    p,
                    body,
                    skeleton,
                    goal,
                    moving
                );
            }
        }


        // =================================================
        // 제거되거나 외형이 교체된 기물 정리
        // =================================================

        staleFades.Clear();

        foreach (var pair in fades)
        {
            if (pair.Value.seen != Time.frameCount)
            {
                pair.Value.Restore();

                staleFades.Add(
                    pair.Key
                );
            }
        }

        foreach (var p in staleFades)
        {
            fades.Remove(p);
        }
    }


    // =====================================================
    // Occlusion Detection
    // =====================================================

    private bool CursorIconCovers(Tile tile, SpriteRenderer icon)
    {
        return icon && icon.enabled && icon.gameObject.activeInHierarchy &&
               icon.sprite && tileCursor.ObscuredBy(tile, icon.bounds);
    }

    private bool Covers(
        Piece p,
        Bounds box,
        Tile tile,
        bool unit)
    {
        if (tile == null ||
            p.CurrentTile == tile)
        {
            return false;
        }

        // <변경부분>
        // 현재 PieceManager의 정렬 공식에 맞춰
        // 앞쪽에 있는 기물만 가림 대상으로 검사한다.
        if (p.X + p.Y >= tile.X + tile.Y)
        {
            return false;
        }


        Vector3 a =
            tile.transform.position;

        // WorldRoot 확대 상태를 반영한다.
        float h =
            boardManager.TileHeightHalf *
            Mathf.Abs(
                tile.transform.lossyScale.y
            );

        // 기물의 본체 또는 타일 중심 영역이
        // 앞쪽 캐릭터의 외형과 겹치는지 검사한다.

        return
            a.x >= box.min.x &&
            a.x <= box.max.x &&
            a.y <= box.max.y &&
            a.y + h * (unit ? 1.3f : 0.35f)
                >= box.min.y;
    }


    // =====================================================
    // Smooth Fade
    // =====================================================

    private void FadeOne(
        Piece p,
        Renderer body,
        Spine.Skeleton skeleton,
        float goal,
        bool moving)
    {
        fades.TryGetValue(
            p,
            out BodyFade f
        );


        // 흡수, 승급, 퇴화 등으로
        // 실제 사용하는 외형이 변경된 경우
        if (f != null &&
            (f.body != body ||
             f.spine != skeleton))
        {
            f.Restore();

            fades.Remove(p);

            f = null;
        }


        // 최초 반투명 처리 시 기존 알파값 저장
        if (f == null)
        {
            if (goal >= 1f)
            {
                return;
            }

            f = new BodyFade
            {
                body = body,
                spine = skeleton
            };

            f.original =
                f.written =
                    f.Alpha;

            fades.Add(p, f);
        }


        f.seen = Time.frameCount;


        // 외부 연출에서 알파값을 변경한 경우
        // 새로운 기준값으로 반영한다.
        if (!Mathf.Approximately(
                f.Alpha,
                f.written))
        {
            f.original = f.Alpha;
        }


        if (goal < 1f)
        {
            f.lastCovered =
                Time.unscaledTime;

            // 이동 중에는 기존 반투명 상태를 유지한다.
            if (moving)
            {
                goal =
                    Mathf.Min(
                        goal,
                        f.factor
                    );
            }
        }
        else if (Time.unscaledTime -
                 f.lastCovered <
                 pieceRestoreDelay)
        {
            f.icon.Apply(p.CursorTypeIcon, f.factor);
            f.boxIcon.Apply(p.TypeIconLayoutBackground, f.factor);
            return;
        }


        // 목표값 변경 시 현재 표시 상태에서 시작
        if (goal != f.goal)
        {
            f.goal = goal;

            f.from = f.factor;

            f.elapsed = 0f;
        }


        float duration =
            goal < f.from
                ? pieceFadeOut
                : pieceFadeIn;


        f.elapsed +=
            Time.unscaledDeltaTime;


        float t =
            Mathf.Clamp01(
                f.elapsed /
                Mathf.Max(
                    0.001f,
                    duration
                )
            );


        // 보스와 동일한 Ease In-Out 페이드
        f.factor =
            Mathf.SmoothStep(
                f.from,
                goal,
                t
            );


        f.Alpha =
            f.original *
            f.factor;

        f.written =
            f.Alpha;


        // 완전히 복원된 기물은 관리 목록에서 제거한다.
        f.icon.Apply(p.CursorTypeIcon, f.factor);
        f.boxIcon.Apply(p.TypeIconLayoutBackground, f.factor);

        if (t >= 1f &&
            goal >= 1f)
        {
            fades.Remove(p);
        }
    }
}
