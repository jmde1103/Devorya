using System;
using UnityEditor;
using UnityEngine;

// <변경부분>
// Edit Mode에서 실제 보드 오브젝트를 생성하지 않고
// 아이소메트릭 격자를 표시하는 공용 GUI.
//
// 일반 기물 좌표 선택과
// 보스의 다중 타일 점유 영역 선택을 모두 지원한다.

public static class BoardGridGUI
{
    private static readonly Color backgroundColor =
        new Color(0.12f, 0.12f, 0.14f);

    private static readonly Color tileColorA =
        new Color(0.36f, 0.38f, 0.41f);

    private static readonly Color tileColorB =
        new Color(0.25f, 0.27f, 0.30f);

    private static readonly Color selectedColor =
        new Color(0.40f, 0.32f, 0.78f);

    private static readonly Color hoverColor =
        new Color(0.80f, 0.58f, 0.20f);

    private static readonly Color anchorColor =
        new Color(0.15f, 0.65f, 0.90f);

    private static GUIStyle tileLabelStyle;


    // =====================================================
    // Draw Board
    // =====================================================

    public static bool Draw(
        Vector2Int boardSize,
        Vector2Int occupancySize,
        Vector2Int? selectedTile,
        out Vector2Int clickedTile,
        Func<Vector2Int, string> getTileLabel = null,
        float tileAspectRatio = 2f,
        bool showHover = true,
        RectInt? customSelectedArea = null,
        Vector2Int? areaStartTile = null)
    {
        clickedTile = default;

        if (boardSize.x <= 0 ||
            boardSize.y <= 0)
        {
            return false;
        }

        if (tileLabelStyle == null)
        {
            tileLabelStyle =
                new GUIStyle(EditorStyles.miniLabel);

            tileLabelStyle.alignment =
                TextAnchor.MiddleCenter;

            tileLabelStyle.normal.textColor =
                Color.white;

            tileLabelStyle.fontSize = 10;
        }

        Rect boardRect =
            GUILayoutUtility.GetRect(
                80f,
                10000f,
                240f,
                240f,
                GUILayout.ExpandWidth(true)
            );

        Event currentEvent = Event.current;

        float aspect =
            Mathf.Max(0.1f, tileAspectRatio);

        float extent =
            boardSize.x + boardSize.y;

        float halfWidth = Mathf.Max(
            1f,
            Mathf.Min(
                (boardRect.width - 16f) / extent,
                (boardRect.height - 16f) *
                    aspect / extent
            )
        );

        float halfHeight =
            halfWidth / aspect;

        Vector2 gridCenter = new Vector2(
            (boardSize.x - 1) * 0.5f,
            (boardSize.y - 1) * 0.5f
        );

        Vector2 projectedCenter =
            BossBoardPositionUtility.GridToIsometric(
                gridCenter,
                halfWidth,
                halfHeight
            );

        Vector2 origin =
            boardRect.center -
            new Vector2(
                projectedCenter.x,
                -projectedCenter.y
            );


        // =================================================
        // Mouse Hover
        // =================================================

        Vector2Int? hoveredTile = null;

        if (boardRect.Contains(
                currentEvent.mousePosition))
        {
            for (int y = 0; y < boardSize.y; y++)
            {
                for (int x = 0; x < boardSize.x; x++)
                {
                    Vector2 center =
                        GetGUICenter(
                            x,
                            y,
                            origin,
                            halfWidth,
                            halfHeight
                        );

                    Vector2 delta =
                        currentEvent.mousePosition -
                        center;

                    // 마름모 내부의 Mouse 위치를 검사한다.
                    // 사각형 Button의 겹치는 영역을 사용하지 않는다.

                    float diamondDistance =
                        Mathf.Abs(delta.x) / halfWidth +
                        Mathf.Abs(delta.y) / halfHeight;

                    if (diamondDistance <= 1f)
                    {
                        hoveredTile =
                            new Vector2Int(x, y);

                        break;
                    }
                }

                if (hoveredTile.HasValue)
                {
                    break;
                }
            }
        }


        // =================================================
        // Occupancy Preview
        // =================================================

        RectInt selectedArea = default;

        bool hasSelectedArea =
            selectedTile.HasValue &&
            BossBoardPositionUtility.TryResolveArea(
                selectedTile.Value,
                occupancySize,
                boardSize,
                true,
                out selectedArea
            );

        // <변경부분>
        // 외부에서 전달받은 사용자 지정 영역 표시

        if (customSelectedArea.HasValue)
        {
            selectedArea = customSelectedArea.Value;

            hasSelectedArea = true;
        }


        RectInt hoverArea = default;

        bool hasHoverArea =
            showHover &&
            hoveredTile.HasValue &&
            BossBoardPositionUtility.TryResolveArea(
                hoveredTile.Value,
                occupancySize,
                boardSize,
                true,
                out hoverArea
            );


        // <변경부분>
        // 영역 선택 중 시작점부터 현재 마우스 위치까지
        // 선택 예정 영역을 실시간으로 표시한다.

        if (showHover &&
            areaStartTile.HasValue &&
            hoveredTile.HasValue)
        {
            Vector2Int start = areaStartTile.Value;

            Vector2Int end = hoveredTile.Value;

            hoverArea = new RectInt(
                Mathf.Min(start.x, end.x),
                Mathf.Min(start.y, end.y),
                Mathf.Abs(start.x - end.x) + 1,
                Mathf.Abs(start.y - end.y) + 1
            );

            hasHoverArea = true;
        }


        // =================================================
        // Draw Tile Shapes
        // =================================================

        if (currentEvent.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(
                boardRect,
                backgroundColor
            );

            Handles.BeginGUI();

            Color previousColor = Handles.color;

            Matrix4x4 previousMatrix =
                Handles.matrix;

            Handles.matrix = Matrix4x4.identity;

            for (int y = 0; y < boardSize.y; y++)
            {
                for (int x = 0; x < boardSize.x; x++)
                {
                    Vector2Int position =
                        new Vector2Int(x, y);

                    Vector2 center =
                        GetGUICenter(
                            x,
                            y,
                            origin,
                            halfWidth,
                            halfHeight
                        );

                    Color color =
                        (x + y) % 2 == 0
                            ? tileColorA
                            : tileColorB;

                    if (hasSelectedArea &&
                        selectedArea.Contains(position))
                    {
                        color = selectedColor;
                    }

                    if (hasHoverArea &&
                        hoverArea.Contains(position))
                    {
                        color = hoverColor;
                    }

                    if (selectedTile.HasValue &&
                        selectedTile.Value == position)
                    {
                        color = anchorColor;
                    }

                    DrawDiamond(
                        center,
                        halfWidth * 0.95f,
                        halfHeight * 0.95f,
                        color
                    );
                }
            }

            Handles.color = previousColor;

            Handles.matrix = previousMatrix;

            Handles.EndGUI();


            // =============================================
            // Tile Labels
            // =============================================

            for (int y = 0; y < boardSize.y; y++)
            {
                for (int x = 0; x < boardSize.x; x++)
                {
                    Vector2Int position =
                        new Vector2Int(x, y);

                    Vector2 center =
                        GetGUICenter(
                            x,
                            y,
                            origin,
                            halfWidth,
                            halfHeight
                        );

                    string label =
                        getTileLabel != null
                            ? getTileLabel(position)
                            : null;

                    if (string.IsNullOrEmpty(label))
                    {
                        label = $"{x},{y}";
                    }

                    Rect labelRect = new Rect(
                        center.x - halfWidth,
                        center.y - 9f,
                        halfWidth * 2f,
                        18f
                    );

                    GUI.Label(
                        labelRect,
                        label,
                        tileLabelStyle
                    );
                }
            }
        }


        // =================================================
        // Tile Click
        // =================================================

        if (currentEvent.type == EventType.MouseDown &&
            currentEvent.button == 0 &&
            hoveredTile.HasValue)
        {
            RectInt clickedArea;

            if (BossBoardPositionUtility.TryResolveArea(
                    hoveredTile.Value,
                    occupancySize,
                    boardSize,
                    true,
                    out clickedArea))
            {
                clickedTile =
                    hoveredTile.Value;

                currentEvent.Use();

                return true;
            }
        }

        return false;
    }


    // =====================================================
    // Grid Position
    // =====================================================

    private static Vector2 GetGUICenter(
        int x,
        int y,
        Vector2 origin,
        float halfWidth,
        float halfHeight)
    {
        Vector2 projected =
            BossBoardPositionUtility.GridToIsometric(
                new Vector2(x, y),
                halfWidth,
                halfHeight
            );

        // Unity Editor GUI의 Y축은
        // 화면 아래쪽으로 증가하므로 반전한다.

        return origin +
            new Vector2(
                projected.x,
                -projected.y
            );
    }


    // =====================================================
    // Draw Diamond
    // =====================================================

    private static void DrawDiamond(
        Vector2 center,
        float halfWidth,
        float halfHeight,
        Color color)
    {
        Handles.color = color;

        Handles.DrawAAConvexPolygon(
            new Vector3(
                center.x,
                center.y - halfHeight,
                0f
            ),
            new Vector3(
                center.x + halfWidth,
                center.y,
                0f
            ),
            new Vector3(
                center.x,
                center.y + halfHeight,
                0f
            ),
            new Vector3(
                center.x - halfWidth,
                center.y,
                0f
            )
        );
    }
}
