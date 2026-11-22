using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class HexagonalShieldAssetBuilder
{
    public const string PrefabPath="Assets/Prefabs/Effect/HexagonalShieldEffect.prefab";
    [MenuItem("Devorya/Effects/육각 방어막 프리팹 생성 (신규만)")]
    public static void Build()
    {
        if(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)!=null){Debug.Log("기존 방어막 프리팹을 보존합니다.");return;}
        var shader=Shader.Find("Devorya/HexagonalShield");
        if(shader==null||ShaderUtil.ShaderHasError(shader))throw new Exception("Shield shader missing or invalid");
        var mesh=HexagonalShieldMesh.Build(1);
        AssetDatabase.CreateAsset(mesh,"Assets/Prefabs/Effect/HexagonalShieldPanels.asset");
        Material Mat(string name,CullMode cull,float opacity) {
            var m=new Material(shader){name=name};m.SetFloat("_Cull",(float)cull);m.SetFloat("_SideOpacity",opacity);
            AssetDatabase.CreateAsset(m,"Assets/Shaders/"+name+".mat");return m; }
        var backMat=Mat("M_HexagonalShield_Back",CullMode.Front,.22f);
        var frontMat=Mat("M_HexagonalShield_Front",CullMode.Back,1);
        var root=new GameObject("HexagonalShieldEffect");
        MeshRenderer Surface(string name,Material mat,int order) {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(root.transform,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=mat;
            r.sortingLayerName="Piece";r.sortingOrder=order;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;return r; }
        var back=Surface("BackSurface",backMat,-1);var front=Surface("FrontSurface",frontMat,1);
        var effect=root.AddComponent<HexagonalShieldEffect>();effect.Configure(mesh,back,front);
        PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);UnityEngine.Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();Debug.Log("HEX_SHIELD_PREFAB_CREATED "+PrefabPath);
    }
    [MenuItem("Devorya/Effects/육각 방어막 Inspector 열기")]
    public static void Inspect()
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Selection.activeObject=prefab;
        var inspector=ScriptableObject.CreateInstance(typeof(Editor).Assembly.GetType("UnityEditor.InspectorWindow")) as EditorWindow;
        inspector.titleContent=new GUIContent("Shield Inspector");inspector.position=new Rect(80,80,650,980);inspector.ShowUtility();inspector.Focus();
    }
    public static void ApplyRandomRevision()
    {
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Prefabs/Effect/HexagonalShieldPanels.asset");
        var updated=HexagonalShieldMesh.Build(1);
        EditorUtility.CopySerialized(updated,existing);UnityEngine.Object.DestroyImmediate(updated);EditorUtility.SetDirty(existing);
        var root=PrefabUtility.LoadPrefabContents(PrefabPath);
        root.GetComponent<HexagonalShieldEffect>().hexagonDensity=1;
        PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();
        HexagonalShieldChecks.Run();
    }
    public static void BuildBatch(){try{Build();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
}
