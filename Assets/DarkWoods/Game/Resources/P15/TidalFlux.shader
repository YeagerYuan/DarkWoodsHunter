Shader "DarkWoods/TidalFlux"
{
    Properties
    {
        _Kind("Layer",Float)=0
        _Return("Reflecting",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Kind, _Return;
            CBUFFER_END
            struct V {float4 p:SV_POSITION;float3 local:TEXCOORD0;float3 world:TEXCOORD1;};
            V vert(float4 p:POSITION)
            {
                V o;
                o.local=p.xyz;
                if(_Kind<2.5 && (_Return>.5 || _Kind>1.5))
                {
                    float along=_Return>.5 ? .5-.5*p.y : .5+.5*p.y;
                    p.xz*=lerp(.055,.92,along);
                }
                o.world=TransformObjectToWorld(p.xyz);
                o.p=TransformWorldToHClip(o.world);
                return o;
            }
            float hash(float2 p){return frac(sin(dot(p,float2(37.23,75.836)))*13257.39);}
            float crack(float2 p)
            {
                float2 g=floor(p),f=frac(p);
                return lerp(lerp(hash(g),hash(g+float2(1,0)),f.x),lerp(hash(g+float2(0,1)),hash(g+1),f.x),f.y)-.5;
            }
            float glow(float d,float falloff){return exp2(-abs(d)*falloff);}
            float4 frag(V i):SV_Target
            {
                float t=_Time.y;
                float3 blue=float3(.005,.15,1);
                float3 cyan=float3(.014,.79,1.54);
                float3 white=float3(1.2,1.64,1.85);
                float3 col;
                float opacity=0;
                float2 uv=i.p.xy/_ScaledScreenParams.xy-.5;
                uv.x*=_ScaledScreenParams.x/_ScaledScreenParams.y;
                if(abs(_Kind-3)<.1)
                {
                    float3 p=normalize(i.local);
                    if(p.z<.025)discard;
                    float r=length(p.xy);
                    float a=atan2(p.y,p.x);
                    float jag=crack(float2(a*10,floor(t*18)))+.36*crack(float2(a*34,floor(t*21)));
                    float radial=frac(r*2.42-t*1.94+.032*jag);
                    float front=glow(radial-.53,44)+.32*glow(radial-.45,17);
                    float arc=glow(r-.59-.14*jag-.048*sin(a*5-t*15),72);
                    float spoke=pow(saturate(.5+.5*cos(23*a+4*r+8*jag)),14)*glow(r-.38,6);
                    float rings=0;
                    [unroll] for(int j=0;j<2;j++)
                    {
                        float phi=.9+t*.77+j*1.95;
                        float x=dot(p.xy,float2(cos(phi),sin(phi)));
                        float y=dot(p.xy,float2(-sin(phi),cos(phi)));
                        rings+=glow(length(float2(x,y*2.15))-.86-.055*sin(t*6+j),82);
                    }
                    float halo=glow(r,5.8);
                    col=blue*(1.45*halo+.32*front)+cyan*(.38*halo+arc*2.7+front+spoke*2)
                        +white*(2.3*glow(r,16)+1.12*rings+arc*.62);
                    col+=cyan*(.90*glow(r,5.4)+.24*glow(r-.38,11.));
                    opacity=.91*(1-smoothstep(.14,.72,r));
                    col*=smoothstep(.02,.24,p.z);
                }
                else
                {
                    float3 view=normalize(_WorldSpaceCameraPos-i.world);
                    float3 axis=normalize(TransformObjectToWorldDir(float3(0,1,0)));
                    if(_Kind>3.5)
                    {
                        float d=abs(dot(view,normalize(TransformObjectToWorldDir(i.local))));
                        col=pow(d,4)*(cyan*1.22+white*pow(d,7));
                        if(_Kind>4.5)
                        {
                            float flicker=pow(saturate(.5+.5*sin(atan2(uv.y+.2,uv.x-.05)*13+t*9)),6);
                            col=pow(d,6)*(cyan*(.6+flicker)+white*pow(d,10));
                        }
                    }
                    else
                    {
                        if(abs(i.local.y)>.9999)discard;
                        float3 normal=normalize(TransformObjectToWorldDir(float3(i.local.x,0,i.local.z)));
                        float v=dot(normal,normalize(view-axis*dot(view,axis)+1e-6));
                        float d=sqrt(saturate(1-v*v));
                        float a=atan2(i.local.z,i.local.x);
                        float y=i.local.y;
                        float noise=crack(float2(y*32-t*27,a*4+t));
                        float surge=pow(saturate(.5+.5*sin(24*y-t*32+a*2)),4);
                        float bolt=glow(d-.56-.23*noise-.072*sin(y*44+t*19),79);
                        float strands=pow(saturate(.5+.5*sin(d*95+y*17+a*4-t*22+noise*6)),6);
                        float core=1-smoothstep(.12,.25,d+.052*noise);
                        col=white*core*(1.36+.26*surge)+cyan*(glow(d-.19,8)+bolt*1.5+strands*.43)
                            +blue*(.35+surge*.39+strands*.26);
                        col*=1-smoothstep(.42,1,d);
                        col*=.5;
                        if(_Return>.5 || _Kind>1.5)
                        {
                            float farEnd=_Return>.5 ? 1-y : y+1;
                            col*=smoothstep(0.,.013,farEnd)*(.04+.89*smoothstep(.024,.13,length(uv)));
                        }
                    }
                }
                return float4(col,opacity);
            }
            ENDHLSL
        }
    }
}
