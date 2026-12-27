Shader "DarkWoods/HypnosRuins/LeviathanStormSwell"
{
    Properties { [NoScaleOffset]_CloudNoise("Noise",2D)="gray"{} _Squall("Storm",Range(0,1))=1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-52" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CloudNoise);
            CBUFFER_START(UnityPerMaterial)
                float _Squall;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float3 p:TEXCOORD0; float3 w:TEXCOORD1; };
            V vert(float3 pos:POSITION)
            {
                V o;
                float2 p=pos.xz;
                float t=_Time.y;
                float a=sin(dot(p,float2(.411,.033))+t*1.71+.92*sin(.51*p.y+t));
                float b=sin(dot(p,float2(.73,-.18))+t*2.17);
                float wind=sin(dot(p,float2(1.41,.62))+t*2.72);
                float swell=pow(saturate(.5*a+.5),4)*3.03+.52*b+.18*wind;
                pos.y+=swell*_Squall*smoothstep(16.2,23,p.x);
                o.w=TransformObjectToWorld(pos);
                o.cs=TransformWorldToHClip(o.w);o.p=pos;return o;
            }
            half4 frag(V i):SV_Target
            {
                float t=_Time.y;
                float2 p=i.p.xz;
                float4 noise=SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,(p*1.83+float2(3,-.62)*t)/256);
                float4 fine=SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,(p*9.6+float2(9,3)*t)/256);
                float3 n=normalize(cross(ddy(i.w),ddx(i.w)));
                n=normalize(n*sign(n.y)+float3(noise.x-.5,0,noise.y-.5)*.74);
                float3 view=GetWorldSpaceNormalizeViewDir(i.w);
                float fresnel=pow(1-saturate(dot(view,n)),3);
                float crest=smoothstep(.5,1.8,i.p.y+noise.g*.91+fine.b*.71-.77);
                float3 c=lerp(float3(.012,.046,.062),float3(.17,.24,.29),fresnel);
                c+=float3(.033,.10,.108)*saturate(i.p.y+1.0);
                c=lerp(c,float3(.54,.67,.71)*(.45+.68*fine.r),crest);
                c=lerp(c,unity_FogColor.rgb,smoothstep(24,119,distance(i.w,GetCameraPositionWS())));
                float fade=smoothstep(16.2,20,p.x)*(1-smoothstep(85,119,p.x))*(1-smoothstep(63,90,abs(p.y)));
                return half4(c,fade*_Squall);
            }
            ENDHLSL
        }
    }
}
