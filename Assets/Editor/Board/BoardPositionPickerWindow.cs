using System;
using UnityEditor;
using UnityEngine;

// <변경부분>
// 일반 기물 및 보스의 좌표 선택에 사용하는
// 공용 Board Picker EditorWindow.
//
// 실제 Runtime Tile 또는 BattleScene이 없어도 작동한다.

public class BoardPositionPickerWindow : EditorWindow
{
    private Vector2Int boardSize =
        new Vector2Int(5, 6);

    private Vector2Int occupancySize =
        Vector2Int.one;

    private Vector2Int selectedTile =
        Vector2Int.zero;

    private float tileAspectRatio = 2f;

    private bool isTestMode;

    private Action<Vector2Int> onApply;


    // =====================================================
    // Test Window
    // =====================================================

    [MenuItem("Tools/Devorya/Board Position Picker")]
    private static void OpenTestWindow()
    {
        BoardPositionPickerWindow window =
            CreateInstance<BoardPositionPickerWindow>();

        window.titleContent =
     new GUIContent("Board Picker");

        // <변경부분>
        // 보드 및 하단 점유 영역 정보를
        // 충분히 표시할 수 있도록 최소 높이를 확보한다.

        window.minSize =
            new Vector2(440f, 560f);

        window.isTestMode = true;

        window.ShowUtility();
    }


    // =====================================================
    // External Editor API
    // =====================================================

    // <변경부분>
    // 이후 EventSequenceDataEditor 등의 외부 Editor에서
    // 현재 좌표와 보스 크기를 전달하여 Picker를 호출한다.
    //
    // Apply를 누른 경우에만 선택한 정수 좌표를 반환한다.

    public static void Open(
        Vector2Int boardSize,
        Vector2Int occupancySize,
        Vector2Int currentPosition,
        Action<Vector2Int> onApply,
        float tileAspectRatio = 2f)
    {
        BoardPositionPickerWindow window =
            CreateInstance<BoardPositionPickerWindow>();

        window.titleContent =
     new GUIContent("Select Board Position");

        // <변경부분>
        // Apply / Cancel 버튼까지 표시할 수 있도록
        // Picker Window의 최소 높이를 확보한다.

        window.minSize =
            new Vector2(440f, 560f);

        window.boardSize = boardSize;

        window.occupancySize = occupancySize;

        window.selectedTile = currentPosition;

        window.onApply = onApply;

        window.tileAspectRatio =
            tileAspectRatio;

        window.isTestMode = false;

        window.ShowUtility();
    }


    private void OnEnable()
    {
        wantsMouseMove = true;
    }


    // =====================================================
    // Inspector GUI
    // =====================================================

    private void OnGUI()
    {
        EditorGUILayout.Space(8f);

        EditorGUILayout.LabelField(
            "Board Position Selector",
            EditorStyles.boldLabel
        );

        if (isTestMode)
        {
            boardSize =
                EditorGUILayout.Vector2IntField(
                    "Board Size",
                    boardSize
                );

            boardSize.x =
                Mathf.Clamp(boardSize.x, 1, 20);

            boardSize.y =
                Mathf.Clamp(boardSize.y, 1, 20);

            occupancySize =
                EditorGUILayout.Vector2IntField(
                    "Occupancy Size",
                    occupancySize
                );

            occupancySize.x =
                Mathf.Clamp(occupancySize.x, 1, 20);

            occupancySize.y =
                Mathf.Clamp(occupancySize.y, 1, 20);
        }
        else
        {
            EditorGUILayout.LabelField(
                "Board Size",
                $"{boardSize.x} x {boardSize.y}"
            );

            EditorGUILayout.LabelField(
                "Occupancy Size",
                $"{occupancySize.x} x {occupancySize.y}"
            );
        }

        EditorGUILayout.Space(5f);

        EditorGUILayout.LabelField(
            "Enemy Side / Y Max"
        );

        Vector2Int clickedTile;

        if (BoardGridGUI.Draw(
                boardSize,
                occupancySize,
                selectedTile,
                out clickedTile,
                null,
                tileAspectRatio,
                true))
        {
            selectedTile = clickedTile;

            Repaint();
        }

        EditorGUILayout.LabelField(
            "Player Side / Y 0"
        );

        EditorGUILayout.Space(6f);

        EditorGUILayout.LabelField(
            "Selected Tile",
            $"({selectedTile.x}, {selectedTile.y})"
        );

        RectInt occupiedArea;

        bool valid =
            BossBoardPositionUtility.TryResolveArea(
                selectedTile,
                occupancySize,
                boardSize,
                true,
                out occupiedArea
            );

        if (valid)
        {
            Vector2 center =
                BossBoardPositionUtility.GetGridCenter(
                    occupiedArea
                );

            EditorGUILayout.LabelField(
                "Actual Center",
                $"({center.x:0.##}, {center.y:0.##})"
            );

            EditorGUILayout.LabelField(
                "Occupied X",
                $"{occupiedArea.xMin} ~ " +
                $"{occupiedArea.xMax - 1}"
            );

            EditorGUILayout.LabelField(
                "Occupied Y",
                $"{occupiedArea.yMin} ~ " +
                $"{occupiedArea.yMax - 1}"
            );

            EditorGUILayout.LabelField(
                "Occupied Tiles",
                (occupiedArea.width *
                 occupiedArea.height).ToString()
            );
        }
        else
        {
            EditorGUILayout.HelpBox(
                "현재 보드 크기에서 선택한 영역을 " +
                "배치할 수 없습니다.",
                MessageType.Warning
            );
        }

        EditorGUILayout.Space(6f);

        if (isTestMode)
        {
            EditorGUILayout.HelpBox(
                "좌표 계산 테스트 모드입니다. " +
                "실제 Asset은 변경하지 않습니다.",
                MessageType.Info
            );

            if (GUILayout.Button("Close"))
            {
                Close();
            }
        }
        else
        {
            if (onApply == null)
            {
                EditorGUILayout.HelpBox(
                    "좌표를 전달할 대상 Editor가 없습니다. " +
                    "창을 닫고 다시 실행하세요.",
                    MessageType.Warning
                );
            }

            EditorGUILayout.BeginHorizontal();

            using (new EditorGUI.DisabledScope(
                !valid || onApply == null))
            {
                if (GUILayout.Button(
                        "Apply",
                        GUILayout.Height(28f)))
                {
                    onApply.Invoke(selectedTile);

                    Close();
                }
            }

            if (GUILayout.Button(
                    "Cancel",
                    GUILayout.Height(28f)))
            {
                Close();
            }

            EditorGUILayout.EndHorizontal();
        }

        if (Event.current.type == EventType.MouseMove)
        {
            Repaint();
        }
    }
}
