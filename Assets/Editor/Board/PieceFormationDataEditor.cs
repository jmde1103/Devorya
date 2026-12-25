using UnityEditor;
using UnityEngine;
using UnityEditorInternal;

// <변경부분>
// 실제 BattleScene을 실행하지 않고
// PieceFormationData의 기물 배치 정보를 시각적으로 편집한다.
//
// 기존 ScriptableObject의 데이터 구조와
// Runtime 기물 생성 방식은 변경하지 않는다.

[CustomEditor(typeof(PieceFormationData))]
public class PieceFormationDataEditor : Editor
{
    // =====================================================
    // Preview Settings
    // =====================================================

    private Vector2Int previewBoardSize =
        new Vector2Int(5, 6);

    private Vector2Int? selectedTile;

    private BoardManager previewBoardManager;

    private bool showRawSpawnData;

    // <변경부분>
    // 개별 좌표 선택을 지원하는 직접 입력 목록

    private ReorderableList rawSpawnList;


    // =====================================================
    // New Piece Settings
    // =====================================================

    // 연속해서 같은 기물을 배치할 수 있도록
    // 마지막으로 선택한 설정을 유지한다.

    private PieceData newPieceData;

    private PieceTeam newPieceTeam =
        PieceTeam.Enemy;

    private bool newOverrideCanMove;

    private bool newCanMove = true;

    private bool newAbsorbedVisual;


    private void OnEnable()
    {
        Undo.undoRedoPerformed += Repaint;
    }


    private void OnDisable()
    {
        Undo.undoRedoPerformed -= Repaint;

        rawSpawnList = null;
    }


    // =====================================================
    // 직접 입력 목록
    // =====================================================

    private void DrawRawSpawnList(
        SerializedProperty spawnList)
    {
        if (rawSpawnList == null)
        {
            rawSpawnList = new ReorderableList(
                serializedObject,
                spawnList,
                true,
                true,
                true,
                true
            );

            rawSpawnList.drawHeaderCallback = rect =>
            {
                EditorGUI.LabelField(
                    rect,
                    "Spawn Data List"
                );
            };

            rawSpawnList.elementHeightCallback = index =>
            {
                SerializedProperty list =
                    rawSpawnList.serializedProperty;

                if (index < 0 ||
                    index >= list.arraySize)
                {
                    return EditorGUIUtility.singleLineHeight;
                }

                SerializedProperty entry =
                    list.GetArrayElementAtIndex(index);

                return DrawRawSpawnElement(
                    default,
                    entry,
                    index,
                    true
                );
            };

            rawSpawnList.drawElementCallback =
                (rect, index, active, focused) =>
                {
                    SerializedProperty list =
                        rawSpawnList.serializedProperty;

                    if (index < 0 ||
                        index >= list.arraySize)
                    {
                        return;
                    }

                    DrawRawSpawnElement(
                        rect,
                        list.GetArrayElementAtIndex(index),
                        index,
                        false
                    );
                };
        }

        rawSpawnList.DoLayoutList();
    }


    // =====================================================
    // 개별 Element 표시
    // =====================================================

