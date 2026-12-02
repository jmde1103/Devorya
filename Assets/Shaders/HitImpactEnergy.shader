Shader "Devorya/HitImpactEnergy" {
 Properties { [HideInInspector] _EffectTint("Effect Tint",Color)=(1,1,1,1) [HideInInspector] _UseEffectTint("Use Effect Tint",Float)=0  [PerRendererData] _MainTex("Texture",2D)="white"{} _Intensity("Intensity",Range(0,6))=1.5 [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination Blend",Float)=10 }
 SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
 Cull Off ZWrite Off ZTest LEqual Blend One [_DstBlend]
 Pass {
 Tags {"LightMode"="Universal2D"}
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct Attributes {float4 positionOS:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
 CBUFFER_START(UnityPerMaterial)
 float4 _MainTex_ST;half _Intensity; half4 _EffectTint; float _UseEffectTint;
 CBUFFER_END
 Varyings vert(Attributes v){Varyings o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.uv=v.uv;o.color=lerp(v.color,_EffectTint,_UseEffectTint);return o;}
 half4 frag(Varyings i):SV_Target{half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);half alpha=tex.a*i.color.a;return half4(tex.rgb*i.color.rgb*_Intensity*alpha,alpha);}
 ENDHLSL
 }
 }
}
