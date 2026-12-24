// 亮而发白的灰绿天空。地平线颜色直接取雾色，远楼能化进天里。
Shader "DarkWoods/HypnosRuins/Sky"
{
    Properties
    {
        [NoScaleOffset]_NoiseMap("噪声",2D)="gray"{}
        _Top("天顶",Color)=(.42,.53,.55,1)
        _Mid("半空",Color)=(.70,.77,.74,1)
        _Cloud("云亮部",Color)=(.96,.98,.92,1)
        _CloudDark("云暗部",Color)=(.50,.58,.58,1)
        _Cover("云量",Range(0,1))=.6
        _Exposure("亮度",Range(0,3))=1
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vs
            #pragma fragment fs
            #include "RuinsCore.hlsl"
            TEXTURE2D(_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _Top,_Mid,_Cloud,_CloudDark;
            half _Cover,_Exposure;
            CBUFFER_END
            struct A{float4 pos:POSITION;};struct V{float4 cs:SV_POSITION;float3 d:TEXCOORD0;};
            V vs(A a){V o;o.cs=TransformObjectToHClip(a.pos.xyz);o.d=a.pos.xyz;return o;}
            #define N(p) SAMPLE_TEXTURE2D_LOD(_NoiseMap,sampler_LinearRepeat,p,0)
            half4 fs(V i):SV_Target
            {
                float3 d=normalize(i.d);
                half3 fog=RuinHazeTint(d);
                float y=saturate(d.y);
                half3 c=lerp(_Mid.rgb,_Top.rgb,smoothstep(.12,.85,y));
                float2 p=d.xz/(d.y+.22);
                float t=_Time.y*.0009;
                half a=N(p*.031+t).r*.60+N(p.yx*.067-t).r*.28+N(p*.16+t*2).a*.12;
                half a2=N((p+_MainLightPosition.xz*.7)*.031+t).r*.60+N((p+_MainLightPosition.xz*.7).yx*.067-t).r*.40;
                half m=smoothstep(1-_Cover-.34,1-_Cover+.42,a);
                half lit=saturate(.62+(a-a2)*1.5);
                half s=saturate(dot(d,_MainLightPosition.xyz));
                half3 cl=lerp(_CloudDark.rgb,_Cloud.rgb,saturate(lit+pow(s,5)*.5));
                c=lerp(c,cl,m*.86);
                c+=half3(1,.95,.80)*(pow(s,9)*.22+pow(s,90)*.55+pow(s,1400)*4);
                half horizon=exp(-y*6.5);
                c=lerp(c,fog,saturate(horizon*1.06+.10));
                if(d.y<0)c=fog;
                return half4(c*_Exposure,1);
            }
            ENDHLSL
        }
    }
}
