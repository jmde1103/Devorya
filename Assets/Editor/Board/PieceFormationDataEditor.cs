using UnityEditor;
using UnityEngine;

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
            EditorGUILayout.PropertyField(
                spawnList,
                true
            );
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
            "타일을 클릭하여 기물을 배치하거나 " +
            "기존 기물의 설정을 수정할 수 있습니다.",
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

        EditorGUILayout.LabelField(
            "Enemy Side / Y Max"
        );


        // =================================================
        // Board GUI
        // =================================================

        if (BoardGridGUI.Draw(
                previewBoardSize,
                Vector2Int.one,
                selectedTile,
                out Vector2Int clickedTile,
                position => GetTileLabel(
                    spawnList,
                    position
                ),
                aspectRatio,
                false))
        {
            selectedTile = clickedTile;

            serializedObject.ApplyModifiedProperties();

            Repaint();

            // 선택된 타일에 따라 하단 Inspector 구성이
            // 변경되므로 다음 GUI 이벤트에서 다시 그린다.
            GUIUtility.ExitGUI();
        }

        EditorGUILayout.LabelField(
            "Player Side / Y 0"
        );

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