    private float DrawRawSpawnElement(
        Rect rect,
        SerializedProperty entry,
        int index,
        bool measureOnly)
    {
        float line = EditorGUIUtility.singleLineHeight;
        float spacing = EditorGUIUtility.standardVerticalSpacing;

        float offset = 3f;

        Rect header = new Rect(
            rect.x + 12f,
            rect.y + offset,
            rect.width - 12f,
            line
        );

        if (!measureOnly)
        {
            int x =
                entry.FindPropertyRelative("x").intValue;

            int y =
                entry.FindPropertyRelative("y").intValue;

            bool expanded = EditorGUI.Foldout(
                header,
                entry.isExpanded,
                $"Element {index}    ({x}, {y})",
                true
            );

            if (expanded != entry.isExpanded)
            {
                entry.isExpanded = expanded;

                Repaint();

                return line + 6f;
            }
        }

        offset += line + spacing;

        if (!entry.isExpanded)
        {
            return offset + 3f;
        }


        // 기존 필드를 순서대로 표시한다.
        // 각 필드의 Header 및 Inspector 설정 유지

        string[] fields =
        {
            "pieceData",
            "team",
            "x",
            "y",
            "overrideCanMove",
            "canMove",
            "isAbsorbedPlayerVisual"
        };

        foreach (string fieldName in fields)
        {
            SerializedProperty field =
                entry.FindPropertyRelative(fieldName);

            if (field == null)
            {
                continue;
            }

            float height =
                EditorGUI.GetPropertyHeight(
                    field,
                    true
                );

            Rect fieldRect = new Rect(
                rect.x + 12f,
                rect.y + offset,
                rect.width - 16f,
                height
            );

            if (!measureOnly)
            {
                EditorGUI.PropertyField(
                    fieldRect,
                    field,
                    true
                );
            }

            offset += height + spacing;


            // Y 좌표 바로 아래에 Picker 버튼 추가

            if (fieldName == "y")
            {
                offset += 3f;

                Rect buttonRect = new Rect(
                    rect.x + 12f,
                    rect.y + offset,
                    rect.width - 16f,
                    25f
                );

                if (!measureOnly &&
                    GUI.Button(
                        buttonRect,
                        "Board Picker 열기"
                    ))
                {
                    OpenRawSpawnPicker(index);
                }

                offset += 30f;
            }
        }

        return offset + 6f;
    }


    // =====================================================
    // 직접 입력용 좌표 선택
    // =====================================================

    private void OpenRawSpawnPicker(int index)
    {
        serializedObject.ApplyModifiedProperties();

        PieceFormationData data =
            (PieceFormationData)target;

        if (data == null ||
            data.spawnDataList == null ||
            index < 0 ||
            index >= data.spawnDataList.Length ||
            data.spawnDataList[index] == null)
        {
            return;
        }

        BattlePieceSpawnData originalEntry =
            data.spawnDataList[index];

        Vector2Int currentPosition =
            new Vector2Int(
                originalEntry.x,
                originalEntry.y
            );


        Vector2Int size = previewBoardSize;

        float aspectRatio = 2f;

        if (previewBoardManager != null)
        {
            size = new Vector2Int(
                previewBoardManager.Width,
                previewBoardManager.Height
            );

            aspectRatio =
                Mathf.Abs(
                    previewBoardManager.TileWidthHalf
                ) /
                Mathf.Max(
                    0.001f,
                    Mathf.Abs(
                        previewBoardManager.TileHeightHalf
                    )
                );
        }

        if (size.x <= 0 || size.y <= 0)
        {
            return;
        }


        // 기존 배치 정보 표시

        SerializedProperty list =
            serializedObject.FindProperty(
                "spawnDataList"
            );

        string[,] labels =
            new string[size.x, size.y];

        for (int y = 0; y < size.y; y++)
        {
            for (int x = 0; x < size.x; x++)
            {
                labels[x, y] =
                    GetTileLabel(
                        list,
                        new Vector2Int(x, y)
                    );
            }
        }


        // 잘못된 기존 좌표도 Picker에서 수정 가능

        currentPosition.x =
            Mathf.Clamp(
                currentPosition.x,
                0,
                size.x - 1
            );

        currentPosition.y =
            Mathf.Clamp(
                currentPosition.y,
                0,
                size.y - 1
            );


        BoardPositionPickerWindow.Open(
            size,
            Vector2Int.one,
            currentPosition,

            result =>
            {
                if (data == null ||
                    data.spawnDataList == null)
                {
                    return;
                }


                // Picker를 열어둔 상태에서
                // 배열 순서가 변경되더라도 기존 대상 추적

                int currentIndex =
                    System.Array.IndexOf(
                        data.spawnDataList,
                        originalEntry
                    );

                if (currentIndex < 0)
                {
                    Debug.LogWarning(
                        "[BoardPicker] 편집 대상이 변경되었습니다. " +
                        "Picker를 다시 열어주세요."
                    );

                    return;
                }


                // 다른 기물의 좌표와 중복되는 경우 차단

                for (int i = 0;
                     i < data.spawnDataList.Length;
                     i++)
                {
                    if (i == currentIndex)
                    {
                        continue;
                    }

                    BattlePieceSpawnData other =
                        data.spawnDataList[i];

                    if (other == null)
                    {
                        continue;
                    }

                    if (other.x == result.x &&
                        other.y == result.y)
                    {
                        EditorUtility.DisplayDialog(
                            "기물 중복 배치",
                            $"({result.x}, {result.y}) 위치에는 " +
                            "이미 다른 기물이 있습니다.",
                            "확인"
                        );

                        return;
                    }
                }


                // 선택한 Element의 좌표만 변경

                SerializedObject so =
                    new SerializedObject(data);

                so.Update();

                SerializedProperty entry =
                    so.FindProperty("spawnDataList")
                        .GetArrayElementAtIndex(currentIndex);

                entry.FindPropertyRelative("x")
                    .intValue = result.x;

                entry.FindPropertyRelative("y")
                    .intValue = result.y;

                so.ApplyModifiedProperties();


                if (this != null && target == data)
                {
                    selectedTile = result;

                    Repaint();
                }
            },

            aspectRatio,

            position =>
                labels[position.x, position.y]
        );
    }


