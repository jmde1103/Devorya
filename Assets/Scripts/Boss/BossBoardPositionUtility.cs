using UnityEngine;

// <변경부분>
// 보스의 격자 좌표와 점유 영역을 계산하는 공용 Utility.
//
// 실제 보스 생성, 이동, Slam, 타일 충격파,
// Editor의 보드 영역 미리보기에서 동일한 계산 규칙을 사용한다.
//
// 실제 타일 점유 상태나 Piece 배열은 변경하지 않는다.

public static class BossBoardPositionUtility
{
    // =====================================================
    // Occupancy Area
    // =====================================================

    // <변경부분>
    // 사용자가 지정한 정수 격자 좌표와
    // 보스의 점유 크기를 기준으로 실제 영역을 계산한다.
    //
    // 홀수 크기:
    // 선택한 타일을 중심으로 배치.
    //
    // 짝수 크기:
    // 선택한 타일보다 X+, Y+ 방향으로
    // 한 칸 더 포함하도록 배치.
    //
    // Auto Fit이 활성화된 경우
    // 전체 영역이 보드 내부에 들어오도록 보정한다.

    public static bool TryResolveArea(
        Vector2Int requestedTile,
        Vector2Int occupancySize,
        Vector2Int boardSize,
        bool autoFit,
        out RectInt occupiedArea)
    {
        occupiedArea = default;

        if (boardSize.x <= 0 ||
            boardSize.y <= 0 ||
            occupancySize.x <= 0 ||
            occupancySize.y <= 0)
        {
            return false;
        }

        if (occupancySize.x > boardSize.x ||
            occupancySize.y > boardSize.y)
        {
            return false;
        }

        // 현재 함수는 보드 내부 배치 전용이다.
        // 보드 밖 퇴각은 이후 별도의 위치 모드로 처리한다.

        if (requestedTile.x < 0 ||
            requestedTile.x >= boardSize.x ||
            requestedTile.y < 0 ||
            requestedTile.y >= boardSize.y)
        {
            return false;
        }

        int startX =
            requestedTile.x -
            (occupancySize.x - 1) / 2;

        int startY =
            requestedTile.y -
            (occupancySize.y - 1) / 2;

        if (autoFit)
        {
            startX = Mathf.Clamp(
                startX,
                0,
                boardSize.x - occupancySize.x
            );

            startY = Mathf.Clamp(
                startY,
                0,
                boardSize.y - occupancySize.y
            );
        }

        if (startX < 0 ||
            startY < 0 ||
            startX + occupancySize.x > boardSize.x ||
            startY + occupancySize.y > boardSize.y)
        {
            return false;
        }

        occupiedArea = new RectInt(
            startX,
            startY,
            occupancySize.x,
            occupancySize.y
        );

        return true;
    }


    // =====================================================
    // Grid Center
    // =====================================================

    // <변경부분>
    // 실제 보스 점유 영역의 중앙 격자 좌표.
    //
    // 3x3은 정수 중심,
    // 2x2는 소수점 중심을 자동 계산한다.
    //
    // RectInt.center는 타일 면적 기준이므로
    // 여기서는 타일 중심 좌표의 평균을 별도로 계산한다.

    public static Vector2 GetGridCenter(
        RectInt occupiedArea)
    {
        return new Vector2(
            occupiedArea.xMin +
            (occupiedArea.width - 1) * 0.5f,

            occupiedArea.yMin +
            (occupiedArea.height - 1) * 0.5f
        );
    }


    // =====================================================
    // World Center
    // =====================================================

    // <변경부분>
    // 실제 생성된 타일들의 World Position을 사용해
    // 보스 점유 영역의 월드 중심을 계산한다.
    //
    // WorldRoot 확대 및 이동 상태를 반영한다.
    //
    // 보드 등장 연출이나 충격파가 진행 중인 상태가 아닌
    // 안정된 보드 위치를 기준으로 호출해야 한다.

    public static bool TryGetWorldCenter(
        BoardManager boardManager,
        RectInt occupiedArea,
        out Vector3 worldCenter)
    {
        worldCenter = Vector3.zero;

        if (boardManager == null ||
            occupiedArea.width <= 0 ||
            occupiedArea.height <= 0)
        {
            return false;
        }

        if (occupiedArea.xMin < 0 ||
            occupiedArea.yMin < 0 ||
            occupiedArea.xMax > boardManager.Width ||
            occupiedArea.yMax > boardManager.Height)
        {
            return false;
        }

        Vector3 positionSum = Vector3.zero;

        int tileCount = 0;

        for (int y = occupiedArea.yMin;
             y < occupiedArea.yMax;
             y++)
        {
            for (int x = occupiedArea.xMin;
                 x < occupiedArea.xMax;
                 x++)
            {
                Tile tile =
                    boardManager.GetTile(x, y);

                if (tile == null)
                {
                    return false;
                }

                positionSum +=
                    tile.transform.position;

                tileCount++;
            }
        }

        if (tileCount == 0)
        {
            return false;
        }

        worldCenter =
    positionSum / tileCount;

        return true;
    }


    // =====================================================
    // World Position To Occupancy Area
    // =====================================================

