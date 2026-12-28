Shader "DarkWoods/Finale Glass"
{
    Properties
    {
        [HideInInspector] _Timecode("Seconds",Float)=0
        [HideInInspector] _Onset("Impact",Float)=0
        [HideInInspector] _WriteDepth("Solid",Float)=0
        [HideInInspector] _KeyPosition("Key",Vector)=(0,0,0,0)
        [HideInInspector] _FillPosition("Fill",Vector)=(0,0,0,0)
        [HideInInspector] _KeyColor("Warm",Color)=(1,.6,.3,1)
        [HideInInspector] _FillColor("Rim",Color)=(.1,.5,1,1)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent"}
        Pass
        {
            Tags {"LightMode"="SRPDefaultUnlit"}
            ZWrite [_WriteDepth]
            Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_local _ VAULT_INTACT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _KeyPosition,_FillPosition,_KeyColor,_FillColor;
                float _Timecode,_Onset,_WriteDepth;
            CBUFFER_END

            struct Vertex
            {
                float3 p:POSITION;
                float3 n:NORMAL;
                half4 c:COLOR;
                float4 origin:TEXCOORD0;
                float4 flight:TEXCOORD1;
            };
            struct Varyings
            {
                float4 clipPos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normalWS:TEXCOORD1;
                half4 col:TEXCOORD2;
                float3 rest:TEXCOORD3;
                float3 state:TEXCOORD4;
            };
            float3 Spin(float3 v,float3 axis,float s,float c)
            {
                return c*v+s*cross(axis,v)+(1-c)*axis*dot(axis,v);
            }
            Varyings Vert(Vertex v)
            {
                Varyings o;
                float3 p=v.p,n=v.n;
                float age=0;
                #if !defined(VAULT_INTACT)
                    age=max(0,_Timecode-_Onset);
                    // Brief overcrank on impact. Gravity is evaluated from the same clock as the lens.
                    float t=age*(.63+.37*smoothstep(0,1.75,age));
                    float3 centre=v.origin.xyz;
                    float3 speed=v.flight.xyz;
                    float impactSpeed=sqrt(speed.y*speed.y+19.62*max(.01,centre.y-.036));
                    float hit=(speed.y+impactSpeed)/9.81;
                    float air=min(hit,t);
                    float floorTime=max(0,t-hit);
                    float glide=air+.078*(1-exp(-floorTime*4));
                    float3 axis=normalize(float3(speed.y+.29,speed.x,speed.z*.4));
                    float sn,cs;
                    sincos(glide*v.flight.w,sn,cs);
                    float3 offset=Spin(p-centre,axis,sn,cs);
                    n=Spin(n,axis,sn,cs);
                    centre.xz+=speed.xz*(1-exp(-.7*glide))/.7;
                    centre.y+=air*(speed.y-4.905*air);
                    centre.y+=max(0,floorTime*(impactSpeed*.22-4.905*floorTime));
                    p=centre+offset;
                    p.y=max(.018,p.y);
                #endif
                o.world=TransformObjectToWorld(p);
                o.clipPos=TransformWorldToHClip(o.world);
                o.normalWS=TransformObjectToWorldNormal(n);
                o.col=v.c;
                o.rest=v.p;
                o.state=float3(age,v.origin.w,ComputeFogFactor(o.clipPos.z));
                return o;
            }

            float Hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float Noise(float2 p)
            {
                float2 u=frac(p);
                u=u*u*(3-2*u);
                float2 q=floor(p);
                return lerp(lerp(Hash(q),Hash(q+float2(1,0)),u.x),
                            lerp(Hash(q+float2(0,1)),Hash(q+1),u.x),u.y);
            }

            half3 Cortex(Varyings i,float3 N,float3 V)
            {
                // Anchor the fine folds in the original mesh, including after the pieces separate.
                float2 q=(i.rest.xy+float2(.59,.33)*i.rest.z)*19;
                float ripple=Noise(q*.72);
                float valley=abs(Noise(q+float2(1.6,-1.15)*ripple)-.5);
                float fine=abs(Noise(q*2.38+ripple)-.5);
                float ridge=smoothstep(.015,.168,valley)*(.74+.26*smoothstep(.006,.106,fine));
                float edge=smoothstep(.025,.084,valley)*(1-smoothstep(.09,.18,valley));
                float3 flesh=i.col.rgb*float3(1.34,1.04,.99)*(.27+.84*ridge);
                float fresnel=pow(1-saturate(dot(N,V)),2.5);
                float3 ambient=float3(.34,.46,.62)*(.63+.36*N.y);
                #if defined(VAULT_INTACT)
                    float3 warm=_KeyPosition.xyz-i.world, rim=_FillPosition.xyz-i.world;
                    float3 K=SafeNormalize(warm), R=SafeNormalize(rim);
                    float3 a=_KeyColor.rgb/(.48+dot(warm,warm)*.55);
                    float3 b=_FillColor.rgb/(.69+dot(rim,rim)*.68);
                    float3 transmission=a*saturate(.35+.73*dot(N,K))+b*saturate(.32+.68*dot(N,R));
                    float gloss=pow(saturate(dot(N,SafeNormalize(K+V))),36);
                    float3 wet=.07*gloss*a+(.032+.028*ripple)*edge*(a+b);
                    return flesh*(ambient+transmission)+wet+fresnel*(.11*b+float3(.035,.095,.126));
                #else
                    return flesh*(ambient+float3(.58,.36,.27))+fresnel*float3(.045,.132,.18);
                #endif
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 V=GetWorldSpaceNormalizeViewDir(i.world);
                float3 N=SafeNormalize(i.normalWS);
                float age=i.state.x;
                float kind=i.state.y;
                #if defined(VAULT_INTACT)
                    return half4(MixFog(Cortex(i,N,V),i.state.z),1);
                #else
                    float pulse=exp(-age*12.6);
                    float fade=1-smoothstep(2.38,3.4,age);
                    float3 flare=float3(1,.52,.21)*pulse;
                    if(kind>1.5)
                    {
                        half3 tissue=Cortex(i,N,V)+flare*.62;
                        return half4(MixFog(tissue,i.state.z)*fade,fade);
                    }
                    bool drop=kind>.5;
                    if(drop) fade*=1-smoothstep(.68,1.71,age);
                    float3 R=reflect(-V,N);
                    float rim=pow(1-saturate(abs(dot(N,V))),2.8);
                    float3 width=max(fwidth(i.col.rgb),.0001);
                    float3 bary=i.col.rgb/width;
                    float seam=1-smoothstep(.09,.97,min(bary.x,min(bary.y,bary.z)));
                    // Below a pixel, the three bright edges would otherwise merge into a cyan line.
                    seam*=1-.69*smoothstep(5,18,distance(i.world,_WorldSpaceCameraPos.xyz));
                    float stripe=pow(saturate(1-abs(R.y-.42)),59);
                    float spark=pow(saturate(dot(R,normalize(float3(-.55,.75,-.35)))),50);
                    float sky=pow(saturate(R.y),4);
                    float alpha=saturate(.08+.29*rim+.29*seam+.32*stripe+.28*sky+.44*pulse);
                    float3 col=float3(.035,.27,.45)*(.19+.74*rim+.43*sky);
                    col+=float3(.5,.87,1)*(.26*seam+.74*stripe+1.6*spark+.28*rim);
                    col+=flare*(.45+.71*seam+rim);
                    if(drop){alpha*=.79;col*=float3(.58,.89,1.25);}
                    float nearFade=smoothstep(.13,.55,distance(i.world,_WorldSpaceCameraPos.xyz));
                    fade*=nearFade;
                    return half4(MixFog(col,i.state.z)*fade*(.63+.37*alpha),alpha*fade);
                #endif
            }
            ENDHLSL
        }
        // The opaque cortex supplies its own depth when URP requests a separate prepass for bokeh.
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite [_WriteDepth] ColorMask R Cull Off
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _KeyPosition,_FillPosition,_KeyColor,_FillColor;
                float _Timecode,_Onset,_WriteDepth;
            CBUFFER_END
            float4 DepthVert(float3 p:POSITION):SV_POSITION {return TransformObjectToHClip(p);}
            half DepthFrag(float4 p:SV_POSITION):SV_Target {return p.z;}
            ENDHLSL
        }
    }
}
