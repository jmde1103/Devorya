using UnityEditor;
using UnityEngine;
[CustomEditor(typeof(HitImpactEffect))]
public sealed class HitImpactEffectEditor : Editor {
 PreviewRenderUtility preview;HitImpactEffect instance;double last;bool playing;
 public override void OnInspectorGUI(){DrawDefaultInspector();EditorGUILayout.HelpBox("V2: 흰 핵심광 / 독립 광선 / 링 / 이동 입자. 재생 종료는 마지막 입자가 사라진 뒤 발생합니다. Root Scale은 보존됩니다.",MessageType.Info);}
 public override bool HasPreviewGUI()=>true;
 public override GUIContent GetPreviewTitle()=>new GUIContent("Hit V2 미리보기");
 void Ensure(){if(preview!=null)return;preview=new PreviewRenderUtility();preview.camera.orthographic=true;preview.camera.orthographicSize=1.15f;preview.camera.transform.position=new Vector3(0,0,-10);preview.camera.clearFlags=CameraClearFlags.SolidColor;preview.camera.backgroundColor=new Color(.08f,.07f,.09f);var obj=preview.InstantiatePrefabInScene(((HitImpactEffect)target).gameObject);instance=obj.GetComponent<HitImpactEffect>();instance.Stop();}
 public override void OnPreviewSettings(){if(GUILayout.Button("재생",EditorStyles.toolbarButton)){Cleanup();Ensure();instance.Play(Vector3.zero);playing=true;last=EditorApplication.timeSinceStartup;EditorApplication.update-=Tick;EditorApplication.update+=Tick;}}
 void Tick(){if(!playing||!instance)return;double now=EditorApplication.timeSinceStartup;instance.Advance((float)(now-last));last=now;playing=instance.IsPlaying;Repaint();}
 public override void OnPreviewGUI(Rect rect,GUIStyle background){Ensure();preview.BeginPreview(rect,background);preview.camera.Render();preview.EndAndDrawPreview(rect);}
 void Cleanup(){preview?.Cleanup();preview=null;instance=null;playing=false;}
 void OnDisable(){EditorApplication.update-=Tick;Cleanup();}
}
