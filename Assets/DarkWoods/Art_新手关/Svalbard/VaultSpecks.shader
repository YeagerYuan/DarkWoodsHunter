Shader "DarkWoods/Svalbard/Drift"
{
    Properties
    {
        _Opacity("粒子浓度",Range(0,2))=1
        [NoScaleOffset] _Apertures("天窗与遮光",2D)="black"{}
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30" "DisableBatching"="True"}
        Pass
        {
            Name "Airborne"
            Tags{"LightMode"="SRPDefaultUnlit"}
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Opacity;
            CBUFFER_END
            TEXTURE2D(_Apertures);
            float _BeamCount;
            float4 _Beams[40];
            float3 Shimmer(float3 p)
            {
                float3 light=0;
                UNITY_LOOP for(int i=0;i<(int)_BeamCount;i++)
                {
                    int k=i*5;
                    float4 source=_Beams[k];
                    float3 v=p-source.xyz;
                    float rr=dot(v,v);
                    if(rr>source.w*source.w)continue;
                    float z=dot(v,_Beams[k+3].xyz);
                    if(z<_Beams[k+3].w)continue;
                    float4 x=_Beams[k+1];
                    float4 y=_Beams[k+2];
                    float2 f=float2(dot(x.xyz,v),dot(y.xyz,v))/z;
                    if(any(abs(f)>1.))continue;
                    float2 uv=float2(x.w,y.w)+f*float2(.12451,.24902);
                    float3 beam=SAMPLE_TEXTURE2D_LOD(_Apertures,sampler_LinearClamp,uv,0).rgb;
                    float shadow=saturate(((beam.g+beam.b/255.)*source.w-z)*3.+.45);
                    float energy=min(3.,_Beams[k+4].w/(rr+1.));
                    float fade=saturate(1.-rr/(source.w*source.w));
                    light+=beam.r*shadow*_Beams[k+4].rgb*energy*fade;
                }
                return min(1.45,light);
            }
            struct Input {float4 pos:POSITION;float3 radius:NORMAL;float2 uv:TEXCOORD0;float4 phase:TEXCOORD3;half4 color:COLOR;};
            struct Output {float4 pos:SV_POSITION;float2 offset:TEXCOORD0;half4 col:COLOR;};
            Output Vert(Input i)
            {
                Output o;
                float snow=step(0,i.phase.w);
                float h=abs(i.phase.w);
                float time=_Time.y;
                float3 rad=i.radius;
                float2 swirl=float2(sin(time*(.713+h*.59)+h*363.45),cos(time*(.373+h*.53)+h*163.846));
                float3 vel=lerp(float3(.036,.081,-.017),float3(1.526,-.85,.284),snow)*(.52+h*.873);
                float3 offset=time*vel+float3(swirl.x,swirl.y*.49,swirl.y)*(.213+.347*snow);
                float3 rel=frac(i.phase.xyz+offset/(rad*2.)) *2.-1.;
                float3 p=TransformObjectToWorld(i.pos.xyz)+rad*rel;
                float3 vs=TransformWorldToView(p);
                half3 flare=Shimmer(p);
                half light=saturate(dot(flare,half3(.41,.64,.29)));
                float2 travel=TransformWorldToViewDir(vel).xy;
                float2 dir=normalize(travel+float2(.0001,0));
                float radius=lerp(.0055+.0032*light,.0178,snow)*(.35+.65*h);
                float2 corner=(i.uv*2.-1.);
                float2 streak=corner*radius;
                streak.y*=1.+snow*(1.26+.74*swirl.y)*length(travel);
                vs.xy+=dir*streak.y+float2(dir.y,-dir.x)*streak.x;
                o.pos=mul(UNITY_MATRIX_P,float4(vs,1.));
                o.offset=corner;
                float edge=1.-smoothstep(.775,1.,max(abs(rel.x),max(abs(rel.z),abs(rel.y))));
                float d=max(0,-vs.z);
                float fade=smoothstep(.824,2.07,d)*(1.-smoothstep(8.+4.*snow,18.+26.*snow,d));
                half3 tint=i.color.rgb*(lerp(.32,.816,snow)+.176*h);
                half pulse=.55+.45*pow(saturate(.51+swirl.x*.46),4.);
                tint+=flare*(1.37-.92*snow)*pulse;
                half a=i.color.a*fade*edge*(.794+.182*swirl.y)*_Opacity;
                o.col=half4(tint,saturate(a*lerp(.64+1.697*light,.993,snow)));
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                half falloff=saturate(1.-dot(i.offset,i.offset));
                return half4(i.col.rgb,i.col.a*falloff*falloff);
            }
            ENDHLSL
        }
    }
}
