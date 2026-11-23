#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

// =====================================================
// Battle Effect Manager Editor
// =====================================================

// <변경부분>
// BattleEffectManager Inspector에서
// 데이터베이스에 등록된 이펙트를 드롭다운으로 선택한다.
//
// 선택된 이펙트의 Prefab, Local Offset,
// Uniform Scale을 직접 수정할 수 있다.
//
// 수정된 설정값은 BattleEffectManager가 아니라
// BattleEffectDatabase Asset에 저장된다.

[CustomEditor(typeof(BattleEffectManager))]
public class BattleEffectManagerEditor : Editor
{
    private int selectedEffectIndex = 0;

    private bool showSelectedEffectSettings = true;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        // =====================================================
        // Database Reference
        // =====================================================

        SerializedProperty databaseProperty =
            serializedObject.FindProperty(
                "effectDatabase"
            );

        EditorGUILayout.LabelField(
            "Battle Effect Database",
            EditorStyles.boldLabel
        );

        EditorGUILayout.PropertyField(
            databaseProperty,
            new GUIContent("Effect Database")
        );

        serializedObject.ApplyModifiedProperties();

        BattleEffectDatabase database =
            databaseProperty.objectReferenceValue
                as BattleEffectDatabase;

        if (database == null)
        {
            EditorGUILayout.HelpBox(
                "BattleEffectDatabase를 연결해주세요.",
                MessageType.Warning
            );

            return;
        }

        // =====================================================
        // Database Serialized Data
        // =====================================================

        SerializedObject databaseSerializedObject =
            new SerializedObject(database);

        databaseSerializedObject.Update();

        SerializedProperty effectsProperty =
            databaseSerializedObject.FindProperty(
                "effects"
            );

        if (effectsProperty == null ||
            effectsProperty.arraySize == 0)
        {
            EditorGUILayout.HelpBox(
                "데이터베이스에 등록된 이펙트가 없습니다. " +
                "BattleEffectDatabase Asset에 이펙트를 등록해주세요.",
                MessageType.Info
            );

            return;
        }

        // =====================================================
        // Effect Selection Dropdown
        // =====================================================

        EditorGUILayout.Space(10f);

        EditorGUILayout.LabelField(
            "Effect Settings",
            EditorStyles.boldLabel
        );

        string[] effectNames =
            new string[effectsProperty.arraySize];

        for (int i = 0; i < effectsProperty.arraySize; i++)
        {
            SerializedProperty entry =
                effectsProperty.GetArrayElementAtIndex(i);

            SerializedProperty effectId =
                entry.FindPropertyRelative(
                    "effectId"
                );

            string effectName = "Unknown";

            if (effectId != null &&
                effectId.enumValueIndex >= 0 &&
                effectId.enumValueIndex <
                    effectId.enumDisplayNames.Length)
            {
                effectName =
                    effectId.enumDisplayNames[
                        effectId.enumValueIndex
                    ];
            }

            effectNames[i] =
                effectName;
        }

        selectedEffectIndex =
            Mathf.Clamp(
                selectedEffectIndex,
                0,
                effectsProperty.arraySize - 1
            );

        selectedEffectIndex =
            EditorGUILayout.Popup(
                "이펙트 선택",
                selectedEffectIndex,
                effectNames
            );

        // =====================================================
        // Selected Effect Settings
        // =====================================================

        SerializedProperty selectedEntry =
            effectsProperty.GetArrayElementAtIndex(
                selectedEffectIndex
            );

        SerializedProperty selectedEffectId =
            selectedEntry.FindPropertyRelative(
                "effectId"
            );

        EditorGUILayout.Space(5f);

        showSelectedEffectSettings =
            EditorGUILayout.Foldout(
                showSelectedEffectSettings,
                "선택한 이펙트 설정",
                true
            );

