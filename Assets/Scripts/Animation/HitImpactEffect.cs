using System;
using UnityEngine;

/// <summary>독립 월드 좌표 타격 연출. 원본 기물/전투 판정에는 접근하지 않습니다.</summary>
[DisallowMultipleComponent]
public sealed partial class HitImpactEffect : MonoBehaviour
{
    public enum FinishMode { [InspectorName("비활성화 / 풀 반납")] Disable, [InspectorName("삭제")] Destroy, [InspectorName("렌더러만 숨김")] Hide }
    [Header("독립 색상 / 알파")]
    public Color burstColor=Color.white;
    public Color coreColor=Color.black;
    public Color accentColor=new Color(0,0,0,.8f);
    [Tooltip("밝은 바닥에서 흰 가시를 구분하는 1픽셀 외곽선입니다.")] public bool showOutline=true;
    [Header("재생")]
    [Min(.02f)] public float duration=.25f;
    [Range(.05f,.8f)] public float peakTime=.3f;
    [Range(.01f,1)] public float initialScale=.24f;
    [Range(1,2)] public float endScale=1.18f;
    [Range(.1f,4)] public float fadePower=1.45f;
    [Tooltip("전체 재생 동안 추가 회전하는 각도. 음수는 시계 방향입니다.")] public float rotationDegrees=12;
    public bool playOnEnable=true;
    public FinishMode finishMode=FinishMode.Disable;
    [Header("프리팹 레이어 연결")]
    public SpriteRenderer burst,core,outline;
    public SpriteRenderer[] fragments=new SpriteRenderer[0];
    public bool IsPlaying {get;private set;}
    public float Progress => Mathf.Clamp01(age/Mathf.Max(.02f,duration));
    public event Action<HitImpactEffect> Completed;
    float age,playScale=1,angle;
    Color activeBurst,activeCore,activeAccent;
    bool prepared,starting;
    Vector3[] fragmentPositions,fragmentScales;
    Vector3 burstScale,coreScale,outlineScale;
    Quaternion burstRotation,coreRotation,outlineRotation;

    void Awake(){Prepare();}
    void OnEnable(){if(playOnEnable&&!starting)Play(transform.position);}
    void OnDisable(){Stop();}
    void Update(){Advance(Time.deltaTime);}
    void Prepare(){
        if(prepared)return;prepared=true;
        if(burst){burstScale=burst.transform.localScale;burstRotation=burst.transform.localRotation;}
        if(core){coreScale=core.transform.localScale;coreRotation=core.transform.localRotation;}
        if(outline){outlineScale=outline.transform.localScale;outlineRotation=outline.transform.localRotation;}
        fragmentPositions=new Vector3[fragments.Length];fragmentScales=new Vector3[fragments.Length];
        for(int i=0;i<fragments.Length;i++)if(fragments[i]){fragmentPositions[i]=fragments[i].transform.localPosition;fragmentScales[i]=fragments[i].transform.localScale;}
    }
    /// <summary>월드 좌표에서 재생. Root Transform Scale은 변경하지 않고 자식에 배율만 적용합니다.</summary>
    public void Play(Vector3 hitWorldPosition,float scale=1,Color? spikeColor=null,Color? centerColor=null,float directionDegrees=0,Color? outlineColor=null){
        Prepare();starting=true;gameObject.SetActive(true);starting=false;
        transform.position=hitWorldPosition;playScale=Mathf.Max(.001f,scale);angle=directionDegrees;
        activeBurst=spikeColor??burstColor;activeCore=centerColor??coreColor;activeAccent=outlineColor??(luminous&&spikeColor.HasValue?new Color(spikeColor.Value.r*.65f,spikeColor.Value.g*.65f,spikeColor.Value.b*.65f,spikeColor.Value.a):accentColor);
        StopLuminous();age=0;IsPlaying=true;if(luminous)StartLuminous();Apply();
    }
    public static HitImpactEffect Spawn(HitImpactEffect prefab,Vector3 hitWorldPosition,float scale=1,Color? spikeColor=null,Color? centerColor=null,float directionDegrees=0){
        if(!prefab)return null;
        var effect=Instantiate(prefab,hitWorldPosition,prefab.transform.rotation);
        effect.finishMode=FinishMode.Destroy;effect.Play(hitWorldPosition,scale,spikeColor,centerColor,directionDegrees);return effect;
    }
    // Inspector 미리보기와 테스트에서도 동일한 시간 계산을 사용합니다.
    public void Advance(float seconds){
        if(!IsPlaying)return;if(luminous){AdvanceLuminous(seconds);return;}age+=Mathf.Max(0,seconds);
        if(age>=Mathf.Max(.02f,duration)){
            Stop();if(Application.isPlaying){if(finishMode==FinishMode.Disable)gameObject.SetActive(false);else if(finishMode==FinishMode.Destroy)Destroy(gameObject);}
            Completed?.Invoke(this);return;
        }
        Apply();
    }
    public void Stop(){StopLuminous();IsPlaying=false;SetVisible(burst,false);SetVisible(core,false);SetVisible(outline,false);foreach(var r in fragments)SetVisible(r,false);}
    static void SetVisible(SpriteRenderer r,bool value){if(r)r.enabled=value;}
    static Color Alpha(Color c,float a){c.a*=a;return c;}
    void Apply(){
        if(luminous){ApplyLuminous();return;}
        float t=Progress,peak=Mathf.Clamp(peakTime,.05f,.8f);
        float expansion=t<peak?Mathf.Lerp(initialScale,1,1-Mathf.Pow(1-t/peak,3)):Mathf.Lerp(1,endScale,(t-peak)/(1-peak));
        float fade=t<=peak?1:Mathf.Pow(1-(t-peak)/(1-peak),Mathf.Max(.1f,fadePower));
        var rotation=Quaternion.Euler(0,0,angle+rotationDegrees*t);
        Layer(burst,burstScale*expansion*playScale,rotation*burstRotation,Alpha(activeBurst,fade));
        Layer(outline,outlineScale*expansion*playScale,rotation*outlineRotation,Alpha(activeAccent,showOutline?fade:0));
        Layer(core,coreScale*expansion*playScale*Mathf.Lerp(1,.6f,Mathf.InverseLerp(peak,1,t)),rotation*coreRotation,Alpha(activeCore,fade));
        for(int i=0;i<fragments.Length;i++)if(fragments[i]){
            var r=fragments[i];r.transform.localPosition=rotation*(fragmentPositions[i]*playScale*Mathf.Lerp(.55f,1.35f,t));
            r.transform.localScale=fragmentScales[i]*playScale;
            r.color=Alpha(activeBurst,t<.18f?0:fade*.75f);r.enabled=r.color.a>0;
        }
    }
    static void Layer(SpriteRenderer r,Vector3 scale,Quaternion rotation,Color color){if(!r)return;r.transform.localScale=scale;r.transform.localRotation=rotation;r.color=color;r.enabled=color.a>0;}
}
