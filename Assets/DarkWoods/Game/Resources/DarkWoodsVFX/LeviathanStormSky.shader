Shader "DarkWoods/HypnosRuins/LeviathanStormSky"
{
    Properties { [NoScaleOffset]_CloudNoise("Noise",2D)="gray"{} _Squall("Storm",Range(0,1))=1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Pass
        {
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CloudNoise);
            CBUFFER_START(UnityPerMaterial)
                float _Squall;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float3 ray:TEXCOORD0; };
            V vert(float3 pos:POSITION)
            {
                V o;o.cs=TransformObjectToHClip(pos);o.ray=pos;return o;
            }
            // The low deck travels faster. Light through the higher layer backlights its torn edges.
            float n(float2 p)
            {
                float2 f=frac(p);
                p=floor(p)+f*f*(3-2*f);
                return SAMPLE_TEXTURE2D_LOD(_CloudNoise,sampler_LinearRepeat,(p+.5)/256,0).r;
            }
            float cloud(float2 p)
            {
                float2x2 shear=float2x2(1.72,-1.2,1.2,1.72);
                float value=0;
                float gain=.49;
                [unroll] for(int i=0;i<7;i++)
                {
                    value+=gain*n(p);
                    p=mul(shear,p)+float2(11.1,1.4);
                    gain*=.515;
                }
                return value;
            }
            half4 frag(V i):SV_Target
            {
                float3 d=normalize(i.ray);
                float y=saturate(d.y);
                float t=_Time.y;
                float2 p=d.xz/(y+.115);
                float2 drift=float2(.046,-.023)*t;
                float2 uv=p*float2(1.84,1.46)+14.3+drift;
                float2 flow=float2(n(uv*.82),n(uv.yx*.67+3.7));
                float low=cloud(uv+.72*flow);
                float mid=cloud(p*3.6+1.9*flow+drift*.54);
                float edge=smoothstep(.31,.73,mid*.38+low*.62);
                float3 breakDir=normalize(float3(1,.31,.33));
                float facing=saturate(dot(d,breakDir));
                float falloff=pow(facing,6);
                float backlight=falloff*.68+pow(facing,32)*.6;
                float window=exp(-abs(y-.29)*3.8);
                float opacity=saturate(edge*.69+.31+y*.14-window*.10-pow(facing,12)*.23);
                float3 haze=lerp(float3(.236,.283,.31),float3(.432,.544,.602),backlight*.78);
                float3 light=haze*(.45+window*.45+backlight*1.03);
                float3 body=lerp(float3(.125,.17,.211),float3(.052,.084,.11),edge);
                float lining=smoothstep(.05,.55,opacity)*(1-smoothstep(.48,.78,opacity));
                float3 sky=lerp(light,body,smoothstep(.02,.89,opacity));
                sky+=lining*float3(.052,.083,.11)*(.18+backlight);
                sky*=.70+.59*mid;
                float3 marine=unity_FogColor.rgb*(.94+.23*falloff);
                sky=lerp(marine,sky,smoothstep(0,.34,y));
                sky+=float3(.25,.32,.37)*pow(facing,45)*(.29+.82*lining);
                float3 day=lerp(unity_FogColor.rgb,float3(.53,.69,.66)*(1.22-edge*.45),smoothstep(0,.52,y));
                return half4(lerp(day,sky,_Squall),1);
            }
            ENDHLSL
        }
    }
}
