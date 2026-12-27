Shader "DarkWoods/Svalbard/VaultInk"
{
    Properties
    {
        [HideInInspector] _SvalDiffuse("库区返光",2D)="black"{}
        [HideInInspector] _SvalLobe("返光方向",2D)="black"{}
        [NoScaleOffset] _Apron("停机坪积冰与鞋印",2D)="black"{}
        [NoScaleOffset] _Seep("地表水与盐析",2D)="black"{}
        [NoScaleOffset] _Stencil("模板",2D)="white"{}
        [NoScaleOffset] _Cycle("霜蚀",2D)="gray"{}
        [HideInInspector] _Sectors("范围索引",2D)="black"{}
        [HideInInspector] _Imprint("库内遮光",2D)="black"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+34" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite Off
            Offset -1,-1
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VaultVert
            #pragma fragment Paint
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "VaultLighting.hlsl"
            #include "Permafrost.hlsl"
            #include "Pool.hlsl"
            #include "Landing.hlsl"
            TEXTURE2D(_Stencil); SAMPLER(sampler_Stencil);
            half4 Paint(VaultVaryings i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p=i.world;
                half3 n=normalize(i.n);
                float2 uv=abs(n.y)>.8?p.xz:(abs(n.x)>.82?p.zy:p.xy);
                half4 coarse=SAMPLE_TEXTURE2D(_Cycle,sampler_LinearRepeat,uv*.262);
                half4 grit=SAMPLE_TEXTURE2D(_Cycle,sampler_LinearRepeat,uv*1.65);
                SurfaceData surface=(SurfaceData)0;
                surface.alpha=1;
                surface.normalTS=half3(0,0,1);
                half4 shadow=VaultTrace(p,n);
                float2 decalUV=i.uv;
                // 限制远处采样跨入邻字。损耗发生在颜色层，钢印与水渍共用真实照明。
                half ink=SAMPLE_TEXTURE2D(_Stencil,sampler_Stencil,decalUV).r;
                half4 brush=SAMPLE_TEXTURE2D(_Cycle,sampler_LinearRepeat,uv*float2(.72,.13));
                half wear=i.finish.z;
                half porous=.24*coarse.r+.19*brush.g+.27*grit.r+.24*grit.a+.141*coarse.b+.17*grit.b;
                half edge=1.-smoothstep(.007,.36,ink);
                half chip=smoothstep(.631,.792,porous+wear*.204+edge*.111);
                half coverage=i.color.a*ink*(1.-chip*.956);
                clip(coverage-.012);
                half3 c=i.color.rgb*i.color.rgb;
                half patina=clamp(1.-.36*wear+(grit.r-.5)*.43+(brush.g-.5)*.32+(coarse.r-.5)*.33,.384,1.21);
                surface.albedo=c*patina*max(.154,1.-.56*shadow.r-.55*shadow.g-.35*shadow.b);
                surface.smoothness=.294+.17*grit.a-.086*wear;
                surface.occlusion=1.-.68*shadow.r;
                half3 normal=VaultBump(n,p,(grit.a-.5)*.0017+.0007*chip,.123);
                if(n.y>.91)
                {
                    half4 basin=WaterLevel(p);
                    half pool=Liquid(basin.r);
                    surface.albedo*=1.-.42*smoothstep(.38,.645,basin.r)-.24*pool;
                    surface.smoothness=lerp(surface.smoothness,.833,pool);
                    normal=lerp(normal,n,pool);
                    coverage*=1.-.59*basin.b-.3*basin.g;
                    half4 ice=LoadingApron(p);
                    half loss=saturate(.731*ice.r);
                    surface.albedo*=1.-.575*loss-.463*ice.b;
                    coverage*=1.-.66*loss;
                    surface.smoothness=lerp(surface.smoothness,.723,ice.b);
                }
                else surface.albedo*=.875;
                half3 result=VaultLit(i,surface,normal).rgb;
                return half4(result,coverage);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
