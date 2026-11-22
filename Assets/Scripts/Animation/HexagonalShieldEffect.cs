using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class HexagonalShieldEffect : MonoBehaviour
{
    public enum ShieldState { [InspectorName("숨김")] Hidden, [InspectorName("생성")] Spawning,
        [InspectorName("유지")] Idle, [InspectorName("파괴")] Breaking }
    [Header("외형")]
    [Tooltip("모든 패널과 파편의 기본 색상입니다.")] public Color shieldColor = new Color(.29f,.67f,1f,1f);
    [Tooltip("외곽과 생성 선단의 강조 색상입니다.")] public Color highlightColor = new Color(.72f,.91f,1f,1f);
    [Tooltip("방어 성공과 파괴 순간의 반짝임 색상입니다.")] public Color flashColor = Color.white;
    [Range(0,1), Tooltip("패널 내부 면의 투명도. 테두리와 별도입니다.")] public float shieldOpacity=.035f;
    [Range(1,3), Tooltip("1: 42패널, 2: 162패널, 3: 642패널. 생성할 때만 메시를 준비합니다.")] public int hexagonDensity=1;
    [Range(.02f,.4f), Tooltip("패널 반경 대비 테두리 두께입니다.")] public float edgeThickness=.075f;
    [Range(0,1), Tooltip("블룸 없이 테두리 밝기만 조절합니다.")] public float glowIntensity=.25f;
    [Tooltip("화면 픽셀 격자에 꼭짓점을 정렬합니다.")] public bool pixelArtMode=true;
    [Range(1,6), Tooltip("렌더 타깃 기준 픽셀 격자 크기입니다. 카메라 줌에 맞춰 조절하세요.")] public float pixelSize=2;
    [Header("애니메이션")]
    [Min(.01f), Tooltip("무작위 패널 조립이 완성되는 시간입니다.")] public float spawnDuration=.45f;
    [Range(0,.1f), Tooltip("유지 중 밝기 변화의 크기입니다. 크기 자체는 변하지 않습니다.")] public float idleAnimationStrength=.025f;
    [Min(.01f), Tooltip("피격 반짝임과 표면 충격파 지속 시간입니다.")] public float hitFlashDuration=.2f;
    [Range(0,2), Tooltip("충돌 위치에서 표면을 따라 퍼지는 빛의 강도입니다.")] public float shockwaveStrength=1;
    [Min(.01f), Tooltip("연쇄 분리와 파편 페이드가 모두 끝나는 시간입니다.")] public float breakDuration=.5f;
    [Range(0,3), Tooltip("파괴 종료까지 파편이 이동할 로컬 거리의 배율입니다.")] public float fragmentSpeed=.8f;
    [Tooltip("활성화 시 자동 생성합니다. 풀 관리자가 직접 호출하면 해제하세요.")] public bool playOnEnable=true;
    [Tooltip("일시정지 중에도 미리보기를 재생할지 결정합니다.")] public bool useUnscaledTime=false;
    [Header("렌더링")]
    [Tooltip("정렬을 따라갈 Spine MeshRenderer 또는 SpriteRenderer입니다. 선택 사항입니다.")] public Renderer sortingReference;
    public string sortingLayerName="Piece";
    public int orderInLayer=0;
    [SerializeField] private MeshRenderer backSurface;
    [SerializeField] private MeshRenderer frontSurface;
    [SerializeField] private Mesh panelMesh;
    private Mesh ownedMesh;
    private MaterialPropertyBlock block;
    private ShieldState state;
    private float age,hitAge=100,clock,hitIntensity=1,breakReveal=1;
    private uint spawnSequence;
    private float revealSeed;
    private Vector3 hitPoint=Vector3.forward;
    public ShieldState State=>state;
    public bool IsVisible=>state!=ShieldState.Hidden;
    public Mesh PanelMesh=>ownedMesh!=null?ownedMesh:panelMesh;
    private static readonly int Colors=Shader.PropertyToID("_ShieldColor"), Highlight=Shader.PropertyToID("_HighlightColor"),
        Flash=Shader.PropertyToID("_FlashColor"), Settings=Shader.PropertyToID("_Settings"), Animation=Shader.PropertyToID("_Animation"),
        Impact=Shader.PropertyToID("_Impact"), HitPoint=Shader.PropertyToID("_HitPoint"), Pixel=Shader.PropertyToID("_Pixel"),
        Motion=Shader.PropertyToID("_Motion");
    private void OnEnable(){if(playOnEnable)PlaySpawn();else StopEffect();}
    private void OnDisable(){StopEffect();}
    private void ReleaseOwnedMesh(){if(ownedMesh==null)return;if(Application.isPlaying)Destroy(ownedMesh);else DestroyImmediate(ownedMesh);ownedMesh=null;}
    private void OnDestroy(){ReleaseOwnedMesh();}
    private void Prepare()
    {
        if(block==null)block=new MaterialPropertyBlock();
        if(frontSurface==null||backSurface==null)return;
        int expected=10*(1<<(2*Mathf.Clamp(hexagonDensity,1,3)))+2;
        if(PanelMesh==null||PanelMesh.vertexCount!=(expected*6-12)*6)
        {
            ReleaseOwnedMesh();
            ownedMesh=HexagonalShieldMesh.Build(hexagonDensity);
        }
        frontSurface.GetComponent<MeshFilter>().sharedMesh=PanelMesh;
        backSurface.GetComponent<MeshFilter>().sharedMesh=PanelMesh;
    }
    [ContextMenu("미리보기/생성")]
    public void PlaySpawn(){Prepare();spawnSequence++;revealSeed=(spawnSequence*0.754877666f)%1f;age=0;clock=0;hitAge=100;state=ShieldState.Spawning;Apply();}
    [ContextMenu("미리보기/방어 성공")]
    public void PlayHit(){PlayHit(transform.TransformPoint(Vector3.forward),1);}
    public void PlayHit(Vector3 worldPoint,float intensity=1)
    {
        if(state==ShieldState.Hidden||state==ShieldState.Breaking)return;
        hitPoint=transform.InverseTransformPoint(worldPoint).normalized;
        if(hitPoint.sqrMagnitude<.01f)hitPoint=Vector3.forward;
        hitIntensity=Mathf.Clamp(intensity,0,2);hitAge=0;Apply();
    }
    [ContextMenu("미리보기/파괴")]
    public void PlayBreak(){if(state==ShieldState.Hidden||state==ShieldState.Breaking)return;breakReveal=state==ShieldState.Spawning?Mathf.Clamp01(age/Mathf.Max(.01f,spawnDuration)):1;state=ShieldState.Breaking;age=0;hitAge=100;Apply();}
    [ContextMenu("미리보기/즉시 중단")]
    public void StopEffect(){state=ShieldState.Hidden;age=0;hitAge=100;SetVisible(false);}
    [ContextMenu("미리보기/초기화")]
    public void ResetEffect(){StopEffect();clock=0;hitPoint=Vector3.forward;}
    public void SetColor(Color color){shieldColor=color;highlightColor=Color.Lerp(color,Color.white,.65f);Apply();}
    // Editor 미리보기에서도 같은 상태 머신을 사용합니다. 게임에서는 Update만 호출합니다.
    public void Advance(float delta)
    {
        if(state==ShieldState.Hidden)return;
        delta=Mathf.Max(0,delta);age+=delta;clock+=delta;hitAge+=delta;
        if(state==ShieldState.Spawning&&age>=Mathf.Max(.01f,spawnDuration))state=ShieldState.Idle;
        if(state==ShieldState.Breaking&&age>=Mathf.Max(.01f,breakDuration)){StopEffect();return;}
        Apply();
    }
    private void Update(){Advance(useUnscaledTime?Time.unscaledDeltaTime:Time.deltaTime);}
    private void LateUpdate(){if(IsVisible)Apply();}
    private void SetVisible(bool visible){if(frontSurface!=null)frontSurface.enabled=visible;if(backSurface!=null)backSurface.enabled=visible;}
    private void Apply()
    {
        if(block==null||frontSurface==null||backSurface==null)return;
        SetVisible(IsVisible);
        float reveal=state==ShieldState.Spawning?Mathf.Clamp01(age/Mathf.Max(.01f,spawnDuration)):1;
        if(state==ShieldState.Breaking)reveal=breakReveal;
        float breaking=state==ShieldState.Breaking?Mathf.Clamp01(age/Mathf.Max(.01f,breakDuration)):0;
        block.SetColor(Colors,shieldColor);block.SetColor(Highlight,highlightColor);block.SetColor(Flash,flashColor);
        block.SetVector(Settings,new Vector4(shieldOpacity,edgeThickness,glowIntensity,idleAnimationStrength));
        block.SetVector(Animation,new Vector4(reveal,breaking,clock,state==ShieldState.Breaking?1:0));
        block.SetVector(Impact,new Vector4(Mathf.Clamp01(hitAge/Mathf.Max(.01f,hitFlashDuration)),shockwaveStrength,hitIntensity,0));
        block.SetVector(HitPoint,hitPoint);block.SetVector(Pixel,new Vector4(pixelArtMode?pixelSize:0,0,0,0));
        block.SetVector(Motion,new Vector4(fragmentSpeed,revealSeed,0,0));
        frontSurface.SetPropertyBlock(block);backSurface.SetPropertyBlock(block);
        int layer=sortingReference!=null?sortingReference.sortingLayerID:SortingLayer.NameToID(sortingLayerName);
        int order=sortingReference!=null?sortingReference.sortingOrder:orderInLayer;
        backSurface.sortingLayerID=frontSurface.sortingLayerID=layer;
        backSurface.sortingOrder=order-1;frontSurface.sortingOrder=order+1;
    }
    public void Configure(Mesh mesh,MeshRenderer back,MeshRenderer front){panelMesh=mesh;backSurface=back;frontSurface=front;}
}
