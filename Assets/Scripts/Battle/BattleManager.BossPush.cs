using System.Collections.Generic;
using UnityEngine;

// <변경부분> 보스 슬램 밀어내기 대상

public enum SlamPushTarget
{
    [InspectorName("아군 + 적군")]
    Both = 0,

    [InspectorName("아군만 (플레이어)")]
    PlayerOnly = 1,

    [InspectorName("적군만 (AI)")]
    EnemyOnly = 2
}

// 보스 슬램 밀어내기 방향
// 아이소메트릭 화면 기준

public enum SlamPushDirection
{
    [InspectorName("사용 안 함")]
    Off,

    [InspectorName("오른쪽 위 (+X)")]
    NE,

    [InspectorName("왼쪽 위 (+Y)")]
    NW,

    [InspectorName("왼쪽 아래 (-X)")]
    SW,

    [InspectorName("오른쪽 아래 (-Y)")]
    SE,

    [InspectorName("위 (+X +Y)")]
    Up,

    [InspectorName("아래 (-X -Y)")]
    Down,

    [InspectorName("왼쪽 (-X +Y)")]
    Left,

    [InspectorName("오른쪽 (+X -Y)")]
    Right,

    // <변경부분>
    [InspectorName("보스 중심 사방 밀어내기 (8방향)")]
    Radial
}


// =====================================================
// PieceManager 확장
// =====================================================

public partial class PieceManager
{
    // 현재 슬램에 의해 밀려나는 기물
    internal readonly HashSet<Piece> slamFlying =
        new HashSet<Piece>();

    // 기존 PieceManager의 위치 보정값 재사용
    internal Vector3 SlamGround(Tile tile)
    {
        return GetPieceWorldPosition(tile);
    }

    // 실제 보드 좌표와 정렬 순서 갱신
    internal void CommitPush(Piece p, Tile to)
    {
        pieces[p.X, p.Y] = null;

        p.SetPosition(
            to.X,
            to.Y,
            to
        );

        pieces[to.X, to.Y] = p;

        SetPieceSortingOrder(
            p.gameObject,
            to.X,
            to.Y
        );

        slamFlying.Add(p);
    }
}


// =====================================================
// BattleManager 확장
// =====================================================

public partial class BattleManager
{
    private static readonly Vector2Int[] pushSteps =
    {
        new Vector2Int(0, 0),

        new Vector2Int(1, 0),
        new Vector2Int(0, 1),

        new Vector2Int(-1, 0),
        new Vector2Int(0, -1),

        new Vector2Int(1, 1),
        new Vector2Int(-1, -1),

        new Vector2Int(-1, 1),
        new Vector2Int(1, -1)
    };

    private struct Push
    {
        public Piece p;

        public Tile from;

        public Tile to;
    }

    private readonly List<Push> pushes =
        new List<Push>();

    private int pushFrame;

    private float pushTime;

    private bool Pushing =>
        pushes.Count > 0;


    // =====================================================
    // 밀어내기 시작
    // =====================================================

    // <변경부분>
    // 보스 영역 중심을 기준으로
    // 각 타일의 방사형 밀어내기 방향을 계산한다.
    //
    // 2배 좌표를 사용하여 짝수 크기 보스의
    // 0.5 중심 좌표까지 정확하게 처리한다.

    private static Vector2Int GetRadialStep(
        Vector2Int cell,
        RectInt origin)
    {
        int x =
            2 * (cell.x - origin.xMin)
            - (origin.width - 1);

        int y =
            2 * (cell.y - origin.yMin)
            - (origin.height - 1);

        int ax = Mathf.Abs(x);
        int ay = Mathf.Abs(y);

        // 한쪽 축의 거리가 충분히 큰 경우
        // 해당 축 방향으로 밀어낸다.
        //
        // 나머지는 대각선 방향으로 밀어낸다.

        return new Vector2Int(
            2 * ax < ay
                ? 0
                : System.Math.Sign(x),

            2 * ay < ax
                ? 0
                : System.Math.Sign(y)
        );
    }


