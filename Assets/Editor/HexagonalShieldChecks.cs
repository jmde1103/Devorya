using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
public static class HexagonalShieldChecks
{
    const string Pending="HexShield.Checks";
    const string CaptureRoot="Reports/HexagonalShieldRandomCapture";
    static int checks;
    static HexagonalShieldChecks(){EditorApplication.playModeStateChanged+=s=>{
        if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool(Pending,false))return;
        SessionState.SetBool(Pending,false);
        new GameObject("ShieldChecks").AddComponent<PieceAnimationManager>().StartCoroutine(Guard());};}
    [MenuItem("Devorya/Effects/육각 방어막 자동 검증 및 캡처")]
    public static void Run()
    {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        HexagonalShieldAssetBuilder.Build();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
    }
    static void Check(bool value,string name){if(!value)throw new Exception(name);checks++;Debug.Log("HEX_SHIELD_CHECK "+name);}
    static IEnumerator Guard()
    {
        var stack=new Stack<IEnumerator>();stack.Push(Cases());
        while(stack.Count>0){object next;try{if(!stack.Peek().MoveNext()){stack.Pop();continue;}next=stack.Peek().Current;}
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);yield break;}
            if(next is IEnumerator nested)stack.Push(nested);else yield return next;}
        Debug.Log("HEX_SHIELD_PASS checks="+checks);EditorApplication.Exit(0);
    }
    static void Capture(Camera cam,string name)
    {
        var before=cam.targetTexture;var active=RenderTexture.active;
        var rt=new RenderTexture(1280,720,24);var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
        try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
            File.WriteAllBytes(CaptureRoot+"/"+name+".png",tex.EncodeToPNG());}
        finally{cam.targetTexture=before;RenderTexture.active=active;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
    }
    static IEnumerator Cases()
    {
        Directory.CreateDirectory(CaptureRoot);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(HexagonalShieldAssetBuilder.PrefabPath);
        Check(prefab!=null,"Actual prefab asset exists");
        Check(prefab.transform.localScale==Vector3.one,"Prefab root scale is one");
        foreach(var vertex in prefab.GetComponent<HexagonalShieldEffect>().PanelMesh.vertices)
            if(Mathf.Abs(vertex.magnitude-1)>.0001f)throw new Exception("Rest geometry must lie on unit sphere");
        Check(true,"Every vertex lies on unit sphere");
        Check(!ShaderUtil.ShaderHasError(Shader.Find("Devorya/HexagonalShield")),"Shader compiler clean");
        var cam=new GameObject("ShieldPreviewCamera",typeof(Camera)).GetComponent<Camera>();cam.tag="MainCamera";
        cam.orthographic=true;cam.orthographicSize=2.8125f;cam.transform.position=new Vector3(0,0,-10);
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.12f,.16f,.19f);cam.allowHDR=false;cam.allowMSAA=false;
        cam.gameObject.AddComponent<UniversalAdditionalCameraData>().SetRenderer(0);
        var light=new GameObject("PreviewGlobalLight").AddComponent<Light2D>();light.lightType=Light2D.LightType.Global;light.intensity=1;
        var shields=new List<HexagonalShieldEffect>();
        var visualPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/PieceVisuals/Devorya/Devorya_Pawn.prefab");
        for(int i=0;i<3;i++)
        {
            float scale=1f;Vector3 center=new Vector3((i-1)*3,0,0);
            var host=new GameObject("PreviewPiece_"+i);host.transform.position=center;
            var visual=UnityEngine.Object.Instantiate(visualPrefab,host.transform);
            foreach(var anim in visual.GetComponentsInChildren<Spine.Unity.SkeletonAnimation>())anim.Initialize(false);
            yield return null;
            var r=visual.GetComponentInChildren<Renderer>();
            var bounds=r.bounds;float fit=.9f*scale/Mathf.Max(.01f,bounds.size.y);
            visual.transform.localScale*=fit;
            yield return null;
            visual.transform.position+=center-r.bounds.center;
            r.sortingLayerName="Piece";r.sortingOrder=0;
            var go=UnityEngine.Object.Instantiate(prefab,host.transform);go.transform.localPosition=Vector3.zero;
            go.transform.localScale=Vector3.one*scale;
            var effect=go.GetComponent<HexagonalShieldEffect>();effect.sortingReference=r;
            effect.hexagonDensity=i==2?2:1;
            Check(go.transform.localScale==Vector3.one,"Round preview uses uniform scale");
            shields.Add(effect);
        }
        foreach(var s in shields)s.PlaySpawn();
        yield return new WaitForSeconds(.21f);Capture(cam,"01_Spawn");
        yield return new WaitForSeconds(.4f);Capture(cam,"02_Idle");
        foreach(var s in shields)Check(s.State==HexagonalShieldEffect.ShieldState.Idle,"Spawn reaches persistent idle");
        foreach(var s in shields)s.PlayHit(s.transform.TransformPoint(new Vector3(-.4f,.3f,-1)));
        yield return null;Capture(cam,"03_Hit");
        yield return new WaitForSeconds(.07f);Capture(cam,"03b_Shockwave");
        yield return new WaitForSeconds(.25f);
        foreach(var s in shields)Check(s.IsVisible,"Hit keeps shield");
        Capture(cam,"04_AfterHit");
        foreach(var s in shields)s.PlayBreak();yield return new WaitForSeconds(.24f);Capture(cam,"05_Break");
        yield return new WaitForSeconds(.4f);
        foreach(var s in shields)Check(!s.IsVisible,"Break hides all surfaces");Capture(cam,"06_Removed");
        var test=shields[1];Vector3 savedScale=test.transform.localScale;
        test.PlayBreak();Check(!test.IsVisible,"Repeated break on hidden is safe");
        test.PlaySpawn();test.Advance(.1f);test.PlayHit();test.PlayBreak();test.PlayHit();
        Check(test.State==HexagonalShieldEffect.ShieldState.Breaking,"Break wins over hit during spawn");
        test.Advance(1);Check(!test.IsVisible,"Interrupted spawn ends cleanly");
        test.PlaySpawn();test.Advance(1);test.PlayHit();test.PlayHit();Check(test.IsVisible,"Repeated hit safe");
        test.gameObject.SetActive(false);Check(!test.IsVisible,"Disable clears animation");
        test.gameObject.SetActive(true);test.Advance(1);Check(test.IsVisible,"Reenable restarts");
        test.playOnEnable=false;test.gameObject.SetActive(false);test.gameObject.SetActive(true);Check(!test.IsVisible,"Pool manual restart mode");
        test.ResetEffect();test.PlaySpawn();test.Advance(1);Check(test.transform.localScale==savedScale,"Scale survives state transitions");
        var parent=test.transform.parent;parent.localScale=new Vector3(1.2f,.8f,1.3f);test.PlayBreak();test.Advance(1);
        Check(parent.localScale==new Vector3(1.2f,.8f,1.3f)&&test.transform.localScale==savedScale,"Parent nonuniform scale preserved");parent.localScale=Vector3.one;
        var mat=test.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;Color original=mat.GetColor("_ShieldColor");
        test.SetColor(Color.red);Check(mat.GetColor("_ShieldColor")==original,"Per-instance colors never mutate shared material");
        Check(shields[0].shieldColor!=test.shieldColor,"Color independence");test.SetColor(new Color(.29f,.67f,1));
        test.hexagonDensity=1;test.PlaySpawn();Check(test.PanelMesh.vertexCount==1440,"Low density geometry");
        test.hexagonDensity=3;test.PlaySpawn();Check(test.PanelMesh.vertexCount==23040,"High density geometry");
        test.hexagonDensity=1;test.PlaySpawn();
        var spriteGo=new GameObject("SpriteCompatibility",typeof(SpriteRenderer));
        var spriteRenderer=spriteGo.GetComponent<SpriteRenderer>();
        spriteRenderer.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Piece/Unit_Devorya_Pawn.png");
        spriteRenderer.sortingLayerName="Piece";spriteRenderer.sortingOrder=10;spriteGo.transform.position=new Vector3(0,-1.7f,0);
        var spriteShield=UnityEngine.Object.Instantiate(prefab,spriteGo.transform).GetComponent<HexagonalShieldEffect>();
        spriteShield.transform.localScale=Vector3.one*.4f;spriteShield.sortingReference=spriteRenderer;spriteShield.Advance(1);
        Check(spriteShield.GetComponentsInChildren<MeshRenderer>()[0].sortingOrder==9,"SpriteRenderer back sorting follows reference");
        Capture(cam,"07b_SpriteCompatibility");UnityEngine.Object.Destroy(spriteGo);
        var extra=new List<GameObject>();
        for(int i=0;i<20;i++){var go=UnityEngine.Object.Instantiate(prefab);go.transform.position=new Vector3(20+i*3,0,0);extra.Add(go);}
        yield return null;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        for(int frame=0;frame<100;frame++)foreach(var go in extra)go.GetComponent<HexagonalShieldEffect>().Advance(.016f);
        watch.Stop();Debug.Log("HEX_SHIELD_PERF 20 shields x100 Advance CPU ms="+watch.Elapsed.TotalMilliseconds+" (not GPU benchmark)");
        foreach(var go in extra){Check(go.GetComponent<HexagonalShieldEffect>().PanelMesh==prefab.GetComponent<HexagonalShieldEffect>().PanelMesh,"Instances share immutable geometry");UnityEngine.Object.Destroy(go);}
        Check(prefab.GetComponentsInChildren<MeshRenderer>(true).Length==2,"Two renderers per shield, no per-cell GameObjects");
        foreach(var s in shields)s.PlaySpawn();yield return new WaitForSeconds(.6f);
        cam.orthographicSize=4;Capture(cam,"07_ZoomOut");cam.orthographicSize=2.8125f;
        // 실제 Game View의 프레임도 별도로 기록합니다.
        ScreenCapture.CaptureScreenshot(CaptureRoot+"/08_GameView.png");yield return new WaitForSeconds(.6f);
        // 다양한 상태의 짧은 프레임 시퀀스. 실제 Unity 카메라 렌더이며 콘셉트 이미지가 아닙니다.
        foreach(var s in shields)s.PlaySpawn();
        for(int frame=0;frame<40;frame++) {
            if(frame==15)foreach(var s in shields)s.PlayHit();
            if(frame==28)foreach(var s in shields)s.PlayBreak();
            Capture(cam,"Frame_"+frame.ToString("D2"));yield return new WaitForSeconds(.05f);
        }
        Selection.activeGameObject=test.gameObject;
    }
}
