using UnityEngine;

public sealed partial class HitImpactEffect
{
    [Header("V2 발광 / 파티클")]
    public bool luminous=true;
    [Range(4,16)] public int streakCount=9;
    [Range(4,32)] public int sparkCount=18;
    [Range(0,12)] public int emberCount=6;
    [Range(.4f,2)] public float spread=1;
    [Range(0,2)] public float haloStrength=.65f;
    public Transform luminousRoot;
    public SpriteRenderer impactFlash,softHalo,shockwaveRing,shockwaveGlow;
    public ParticleSystem radialStreaks,sparkBurst,emberAfterglow;
    Vector3 luminousScale=Vector3.one;
    bool luminousPrepared;
    public int LiveParticleCount => (radialStreaks?radialStreaks.particleCount:0)+(sparkBurst?sparkBurst.particleCount:0)+(emberAfterglow?emberAfterglow.particleCount:0);
    void StartLuminous(){
        if(!luminousPrepared&&luminousRoot){luminousScale=luminousRoot.localScale;luminousPrepared=true;}
        SetVisible(burst,false);SetVisible(core,false);SetVisible(outline,false);foreach(var r in fragments)SetVisible(r,false);
        if(luminousRoot){luminousRoot.localScale=luminousScale*playScale;luminousRoot.localRotation=Quaternion.Euler(0,0,angle);}
        float time=Mathf.Max(.15f,duration)/.48f;
        StartParticles(radialStreaks,streakCount,0,.12f*time,.24f*time,2.2f/time,4.5f/time,.18f,.40f);
        StartParticles(sparkBurst,sparkCount,.015f*time,.16f*time,.32f*time,1.5f/time,4.2f/time,.035f,.09f);
        StartParticles(emberAfterglow,emberCount,.09f*time,.22f*time,.36f*time,.5f/time,1.4f/time,.025f,.055f);
    }
    void StartParticles(ParticleSystem ps,int count,float delay,float lifeMin,float lifeMax,float speedMin,float speedMax,float sizeMin,float sizeMax){
        if(!ps)return;ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.useAutoRandomSeed=false;ps.randomSeed=(uint)Random.Range(1,int.MaxValue);
        var main=ps.main;main.duration=Mathf.Max(.15f,duration);main.startLifetime=new ParticleSystem.MinMaxCurve(lifeMin,lifeMax);main.startSpeed=new ParticleSystem.MinMaxCurve(speedMin*spread,speedMax*spread);main.startSize=new ParticleSystem.MinMaxCurve(sizeMin,sizeMax);main.startColor=Color.white;
        var emission=ps.emission;emission.enabled=true;emission.rateOverTime=0;emission.SetBursts(new[]{new ParticleSystem.Burst(delay,(short)count)});
        var color=ps.colorOverLifetime;color.enabled=true;
        var warm=Color.Lerp(activeBurst,activeAccent,.65f);var hot=Color.Lerp(activeBurst,activeCore,.6f);
        var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(hot,0),new GradientColorKey(Color.Lerp(activeBurst,activeCore,.35f),.40f),new GradientColorKey(warm,1)},new[]{new GradientAlphaKey(activeBurst.a,0),new GradientAlphaKey(activeBurst.a*.9f,.35f),new GradientAlphaKey(0,1)});color.color=gradient;
        ps.Simulate(0,false,true);ps.Play(false);ps.Pause(false);
    }
    void AdvanceLuminous(float seconds){
        float step=Mathf.Max(0,seconds);age+=step;
        Simulate(radialStreaks,step);Simulate(sparkBurst,step);Simulate(emberAfterglow,step);
        if(age>=Mathf.Max(.15f,duration)&&LiveParticleCount==0){Stop();if(Application.isPlaying){if(finishMode==FinishMode.Disable)gameObject.SetActive(false);else if(finishMode==FinishMode.Destroy)Destroy(gameObject);}Completed?.Invoke(this);return;}
        ApplyLuminous();
    }
    static void Simulate(ParticleSystem ps,float seconds){if(ps){ps.Simulate(seconds,false,false,true);ps.Pause(false);}}
    void StopLuminous(){
        foreach(var ps in new[]{radialStreaks,sparkBurst,emberAfterglow})if(ps)ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        SetVisible(impactFlash,false);SetVisible(softHalo,false);SetVisible(shockwaveRing,false);SetVisible(shockwaveGlow,false);
    }
    void ApplyLuminous(){
        float t=age/Mathf.Max(.15f,duration)*.48f;
        float flashAlpha=Mathf.Pow(Mathf.Clamp01(1-t/.12f),1.2f);
        float flashSize=Mathf.Lerp(.8f,.22f,Mathf.Clamp01(t/.12f));
        LuminousLayer(impactFlash,flashSize,Alpha(activeCore,flashAlpha),rotationDegrees*t/.48f);
        float haloAlpha=Mathf.Pow(Mathf.Clamp01(1-t/.32f),2)*haloStrength;
        LuminousLayer(softHalo,Mathf.Lerp(.6f,1.3f,Mathf.Clamp01(t/.25f)),Alpha(activeBurst,haloAlpha),0);
        float ringT=Mathf.Clamp01((t-.018f)/.20f),ringSize=Mathf.Lerp(.25f,1.8f,1-Mathf.Pow(1-ringT,2));
        float ringAlpha=t<.018f?0:Mathf.Pow(1-ringT,1.8f)*.8f;
        LuminousLayer(shockwaveRing,ringSize,Alpha(Color.Lerp(activeBurst,activeAccent,.35f),ringAlpha),0);
        LuminousLayer(shockwaveGlow,ringSize*1.015f,Alpha(activeBurst,ringAlpha*.65f),0);
    }
    static MaterialPropertyBlock luminousProperties;
    static void LuminousLayer(SpriteRenderer r,float size,Color tint,float rotation){if(!r)return;r.transform.localScale=new Vector3(size,size,1);r.transform.localRotation=Quaternion.Euler(0,0,rotation);r.color=tint;if(luminousProperties==null)luminousProperties=new MaterialPropertyBlock();luminousProperties.Clear();luminousProperties.SetColor("_EffectTint",tint);luminousProperties.SetFloat("_UseEffectTint",1);r.SetPropertyBlock(luminousProperties);r.enabled=tint.a>.001f;}
}
