using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BossSummonData))]
public class BossSummonDataEditor : Editor
{
    private SerializedProperty fixedPieces;

    private SerializedProperty randomCount;

    private SerializedProperty randomPieces;

    private SerializedProperty useEntireBoard;

    private SerializedProperty summonArea;


    // Devorya 기본 전투 보드 크기

    private Vector2Int boardSize =
        new Vector2Int(5, 6);


    private void OnEnable()
    {
        fixedPieces =
            serializedObject.FindProperty("fixedPieces");

        randomCount =
            serializedObject.FindProperty("randomCount");

        randomPieces =
            serializedObject.FindProperty("randomPieces");

        useEntireBoard =
            serializedObject.FindProperty("useEntireBoard");

        summonArea =
            serializedObject.FindProperty("summonArea");
    }


    public override void OnInspectorGUI()
    {
        serializedObject.Update();


        // 기존 소환 데이터

        EditorGUILayout.PropertyField(
            fixedPieces,
            true
        );

        EditorGUILayout.PropertyField(
            randomCount
        );

        EditorGUILayout.PropertyField(
            randomPieces,
            true
        );


        // 소환 영역

        EditorGUILayout.Space(10f);

        EditorGUILayout.PropertyField(
            useEntireBoard
        );


        boardSize =
            EditorGUILayout.Vector2IntField(
                "미리보기 보드 크기",
                boardSize
            );

        boardSize.x = Mathf.Clamp(boardSize.x, 1, 30);
        boardSize.y = Mathf.Clamp(boardSize.y, 1, 30);


        if (!useEntireBoard.boolValue)
        {
            EditorGUILayout.PropertyField(
                summonArea
            );
        }


        RectInt fullArea = new RectInt(
            0,
            0,
            boardSize.x,
            boardSize.y
        );

        RectInt currentArea =
            useEntireBoard.boolValue
                ? fullArea
                : summonArea.rectIntValue;


        int tileCount = 0;

        foreach (Vector2Int tile in fullArea.allPositionsWithin)
        {
            if (currentArea.Contains(tile))
            {
                tileCount++;
            }
        }


        EditorGUILayout.LabelField(
            "선택 타일 수",
            $"{tileCount} / {boardSize.x * boardSize.y}"
        );


        EditorGUILayout.Space(4f);


        // 기존 Board Picker 창 호출

        if (GUILayout.Button(
                "Board Picker 열기",
                GUILayout.Height(28f)))
        {
            serializedObject.ApplyModifiedProperties();

            OpenAreaPicker(currentArea);
        }


        EditorGUILayout.Space(10f);


        // <변경부분>
        // 고정 기물 및 랜덤 기물 개별 위치 설정

        DrawSummonPositions(
            "fixedPositions",
            fixedPieces.arraySize,
            true,
            currentArea
        );

        DrawSummonPositions(
            "randomPositions",
            Mathf.Max(0, randomCount.intValue),
            false,
            currentArea
        );


        EditorGUILayout.Space(6f);


        // 소환 가능 수량 안내

        int requestedCount =
            fixedPieces.arraySize +
            Mathf.Max(0, randomCount.intValue);

        EditorGUILayout.LabelField(
            "소환 예정 기물 수",
            requestedCount.ToString()
        );


        if (tileCount == 0)
        {
            EditorGUILayout.HelpBox(
                "소환 영역이 비어 있습니다.",
                MessageType.Warning
            );
        }
        else if (tileCount < fixedPieces.arraySize)
        {
            EditorGUILayout.HelpBox(
                "고정 소환 기물을 배치할 공간이 부족합니다.",
                MessageType.Error
            );
        }
        else if (tileCount < requestedCount)
        {
            EditorGUILayout.HelpBox(
                "소환 영역이 부족하여 랜덤 소환 수량이 감소합니다.",
                MessageType.Warning
            );
        }


        serializedObject.ApplyModifiedProperties();
    }


    // =====================================================
    // 개별 소환 위치 설정
    // =====================================================

