Shader "DarkWoods/P15/Logic Field"
{
    Properties { _Tint("力场颜色",Color)=(1,0,0,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Tint, _Wave; // elapsed, expanded fraction, opacity, charging pulse
            float _Core;
            struct Varying { float4 position:SV_POSITION; float3 dir:TEXCOORD0; float3 eye:TEXCOORD1; };
            Varying vert(float3 p:POSITION)
            {
                Varying o;
                float3 world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(world);
                o.dir=p;
                o.eye=GetWorldSpaceViewDir(world);
                return o;
            }
            float hash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float noise(float3 p)
            {
                float3 id=floor(p),f=frac(p);
                f=f*f*(3.-2.*f);
                float4 a=float4(hash(id),hash(id+float3(0,1,0)),hash(id+float3(0,0,1)),hash(id+float3(0,1,1)));
                id.x++;
                float4 b=float4(hash(id),hash(id+float3(0,1,0)),hash(id+float3(0,0,1)),hash(id+float3(0,1,1)));
                float4 x=lerp(a,b,f.x);
                return lerp(lerp(x.x,x.y,f.y),lerp(x.z,x.w,f.y),f.z);
            }
            float4 frag(Varying i):SV_Target
            {
                float3 n=normalize(i.dir);
                float edge=1-saturate(abs(dot(n,normalize(i.eye))));
                float3 tint=_Tint.rgb;
                float opacity=_Wave.z;
                if(_Core>.5)
                    return float4(lerp(tint*3+1.4,tint*3,edge)*opacity,.8*opacity);
                float3 p=n*5.+float3(0,_Wave.x*2.,0);
                float cloud=noise(p);
                float fault=abs(cloud-.5+.22*(noise(p*3.2)-.5)+.084*(noise(p*9)-.5));
                float arcs=exp2(-fault*105.);
                float glow=exp2(-fault*24.);
                // The capture wave frames the falling chassis. Keep its centre transparent.
                if(_Wave.w<0){
                    float grazing=1.-saturate(abs(dot(TransformObjectToWorldDir(n),normalize(i.eye))));
                    float thinRim=pow(grazing,6.)+.21*pow(grazing,2.);
                    float energy=.009+.036*glow+.23*arcs+thinRim;
                    return float4((tint*energy+float3(.16,.024,.01)*thinRim)*opacity,.022*opacity);
                }
                float impact=exp2(-12.*_Wave.y)*step(.001,_Wave.y);
                float rim=pow(edge,3.);
                float strength=.5+.5*_Wave.w+impact;
                float3 col=tint*(.084+.1*cloud+.13*glow+rim*1.7+.14*impact);
                col+=lerp(tint,1.,.36)*arcs*strength*.95;
                col+=rim*rim*(.46+strength);
                return float4(col*opacity,saturate(.085+.12*rim+.13*arcs+.09*cloud)*opacity);
            }
            ENDHLSL
        }
    }
}