    // =====================================================
    // Inspector
    // =====================================================

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        SerializedProperty scriptProperty =
            serializedObject.FindProperty("m_Script");

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.PropertyField(
                scriptProperty
            );
        }

        // 기존 Manual Spawn Data를 제외한
        // 모든 Inspector 설정을 유지한다.

        DrawPropertiesExcluding(
            serializedObject,
            "m_Script",
            "spawnDataList"
        );

        SerializedProperty spawnMode =
            serializedObject.FindProperty(
                "spawnMode"
            );

        SerializedProperty spawnList =
            serializedObject.FindProperty(
                "spawnDataList"
            );

        if (spawnMode == null ||
            spawnList == null)
        {
            serializedObject.ApplyModifiedProperties();
            return;
        }

        // Manual 모드에서만 시각적 배치 기능을 표시한다.
        // Random 및 Empty 모드는 기존 구조를 유지한다.

        if (spawnMode.intValue ==
            (int)PieceFormationSpawnMode.Manual)
        {
            EditorGUILayout.Space(12f);

            DrawVisualFormationEditor(
                spawnList
            );
        }

        EditorGUILayout.Space(8f);

        showRawSpawnData =
            EditorGUILayout.Foldout(
                showRawSpawnData,
                "Manual Spawn Data - 직접 입력",
                true
            );

        if (showRawSpawnData)
        {
            DrawRawSpawnList(spawnList);
        }

        serializedObject.ApplyModifiedProperties();
    }


    // =====================================================
    // Visual Formation Editor
    // =====================================================

    private void DrawVisualFormationEditor(
        SerializedProperty spawnList)
    {
        EditorGUILayout.LabelField(
            "Visual Formation Editor",
            EditorStyles.boldLabel
        );

        EditorGUILayout.HelpBox(
            "Board Picker에서 타일을 선택하여 " +
            "기물을 배치하거나 기존 기물을 수정할 수 있습니다.",
            MessageType.Info
        );


        // =================================================
        // Preview Board
        // =================================================

        previewBoardManager =
            (BoardManager)EditorGUILayout.ObjectField(
                "Preview Board Manager",
                previewBoardManager,
                typeof(BoardManager),
                true
            );

        float aspectRatio = 2f;

        if (previewBoardManager != null)
        {
            previewBoardSize =
                new Vector2Int(
                    previewBoardManager.Width,
                    previewBoardManager.Height
                );

            aspectRatio =
                Mathf.Abs(
                    previewBoardManager.TileWidthHalf
                ) /
                Mathf.Max(
                    0.001f,
                    Mathf.Abs(
                        previewBoardManager.TileHeightHalf
                    )
                );

            EditorGUILayout.LabelField(
                "Board Size",
                $"{previewBoardSize.x} x " +
                $"{previewBoardSize.y}"
            );
        }
        else
        {
            previewBoardSize =
                EditorGUILayout.Vector2IntField(
                    "Preview Board Size",
                    previewBoardSize
                );

            previewBoardSize.x =
                Mathf.Clamp(
                    previewBoardSize.x,
                    1,
                    20
                );

            previewBoardSize.y =
                Mathf.Clamp(
                    previewBoardSize.y,
                    1,
                    20
                );
        }

        EditorGUILayout.Space(5f);

        // =================================================
        // <변경부분> 공용 Board Picker 호출
        // =================================================

        if (previewBoardSize.x <= 0 ||
            previewBoardSize.y <= 0)
        {
            EditorGUILayout.HelpBox(
                "보드 크기를 확인하세요.",
                MessageType.Warning
            );

            return;
        }


        // 보드 크기가 변경된 경우 기존 선택 위치 검사

        if (selectedTile.HasValue &&
            !IsInsidePreviewBoard(selectedTile.Value))
        {
            selectedTile = null;
        }


        if (GUILayout.Button(
                "Board Picker 열기",
                GUILayout.Height(28f)))
        {
            serializedObject.ApplyModifiedProperties();


            // 현재 배치된 기물 정보를 복사한다.
            // Picker가 열린 동안 SerializedProperty를
            // 직접 참조하지 않도록 처리한다.

            string[,] labels =
                new string[
                    previewBoardSize.x,
                    previewBoardSize.y
                ];

            for (int y = 0; y < previewBoardSize.y; y++)
            {
                for (int x = 0; x < previewBoardSize.x; x++)
                {
                    labels[x, y] =
                        GetTileLabel(
                            spawnList,
                            new Vector2Int(x, y)
                        );
                }
            }


            var asset = target;


            BoardPositionPickerWindow.Open(
                previewBoardSize,
                Vector2Int.one,
                selectedTile ?? Vector2Int.zero,

                tile =>
                {
                    // Picker 실행 중 편집 대상 변경 방지

                    if (this == null ||
                        asset == null ||
                        target != asset ||
                        !IsInsidePreviewBoard(tile))
                    {
                        return;
                    }

                    selectedTile = tile;

                    Repaint();
                },

                aspectRatio,

                position =>
                    labels[position.x, position.y]
            );
        }

        EditorGUILayout.LabelField(
            "P = Player / E = Enemy / N = Neutral",
            EditorStyles.miniLabel
        );

        EditorGUILayout.Space(6f);

        DrawFormationWarnings(
            spawnList
        );

        if (!selectedTile.HasValue)
        {
            EditorGUILayout.HelpBox(
                "편집할 타일을 선택하세요.",
                MessageType.None
            );

            return;
        }

        Vector2Int positionToEdit =
            selectedTile.Value;

        if (!IsInsidePreviewBoard(
                positionToEdit))
        {
            return;
        }

        EditorGUILayout.LabelField(
            "Selected Tile",
            $"({positionToEdit.x}, " +
            $"{positionToEdit.y})"
        );


        // =================================================
        // Existing / New Piece
        // =================================================

        int existingIndex =
            FindSpawnIndex(
                spawnList,
                positionToEdit,
                out int matchCount
            );

        if (matchCount > 1)
        {
            EditorGUILayout.HelpBox(
                "현재 타일에 중복 배치된 기물이 있습니다. " +
                "직접 입력 목록에서 중복을 정리하세요.",
                MessageType.Error
            );

            return;
        }

        if (existingIndex >= 0)
        {
            DrawExistingPieceEditor(
                spawnList,
                existingIndex
            );
        }
        else
        {
            DrawNewPieceEditor(
                spawnList,
                positionToEdit
            );
        }
    }


    // =====================================================
    // Existing Piece
    // =====================================================

    private void DrawExistingPieceEditor(
        SerializedProperty spawnList,
        int index)
    {
        SerializedProperty entry =
            spawnList.GetArrayElementAtIndex(index);

        EditorGUILayout.Space(4f);

        EditorGUILayout.LabelField(
            "Existing Piece",
            EditorStyles.boldLabel
        );

        EditorGUILayout.PropertyField(
            entry.FindPropertyRelative("pieceData")
        );

        EditorGUILayout.PropertyField(
            entry.FindPropertyRelative("team")
        );

        SerializedProperty overrideCanMove =
            entry.FindPropertyRelative(
                "overrideCanMove"
            );

        EditorGUILayout.PropertyField(
            overrideCanMove
        );

        using (new EditorGUI.DisabledScope(
            !overrideCanMove.boolValue))
        {
            EditorGUILayout.PropertyField(
                entry.FindPropertyRelative("canMove")
            );
        }

        EditorGUILayout.PropertyField(
            entry.FindPropertyRelative(
                "isAbsorbedPlayerVisual"
            )
        );

        EditorGUILayout.Space(4f);

        if (GUILayout.Button(
                "Remove Piece",
                GUILayout.Height(26f)))
        {
            spawnList.DeleteArrayElementAtIndex(
                index
            );

            serializedObject.ApplyModifiedProperties();

            Repaint();

            GUIUtility.ExitGUI();
        }
    }


    // =====================================================
    // New Piece
    // =====================================================

    private void DrawNewPieceEditor(
        SerializedProperty spawnList,
        Vector2Int position)
    {
        EditorGUILayout.Space(4f);

        EditorGUILayout.LabelField(
            "Add New Piece",
            EditorStyles.boldLabel
        );

        newPieceData =
            (PieceData)EditorGUILayout.ObjectField(
                "Piece Data",
                newPieceData,
                typeof(PieceData),
                false
            );

        newPieceTeam =
            (PieceTeam)EditorGUILayout.EnumPopup(
                "Team",
                newPieceTeam
            );

        newOverrideCanMove =
            EditorGUILayout.Toggle(
                "Override Can Move",
                newOverrideCanMove
            );

        using (new EditorGUI.DisabledScope(
            !newOverrideCanMove))
        {
            newCanMove =
                EditorGUILayout.Toggle(
                    "Can Move",
                    newCanMove
                );
        }

        newAbsorbedVisual =
            EditorGUILayout.Toggle(
                "Absorbed Player Visual",
                newAbsorbedVisual
            );

        using (new EditorGUI.DisabledScope(
            newPieceData == null))
        {
            if (GUILayout.Button(
                    "Add Piece",
                    GUILayout.Height(28f)))
            {
                AddPiece(
                    spawnList,
                    position
                );

                serializedObject.ApplyModifiedProperties();

                Repaint();

                GUIUtility.ExitGUI();
            }
        }
    }


    // =====================================================
    // Add Piece
    // =====================================================

    private void AddPiece(
        SerializedProperty spawnList,
        Vector2Int position)
    {
        if (newPieceData == null ||
            !IsInsidePreviewBoard(position))
        {
            return;
        }

        FindSpawnIndex(
            spawnList,
            position,
            out int matchCount
        );

        if (matchCount > 0)
        {
            return;
        }

        int newIndex =
            spawnList.arraySize;

        spawnList.arraySize++;

        SerializedProperty entry =
            spawnList.GetArrayElementAtIndex(
                newIndex
            );

        // 배열 확장 시 이전 Element의 값이
        // 복제될 수 있으므로 모든 필드를 설정한다.

        entry.FindPropertyRelative("pieceData")
            .objectReferenceValue =
                newPieceData;

        entry.FindPropertyRelative("team")
            .intValue =
                (int)newPieceTeam;

        entry.FindPropertyRelative("x")
            .intValue =
                position.x;

        entry.FindPropertyRelative("y")
            .intValue =
                position.y;

        entry.FindPropertyRelative("overrideCanMove")
            .boolValue =
                newOverrideCanMove;

        entry.FindPropertyRelative("canMove")
            .boolValue =
                newCanMove;

        entry.FindPropertyRelative(
            "isAbsorbedPlayerVisual")
            .boolValue =
                newAbsorbedVisual;
    }


    // =====================================================
    // Find Spawn Data
    // =====================================================

    private int FindSpawnIndex(
        SerializedProperty spawnList,
        Vector2Int position,
        out int matchCount)
    {
        int foundIndex = -1;

        matchCount = 0;

        for (int i = 0;
             i < spawnList.arraySize;
             i++)
        {
            SerializedProperty entry =
                spawnList.GetArrayElementAtIndex(i);

            int x =
                entry.FindPropertyRelative("x")
                    .intValue;

            int y =
                entry.FindPropertyRelative("y")
                    .intValue;

            if (x != position.x ||
                y != position.y)
            {
                continue;
            }

            if (foundIndex < 0)
            {
                foundIndex = i;
            }

            matchCount++;
        }

        return foundIndex;
    }


    // =====================================================
    // Tile Label
    // =====================================================

    private string GetTileLabel(
        SerializedProperty spawnList,
        Vector2Int position)
    {
        int index =
            FindSpawnIndex(
                spawnList,
                position,
                out int matchCount
            );

        if (matchCount > 1)
        {
            return "!";
        }

        if (index < 0)
        {
            return null;
        }

        SerializedProperty entry =
            spawnList.GetArrayElementAtIndex(index);

        PieceData pieceData =
            entry.FindPropertyRelative("pieceData")
                .objectReferenceValue as PieceData;

        if (pieceData == null)
        {
            return "?";
        }

        PieceTeam team =
            (PieceTeam)entry
                .FindPropertyRelative("team")
                .intValue;

        string teamLabel =
            team == PieceTeam.Player
                ? "P"
                : team == PieceTeam.Enemy
                    ? "E"
                    : "N";

        return teamLabel + ":" +
            GetPieceTypeLabel(pieceData.pieceType);
    }


    private string GetPieceTypeLabel(
        PieceType pieceType)
    {
        switch (pieceType)
        {
            case PieceType.Pawn:
                return "P";

            case PieceType.Rook:
                return "R";

            case PieceType.Knight:
                return "N";

            case PieceType.Bishop:
                return "B";

            case PieceType.King:
                return "K";

            case PieceType.Queen:
                return "Q";

            case PieceType.Special:
                return "S";

            default:
                return "?";
        }
    }


    // =====================================================
    // Validation
    // =====================================================

    private bool IsInsidePreviewBoard(
        Vector2Int position)
    {
        return
            position.x >= 0 &&
            position.x < previewBoardSize.x &&
            position.y >= 0 &&
            position.y < previewBoardSize.y;
    }


    private void DrawFormationWarnings(
        SerializedProperty spawnList)
    {
        int outsideCount = 0;

        for (int i = 0;
             i < spawnList.arraySize;
             i++)
        {
            SerializedProperty entry =
                spawnList.GetArrayElementAtIndex(i);

            Vector2Int position =
                new Vector2Int(
                    entry.FindPropertyRelative("x")
                        .intValue,

                    entry.FindPropertyRelative("y")
                        .intValue
                );

            if (!IsInsidePreviewBoard(position))
            {
                outsideCount++;
            }
        }

        if (outsideCount > 0)
        {
            EditorGUILayout.HelpBox(
                $"현재 미리보기 보드 밖에 " +
                $"{outsideCount}개의 배치 데이터가 있습니다. " +
                "기존 데이터를 자동 삭제하지 않습니다.",
                MessageType.Warning
            );
        }
    }
}
