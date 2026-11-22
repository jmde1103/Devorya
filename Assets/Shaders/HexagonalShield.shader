Shader "Devorya/HexagonalShield"
{
    Properties
    {
        _ShieldColor("Shield Color",Color)=(.29,.67,1,1)
        _HighlightColor("Highlight Color",Color)=(.72,.91,1,1)
        _FlashColor("Flash Color",Color)=(1,1,1,1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull",Float)=2
        _SideOpacity("Hemisphere Opacity",Float)=1
        _Settings("Opacity / Edge / Glow / Idle",Vector)=(.035,.075,.25,.025)
        _Animation("Reveal / Break / Clock / Breaking",Vector)=(1,0,0,0)
        _Impact("Progress / Strength / Intensity",Vector)=(1,1,1,0)
        _HitPoint("Local Hit",Vector)=(0,0,1,0)
        _Pixel("Pixel Size",Vector)=(2,0,0,0)
        _Motion("Fragment Speed",Vector)=(.8,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull [_Cull]
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes {float3 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;float4 center:TEXCOORD1;};
            struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float4 effect:TEXCOORD1;float3 normalWS:TEXCOORD2;float3 positionWS:TEXCOORD3;};
            CBUFFER_START(UnityPerMaterial)
            float4 _ShieldColor,_HighlightColor,_FlashColor,_Settings,_Animation,_Impact,_HitPoint,_Pixel,_Motion;
            float _Cull,_SideOpacity;
            CBUFFER_END
            Varyings Vert(Attributes v)
            {
                Varyings o;
                // 셀별 난수는 한 번의 재생 동안 고정됩니다. 프레임별 깜빡임이 없습니다.
                float randomOrder=frac(sin(v.uv.y*127.1+_Motion.y*311.7)*43758.5453);
                float reveal=saturate((_Animation.x-randomOrder*.88)/.12);
                float delay=v.center.w*.22;
                float broken=saturate((_Animation.y-delay)/max(.01,1-delay));
                float3 center=v.center.xyz;
                float3 n=normalize(center);
                float3 axis=normalize(float3(n.y+.23,-n.x+.37,n.z+.51));
                float angle=broken*(2+v.uv.y*4);
                float3 p=(v.positionOS-center)*lerp(.7,1,reveal);
                p=p*cos(angle)+cross(axis,p)*sin(angle)+axis*dot(axis,p)*(1-cos(angle));
                p+=center+n*broken*_Motion.x*(.6+v.uv.y*.7);
                p.y-=broken*broken*.22;
                o.positionWS=TransformObjectToWorld(p);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                // 루트/부모 스케일을 보존하며 렌더 타깃의 픽셀 격자에 정렬합니다.
                if(_Pixel.x>.5) {
                    float2 grid=_ScaledScreenParams.xy/_Pixel.x;
                    float2 ndc=o.positionCS.xy/o.positionCS.w;
                    o.positionCS.xy=round(ndc*grid*.5)/(grid*.5)*o.positionCS.w;
                }
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                o.uv=v.uv;
                float distanceFromHit=acos(clamp(dot(n,normalize(_HitPoint.xyz)),-1,1))/3.14159265;
                o.effect=float4(reveal,broken,distanceFromHit,v.center.w);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                clip(i.effect.x-.001);
                float edge=step(1-_Settings.y,i.uv.x);
                float rim=pow(1-abs(dot(normalize(i.normalWS),GetWorldSpaceNormalizeViewDir(i.positionWS))),2);
                float wave=(1-smoothstep(.025,.10,abs(i.effect.z-_Impact.x*1.25)))*(1-_Impact.x)*_Impact.y;
                float flash=pow(1-_Impact.x,3)*_Impact.z;
                float breakingFlash=_Animation.w*(1-smoothstep(0,.18,_Animation.y));
                float spawnEdge=(1-i.effect.x)*.8;
                float brightness=1+sin(_Animation.z*2)*_Settings.w;
                float3 color=lerp(_ShieldColor.rgb,_HighlightColor.rgb,saturate(rim*.75+spawnEdge+wave));
                color=lerp(color,_FlashColor.rgb,saturate(flash+wave+breakingFlash));
                color*=brightness*(1+edge*_Settings.z*.35);
                float fill=_Settings.x;
                float alpha=lerp(fill,.55+rim*.35,edge);
                alpha+=rim*.045+wave*.1+flash*.07+breakingFlash*.1;
                alpha*=i.effect.x*(1-smoothstep(.45,1,i.effect.y))*_SideOpacity*_ShieldColor.a;
                return half4(color,saturate(alpha));
            }
            ENDHLSL
        }
    }
}
