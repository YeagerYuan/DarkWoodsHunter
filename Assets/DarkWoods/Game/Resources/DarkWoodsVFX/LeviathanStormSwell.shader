Shader "DarkWoods/HypnosRuins/LeviathanStormSwell"
{
    Properties
    {
        _Harbour("Port shoreline",Float)=0
        [NoScaleOffset]_CloudNoise("Noise",2D)="gray"{}
        _Squall("Storm",Range(0,1))=1
        _Lightning("Cloud flash",Vector)=(0,0,0,0)
    }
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
            #include "LeviathanStormWater.hlsl"
            TEXTURE2D(_CloudNoise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Lightning;
                float _Squall, _Harbour;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float3 p:TEXCOORD0; float3 w:TEXCOORD1; float3 slope:TEXCOORD2; };
            V vert(float3 pos:POSITION){
                V o;
                float2 p=pos.xz;
                float3 h=WaveField(p);
                float distanceToHull=HullDistance(p);
                float coast=lerp(1,smoothstep(-39,-17,p.x),_Harbour);
                pos.y+=WaveHeight(h.x,distanceToHull,coast,_Squall);
                o.w=TransformObjectToWorld(pos);o.p=pos;
                o.cs=TransformWorldToHClip(o.w);
                float gradient=lerp(.37,1,smoothstep(.7,12,distanceToHull))*(.57+.34*h.x);
                o.slope=float3(h.yz*gradient*coast,h.x);
                return o;
            }
            half4 frag(V i):SV_Target{
                float2 p=i.p.xz;
                float t=_Time.y;
                float3 view=GetWorldSpaceNormalizeViewDir(i.w);
                float dist=distance(i.w,GetCameraPositionWS());
                float2 flow=float2(dot(p,float2(.912,.409)),dot(p,float2(-.409,.912)));
                float4 rip=SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,(flow*float2(2.9,1.57)+float2(3.5,-.86)*t)/256);
                float4 small=SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,(flow*float2(9.4,12)+float2(5.1,2.4)*t)/256);
                float4 lace=SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,(flow*float2(.95,.58)+rip.xy*.58+float2(1.7,.45)*t)/256);
                float2 slope=i.slope.xy+((rip.xy-.5)*.25+(small.xy-.5)*.18+(lace.zw-.5)*.18)*(1-.78*smoothstep(36,122,dist));
                float3 n=normalize(float3(-slope.x,1,-slope.y));
                float3 r=reflect(-view,n);
                float fresnel=.025+.85*pow(1-saturate(dot(n,view)),4);
                float3 grey=lerp(float3(.26,.34,.36),float3(.11,.17,.235),_Squall);
                float3 sky=grey*(.59+.6*smoothstep(-.2,.32,r.y));
                float glint=pow(saturate(dot(r,normalize(float3(.912,.42,.409)))),76);
                float flash=_Lightning.z*pow(saturate(dot(r.xz,_Lightning.xy)+.22*r.y),15);
                float3 scatter=float3(.016,.082,.087)*smoothstep(-.36,1.6,i.slope.z);
                float3 col=lerp(float3(.012,.039,.046)+scatter,sky,fresnel)+glint*.62+float3(.51,.74,1)*flash*.65;
                float hull=HullDistance(p);
                float surge=smoothstep(-.62,1.26,i.slope.z);
                float wash=exp(-abs(hull-.32)/(.45+1.74*surge))*smoothstep(.11,.61,lace.x)*1.55;
                float curl=abs(hull-(.54+surge*1.72+lace.z*.81));
                wash+=surge*(1-smoothstep(.06,.42,curl))*lace.x;
                float foam=smoothstep(.88,1.58,i.slope.z+.68*(lace.y-.5)+.23*(rip.a-.5));
                float bubble=saturate((lace.z*.52+small.b*.28+rip.w*.2-.34)*3.4);
                col=lerp(col,float3(.56,.635,.645)*(.56+small.y*.63+.29*_Lightning.z),saturate(foam+wash)*bubble*.9);
                float bank=SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,(flow*.054+float2(.26,.044)*t)/256).r;
                col=lerp(col,unity_FogColor.rgb,smoothstep(43,190,dist+bank*22)*.96);
                float coast=lerp(1,smoothstep(-39,-22,p.x),_Harbour);
                // 过场前半保留原港的水面倒影，西舷顺堤收淡，避免在岸上铺一层风暴海。
                float strength=lerp(1,.91*_Squall*(1-smoothstep(153,208,max(abs(p.x),abs(p.y)))),_Harbour);
                return half4(col,coast*strength);
            }
            ENDHLSL
        }
    }
}
