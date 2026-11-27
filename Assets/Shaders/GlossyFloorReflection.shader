Shader "Devorya/GlossyFloorReflection"
{
 Properties {
  [HideInInspector] _StencilComp("Stencil Compare",Float)=8
  [HideInInspector] _StencilWriteMask("Stencil Write Mask",Float)=0
  [HideInInspector] _ColorMask("Color Mask",Float)=15
  [HideInInspector] _OcclusionPass("Occlusion Pass",Float)=0
  _MainTex("Source Texture",2D)="white"{}
  _ReflectionStrength("Reflection Strength",Range(0,1))=0.6
  _ReflectionTint("Reflection Tint",Color)=(1,1,1,1)
  _ReflectionFade("Reflection Fade",Range(0,1))=0
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Blend SrcAlpha OneMinusSrcAlpha
  ZWrite Off Cull Off
  Pass {
   Tags {"LightMode"="Universal2D"}
   ColorMask [_ColorMask]
   Stencil { Ref 128 ReadMask 128 WriteMask [_StencilWriteMask] Comp [_StencilComp] Pass Replace }
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_FloorMask); SAMPLER(sampler_FloorMask);
   CBUFFER_START(UnityPerMaterial)
   float4x4 _SourceToWorld, _SurfaceInverse;
   float4 _Anchor, _ReflectionTransform, _SurfaceRect, _Diamond, _SourceColor, _ReflectionTint, _SourceBounds;
   float _OcclusionPass;
   float _TileMode, _BlurRadius, _DistanceFade;
   float _ReflectionStrength, _ReflectionFade, _TexturePma, _VertexPma, _Hue, _Saturation, _Brightness;
   CBUFFER_END
   struct A {float3 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float3 tap:TEXCOORD1;};
   struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float2 surface:TEXCOORD1;float4 color:COLOR;float height:TEXCOORD2;float2 source:TEXCOORD3;float weight:TEXCOORD4;float2 reflectedWorld:TEXCOORD5;};
   V Vert(A i) {
    V o;float3 world=mul(_SourceToWorld,float4(i.vertex,1)).xyz;
    o.height=abs(world.y-_Anchor.y);
    o.source=world.xy;o.weight=_BlurRadius>0?i.tap.z:1;
    world.xy=_Anchor.xy+(world.xy-_Anchor.xy)*float2(_ReflectionTransform.z,_ReflectionTransform.w*(_TileMode>.5?1:-1))+_ReflectionTransform.xy;
    world.xy+=i.tap.xy*_BlurRadius;
    o.reflectedWorld=world.xy;o.pos=TransformWorldToHClip(world);o.uv=i.uv;o.color=i.color;
    float2 local=mul(_SurfaceInverse,float4(world,1)).xy;
    o.surface=(local-_SurfaceRect.xy)/_SurfaceRect.zw;
    return o;
   }
   float3 RgbToHsv(float3 c){float4 k=float4(0,-1.0/3.0,2.0/3.0,-1);float4 p=lerp(float4(c.bg,k.wz),float4(c.gb,k.xy),step(c.b,c.g));float4 q=lerp(float4(p.xyw,c.r),float4(c.r,p.yzx),step(p.x,c.r));float d=q.x-min(q.w,q.y);return float3(abs(q.z+(q.w-q.y)/(6*d+1e-10)),d/(q.x+1e-10),q.x);}
   float3 HsvToRgb(float3 c){float3 p=abs(frac(c.xxx+float3(1,2.0/3.0,1.0/3.0))*6-3);return saturate(c.z)*lerp(1,saturate(p-1),saturate(c.y));}
   half4 Frag(V i):SV_Target {
    clip(i.surface);clip(1-i.surface);clip(SAMPLE_TEXTURE2D(_FloorMask,sampler_FloorMask,i.surface).a-.5);
    half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
    if(_TexturePma>0.5)c.rgb/=max(c.a,.001);
    half4 v=i.color;if(_VertexPma>0.5)v.rgb/=max(v.a,.001);
    c*=v*_SourceColor;
    if(_OcclusionPass>.5){clip(c.a-.1);return 0;}
    float3 hsv=RgbToHsv(c.rgb);hsv.x+=_Hue;hsv.y*=_Saturation;hsv.z*=_Brightness;c.rgb=HsvToRgb(hsv);
    c.rgb*=_ReflectionTint.rgb;
    c.a*=_ReflectionStrength*_ReflectionTint.a*(1-_ReflectionFade*saturate(i.height));
    float distance=_TileMode>.5?saturate((_SourceBounds.y+_SourceBounds.w-i.source.y)/max(_SourceBounds.w,.0001)):saturate(i.height/max(_SourceBounds.w,.0001));
    c.a*=lerp(1,1-smoothstep(0,1,distance),_DistanceFade);
    // 가중 알파 누적으로 투명 가장자리를 부드럽게 합성합니다. RGB는 검정 배경과 섞지 않습니다.
    c.a=1-pow(max(1-c.a,.001),i.weight);
    return c;
   }
   ENDHLSL
  }
 }
}
