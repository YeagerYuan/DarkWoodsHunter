Shader "DarkWoods/HypnosRuins/LeviathanStormLamps"
{
    Properties { _Squall("Storm",Range(0,1))=1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+8" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Squall;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float2 uv:TEXCOORD0; float tower:TEXCOORD1; };
            V vert(float3 pos:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.uv=(uv-.5)*2;
                o.tower=step(8,pos.y)+step(60,pos.z);
                if(o.tower>0)
                {
                    float3 w=TransformObjectToWorld(pos);
                    bool beacon=o.tower>1;
                    float2 radius=beacon?float2(41,9):float2(3.4,3.4);
                    o.uv*=radius;
                    w+=GetWorldSpaceNormalizeViewDir(w)*(beacon?1.42:.14);
                    o.cs=TransformWorldToHClip(w+o.uv.x*UNITY_MATRIX_V[0].xyz+o.uv.y*UNITY_MATRIX_V[1].xyz);
                }
                else o.cs=TransformObjectToHClip(pos+float3(0,o.uv.y,o.uv.x)*1.24);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float r=length(i.uv);
                if(i.tower>0)
                {
                    float2 p=abs(i.uv);
                    float3 radiance;
                    if(i.tower>1)
                    {
                        float beam=exp(-pow(p.y/(.79+.131*p.x),2))*saturate(1-p.x/41);
                        float power=.7+.3*cos(_Time.y*.62+i.uv.x*.038);
                        radiance=float3(1,.73,.32)*power*(.31*beam+.78*exp(-r*.41)+5.2*exp(-r*r*.55));
                    }
                    else radiance=float3(1,.39,.11)*(1.55*exp(-r*2.3)+17*exp(-r*r*35)+.21*exp(-p.x-9*p.y));
                    return half4(radiance*_Squall,0);
                }
                float3 c=float3(1,.31,.083)*(.64*exp(-8*r)+.108*exp(-3*r));
                c+=float3(1,.46,.17)*(3*exp(-r*r*293)+.29*exp(-26*abs(i.uv.y)-4*r));
                float2 p=abs(i.uv)*1.24;
                float2 q=p-float2(.169,.123);
                float housing=1-smoothstep(.012,.019,length(max(0,q)));
                float lamp=1-smoothstep(.114,.122,length(p*float2(1,1.44)));
                float grille=1-smoothstep(.008,.012,abs(p.y-.031));
                float3 fixture=lerp(float3(.039,.028,.025),float3(.086,.086,.088),smoothstep(.085,.13,p.y));
                fixture+=float3(6.2,2.09,.47)*lamp*(1-.85*grille);
                return half4((c*saturate(1-r)+fixture*housing)*_Squall,housing*_Squall);
            }
            ENDHLSL
        }
    }
}
