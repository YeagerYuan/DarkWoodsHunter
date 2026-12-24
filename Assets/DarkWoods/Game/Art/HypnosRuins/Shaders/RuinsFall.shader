// 从楼板边和管口落下来的水：竖向水丝、边缘散开、落点淡出。
Shader "DarkWoods/HypnosRuins/Fall"
{
    Properties
    {
        [NoScaleOffset]_NoiseMap("噪声",2D)="gray"{}
        _BaseColor("颜色",Color)=(.86,.90,.84,1)
        _Speed("下落速度",Float)=1
        _Density("水量",Range(0,1))=.6
        _Soft("贴物淡出（米）",Float)=.5
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent"}
        Pass
        {
            Tags{"LightMode"="UniversalForward"}
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vs
            #pragma fragment fs
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "RuinsCore.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;float _Speed,_Density,_Soft;
            CBUFFER_END
            struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;half4 col:COLOR;};struct V{float4 cs:SV_POSITION;float3 ws:TEXCOORD0;float2 uv:TEXCOORD1;half4 col:TEXCOORD2;};
            V vs(A a){V o;o.ws=TransformObjectToWorld(a.pos.xyz);o.cs=TransformWorldToHClip(o.ws);o.uv=a.uv;o.col=a.col;return o;}
            half4 fs(V i):SV_Target
            {
                float t=_Time.y*_Speed;
                half u=i.col.r,f=i.col.g;
                half n1=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,float2(i.uv.x*.43,i.uv.y*.035-t*.30)).r;
                half n2=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,float2(i.uv.x*1.15+.31,i.uv.y*.08-t*.62)).g;
                half n3=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,float2(i.uv.x*2.7+.7,i.uv.y*.05-t*.45)).r;
                half fray=(n1-.5)*.30+(n2-.5)*.16;
                half edge=smoothstep(0,.20,u+fray)*smoothstep(0,.20,1-u-fray);
                half s=n1*.40+n2*.35+n3*.35;
                half thin=lerp(0,.10,f);
                half a=edge*smoothstep(.62-_Density*.40+thin,.92-_Density*.28+thin,s);
                a=saturate(a+edge*.20*_Density);
                float self=LinearEyeDepth(i.ws,UNITY_MATRIX_V);
                float z=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.cs)),_ZBufferParams);
                a*=saturate((z-self)/_Soft)*saturate((self-.3)/1.2)*smoothstep(0,.05,f)*lerp(1,.82,f);
                Light m=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 dir=normalize(i.ws-_WorldSpaceCameraPos);
                half back=pow(saturate(dot(dir,m.direction)),3);
                half3 c=_BaseColor.rgb*(SampleSH(half3(0,1,0))*.42+m.color*m.shadowAttenuation*(.16+.5*back))*(.75+.5*s);
                return half4(RuinAir(c,i.ws),a*_BaseColor.a);
            }
            ENDHLSL
        }
    }
}
