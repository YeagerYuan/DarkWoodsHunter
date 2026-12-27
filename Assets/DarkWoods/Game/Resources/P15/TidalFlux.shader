Shader "DarkWoods/TidalFlux"
{
    Properties
    {
        _Kind("Layer",Float)=0
        _Return("Reflecting",Float)=0
        _Span("Ray and radius",Vector)=(0,1,0,1)
        _Turn("Bend and trim",Vector)=(0,0,0,0)
        _Fade("Feather distance",Float)=1
        _Submerged("Extension under deck",Float)=0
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
            float4 _Turn,_Span;
            float _Kind,_Return,_Fade,_Submerged;
            CBUFFER_END
            struct V
            {
                float4 p:SV_POSITION;
                float3 local:TEXCOORD0;
                float3 world:TEXCOORD1;
                float3 axis:TEXCOORD2;
                float4 beam:TEXCOORD3;
            };
            float pointDistance(float3 samplePos,float3 edge)
            {
                return length(samplePos-edge*saturate(dot(samplePos,edge)/max(dot(edge,edge),1e-6)));
            }
            V vert(float4 p:POSITION)
            {
                V o=(V)0;
                if(_Kind<.5 || abs(_Kind-2)<.1)
                {
                    float3 start=TransformObjectToWorld(float3(0,0,0));
                    float3 eye=GetCameraPositionWS()-start;
                    float3 ray=_Span.xyz;
                    float3 axis=normalize(ray);
                    float3 side=cross(axis,abs(axis.z)<.95?float3(0,0,1):float3(0,1,0));
                    float u=(p.y+1)/3;
                    float3 center=ray*u;
                    float total=length(ray);
                    float along=u*total;
                    float nearest=pointDistance(eye,ray);
                    if(_Turn.w>1e-4)
                    {
                        // One tangent frame across both straight legs and the curved elbow.
                        float3 a=_Turn.xyz,b=ray-a;
                        float3 t0=normalize(a),t1=normalize(b);
                        float3 plane=cross(t0,t1);
                        if(dot(plane,plane)>1e-6)side=plane;
                        float k=saturate(p.y);
                        float3 left=lerp(a-t0*_Turn.w,a,k);
                        float3 right=lerp(a,a+t1*_Turn.w,k);
                        center=p.y<0?float3(0,0,0):p.y>1?ray:lerp(left,right,k);
                        axis=normalize(lerp(t0,t1,k));
                        total=length(a)+length(b);
                        along=p.y<0?0:p.y>1?total:length(a)+(2*k-1)*_Turn.w;
                        nearest=min(pointDistance(eye,a),pointDistance(eye-a,b));
                    }
                    side=normalize(side);
                    o.local=side*p.x+cross(axis,side)*p.z;
                    float r=_Span.w;
                    if(_Submerged>0)
                    {
                        // Concentrate the rings at the last few metres. The narrow rim
                        // continues through the surface, hidden by the deck depth.
                        float touch=max(0,total-_Submerged);
                        float shoulder=max(0,touch-r*3.1);
                        along=p.y<0?0:p.y>1?total:lerp(shoulder,touch,p.y);
                        center=axis*along;
                        r*=lerp(1,.38,smoothstep(0.,1.,p.y));
                    }
                    else if(_Return>.5)r*=lerp(.055,.92,_Return>1.5?u:1-u);
                    o.world=start+center+o.local*r;
                    o.axis=axis;
                    o.beam=float4(along,total-along,smoothstep(.94,1.60,nearest/max(.001,r)),r);
                }
                else
                {
                    o.local=p.xyz;
                    o.world=TransformObjectToWorld(p.xyz);
                }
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
                if(abs(_Kind-1)<.1)
                {
                    // Surface-aligned caustic with a rolling fringe, fading before the quad boundary.
                    float2 q=i.local.xy*2;
                    float r=length(q);
                    float a=atan2(q.y,q.x);
                    float foam=.5+.5*sin(13*a+8*r-t*8+2*sin(a*5+t*3));
                    float crest=glow(frac(r*2.7-1.8*t+.08*foam)-.5,24);
                    float spray=pow(saturate(.5+.5*sin(a*35+r*13+t*5)),6);
                    float inner=glow(r,6);
                    col=white*(2.8*glow(r,13)+.18*crest)+cyan*(1.1*inner+.4*crest+.28*spray*foam)+blue*(.24+.21*foam);
                    col*=1-smoothstep(.28,.98,r);
                }
                else if(abs(_Kind-3)<.1)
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
                    float3 axis=SafeNormalize(i.axis);
                    if(_Kind>3.5)
                    {
                        float d=abs(dot(view,normalize(TransformObjectToWorldDir(i.local))));
                        col=pow(d,4)*(cyan*1.22+white*pow(d,7));
                        if(_Kind>5.5)
                        {
                            col=pow(saturate(d),7)*(cyan*.29+white*(.46*pow(saturate(d),8)));
                        }
                        else if(_Kind>4.5)
                        {
                            float flicker=pow(saturate(.5+.5*sin(atan2(uv.y+.2,uv.x-.05)*13+t*9)),6);
                            col=pow(d,6)*(cyan*(.6+flicker)+white*pow(d,10));
                        }
                    }
                    else
                    {
                        float3 normal=SafeNormalize(i.local);
                        float v=dot(normal,normalize(view-axis*dot(view,axis)+1e-6));
                        float d=sqrt(saturate(1-v*v));
                        float a=atan2(dot(cross(normal,axis),view),dot(normal,view));
                        float y=i.beam.x*.061;
                        float noise=crack(float2(y*32-t*27,a*4+t));
                        float surge=pow(saturate(.5+.5*sin(24*y-t*32+a*2)),4);
                        float bolt=glow(d-.56-.23*noise-.072*sin(y*44+t*19),79);
                        float strands=pow(saturate(.5+.5*sin(d*95+y*17+a*4-t*22+noise*6)),6);
                        float core=1-smoothstep(.12,.25,d+.052*noise);
                        col=white*core*(1.36+.26*surge)+cyan*(glow(d-.19,8)+bolt*1.5+strands*.43)
                            +blue*(.35+surge*.39+strands*.26);
                        col*=1-smoothstep(.42,1,d);
                        col*=.5;
                        col*=smoothstep(0.,max(_Fade,.001),i.beam.y);
                        if(_Submerged>0)
                        {
                            // Shift the apparent rim back to the beam axis. Without this,
                            // the near side projects past the contact point at grazing angles.
                            float cosView=dot(view,axis);
                            float offset=i.beam.w*dot(normal,view)*cosView/max(.14,1-cosView*cosView);
                            float untilImpact=(i.beam.y-_Submerged+offset)/_Span.w;
                            col*=.91*smoothstep(-.42,.94,untilImpact);
                        }
                        if(_Return>.5)
                        {
                            if(_Return>1.5)col*=smoothstep(0.,.08,i.beam.x);
                            col*=.08+.89*smoothstep(.024,.13,length(uv));
                        }
                        else
                        {
                            // 摄像机进入光束后仍能看清独眼，准星附近留下少量蓝光。
                            float inside=.025+.115*smoothstep(.06,.67,length(uv));
                            col*=lerp(inside,1,i.beam.z);
                        }
                    }
                }
                return float4(col,opacity);
            }
            ENDHLSL
        }
    }
}
