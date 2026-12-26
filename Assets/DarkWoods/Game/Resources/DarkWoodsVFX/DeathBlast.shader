Shader "DarkWoods/Death Blast"
{
    Properties
    {
        _Sheet("Flipbook", 2D) = "black" {}
        _Tint("Heat", Color) = (1,.5,.1,1)
        _Phase("Life", Range(0,1)) = 0
        _Motion("Grid, sparks, speed, wave", Vector) = (5,25,1,1)
        _Recolor("Spectral", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Sheet);
            SAMPLER(sampler_Sheet);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Motion;
                float _Phase, _Recolor;
            CBUFFER_END
            struct In { float3 dir:POSITION; float2 uv:TEXCOORD0; float2 data:TEXCOORD1; };
            struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 data:TEXCOORD1; float fog:TEXCOORD2; };
            Out Vert(In v)
            {
                Out o;
                float3 center = TransformObjectToWorld(float3(0,0,0));
                float size = length(TransformObjectToWorldDir(float3(1,0,0),false));
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 shift = (v.uv.x-.5)*right + (v.uv.y-.5)*up;
                if (v.data.x > .5)
                {
                    float age = max(0, _Phase - (1-v.uv.y)*.048);
                    float3 speed = v.dir * (v.data.y * _Motion.z);
                    float3 width = SafeNormalize(cross(speed, GetWorldSpaceNormalizeViewDir(center)));
                    shift = speed * (1-exp(-age*4.6)) - float3(0,.7*age*age,0)
                          + width * ((v.uv.x-.5)*.008*(1-_Phase));
                    if (v.data.x > _Motion.y) shift = 0;
                }
                o.pos = TransformWorldToHClip(center + size*shift);
                o.uv = v.uv;
                o.data = v.data;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                float t = saturate(_Phase);
                float3 glow = _Tint.rgb;
                float visibility = MixFogColor(float3(1,1,1),float3(0,0,0),i.fog).r;
                if (i.data.x > .5)
                {
                    float spark = saturate(1-abs(2*i.uv.x-1)) * i.uv.y * saturate(1-t*(1.3+i.data.y));
                    return half4((glow+.24)*spark*5*visibility,0);
                }
                float n = _Motion.x;
                float frame = min(floor(t*n*n),n*n-1);
                float2 cell = float2(fmod(frame,n),n-1-floor(frame/n));
                float2 uv = (cell+lerp(.017,.983,i.uv))/n;
                float4 fire = SAMPLE_TEXTURE2D(_Sheet,sampler_Sheet,uv);
                float coverage = n < 6 ? fire.a : 1;
                float heat = max(fire.r,max(fire.g,fire.b));
                float luminance = dot(fire.rgb,float3(.21,.72,.07));
                float3 color = lerp(fire.rgb,glow*luminance + .28*fire.b*fire.b,_Recolor);
                float r = length(i.uv-.5);
                float flash = exp(-r*r*46-17*t) * 4.9;
                float wave = (r-.465*(1-exp(-t*8))) * 96;
                float shock = exp(-wave*wave) * _Motion.w * saturate(1-t*2.9) * (.63+.32*sin(i.uv.x*31+i.uv.y*41));
                float fade = saturate((1-t)*5) * saturate((.5-r)*19);
                float alpha = n < 6 ? coverage*.88 : 0;
                color = color*coverage*(n < 6 ? 1.08+heat*2.1 : .69+heat*.55) + (glow+.17)*flash + glow*shock;
                return half4(color * fade * visibility, alpha * fade * visibility);
            }
            ENDHLSL
        }
    }
}
