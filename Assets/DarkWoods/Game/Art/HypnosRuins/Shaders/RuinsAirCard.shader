// 低雾片和光束：靠近镜头、贴近物体、到边缘都会自己淡掉。
Shader "DarkWoods/HypnosRuins/AirCard"
{
    Properties
    {
        [NoScaleOffset]_NoiseMap("噪声",2D)="gray"{}
        [HDR]_BaseColor("颜色",Color)=(1,1,1,.4)
        _Scale("噪声比例",Float)=.05
        _Speed("飘动",Float)=.01
        _Soft("贴物淡出（米）",Float)=3
        _Near("近处淡出（米）",Float)=6
        [Toggle]_Beam("光束",Float)=0
        [Enum(UnityEngine.Rendering.BlendMode)]_Dst("混合",Float)=10
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent"}
        Pass
        {
            Tags{"LightMode"="UniversalForward"}
            Cull Off ZWrite Off Blend SrcAlpha [_Dst]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vs
            #pragma fragment fs
            #include "RuinsCore.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;float _Scale,_Speed,_Soft,_Near,_Beam,_Dst;
            CBUFFER_END
            struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;half4 col:COLOR;};struct V{float4 cs:SV_POSITION;float3 ws:TEXCOORD0;float2 uv:TEXCOORD1;half4 col:TEXCOORD2;};
            V vs(A a){V o;o.ws=TransformObjectToWorld(a.pos.xyz);o.cs=TransformWorldToHClip(o.ws);o.uv=a.uv;o.col=a.col;return o;}
            half4 fs(V i):SV_Target
            {
                float self=LinearEyeDepth(i.ws,UNITY_MATRIX_V);
                float z=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.cs)),_ZBufferParams);
                half a=saturate((z-self)/_Soft)*saturate((self-.5)/_Near);
                half2 e=i.uv*2-1;
                float t=_Time.y*_Speed;
                half n=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,(i.ws.xz+i.ws.y*.6)*_Scale+float2(t,t*.6)).r;
                if(_Beam>.5)
                {
                    half n2=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,float2(i.uv.x*1.7+t,t*.3)).a;
                    a*=pow(saturate(1-e.x*e.x),1.6)*smoothstep(0,.12,i.uv.y)*pow(saturate(i.uv.y),1.1)*(.35+.9*n2)*(.6+.6*n);
                }
                else a*=pow(saturate(1-dot(e,e)),1.4)*smoothstep(.15,.85,n);
                half3 c=_Beam>.5?_BaseColor.rgb:RuinHazeTint(normalize(i.ws-_WorldSpaceCameraPos))*_BaseColor.rgb;
                return half4(c,saturate(a*_BaseColor.a*i.col.a));
            }
            ENDHLSL
        }
    }
}
