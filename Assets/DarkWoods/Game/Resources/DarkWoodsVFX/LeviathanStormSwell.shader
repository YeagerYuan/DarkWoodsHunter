Shader "DarkWoods/HypnosRuins/LeviathanStormSwell"
{
    Properties { _Harbour("Port shoreline",Float)=0  [NoScaleOffset]_CloudNoise("Noise",2D)="gray"{} _Squall("Storm",Range(0,1))=1 }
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
                float _Squall, _Harbour;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float3 p:TEXCOORD0; float3 w:TEXCOORD1; float3 slope:TEXCOORD2; };
            // Height and analytical derivatives of a deep-water wave with a second harmonic.
            void swell(float2 p, float2 dir, float k, float amp, float phase, inout float3 h){
                float angle=dot(p,dir)*k+sqrt(9.81*k)*_Time.y+phase;
                float s,c;sincos(angle,s,c);
                h.x+=amp*(s+.17*(s*s-.5));
                h.yz+=amp*k*dir*c*(1+.34*s);
            }
            V vert(float3 pos:POSITION){
                V o;
                float2 p=pos.xz;
                float3 h=0;
                swell(p,float2(.98,.2),.226,.77,.06,h);
                swell(p,float2(.86,-.51),.326,.43,2.9,h);
                swell(p,float2(.59,.807),.48,.23,4.3,h);
                swell(p,float2(.947,-.32),.81,.185,.7,h);
                swell(p,float2(.8,.6),1.42,.067,5.8,h);
                float distanceToHull=max(abs(p.x)-15.6,abs(p.y+2)-40);
                float energy=smoothstep(-.4,14,distanceToHull)*lerp(.61,1,_Squall);
                float coast=lerp(1,smoothstep(-39,-17,p.x),_Harbour);
                // Lift the trough above the scene's far-water plane and taper into it out of sight.
                float height=(.405+.57*h.x+.17*h.x*h.x)*energy;
                pos.y+=height*coast;
                o.w=TransformObjectToWorld(pos);o.p=pos;
                o.cs=TransformWorldToHClip(o.w);
                o.slope=float3(h.yz*energy,h.x);
                return o;
            }
            half4 frag(V i):SV_Target{
                float2 p=i.p.xz;
                float t=_Time.y;
                float3 view=GetWorldSpaceNormalizeViewDir(i.w);
                float dist=distance(i.w,GetCameraPositionWS());
                float4 rip=SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,(p*float2(2.9,1.57)+float2(3.5,-.86)*t)/256);
                float4 small=SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,(p*float2(9.4,12)+float2(-5.1,2.4)*t)/256);
                float4 lace=SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,(p*float2(.95,.58)+rip.xy*.58+float2(1.7,.45)*t)/256);
                float2 slope=i.slope.xy+(rip.xy-.5)*.25+(small.xy-.5)*.18+(lace.zw-.5)*.18;
                float3 n=normalize(float3(-slope.x,1,-slope.y));
                float3 r=reflect(-view,n);
                float fresnel=.025+.85*pow(1-saturate(dot(n,view)),4);
                float3 grey=lerp(float3(.26,.34,.36),float3(.11,.17,.235),_Squall);
                float3 sky=grey*(.59+.6*smoothstep(-.2,.32,r.y));
                float glint=pow(saturate(dot(r,normalize(float3(.62,.48,-.35)))),76);
                float3 scatter=float3(.013,.069,.083)*smoothstep(-.36,1.6,i.slope.z);
                float3 col=lerp(float3(.007,.032,.045)+scatter,sky,fresnel)+glint*.62;
                float hull=max(abs(p.x)-15.6,abs(p.y+2)-40);
                float wash=exp(-.55*abs(hull-.6))*smoothstep(.20,.68,lace.x)*1.26;
                float foam=smoothstep(.88,1.58,i.slope.z+.68*(lace.y-.5)+.23*(rip.a-.5));
                float bubble=saturate((lace.z*.52+small.b*.28+rip.w*.2-.34)*3.4);
                col=lerp(col,float3(.56,.635,.645)*(.56+small.y*.63),saturate(foam+wash)*bubble*.9);
                col=lerp(col,unity_FogColor.rgb,smoothstep(48,208,dist)*.96);
                float coast=lerp(1,smoothstep(-39,-22,p.x),_Harbour);
                return half4(col,coast*lerp(1,.985*(1-smoothstep(153,208,max(abs(p.x),abs(p.y)))),_Harbour));
            }
            ENDHLSL
        }
    }
}