        if (showSelectedEffectSettings)
        {
            EditorGUI.indentLevel++;

            EditorGUILayout.PropertyField(
                selectedEntry.FindPropertyRelative(
                    "prefab"
                ),
                new GUIContent("Prefab")
            );

            EditorGUILayout.PropertyField(
                selectedEntry.FindPropertyRelative(
                    "localOffset"
                ),
                new GUIContent("Local Offset")
            );

            EditorGUILayout.PropertyField(
                selectedEntry.FindPropertyRelative(
                    "uniformScale"
                ),
                new GUIContent("Uniform Scale")
            );
            // =====================================================
            // Legacy Defense Shield Migration
            // =====================================================

            // <변경부분>
            // 기존 BattleEffectManager에 저장되어 있던
            // 방어막 위치 및 크기 값을 데이터베이스로 복사한다.
            //
            // 복사 버튼을 직접 누른 경우에만 값을 변경한다.
            // 이후에는 데이터베이스의 값을 사용한다.

            if (selectedEffectId != null &&
                selectedEffectId.intValue ==
                    (int)BattleEffectId.DefenseShield)
            {
                EditorGUILayout.Space(8f);

                if (GUILayout.Button(
                    "기존 방어막 설정 가져오기"
                ))
                {
                    SerializedProperty oldOffset =
                        serializedObject.FindProperty(
                            "defenseShieldLocalOffset"
                        );

                    SerializedProperty oldScale =
                        serializedObject.FindProperty(
                            "defenseShieldUniformScale"
                        );

                    if (oldOffset != null &&
                        oldScale != null)
                    {
                        selectedEntry.FindPropertyRelative(
                            "localOffset"
                        ).vector3Value =
                            oldOffset.vector3Value;

                        selectedEntry.FindPropertyRelative(
                            "uniformScale"
                        ).floatValue =
                            Mathf.Max(
                                0.01f,
                                oldScale.floatValue
                            );
                    }
                }
            }

            // =====================================================
            // Selected Effect Specific Settings
            // =====================================================

            // <변경부분>
            // 선택한 이펙트의 실제 프리팹 컴포넌트에서
            // 해당 이펙트 고유 설정만 찾아 표시한다.
            //
            // 공통 설정은 BattleEffectDatabase에 저장하고,
            // 고유 설정은 원본 Prefab에 직접 저장한다.
            //
            // 다른 이펙트의 고유 설정은 표시하지 않는다.

            EditorGUILayout.Space(12f);

            EditorGUILayout.LabelField(
                "이펙트 고유 설정",
                EditorStyles.boldLabel
            );

            SerializedProperty prefabProperty =
                selectedEntry.FindPropertyRelative(
                    "prefab"
                );

            GameObject selectedPrefab =
                prefabProperty.objectReferenceValue
                    as GameObject;

            if (selectedPrefab == null)
            {
                EditorGUILayout.HelpBox(
                    "이펙트 프리팹을 먼저 연결해주세요.",
                    MessageType.Info
                );
            }
            else if (selectedEffectId != null)
            {
                MonoBehaviour effectComponent = null;
                string[] settingFieldNames = null;

                BattleEffectId effectType =
                    (BattleEffectId)selectedEffectId.intValue;

                switch (effectType)
                {
                    case BattleEffectId.DefenseShield:

                        effectComponent =
                            selectedPrefab
                                .GetComponentInChildren<
                                    HexagonalShieldEffect
                                >(true);

                        // <변경부분> 실제 HexagonalShieldEffect에
                        // 존재하는 외형 및 애니메이션 설정.
                        settingFieldNames = new string[]
                        {
                            "shieldColor",
                            "highlightColor",
                            "flashColor",
                            "shieldOpacity",
                            "hexagonDensity",
                            "edgeThickness",
                            "glowIntensity",
                            "pixelArtMode",
                            "pixelSize",
                            "spawnDuration",
                            "idleAnimationStrength",
                            "hitFlashDuration",
                            "shockwaveStrength",
                            "breakDuration",
                            "fragmentSpeed",
                            "playOnEnable",
                            "useUnscaledTime"
                        };

                        break;

                    case BattleEffectId.BlackPixelBurstEffect:

                        effectComponent =
                            selectedPrefab
                                .GetComponentInChildren<
                                    PixelBurstEffect
                                >(true);

                        // <변경부분> PixelBurstEffect가 실제로
                        // 직렬화해 보관하는 고유 설정.
                        settingFieldNames = new string[]
                        {
                            "particleSystemEffect",
                            "disableAfterPlay"
                        };

                        break;
                }

                if (effectComponent == null ||
                    settingFieldNames == null)
                {
                    EditorGUILayout.HelpBox(
                        "선택한 이펙트의 전용 컴포넌트를 " +
                        "프리팹에서 찾지 못했습니다. " +
                        "Prefab의 컴포넌트를 확인해주세요.",
                        MessageType.Warning
                    );
                }
                else
                {
                    // <변경부분>
                    // 원본 프리팹 컴포넌트의 SerializedObject를
                    // 사용하여 실제 설정값을 표시한다.
                    //
                    // 별도의 복사 데이터를 만들지 않으므로
                    // 프리팹 설정과 Inspector 값이 일치한다.

                    SerializedObject effectSerializedObject =
                        new SerializedObject(effectComponent);

                    effectSerializedObject.Update();

                    EditorGUI.BeginChangeCheck();

                    for (int i = 0;
                         i < settingFieldNames.Length;
                         i++)
                    {
                        SerializedProperty setting =
                            effectSerializedObject.FindProperty(
                                settingFieldNames[i]
                            );

                        if (setting == null)
                        {
                            continue;
                        }

                        EditorGUILayout.PropertyField(
                            setting,
                            true
                        );
                    }

                    bool effectSettingsChanged =
                        EditorGUI.EndChangeCheck();

                    if (effectSettingsChanged)
                    {
                        // <변경부분>
                        // SerializedObject를 통한 변경은
                        // Unity Undo 기록을 지원한다.
                        bool applied =
                            effectSerializedObject
                                .ApplyModifiedProperties();

                        if (applied)
                        {
                            EditorUtility.SetDirty(
                                effectComponent
                            );

                            // <변경부분>
                            // Prefab Asset의 변경사항을 저장한다.
                            // 기존 프리팹과 컴포넌트를
                            // 새로 생성하거나 교체하지 않는다.
                            if (PrefabUtility
                                .IsPartOfPrefabAsset(
                                    selectedPrefab
                                ))
                            {
                                PrefabUtility.SavePrefabAsset(
                                    selectedPrefab
                                );
                            }
                        }
                    }

                    if (effectType ==
                        BattleEffectId.BlackPixelBurstEffect)
                    {
                        EditorGUILayout.HelpBox(
                            "파티클의 색상, 방출량, 속도, " +
                            "수명 등의 세부 설정은 " +
                            "프리팹의 ParticleSystem " +
                            "컴포넌트에서 관리합니다.",
                            MessageType.Info
                        );
                    }

                    EditorGUILayout.Space(5f);

                    if (GUILayout.Button(
                        "이펙트 프리팹 열기"
                    ))
                    {
                        AssetDatabase.OpenAsset(
                            selectedPrefab
                        );
                    }
                }
            }

            EditorGUI.indentLevel--;
        }

        // =====================================================
        // Save Database Changes
        // =====================================================

        bool databaseChanged =
            databaseSerializedObject.ApplyModifiedProperties();

        if (databaseChanged)
        {
            EditorUtility.SetDirty(database);
        }
    }
}

#endif
