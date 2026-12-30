using UnityEditor;
using UnityEngine;

// =====================================================
// 전투 타일 좌표 공용 Inspector
// =====================================================

public abstract class BoardTilePickerEditor : Editor
{
    protected abstract string TileField { get; }


    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        SerializedProperty field =
            serializedObject.GetIterator();

        bool open = false;


        // 기존 Inspector 필드 순서 유지

        for (bool first = true;
             field.NextVisible(first);
             first = false)
        {
            using (new EditorGUI.DisabledScope(
                field.propertyPath == "m_Script"))
            {
                EditorGUILayout.PropertyField(
                    field,
                    true
                );
            }


            // 지정된 좌표 아래에 Picker 버튼 추가

            if (field.propertyPath == TileField)
            {
                open = GUILayout.Button(
                    "Board Picker 열기",
                    GUILayout.Height(28f)
                );
            }
        }


        serializedObject.ApplyModifiedProperties();

        if (open)
        {
            OpenTilePicker();
        }
    }


    // =====================================================
    // 공용 Board Picker 실행
    // =====================================================

    private void OpenTilePicker()
    {
        var owner = target;

        string path = TileField;


        // BoardManager 연결 확인

        SerializedProperty boardField =
            serializedObject.FindProperty(
                "boardManager"
            );

        BoardManager board =
            boardField?.objectReferenceValue
            as BoardManager;


        // 기본 점유 크기

        SerializedProperty sizeField =
            serializedObject.FindProperty(
                "testOccupancySize"
            );

        Vector2Int size =
           sizeField?.vector2IntValue
           ?? Vector2Int.one;


        // <변경부분>
        // BossBattleData의 실제 보스 점유 크기 사용

        if (owner is BossBattleData bossData)
        {
            size = bossData.occupancySize;
        }


        // Slam Controller는 연결된
        // TileImpactWave의 보드 참조 사용

        if (owner is BossSlamController slam)
        {
            size = slam.SlamPickerSize;

            var wave =
                serializedObject.FindProperty(
                    "tileImpactWave"
                ).objectReferenceValue;

            if (wave != null)
            {
                using (var source =
                    new SerializedObject(wave))
                {
                    board =
                        source.FindProperty(
                            "boardManager"
                        ).objectReferenceValue
                        as BoardManager;
                }
            }
        }


        // 실제 보드 크기 우선 사용

        Vector2Int grid =
            board != null
                ? new Vector2Int(
                    board.Width,
                    board.Height
                )
                : new Vector2Int(5, 6);


        // 점유 크기 검사

        if (size.x < 1 ||
            size.y < 1 ||
            size.x > grid.x ||
            size.y > grid.y)
        {
            EditorUtility.DisplayDialog(
                "Board Picker",
                "보드와 점유 크기를 확인하세요.",
                "확인"
            );

            return;
        }


        // 실제 아이소메트릭 타일 비율

        float aspect =
            board != null &&
            Mathf.Abs(board.TileHeightHalf) > 0.001f
                ? Mathf.Abs(
                    board.TileWidthHalf /
                    board.TileHeightHalf
                )
                : 2f;


        Vector2Int current =
            serializedObject.FindProperty(path)
                .vector2IntValue;

        current.Clamp(
            Vector2Int.zero,
            grid - Vector2Int.one
        );


        // 기존 공용 Picker 실행

        BoardPositionPickerWindow.Open(
            grid,
            size,
            current,

            tile =>
            {
                if (owner == null)
                {
                    return;
                }

                using (var so =
                    new SerializedObject(owner))
                {
                    so.Update();

                    so.FindProperty(path)
                        .vector2IntValue = tile;

                    so.ApplyModifiedProperties();
                }

                if (this != null)
                {
                    Repaint();
                }
            },

            aspect
        );
    }
}


// =====================================================
// 보스 자동 복귀 타일 선택
// =====================================================

[CustomEditor(typeof(BossBattleData))]
public class BossBattleDataPickerEditor
    : BoardTilePickerEditor
{
    protected override string TileField =>
        "returnBoardTile";
}


// =====================================================
// 보스 점유 확인
// =====================================================

[CustomEditor(typeof(BossBattleController))]
public class BossOccupancyPickerEditor
    : BoardTilePickerEditor
{
    protected override string TileField =>
        "testOccupancyTile";
}


// =====================================================
// 보스 Slam 목적지
// =====================================================

[CustomEditor(typeof(BossSlamController))]
public class BossSlamPickerEditor
    : BoardTilePickerEditor
{
    protected override string TileField =>
        "testBoardTile";
}


// =====================================================
// 배틀 타일 충격파
// =====================================================

[CustomEditor(typeof(BattleTileImpactWave))]
public class BattleWavePickerEditor
    : BoardTilePickerEditor
{
    protected override string TileField =>
        "testTilePosition";
}
