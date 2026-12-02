using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Spine.Unity;

/// <summary>현재 Sprite/Spine 메시를 배경 바닥에 반사합니다. 전투 타일 렌더러는 변경하지 않습니다.</summary>
[DisallowMultipleComponent, DefaultExecutionOrder(10000)]
public sealed class GlossyFloorReflection : MonoBehaviour
{
 [Header("Reflection Receiver")]
 [Tooltip("흰 격자 바닥의 BackgroundTileParent입니다. 전투 보드 Root를 넣지 않습니다.")] public Transform receiverRoot;
 [Tooltip("이 스프라이트를 사용하는 배경 셀에만 반사합니다. 다른 배경과 빈 셀은 마스킹합니다.")] public Sprite receiverSprite;
 [Tooltip("지정한 Root가 활성화되었을 때만 반사합니다. 비어 있으면 항상 동작합니다.")] public GameObject activationRoot;
 [Tooltip("배경 반사 전용 재질입니다. 기존 바닥/전투 타일 재질은 교체하지 않습니다.")] public Material reflectionMaterial;
 [Header("Reflection Appearance")]
 [Tooltip("반사 표시 여부입니다.")] public bool enableReflection=true;
 [Tooltip("재질의 강도, 색상, 페이드 설정을 사용합니다.")] public bool useMaterialAppearance=true;
 [Range(0,1),Tooltip("개별 바닥 반사 강도입니다.")] public float reflectionStrength=.6f;
 [Tooltip("개별 바닥 반사 색상입니다.")] public Color reflectionTint=Color.white;
 [Range(0,1),Tooltip("접지점에서 멀어질수록 투명해지는 정도입니다.")] public float reflectionFade;
 [Header("Piece Reflection V2")]
 [Tooltip("켜면 기존 재질 강도 대신 아래 피스 전용 강도를 사용합니다. 기존 프리셋은 그대로 보존됩니다.")] public bool overridePieceStrength;
 [Range(0,1),Tooltip("피스 전용 반사 강도입니다.")] public float pieceReflectionStrength=.6f;
 [Range(0,.08f),Tooltip("반사 실루엣의 월드 좌표 흐림 반경입니다. 0이면 기존 선명한 메시를 사용합니다.")] public float pieceBlurStrength=.025f;
 [Range(0,1),Tooltip("접지점에서 먼 끝으로 갈수록 사라지는 정도입니다.")] public float pieceFadeStrength=.75f;
 [Tooltip("기존 피스 반사 좌표에 더할 월드 X/Y 보정입니다.")] public Vector2 pieceReflectionOffset;
 [Header("Board Tile Reflection V2")]
 [Range(0,1),Tooltip("타일 측면 반사 전용 강도입니다.")] public float tileReflectionStrength=.35f;
 [Range(0,.08f),Tooltip("타일 측면 반사의 월드 좌표 흐림 반경입니다.")] public float tileBlurStrength=.012f;
 [Range(0,1),Tooltip("측면 아래쪽으로 사라지는 정도입니다.")] public float tileFadeStrength=.8f;
 [Min(0),Tooltip("동일 방향 전체 타일 복사본의 하향 이동량입니다. 원본 Transform은 변경하지 않습니다.")] public float tileDownwardOffset=.035f;
 [HideInInspector] public float tileSideMask=.12f; // 이전 저장값 호환용. 전체 타일 복사에는 사용하지 않습니다.
 [Header("Reflection Offsets")]
 [Tooltip("모든 반사 영상과 차폐 영역에 더하는 월드 X/Y 보정입니다. 원본 Transform은 변경하지 않습니다.")] public Vector2 globalReflectionOffset;
 [Tooltip("타일 측면 반사와 차폐 영역에 더하는 월드 X/Y 보정입니다.")] public Vector2 tileReflectionOffset;
 [Tooltip("필요한 오브젝트에만 개별 보정을 추가합니다. 대상의 하위 렌더러에도 적용하며 첫 일치 항목을 사용합니다.")] public IndividualOffset[] individualReflectionOffsets=new IndividualOffset[0];
 [System.Serializable] public class IndividualOffset {
  [Tooltip("원본 피스/타일/렌더러 Transform입니다.")] public Transform target;
  [Tooltip("반사 영상에만 더하는 월드 X/Y 보정입니다.")] public Vector2 individualReflectionOffset;
 }
 [Header("Reflection Position")]
 [Min(0),Tooltip("원본 기물 접지점보다 낮은 가상 바닥 평면 높이입니다. 반사 위치는 높이 차이의 두 배만큼 아래로 이동합니다.")] public float floorDrop=.12f;
 [Tooltip("반사 영상의 월드 좌표 보정입니다.")] public Vector2 reflectionOffset;
 [Tooltip("접지점을 기준으로 반사 영상의 가로/세로 배율입니다.")] public Vector2 reflectionScale=Vector2.one;
 [Header("Reflection Sources")]
 [Tooltip("현재 씬의 Piece 본체만 자동 반사합니다. 아이콘/그림자/UI는 포함하지 않습니다.")] public bool includePieces=true;
 [Tooltip("기물과 함께 생성된 Tile 본체도 배경 바닥에 반사합니다. 타일 재질은 변경하지 않습니다.")] public bool includeBoardTiles=true;
 [Tooltip("지정하면 이 Root 아래 기물만 자동 포함합니다.")] public Transform targetRoot;
 [Tooltip("자동/명시 대상 모두에 적용할 GameObject Layer 필터입니다.")] public LayerMask targetLayers=~0;
 [Tooltip("자동 기물의 피스 Root 기준 접지점 보정입니다. 기물 크기를 따라갑니다.")] public Vector2 pieceGroundOffset;
 [Tooltip("자동 기물의 현재 외형 하단을 접지점으로 사용합니다. 공중 동작은 끄고 접지점 보정으로 고정합니다.")] public bool useVisualFoot=true;
 [Tooltip("명시적으로 추가할 Sprite 또는 Spine 렌더러입니다.")] public ReflectionObject[] includeObjects=new ReflectionObject[0];
 [Tooltip("반사에서 제외할 렌더러입니다.")] public Renderer[] excludeObjects=new Renderer[0];
 [System.Serializable] public class ReflectionObject {
  public Renderer renderer;
  [Tooltip("접지 기준 Transform입니다. 비어 있으면 렌더러 Transform을 사용합니다.")] public Transform groundAnchor;
  [Tooltip("접지 Transform 로컬 좌표 보정입니다.")] public Vector2 groundOffset;
 }
 sealed class Entry {
  public Renderer source; public Transform anchor; public Vector2 offset; public bool piece; public bool tile; public SkeletonRenderer skeleton;
  public MeshFilter filter; public MeshRenderer proxy; public MeshFilter sourceFilter;
  public readonly List<Material> materials=new List<Material>(4);
  public readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
  public Material[] proxyMaterials;
  public SoftMesh soft;
  public MeshFilter maskFilter;public MeshRenderer mask;
 }
 readonly List<Entry> entries=new List<Entry>();
 readonly Dictionary<Sprite,Mesh> spriteMeshes=new Dictionary<Sprite,Mesh>();
 readonly HashSet<Renderer> wanted=new HashSet<Renderer>();
 readonly List<Transform> candidateReflectionRoots=new List<Transform>();
 readonly List<BackgroundTile> floorTiles=new List<BackgroundTile>();
 Texture2D floorMask; Matrix4x4 floorInverse; Vector4 floorRect;
 Transform frameOrigin, frameX, frameY; int floorLayer, floorOrder;
 public int ReceiverCount {get;private set;}
 Material pieceMaterial,occlusionMaterial;
 float nextFloorRefresh;
 float nextRefresh; public int ActiveProxyCount {get;private set;}
 public int ActiveDrawCount {get;private set;}
 void OnEnable(){nextRefresh=nextFloorRefresh=0;}
 public void Invalidate(){nextRefresh=nextFloorRefresh=0;}
 void LateUpdate(){RefreshNow();}
 public void RefreshNow(){
  bool active=enableReflection&&reflectionMaterial&&(!activationRoot||activationRoot.activeInHierarchy);
  if(active&&Time.unscaledTime>=nextFloorRefresh){BuildFloor();nextFloorRefresh=Time.unscaledTime+.5f;}
  bool visible=active&&floorMask&&frameOrigin&&frameX&&frameY&&receiverRoot&&receiverRoot.gameObject.activeInHierarchy;
  if(visible){var frame=Matrix4x4.identity;frame.SetColumn(0,frameX.position-frameOrigin.position);frame.SetColumn(1,frameY.position-frameOrigin.position);frame.SetColumn(2,new Vector4(0,0,1,0));frame.SetColumn(3,new Vector4(frameOrigin.position.x,frameOrigin.position.y,frameOrigin.position.z,1));floorInverse=frame.inverse;}
  if(visible && Time.unscaledTime>=nextRefresh){Discover();nextRefresh=Time.unscaledTime+.25f;}
  if(reflectionMaterial){
   if(!pieceMaterial)pieceMaterial=new Material(reflectionMaterial){hideFlags=HideFlags.DontSave};
   if(!occlusionMaterial)occlusionMaterial=new Material(reflectionMaterial){hideFlags=HideFlags.DontSave};
   pieceMaterial.CopyPropertiesFromMaterial(reflectionMaterial);pieceMaterial.SetInt("_StencilComp",6);
   occlusionMaterial.CopyPropertiesFromMaterial(reflectionMaterial);occlusionMaterial.SetInt("_StencilComp",8);occlusionMaterial.SetInt("_StencilWriteMask",128);occlusionMaterial.SetInt("_ColorMask",0);occlusionMaterial.SetFloat("_OcclusionPass",1);
  }
  ActiveProxyCount=ActiveDrawCount=0;
  foreach(var e in entries){
   if(!e.proxy)continue;e.proxy.enabled=false;if(e.mask)e.mask.enabled=false;
   if(!visible||!e.source||!e.source.enabled||!e.source.gameObject.activeInHierarchy||!e.anchor||!Allowed(e.source))continue;
   var sr=e.source as SpriteRenderer;
   Mesh mesh=sr?SpriteMesh(sr.sprite):e.sourceFilter?e.sourceFilter.sharedMesh:null;
   if(!mesh)continue;
   Vector2 offset=e.piece?pieceGroundOffset:e.offset;
   Vector3 anchor=e.anchor.TransformPoint(offset);
   if(e.tile||(e.piece&&useVisualFoot))anchor.y=e.source.bounds.min.y+e.anchor.TransformVector(offset).y;
   float blur=e.tile?tileBlurStrength:pieceBlurStrength;
   Vector2 imageOffset=GetImageOffset(e);
   Vector2 scale=e.tile?Vector2.one:reflectionScale;
   Matrix4x4 sourceMatrix=e.source.localToWorldMatrix;
   if(sr)sourceMatrix*=Matrix4x4.Scale(new Vector3(sr.flipX?-1:1,sr.flipY?-1:1,1));
   Bounds bounds=e.source.bounds;
   Vector3 center=bounds.center;
   center.x=anchor.x+(center.x-anchor.x)*scale.x+imageOffset.x;
   center.y=anchor.y+(center.y-anchor.y)*scale.y*(e.tile?1:-1)+imageOffset.y;
   bounds=new Bounds(center,new Vector3(bounds.size.x*Mathf.Abs(scale.x)+blur*2,bounds.size.y*Mathf.Abs(scale.y)+blur*2,Mathf.Max(.1f,bounds.size.z)));

   if(blur>0){if(e.soft==null)e.soft=new SoftMesh();e.filter.sharedMesh=e.soft.Update(mesh);}else e.filter.sharedMesh=mesh;
   e.source.GetSharedMaterials(e.materials);
   int count=mesh.subMeshCount;Material drawMaterial=e.tile?reflectionMaterial:pieceMaterial;
   if(e.proxyMaterials==null||e.proxyMaterials.Length!=count){e.proxyMaterials=new Material[count];for(int i=0;i<count;i++)e.proxyMaterials[i]=drawMaterial;e.proxy.sharedMaterials=e.proxyMaterials;}
   else if(count>0&&e.proxyMaterials[0]!=drawMaterial){for(int i=0;i<count;i++)e.proxyMaterials[i]=drawMaterial;e.proxy.sharedMaterials=e.proxyMaterials;}

   for(int i=0;i<count;i++){
    var mat=e.materials.Count>i?e.materials[i]:null;if(!mat)continue;
    var b=e.block;b.Clear();e.source.GetPropertyBlock(b);
    b.SetMatrix("_SourceToWorld",sourceMatrix);b.SetMatrix("_SurfaceInverse",floorInverse);
    b.SetVector("_Anchor",anchor);b.SetVector("_ReflectionTransform",new Vector4(imageOffset.x,imageOffset.y,scale.x,scale.y));
    b.SetVector("_SurfaceRect",floorRect);

    var sourceBounds=e.source.bounds;
    b.SetVector("_SourceBounds",new Vector4(sourceBounds.center.x,sourceBounds.min.y,sourceBounds.extents.x,sourceBounds.size.y));
    b.SetFloat("_TileMode",e.tile?1:0);
    b.SetFloat("_BlurRadius",blur);b.SetFloat("_DistanceFade",e.tile?tileFadeStrength:pieceFadeStrength);
    b.SetTexture("_FloorMask",floorMask);
    b.SetTexture("_MainTex",sr?sr.sprite.texture:mat.mainTexture?mat.mainTexture:Texture2D.whiteTexture);
    b.SetColor("_SourceColor",sr?sr.color:mat.HasProperty("_Color")?mat.GetColor("_Color"):Color.white);
    b.SetFloat("_VertexPma",e.skeleton&&e.skeleton.pmaVertexColors?1:0);
    b.SetFloat("_TexturePma",!sr&&(mat.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON")||(mat.HasProperty("_StraightAlphaInput")&&mat.GetFloat("_StraightAlphaInput")==0))?1:0);
    b.SetFloat("_Hue",mat.HasProperty("_Hue")?mat.GetFloat("_Hue"):0);
    b.SetFloat("_Saturation",mat.HasProperty("_Saturation")?mat.GetFloat("_Saturation"):1);
    b.SetFloat("_Brightness",mat.HasProperty("_Brightness")?mat.GetFloat("_Brightness"):1);
    if(!useMaterialAppearance){b.SetFloat("_ReflectionStrength",reflectionStrength);b.SetColor("_ReflectionTint",reflectionTint);b.SetFloat("_ReflectionFade",reflectionFade);}
    if(e.tile){b.SetFloat("_ReflectionStrength",tileReflectionStrength);b.SetFloat("_ReflectionFade",0);}
    else if(overridePieceStrength)b.SetFloat("_ReflectionStrength",pieceReflectionStrength);
    e.proxy.SetPropertyBlock(b,i);
    if(e.tile&&tileReflectionStrength>0){
     if(!e.mask){var maskObject=new GameObject("GlossyTileOcclusion"){hideFlags=HideFlags.DontSave,layer=gameObject.layer};maskObject.transform.SetParent(e.proxy.transform,false);e.maskFilter=maskObject.AddComponent<MeshFilter>();e.mask=maskObject.AddComponent<MeshRenderer>();e.mask.shadowCastingMode=ShadowCastingMode.Off;e.mask.receiveShadows=false;}
     e.maskFilter.sharedMesh=mesh;e.mask.sharedMaterial=occlusionMaterial;b.SetFloat("_BlurRadius",0);e.mask.SetPropertyBlock(b,0);e.mask.sortingLayerID=floorLayer;e.mask.sortingOrder=floorOrder;e.mask.bounds=bounds;e.mask.enabled=true;
    }
   }
   e.proxy.sortingLayerID=floorLayer;e.proxy.sortingOrder=floorOrder+(e.tile?2:1);
   e.proxy.bounds=bounds;e.proxy.enabled=true;ActiveProxyCount++;ActiveDrawCount+=count+(e.mask&&e.mask.enabled?1:0);
  }
 }
 Vector2 GetImageOffset(Entry e){
  Vector2 value=globalReflectionOffset+(e.tile?tileReflectionOffset+Vector2.down*Mathf.Max(0,tileDownwardOffset):reflectionOffset+pieceReflectionOffset+Vector2.down*floorDrop*2);
  if(individualReflectionOffsets!=null)foreach(var item in individualReflectionOffsets){if(item!=null&&item.target&&e.source.transform.IsChildOf(item.target)){value+=item.individualReflectionOffset;break;}}
  return value;
 }
 // BackgroundTile 좌표를 바닥 격자 기저로 변환합니다. 셀의 빈 곳과 다른 스프라이트는 마스크에서 제외합니다.
 void BuildFloor(){
  if(!receiverRoot||!receiverSprite){ReceiverCount=0;Release(floorMask);floorMask=null;return;}
  floorTiles.Clear();receiverRoot.GetComponentsInChildren(false,floorTiles);
  if(floorTiles.Count==0){ReceiverCount=0;Release(floorMask);floorMask=null;return;}
  int minX=int.MaxValue,minY=int.MaxValue,maxX=int.MinValue,maxY=int.MinValue;ReceiverCount=0;
  BackgroundTile origin=null,xTile=null,yTile=null;floorOrder=int.MinValue;
  foreach(var t in floorTiles){if(!origin||t.X<origin.X||(t.X==origin.X&&t.Y<origin.Y))origin=t;minX=Mathf.Min(minX,t.X);minY=Mathf.Min(minY,t.Y);maxX=Mathf.Max(maxX,t.X);maxY=Mathf.Max(maxY,t.Y);}
  foreach(var t in floorTiles){if(t.X==origin.X+1&&t.Y==origin.Y)xTile=t;if(t.X==origin.X&&t.Y==origin.Y+1)yTile=t;}
  if(!xTile||!yTile){ReceiverCount=0;Release(floorMask);floorMask=null;return;}
  frameOrigin=origin.transform;frameX=xTile.transform;frameY=yTile.transform;
  int width=maxX-minX+1,height=maxY-minY+1;
  if(width>4096||height>4096)return;
  if(!floorMask||floorMask.width!=width||floorMask.height!=height){Release(floorMask);floorMask=new Texture2D(width,height,TextureFormat.Alpha8,false,true){name="GlossyFloorMask",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave};}
  var pixels=new Color32[width*height];
  foreach(var t in floorTiles){var r=t.GetComponent<SpriteRenderer>();if(!r||!r.enabled||r.sprite!=receiverSprite)continue;pixels[(t.Y-minY)*width+t.X-minX]=new Color32(255,255,255,255);ReceiverCount++;floorLayer=r.sortingLayerID;floorOrder=Mathf.Max(floorOrder,r.sortingOrder+1);}
  floorMask.SetPixels32(pixels);floorMask.Apply(false,false);
  floorRect=new Vector4(minX-origin.X-.5f,minY-origin.Y-.5f,width,height);
 }
 bool Allowed(Renderer r){if((targetLayers.value&(1<<r.gameObject.layer))==0)return false;foreach(var x in excludeObjects)if(x==r)return false;return true;}
 bool InSourceScope(Transform source){
  if(!targetRoot||source.IsChildOf(targetRoot))return true;
  foreach(var root in candidateReflectionRoots)if(root&&source.IsChildOf(root))return true;
  return false;
 }
 void Discover(){
  for(int i=entries.Count-1;i>=0;i--)if(!entries[i].proxy||!entries[i].source){Release(entries[i].proxy?entries[i].proxy.gameObject:null);entries[i].soft?.Dispose();entries.RemoveAt(i);}
  wanted.Clear();
  candidateReflectionRoots.Clear();
  foreach(var controller in FindObjectsByType<EventSceneRecompositionCandidateController>(FindObjectsSortMode.None))
   if(controller.isActiveAndEnabled&&controller.gameObject.scene==gameObject.scene&&controller.ReflectionSourceRoot)
    candidateReflectionRoots.Add(controller.ReflectionSourceRoot);
  if(includePieces)foreach(var p in FindObjectsByType<Piece>(FindObjectsSortMode.None)){
   if(p.gameObject.scene!=gameObject.scene||!InSourceScope(p.transform))continue;
   var sr=p.GetComponent<SpriteRenderer>();if(sr)Add(sr,p.transform,Vector2.zero,true);
   var root=p.transform.Find("SpineVisualRoot");
   if(root)foreach(var skeleton in root.GetComponentsInChildren<SkeletonRenderer>()){
    var r=skeleton.GetComponent<MeshRenderer>();if(r)Add(r,p.transform,Vector2.zero,true);
   }
  }
  if(includeBoardTiles)foreach(var tile in FindObjectsByType<Tile>(FindObjectsSortMode.None)){
   if(tile.gameObject.scene!=gameObject.scene||!InSourceScope(tile.transform))continue;
   var r=tile.GetComponent<SpriteRenderer>();if(r)Add(r,tile.transform,Vector2.zero,false,true);
  }
  foreach(var o in includeObjects)if(o!=null&&o.renderer)Add(o.renderer,o.groundAnchor?o.groundAnchor:o.renderer.transform,o.groundOffset,false);
  for(int i=entries.Count-1;i>=0;i--)if(!entries[i].source||!wanted.Contains(entries[i].source)){Release(entries[i].proxy?entries[i].proxy.gameObject:null);entries[i].soft?.Dispose();entries.RemoveAt(i);}
 }
 void Add(Renderer r,Transform anchor,Vector2 offset,bool piece,bool tile=false){
  if(!Allowed(r)||!wanted.Add(r))return;
  foreach(var e in entries)if(e.source==r){e.anchor=anchor;e.offset=offset;e.piece=piece;e.tile=tile;return;}
  if(!(r is SpriteRenderer)&&!(r is MeshRenderer))return;
  var go=new GameObject("GlossyReflectionProxy"){hideFlags=HideFlags.DontSave,layer=gameObject.layer};go.transform.SetParent(transform,false);
  var filter=go.AddComponent<MeshFilter>();var proxy=go.AddComponent<MeshRenderer>();proxy.shadowCastingMode=ShadowCastingMode.Off;proxy.receiveShadows=false;proxy.lightProbeUsage=LightProbeUsage.Off;proxy.reflectionProbeUsage=ReflectionProbeUsage.Off;
  entries.Add(new Entry{source=r,anchor=anchor,offset=offset,piece=piece,tile=tile,filter=filter,proxy=proxy,sourceFilter=r.GetComponent<MeshFilter>(),skeleton=r.GetComponent<SkeletonRenderer>()});
 }
 Mesh SpriteMesh(Sprite sprite){
  if(!sprite)return null;if(spriteMeshes.TryGetValue(sprite,out var mesh))return mesh;
  var v=sprite.vertices;var points=new Vector3[v.Length];var colors=new Color[v.Length];for(int i=0;i<v.Length;i++){points[i]=v[i];colors[i]=Color.white;}
  var t=sprite.triangles;var indices=new int[t.Length];for(int i=0;i<t.Length;i++)indices[i]=t[i];
  mesh=new Mesh{name="GlossySpriteMesh",hideFlags=HideFlags.DontSave};mesh.vertices=points;mesh.uv=sprite.uv;mesh.colors=colors;mesh.triangles=indices;mesh.RecalculateBounds();spriteMeshes.Add(sprite,mesh);return mesh;
 }
 void OnDisable(){foreach(var e in entries){Release(e.proxy?e.proxy.gameObject:null);e.soft?.Dispose();}entries.Clear();Release(pieceMaterial);Release(occlusionMaterial);pieceMaterial=occlusionMaterial=null;foreach(var mesh in spriteMeshes.Values)Release(mesh);spriteMeshes.Clear();Release(floorMask);floorMask=null;ActiveProxyCount=ActiveDrawCount=0;}
 // 원본 UV를 유지하는 9점 가중 메시: Atlas 밖의 색을 읽지 않으며 서브메시별 Draw 수는 유지합니다.
 sealed class SoftMesh {
  readonly Mesh output=new Mesh{name="GlossySoftMesh",hideFlags=HideFlags.DontSave};
  readonly List<Vector3> sourceVertices=new List<Vector3>(), vertices=new List<Vector3>();
  readonly List<Vector2> sourceUV=new List<Vector2>(),uv=new List<Vector2>();
  readonly List<Color> sourceColors=new List<Color>(),colors=new List<Color>();
  readonly List<Vector3> taps=new List<Vector3>();
  readonly List<int> indices=new List<int>(),expanded=new List<int>();
  static readonly Vector3[] kernel={new Vector3(-1,-1,.0625f),new Vector3(1,-1,.0625f),new Vector3(-1,1,.0625f),new Vector3(1,1,.0625f),new Vector3(-1,0,.125f),new Vector3(1,0,.125f),new Vector3(0,-1,.125f),new Vector3(0,1,.125f),new Vector3(0,0,.25f)};
  public SoftMesh(){output.MarkDynamic();}
  public Mesh Update(Mesh source){
   source.GetVertices(sourceVertices);source.GetUVs(0,sourceUV);source.GetColors(sourceColors);
   vertices.Clear();uv.Clear();colors.Clear();taps.Clear();int count=sourceVertices.Count;
   foreach(var tap in kernel)for(int i=0;i<count;i++){vertices.Add(sourceVertices[i]);uv.Add(sourceUV[i]);colors.Add(sourceColors.Count==count?sourceColors[i]:Color.white);taps.Add(tap);}
   output.Clear();output.indexFormat=count*9>65535?IndexFormat.UInt32:IndexFormat.UInt16;
   output.SetVertices(vertices);output.SetUVs(0,uv);output.SetColors(colors);output.SetUVs(1,taps);output.subMeshCount=source.subMeshCount;
   for(int sub=0;sub<source.subMeshCount;sub++){source.GetIndices(indices,sub);expanded.Clear();for(int k=0;k<9;k++)foreach(var index in indices)expanded.Add(index+k*count);output.SetTriangles(expanded,sub,false);}
   output.bounds=source.bounds;return output;
  }
  public void Dispose(){Release(output);}
 }
 static void Release(Object obj){if(!obj)return;if(Application.isPlaying){if(obj is GameObject go)go.SetActive(false);Destroy(obj);}else DestroyImmediate(obj);}
}