    // <변경부분>
    // 실제 생성된 배틀 타일을 기준으로
    // 월드 좌표를 보드 격자 좌표로 역변환한다.
    //
    // 보드 외부의 좌표도 계산할 수 있으며
    // 실제 보스의 위치나 점유 상태는 변경하지 않는다.

    public static bool TryWorldToGrid(
        BoardManager boardManager,
        Vector3 worldPosition,
        out Vector2 gridPosition)
    {
        gridPosition = Vector2.zero;

        if (boardManager == null ||
            boardManager.Width < 2 ||
            boardManager.Height < 2)
        {
            return false;
        }

        Tile originTile =
            boardManager.GetTile(0, 0);

        Tile xTile =
            boardManager.GetTile(1, 0);

        Tile yTile =
            boardManager.GetTile(0, 1);

        if (originTile == null ||
            xTile == null ||
            yTile == null)
        {
            return false;
        }

        Vector2 origin =
            originTile.transform.position;

        Vector2 axisX =
            (Vector2)xTile.transform.position -
            origin;

        Vector2 axisY =
            (Vector2)yTile.transform.position -
            origin;

        float determinant =
            axisX.x * axisY.y -
            axisX.y * axisY.x;

        float axisScale =
            axisX.magnitude *
            axisY.magnitude;

        if (axisScale <= 0f ||
            Mathf.Abs(determinant) <=
            axisScale * 0.00001f)
        {
            return false;
        }

        Vector2 delta =
            (Vector2)worldPosition -
            origin;

        float gridX =
            (
                delta.x * axisY.y -
                delta.y * axisY.x
            ) / determinant;

        float gridY =
            (
                axisX.x * delta.y -
                axisX.y * delta.x
            ) / determinant;

        if (float.IsNaN(gridX) ||
            float.IsNaN(gridY) ||
            float.IsInfinity(gridX) ||
            float.IsInfinity(gridY))
        {
            return false;
        }

        gridPosition =
            new Vector2(
                gridX,
                gridY
            );

        return true;
    }


    // <변경부분>
    // 현재 보스의 월드 중심 및 점유 크기를 기준으로
    // Wave 전용 점유 영역을 계산한다.
    //
    // 보드 외부에서도 사용할 수 있도록
    // Auto Fit이나 Clamp를 적용하지 않는다.
    //
    // 홀수 및 짝수 점유 크기를 모두 지원한다.

    public static bool TryResolveWorldArea(
        BoardManager boardManager,
        Vector3 worldPosition,
        Vector2Int occupancySize,
        out RectInt occupiedArea)
    {
        occupiedArea = default;

        if (occupancySize.x <= 0 ||
            occupancySize.y <= 0)
        {
            return false;
        }

        if (!TryWorldToGrid(
                boardManager,
                worldPosition,
                out Vector2 gridPosition))
        {
            return false;
        }

        float halfWidth =
            (occupancySize.x - 1) * 0.5f;

        float halfHeight =
            (occupancySize.y - 1) * 0.5f;

        int startX =
            Mathf.FloorToInt(
                gridPosition.x -
                halfWidth +
                0.5f
            );

        int startY =
            Mathf.FloorToInt(
                gridPosition.y -
                halfHeight +
                0.5f
            );

        occupiedArea =
            new RectInt(
                startX,
                startY,
                occupancySize.x,
                occupancySize.y
            );

        return true;
    }


    // =====================================================
    // Impact Wave Distance
    // =====================================================

    // <변경부분>
    // 지정 타일에서 보스 점유 영역까지의 최단 격자 거리.
    //
    // 보스 영역 내부: 0
    // 바로 인접한 타일: 1
    // 대각선 인접 타일: 약 1.414
    //
    // 이후 보스 크기 기반 충격파 계산에 사용한다.

    public static float GetDistanceToArea(
        Vector2Int tilePosition,
        RectInt occupiedArea)
    {
        if (occupiedArea.width <= 0 ||
            occupiedArea.height <= 0)
        {
            return float.PositiveInfinity;
        }

        int nearestX = Mathf.Clamp(
            tilePosition.x,
            occupiedArea.xMin,
            occupiedArea.xMax - 1
        );

        int nearestY = Mathf.Clamp(
            tilePosition.y,
            occupiedArea.yMin,
            occupiedArea.yMax - 1
        );

        return Vector2.Distance(
            new Vector2(
                tilePosition.x,
                tilePosition.y
            ),
            new Vector2(
                nearestX,
                nearestY
            )
        );
    }


    // =====================================================
    // Isometric Projection
    // =====================================================

    // <변경부분>
    // 현재 BoardManager와 동일한
    // 아이소메트릭 격자 변환 공식.
    //
    // Editor에서는 실제 Tile을 생성하지 않고
    // 이 공식으로 보드 형태를 그린다.

    public static Vector2 GridToIsometric(
        Vector2 gridPosition,
        float tileWidthHalf,
        float tileHeightHalf)
    {
        return new Vector2(
            (gridPosition.x - gridPosition.y) *
                tileWidthHalf,

            (gridPosition.x + gridPosition.y) *
                tileHeightHalf
        );
    }
}

