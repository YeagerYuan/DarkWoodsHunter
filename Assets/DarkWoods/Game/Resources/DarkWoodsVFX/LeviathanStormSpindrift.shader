Shader "DarkWoods/HypnosRuins/LeviathanStormSpindrift"
{
    Properties
    {
        [NoScaleOffset]_CloudNoise("Noise",2D)="gray"{}
        _Harbour("Port shoreline",Float)=0
        _Squall("Storm",Range(0,1))=1
        _Lightning("Cloud flash",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-44" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LeviathanStormWater.hlsl"
            TEXTURE2D(_CloudNoise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Lightning;
                float _Harbour,_Squall;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float2 uv:TEXCOORD0; float2 mist:TEXCOORD1; half2 fade:TEXCOORD2; };
            V vert(float3 seed:POSITION,float2 uv:TEXCOORD0)
            {
                float side=seed.x<.5?-1:1;
                float z=lerp(-44,49,seed.y);
                float2 start=float2(side*(HullBeam(z)+.26),z);
                float crest=WaveField(start).x;
                float force=smoothstep(-.24,1.14,crest);
                float t=frac(_Time.y*(.89+seed.x*.26)+seed.z);
                float q=frac(dot(seed,float3(31.64,17.53,56.34)));
                float mist=step(.73,q);
                float h=WaveHeight(crest,.26,1,_Squall);
                float height=(.34+1.53*force)*(.55+.6*seed.z);
                // 浪尖打舷后溅回海面；细雾被风吹向靠岸一侧。
                float2 path=start+float2(side*(.74+seed.z*1.53),.48-seed.z)*t
                    -float2(.912,.409)*t*t*(.51+mist*1.9);
                float3 p=float3(path.x,h+4*t*(1-t)*height,path.y);
                float2 disc=uv*2-1;
                float size=lerp(.035+.067*q,.28+t*.73,mist);
                float3 w=TransformObjectToWorld(p);
                w+=size*(disc.x*UNITY_MATRIX_V[0].xyz+disc.y*UNITY_MATRIX_V[1].xyz*lerp(1.9,.72,mist));
                float age=smoothstep(0,.15,t)*(1-smoothstep(.54,1,t));
                float shelter=lerp(1,.49,_Harbour*step(0,-side));
                V o;
                o.cs=TransformWorldToHClip(w);
                o.uv=disc;
                o.mist=(seed.yz*256+disc*4+t*float2(1,-4))/256;
                o.fade=half2(age*_Squall*shelter*(.11+.89*force)*lerp(.65,.16,mist),mist);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half grain=SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,i.mist).r;
                half mask=saturate(1-dot(i.uv,i.uv))*lerp(1,saturate(grain*1.58-.29),i.fade.y);
                return half4(half3(.64,.81,.87)*(.88+.39*_Lightning.z),mask*i.fade.x);
            }
            ENDHLSL
        }
    }
}
