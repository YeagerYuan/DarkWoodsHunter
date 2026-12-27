Shader "DarkWoods/Svalbard/VaultGlass"
{
    Properties
    {
        [HideInInspector] _SvalDiffuse("库区返光",2D)="black"{}
        [HideInInspector] _SvalLobe("返光方向",2D)="black"{}
        [NoScaleOffset] _Stencil("模板",2D)="white"{}
        [NoScaleOffset] _Cycle("霜蚀",2D)="gray"{}
        [HideInInspector] _Sectors("范围索引",2D)="black"{}
        [HideInInspector] _Imprint("库内遮光",2D)="black"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-32" }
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
                half2 xy=i.finish.xy*2.-1.;
                half dist=length(xy);
                half weight=saturate(dot(n,GetWorldSpaceNormalizeViewDir(p)));
                half fres=pow(1.-weight,3.);
                half rim=smoothstep(.79,1.02,max(abs(xy.x),abs(xy.y)));
                half frost=smoothstep(.38,.91,grit.a*.51+coarse.r*.28+coarse.g*.12+rim*.41-.158);
                surface.albedo=lerp(half3(.034,.052,.058),half3(.38,.44,.46),frost*.62);
                surface.smoothness=.911-.34*frost;
                surface.metallic=.347;
                surface.occlusion=1;
                half alpha=.069+frost*.365+rim*.109+fres*.495;
                if(i.finish.w>.5){
                    // 圆形透明护面保留原机关的动态红蓝色和开关反馈。
                    clip(1.-dist);
                    half ribs=.48+.51*cos(dist*145);
                    half lens=smoothstep(.61,.78,dist)*(1.-smoothstep(.845,.967,dist));
                    half hub=1.-smoothstep(.348,.366,dist);
                    half right=1.-smoothstep(.013,.051,abs(dist-.371));
                    half g=saturate(1.-length(xy-half2(-.33,.52))*1.64);
                    surface.albedo=.057+hub*half3(.48,.51,.52);
                    surface.smoothness=.77+g*.12;
                    surface.metallic=.21;
                    surface.emission=(lens*(.283+ribs*.37)+g*g*.79+hub*(.32+.29*ribs)+right*.42)*half3(.94,1,1);
                    alpha=saturate(.031+hub*.91+lens*.256+g*.34+ribs*.046+right*.26+fres*.3);
                    n=normalize(n+half3(.126*xy.x,.126*xy.y,.0));
                }
                half3 result=VaultLit(i,surface,n).rgb;
                return half4(result,alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
