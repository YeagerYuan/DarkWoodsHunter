Shader "DarkWoods/HypnosRuins/LeviathanStormBreakers"
{
    Properties
    {
        _Plume ("Age / impact / spread / phase", Vector) = (0,1,1,0)
        _Origin ("Deck XZ / port / scale", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-4" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Plume, _Origin;
            CBUFFER_END
            struct V
            {
                float4 clip:SV_POSITION;
                float2 uv:TEXCOORD0;
                half3 tint:TEXCOORD1;
                float fog:TEXCOORD2;
            };
            V vert(float3 seed:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                float age=_Plume.x;
                float power=_Plume.y*_Plume.z;
                float3 p;
                if(seed.z<0)
                {
                    // The front curls towards the advancing lip, then settles into the harbour swell.
                    float a=6.2831853*uv.x;
                    float v=uv.y;
                    float crest=exp2(-34*(v-.69)*(v-.69));
                    float broken=.33*sin(7*a+_Plume.w)+.21*sin(19*a+3*age)+.17*sin(31*a-5*age);
                    float span=(.65+.35*_Plume.z)*(7+33*age*(1.45-.45*age)+2*broken);
                    float decay=1-smoothstep(.06,.97,age);
                    p.xz=seed.xy*(span+(v-.67)*(9+10*age)+crest*decay*.94);
                    float2 xz=_Origin.xy+p.xz*_Origin.w;
                    float h=.77*sin(.226*dot(xz,float2(.912,.409))+sqrt(9.81*.226)*_Time.y+.06);
                    float swell=.48+.57*h+.17*h*h;
                    float lip=crest*decay*smoothstep(0,.14,age);
                    p.y=swell/_Origin.w+lip*power*(3.85+3.6*broken)-.28;
                    float fade=smoothstep(0,.092,age)*(1-smoothstep(.52,1,age));
                    o.uv=uv;
                    o.tint=half3(.52+.36*crest+.13*broken,fade,1);
                }
                else
                {
                    // Ballistic fans vary with the strike angle and drift downwind from the crest.
                    float s=frac(dot(seed,float3(37.3,86.1,107.9)));
                    float phi=6.2831853*seed.x;
                    float2 radial=float2(cos(phi),sin(phi));
                    float t=max(0,2.8*age-.32*seed.y-.18*seed.z);
                    float lift=seed.z*seed.z*(.78+.22*sin(9*phi+_Plume.w));
                    float duration=.62+1.3*lift+.3*seed.y;
                    float u=saturate(t/duration);
                    float height=(1.8+20*lift)*power;
                    float h=4*u*(1-u)*height;
                    float speed=(9+12*s)*(1-.32*lift)*_Plume.z;
                    float2 wind=float2(-1.7,-.77)*(.4+seed.y);
                    p.xz=radial*(4+9*seed.y+speed*t)+wind*t*t;
                    p.y=h+.2;
                    float3 eye=SafeNormalize(TransformWorldToObject(GetCameraPositionWS())-p);
                    float2 drift=radial*speed+2*wind*t;
                    float3 velocity=float3(drift.x,4*(1-2*u)*height/duration,drift.y);
                    float3 side=SafeNormalize(cross(eye,velocity));
                    float3 axis=cross(side,eye);
                    float radius=.035+.16*s*s+.47*(1-lift)*pow(s,6);
                    float2 disc=2*uv-1;
                    p+=radius*(disc.x*side+disc.y*axis*(1+abs(1-2*u)*(1.5+s*4)));
                    o.uv=disc;
                    o.tint=half3(.56+.44*seed.y,smoothstep(0,.07,u)*(1-smoothstep(.74,1,u))*(.76-.3*s),0);
                }
                // Never project a foam sheet onto the new deck, the gangway or the quay.
                float2 q=_Origin.xy+p.xz*_Origin.w;
                float hull=max(abs(q.x)-15.8,abs(q.y+3.95)-38.05);
                float bridge=max(abs(q.x+27)-13,abs(q.y)-4);
                o.tint.y*=smoothstep(-.1,1.7,min(hull,bridge))*lerp(1,smoothstep(-40,-32,q.x),_Origin.z);
                o.clip=TransformObjectToHClip(p);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half edge=saturate(1-dot(i.uv,i.uv));
                half3 color=half3(.79,.95,1)*i.tint.x;
                if(i.tint.z>.5)
                {
                    float v=i.uv.y;
                    float a=6.2831853*i.uv.x;
                    float lace=.11*sin(32*a+7*v-4*_Plume.x)+.06*sin(85*a-14*v+6*_Plume.x);
                    half foam=smoothstep(.27,.62,v+lace)*(1-smoothstep(.7,1,v-lace*.5));
                    edge=smoothstep(0,.48,v)*(1-smoothstep(.71,1,v))*(.37+.5*foam);
                    color=lerp(half3(.022,.106,.14),color,foam);
                }
                return half4(MixFog(color,i.fog),edge*i.tint.y);
            }
            ENDHLSL
        }
    }
}
