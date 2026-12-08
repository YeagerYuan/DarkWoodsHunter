Shader "DarkWoods/Obstacle Panels"
{
    Properties { _Tint("面板色", Color) = (0.1,0.12,0.14,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            Name "Panel"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            CBUFFER_END
            struct Input { float4 pos:POSITION; float3 normal:NORMAL; };
            struct Vary { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; float2 span:TEXCOORD1; float3 normal:TEXCOORD2; float3 world:TEXCOORD3; half fog:TEXCOORD4; };
            Vary Vert(Input i){
                Vary o;
                o.world=TransformObjectToWorld(i.pos.xyz);o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(i.normal);o.fog=ComputeFogFactor(o.clip.z);
                float3 size=float3(length(TransformObjectToWorldDir(float3(1,0,0),false)),length(TransformObjectToWorldDir(float3(0,1,0),false)),length(TransformObjectToWorldDir(float3(0,0,1),false)));
                float3 local=i.pos.xyz+.5;
                if(abs(i.normal.y)>.5){o.span=size.xz;o.uv=local.xz;}
                else if(abs(i.normal.x)>.5){o.span=size.zy;o.uv=local.zy;}
                else{o.span=size.xy;o.uv=local.xy;}
                o.uv*=o.span;
                return o;
            }
            half4 Frag(Vary i):SV_Target{
                float2 span=max(i.span,.0001);
                float2 rim=min(i.uv,span-i.uv);
                float border=min(rim.x,rim.y);
                float2 cells=max(1.0,round(span/float2(1.05,.8)));
                float2 pitch=span/cells;
                float2 p=frac(i.uv/pitch)*pitch;
                float2 clearance=min(p,pitch-p);
                float edge=min(clearance.x,clearance.y);
                float aa=max(.0005,min(.035,max(fwidth(i.uv.x),fwidth(i.uv.y))));
                float seam=smoothstep(.009-aa,.009+aa,edge);
                float frame=smoothstep(.038-aa,.038+aa,border);
                float bevel=1-smoothstep(.012,.027,edge);
                half3 base=lerp(half3(.036,.044,.055),_Tint.rgb,seam*frame);
                base+=.045*bevel*seam;
                // Two inset fasteners per metal tile; distances are measured in world units.
                float radius=min(length(p-float2(.075,.075)),length(p-(pitch-float2(.075,.075))));
                base=lerp(base,half3(.16,.18,.2),1-smoothstep(.018-aa,.018+aa,radius));
                float3 n=normalize(i.normal);
                float3 v=normalize(GetWorldSpaceViewDir(i.world));
                Light key=GetMainLight(TransformWorldToShadowCoord(i.world));
                half ndl=(dot(n,key.direction)*0.5h+0.5h)*lerp(0.38h,1.0h,key.shadowAttenuation);
                half cel=smoothstep(0.40h,0.46h,ndl)*0.72h+smoothstep(0.68h,0.74h,ndl)*0.28h;
                half3 amb=max(half3(0.20h,0.22h,0.28h),SampleSH(n));
                half3 darkCol=base*half3(0.48h,0.52h,0.65h)*(0.58h+amb*0.55h);
                half3 litCol=base*(amb*0.42h+key.color*0.95h);
                half rimLight=smoothstep(0.50h,0.62h,pow(1.0h-saturate(dot(n,v)),3.2h))*0.28h;
                half3 col=lerp(darkCol,litCol,cel)+(_Tint.rgb+0.35h)*rimLight;
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