    internal void BeginSlamPush(
       RectInt area,
       SlamPushDirection dir,
       SlamPushTarget target = SlamPushTarget.Both,
       RectInt? originArea = null)
    {
        // <변경부분>
        // 배경 및 배틀 타일 Slam 공통 안전 검사

        if (dir == SlamPushDirection.Off ||
            Pushing ||
            isBattleEnded ||
            isActionAnimating ||
            isResolvingTurnEnd ||
            isResolvingBossSlamCapture ||
            !IsBossBattleStage ||
            boardManager == null ||
            pieceManager == null ||
            !pieceManager.IsGridReadyFor(boardManager))
        {
            return;
        }

        // <변경부분>
        // 고정 방향 및 방사형 밀어내기 구분

        bool radial =
            dir == SlamPushDirection.Radial;

        // 배경 슬램은 별도로 전달된
        // 실제 보스 착지 영역을 사용한다.

        RectInt origin =
            originArea ?? area;

        if (radial &&
            (origin.width <= 0 ||
             origin.height <= 0))
        {
            return;
        }

        Vector2Int fixedStep =
            radial
                ? Vector2Int.zero
                : pushSteps[(int)dir];


        RectInt board =
            new RectInt(
                0,
                0,
                boardManager.Width,
                boardManager.Height
            );

        List<Push> plan =
            new List<Push>();

        // 밀려나는 방향의 가장 끝 타일부터 검사한다.
        // 앞쪽 기물부터 목적지를 확보하여
        // 기물의 순서가 뒤바뀌지 않도록 한다.

        foreach (var edge in board.allPositionsWithin)
        {
            // <변경부분>
            // 방사형은 보스 중심에서 바깥쪽으로
            // 각 타일의 진행 방향을 계산한다.

            Vector2Int d =
                radial
                    ? GetRadialStep(edge, origin)
                    : fixedStep;

            if (d == Vector2Int.zero ||
                board.Contains(edge + d))
            {
                continue;
            }

            Vector2Int dest = edge;

            for (var cell = edge;
                 board.Contains(cell);
                 cell -= d)
            {
                // <변경부분>
                // 다른 방사형 방향 영역에 진입하면
                // 현재 이동 경로 검사를 종료한다.
                //
                // 서로 다른 방향의 기물이
                // 동일한 목적지를 사용하는 것을 방지한다.

                if (radial &&
                    GetRadialStep(cell, origin) != d)
                {
                    break;
                }

                Tile tile =
                    boardManager.GetTile(
                        cell.x,
                        cell.y
                    );

                // 보스 점유 영역 또는 없는 타일은
                // 통과할 수 없는 경계로 처리한다.

                if (!tile || area.Contains(cell))
                {
                    dest = cell - d;

                    continue;
                }

                Piece p =
                    pieceManager.GetPieceAt(
                        cell.x,
                        cell.y
                    );

                if (!p)
                {
                    continue;
                }

                // 기물 좌표 안전 검사

                if (p.CurrentTile != tile ||
                    p.X != cell.x ||
                    p.Y != cell.y)
                {
                    Debug.LogWarning(
                        "[SlamPush] 기물 좌표 불일치"
                    );

                    return;
                }

                // <변경부분> 밀어내기 대상 진영 확인

                bool affected =
                    target == SlamPushTarget.Both ||

                    (target == SlamPushTarget.PlayerOnly &&
                     p.Team == PieceTeam.Player) ||

                    (target == SlamPushTarget.EnemyOnly &&
                     p.Team == PieceTeam.Enemy);

                // 밀어내기 대상이 아닌 기물은
                // 현재 위치를 유지하고 장애물로 처리한다.
                //
                // 뒤쪽 기물이 해당 기물을 통과하거나
                // 같은 위치에 겹치는 것을 방지한다.

                if (!affected)
                {
                    dest = cell - d;

                    continue;
                }

                // 이동할 위치가 있는 기물만 등록한다.

                if (dest != cell)
                {
                    plan.Add(
                        new Push
                        {
                            p = p,
                            from = tile,

                            to = boardManager.GetTile(
                                dest.x,
                                dest.y
                            )
                        }
                    );
                }

                // 다음 기물은 앞 기물의 바로 뒤에 배치한다.

                dest -= d;
            }
        }

        if (plan.Count == 0)
        {
            return;
        }

        pushes.AddRange(plan);

        // 플레이어 및 AI 추가 행동 방지

        isActionAnimating = true;

        pushTime = 0f;

        pushFrame = Time.frameCount;

        // 모든 이동 목적지 계산 완료 후
        // 실제 보드 데이터를 갱신한다.

        foreach (var m in pushes)
        {
            pieceManager.CommitPush(
                m.p,
                m.to
            );
        }
    }


