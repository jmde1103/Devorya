using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(HexagonalShieldEffect))]
public sealed class HexagonalShieldEffectEditor : Editor
{
    private double lastTime;
    private bool preview;
    private void OnEnable(){lastTime=EditorApplication.timeSinceStartup;EditorApplication.update+=Tick;}
    private void OnDisable(){EditorApplication.update-=Tick;if(preview&&!Application.isPlaying&&target!=null)((HexagonalShieldEffect)target).ResetEffect();}
    private void Tick()
    {
        double now=EditorApplication.timeSinceStartup;
        if(preview&&!Application.isPlaying&&target!=null) {
            ((HexagonalShieldEffect)target).Advance((float)(now-lastTime));SceneView.RepaintAll();
        }
        lastTime=now;
    }
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("루트 Transform Scale로 크기를 조절하세요. Sorting Reference에 피스의 Renderer를 연결하면 앞/뒷면이 해당 피스를 사이에 두고 정렬됩니다. 프리팹 원본 에셋은 직접 미리보기하지 않고 Scene 또는 Prefab Mode에서 실행하세요.",MessageType.Info);
        var effect=(HexagonalShieldEffect)target;
        using(new EditorGUI.DisabledScope(EditorUtility.IsPersistent(effect))) {
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("생성")){effect.PlaySpawn();preview=true;}
            if(GUILayout.Button("방어 성공"))effect.PlayHit();
            if(GUILayout.Button("파괴"))effect.PlayBreak();
            if(GUILayout.Button("초기화")){effect.ResetEffect();preview=false;}
            EditorGUILayout.EndHorizontal();
        }
    }
}