    private void DrawSummonPositions(
        string propertyName,
        int count,
        bool isFixedPiece,
        RectInt allowedArea)
    {
        if (count <= 0)
        {
            return;
        }

        SerializedProperty positions =
            serializedObject.FindProperty(propertyName);


        // 수량 증가 시 새로운 항목을 랜덤 위치로 초기화
        // 수량 감소 시 기존 설정은 보존한다.

        if (positions.arraySize < count)
        {
            int previousCount = positions.arraySize;

            positions.arraySize = count;

            for (int i = previousCount; i < count; i++)
            {
                SerializedProperty newEntry =
                    positions.GetArrayElementAtIndex(i);

                newEntry.FindPropertyRelative("mode")
                    .enumValueIndex = 0;

                newEntry.FindPropertyRelative("position")
                    .vector2IntValue = Vector2Int.zero;
            }
        }


        string title =
            isFixedPiece
                ? "고정 기물 소환 위치"
                : "랜덤 기물 소환 위치";


        EditorGUILayout.Space(6f);

        positions.isExpanded =
            EditorGUILayout.Foldout(
                positions.isExpanded,
                $"{title} ({count})",
                true
            );

        if (!positions.isExpanded)
        {
            return;
        }


        for (int i = 0; i < count; i++)
        {
            SerializedProperty entry =
                positions.GetArrayElementAtIndex(i);

            SerializedProperty mode =
                entry.FindPropertyRelative("mode");

            SerializedProperty position =
                entry.FindPropertyRelative("position");


            using (new EditorGUILayout.VerticalScope(
                EditorStyles.helpBox))
            {
                string label =
                    isFixedPiece
                        ? $"고정 {i + 1}"
                        : $"랜덤 {i + 1}";


                // 고정 기물의 실제 데이터 이름 표시

                if (isFixedPiece)
                {
                    Object piece =
                        fixedPieces
                            .GetArrayElementAtIndex(i)
                            .objectReferenceValue;

                    if (piece != null)
                    {
                        label += $" - {piece.name}";
                    }
                }


                EditorGUILayout.LabelField(
                    label,
                    EditorStyles.boldLabel
                );

                EditorGUILayout.PropertyField(
                    mode,
                    new GUIContent("배치 방식")
                );


                if (mode.enumValueIndex ==
                    (int)BossSummonData.SummonPositionMode.Fixed)
                {
                    EditorGUILayout.PropertyField(
                        position,
                        new GUIContent("Position")
                    );


                    if (GUILayout.Button(
                            "Board Picker 열기",
                            GUILayout.Height(26f)))
                    {
                        serializedObject.ApplyModifiedProperties();

                        OpenSummonPositionPicker(
                            propertyName,
                            i,
                            position.vector2IntValue
                        );
                    }


                    Vector2Int tile =
                        position.vector2IntValue;

                    if (!allowedArea.Contains(tile) ||
                        tile.x < 0 ||
                        tile.y < 0 ||
                        tile.x >= boardSize.x ||
                        tile.y >= boardSize.y)
                    {
                        EditorGUILayout.HelpBox(
                            "지정 좌표가 소환 허용 영역을 벗어났습니다.",
                            MessageType.Warning
                        );
                    }
                }
            }
        }
    }


    // =====================================================
    // 개별 좌표 Board Picker
    // =====================================================

    private void OpenSummonPositionPicker(
        string propertyName,
        int index,
        Vector2Int currentPosition)
    {
        BossSummonData data =
            (BossSummonData)target;

        Vector2Int size = boardSize;

        currentPosition.Clamp(
            Vector2Int.zero,
            size - Vector2Int.one
        );


        BoardPositionPickerWindow.Open(
            size,
            Vector2Int.one,
            currentPosition,

            result =>
            {
                if (data == null)
                {
                    return;
                }


                // 허용 영역 검사

                if (!data.useEntireBoard &&
                    !data.summonArea.Contains(result))
                {
                    EditorUtility.DisplayDialog(
                        "소환 영역 확인",
                        "소환 허용 영역 내부를 선택하세요.",
                        "확인"
                    );

                    return;
                }


                SerializedObject so =
                    new SerializedObject(data);

                so.Update();

                SerializedProperty list =
                    so.FindProperty(propertyName);

                int activeCount =
                    propertyName == "fixedPositions"
                        ? so.FindProperty("fixedPieces").arraySize
                        : so.FindProperty("randomCount").intValue;

                if (index < 0 ||
                    index >= activeCount ||
                    index >= list.arraySize)
                {
                    return;
                }


                // 다른 지정 위치와 중복 검사

                string[] names =
                {
                    "fixedPositions",
                    "randomPositions"
                };

                foreach (string name in names)
                {
                    SerializedProperty otherList =
                        so.FindProperty(name);

                    int count =
                        name == "fixedPositions"
                            ? so.FindProperty("fixedPieces").arraySize
                            : so.FindProperty("randomCount").intValue;

                    count = Mathf.Min(
                        count,
                        otherList.arraySize
                    );

                    for (int i = 0; i < count; i++)
                    {
                        if (name == propertyName &&
                            i == index)
                        {
                            continue;
                        }

                        SerializedProperty other =
                            otherList.GetArrayElementAtIndex(i);

                        if (other.FindPropertyRelative("mode")
                                .enumValueIndex != 1)
                        {
                            continue;
                        }

                        if (other.FindPropertyRelative("position")
                                .vector2IntValue == result)
                        {
                            EditorUtility.DisplayDialog(
                                "좌표 중복",
                                "이미 다른 소환 기물이 사용하는 좌표입니다.",
                                "확인"
                            );

                            return;
                        }
                    }
                }


                list.GetArrayElementAtIndex(index)
                    .FindPropertyRelative("position")
                    .vector2IntValue = result;

                so.ApplyModifiedProperties();

                if (this != null)
                {
                    Repaint();
                }
            }
        );
    }


    // =====================================================
    // Board Picker
    // =====================================================

    private void OpenAreaPicker(RectInt currentArea)
    {
        BossSummonData data =
            (BossSummonData)target;

        Vector2Int pickerSize = boardSize;


        BoardPositionPickerWindow.OpenArea(
            pickerSize,
            currentArea,
            result =>
            {
                if (data == null)
                {
                    return;
                }

                SerializedObject so =
                    new SerializedObject(data);

                so.Update();


                bool selectedEntireBoard =
                    result.xMin == 0 &&
                    result.yMin == 0 &&
                    result.width == pickerSize.x &&
                    result.height == pickerSize.y;


                so.FindProperty("useEntireBoard")
                    .boolValue = selectedEntireBoard;

                so.FindProperty("summonArea")
                    .rectIntValue = result;


                so.ApplyModifiedProperties();


                if (this != null)
                {
                    Repaint();
                }
            }
        );
    }
}