    // =====================================================
    // 밀어내기 애니메이션
    // =====================================================

    internal void TickSlamPush(
        BattleTileImpactWave wave)
    {
        if (!Pushing ||
            pushFrame == Time.frameCount)
        {
            return;
        }

        if (isBattleEnded ||
            !pieceManager ||
            !pieceManager.IsGridReadyFor(boardManager))
        {
            FinishSlamPush(wave);

            return;
        }

        pushTime += Time.deltaTime;

        float t = pushTime;

        float u;

        float travel;

        float height;

        // ---------------------------------------------
        // 최초 발사
        // ---------------------------------------------

        if (t < .28f)
        {
            u = t / .28f;

            travel = .86f * u;

            height = .65f;
        }

        // ---------------------------------------------
        // 첫 번째 바운스
        // ---------------------------------------------

        else if (t < .41f)
        {
            u = (t - .28f) / .13f;

            travel = .86f + .10f * u;

            height = .22f;
        }

        // ---------------------------------------------
        // 두 번째 바운스
        // ---------------------------------------------

        else
        {
            u = Mathf.Clamp01(
                (t - .41f) / .11f
            );

            travel = .96f + .04f * u;

            height = .11f;
        }

        // ---------------------------------------------
        // 실제 기물 위치 적용
        // ---------------------------------------------

        foreach (var m in pushes)
        {
            if (!m.p ||
                !m.from ||
                !m.to ||
                m.p.CurrentTile != m.to)
            {
                continue;
            }

            // 타일 웨이브 높이와
            // WorldRoot 확대 상태를 반영한다.

            Vector3 floor =
                Vector3.Lerp(
                    pieceManager.SlamGround(m.from),
                    pieceManager.SlamGround(m.to),
                    travel
                );

            // 포물선 계산

            float arc =
                4f * u * (1f - u);

            m.p.transform.position =
                floor +
                Vector3.up *
                (
                    arc *
                    height *
                    m.to.transform.lossyScale.y
                );
        }

        // 이동과 웨이브가 모두 끝난 후
        // 전투 입력을 복구한다.

        if (t >= .52f &&
            (!wave || !wave.IsPlaying))
        {
            FinishSlamPush();
        }
    }


    // =====================================================
    // 밀어내기 종료 및 안전 복구
    // =====================================================

    internal void FinishSlamPush(
        BattleTileImpactWave wave = null)
    {
        if (!Pushing)
        {
            return;
        }

        if (wave && wave.IsPlaying)
        {
            wave.StopAndRestore();
        }

        if (pieceManager)
        {
            foreach (var m in pushes)
            {
                if (m.p &&
                    m.to &&
                    m.p.CurrentTile == m.to)
                {
                    m.p.transform.position =
                        pieceManager.SlamGround(m.to);
                }
            }

            pieceManager.slamFlying.Clear();
        }

        pushes.Clear();

        isActionAnimating = false;

        if (!isBattleEnded &&
            pieceManager &&
            boardManager)
        {
            RefreshTypeIconVisuals();
        }
    }
}
