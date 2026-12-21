using UnityEngine;

// <변경부분>
// 보스 한 개체의 논리적인 타일 점유 정보를 관리한다.
//
// 실제 보스 Transform의 이동이나
// 일반 기물의 Piece 배열은 변경하지 않는다.
//
// 3x3, 2x2 등 다양한 점유 크기를 지원한다.

public sealed class BossBoardOccupancy
{
    // =====================================================
    // Runtime
    // =====================================================

    private RectInt occupiedArea;

    private GameObject owner;

    private bool registered;


    // =====================================================
    // Properties
    // =====================================================

    public bool HasOccupancy =>
        registered &&
        owner != null;

    public RectInt OccupiedArea =>
        HasOccupancy
            ? occupiedArea
            : default;

    public GameObject Owner =>
        HasOccupancy
            ? owner
            : null;

    public int OccupiedTileCount =>
        HasOccupancy
            ? occupiedArea.width *
              occupiedArea.height
            : 0;


    // =====================================================
    // Validation
    // =====================================================

    // <변경부분>
    // 점유 영역 전체가 실제 배틀 보드 내부에 존재하는지
    // 검사한다.

    public static bool IsValidArea(
        BoardManager boardManager,
        RectInt area)
    {
        if (boardManager == null ||
            area.width <= 0 ||
            area.height <= 0)
        {
            return false;
        }

        if (area.width > boardManager.Width ||
            area.height > boardManager.Height ||
            area.xMin < 0 ||
            area.yMin < 0 ||
            area.xMin > boardManager.Width - area.width ||
            area.yMin > boardManager.Height - area.height)
        {
            return false;
        }

        for (int y = area.yMin;
             y < area.yMax;
             y++)
        {
            for (int x = area.xMin;
                 x < area.xMax;
                 x++)
            {
                Tile tile =
                    boardManager.GetTile(x, y);

                if (tile == null ||
                    !tile.gameObject.activeInHierarchy)
                {
                    return false;
                }
            }
        }

        return true;
    }


    // =====================================================
    // Register
    // =====================================================

    // <변경부분>
    // 모든 검사를 통과한 경우에만 점유 영역을 변경한다.
    //
    // 잘못된 등록 요청으로 기존 점유 정보가
    // 사라지지 않도록 한다.

    public bool TryRegister(
        BoardManager boardManager,
        GameObject bossInstance,
        RectInt area)
    {
        if (bossInstance == null ||
            !bossInstance.activeInHierarchy)
        {
            return false;
        }

        if (HasOccupancy &&
            owner != bossInstance)
        {
            return false;
        }

        if (!IsValidArea(
                boardManager,
                area))
        {
            return false;
        }

        owner = bossInstance;

        occupiedArea = area;

        registered = true;

        return true;
    }


    // =====================================================
    // Query
    // =====================================================

    // <변경부분>
    // 지정된 좌표를 현재 보스가 점유하고 있는지 확인한다.

    public bool Contains(
        Vector2Int gridPosition)
    {
        return
            HasOccupancy &&
            occupiedArea.Contains(gridPosition);
    }


    // <변경부분>
    // 점유 영역 내 어느 타일을 조회하더라도
    // 동일한 보스 인스턴스를 반환한다.

    public bool TryGetBossAt(
        Vector2Int gridPosition,
        out GameObject bossInstance)
    {
        bossInstance = null;

        if (!Contains(gridPosition))
        {
            return false;
        }

        bossInstance = owner;

        return true;
    }


    // =====================================================
    // Clear
    // =====================================================

    // <변경부분>
    // 보스 퇴각, 제거 및 스테이지 종료 시 사용한다.

    public void Clear()
    {
        registered = false;

        occupiedArea = default;

        owner = null;
    }
}
