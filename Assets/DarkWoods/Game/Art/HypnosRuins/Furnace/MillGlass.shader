Shader "DarkWoods/HypnosRuins/MillGlass"
{
    Properties
    {
        [NoScaleOffset]_NoiseMap("风蚀和盐雾", 2D) = "gray"{}
        [NoScaleOffset]_Aging("水印与擦痕", 2D) = "gray"{}
        [NoScaleOffset]_GrainNR("蚀刻法线与粗糙度", 2D)="gray"{}
        _Film("积垢", Range(0,1)) = .72
    }
    HLSLINCLUDE
    #pragma target 3.5
    #define _SURFACE_TYPE_TRANSPARENT 1
    #include "../Shaders/RuinsCore.hlsl"
    TEXTURE2D(_NoiseMap); TEXTURE2D(_GrainNR);
    TEXTURE2D(_Aging);
    CBUFFER_START(UnityPerMaterial)
        half _Film;
    CBUFFER_END
    struct Part
    {
        float4 pos : POSITION;
        float3 n : NORMAL;
        float2 uv : TEXCOORD0;

        half4 color : COLOR;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };
    void Fade(float4 cs)
    {
        #if defined(LOD_FADE_CROSSFADE)
            LODFadeCrossFade(cs);
        #endif
    }
    ENDHLSL
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Name "ForwardLit"
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex DockVert
            #pragma fragment DockFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #define NOISE(x) SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,x)
            RuinV DockVert(Part a)
            {
                RuinV o=(RuinV)0;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_TRANSFER_INSTANCE_ID(a,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.os=a.pos.xyz;o.ws=TransformObjectToWorld(o.os);
                o.cs=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(a.n);
                o.uv=a.uv;o.col=a.color;
                OUTPUT_SH4(o.ws,o.n,GetWorldSpaceNormalizeViewDir(o.ws),o.sh,o.probeOcclusion);
                return o;
            }

            half4 DockFrag(RuinV i, bool front:SV_IsFrontFace):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=normalize(i.n)*(front?1:-1);
                bool roof=abs(n.y)>.71;
                bool endWall=abs(n.x)>abs(n.z);
                float2 q=roof?i.ws.xz:(endWall?i.ws.zy:i.ws.xy);
                float2 uv=i.uv;
                half4 grain=SAMPLE_TEXTURE2D(_GrainNR,sampler_LinearRepeat,q*.572);
                half4 film=SAMPLE_TEXTURE2D(_Aging,sampler_LinearRepeat,q*float2(.59,.38));
                half4 weather=NOISE(q*float2(.14,.071));
                float2 rim=min(uv,1-uv);
                half side=1-smoothstep(.015,.158,min(rim.x,rim.y));
                half foot=1-smoothstep(-.03,.30,uv.y+.088*(film.a-.4));
                half soot=smoothstep(.3,.78,.47*film.r+.5*weather.a+.18*side+.22*foot);
                half streak=smoothstep(.35,.74,.74*film.g+.26*weather.g);
                half dirt=saturate(.17+soot*.607+side*.216+streak*.252+foot*.116)*_Film;
                half3 v=GetWorldSpaceNormalizeViewDir(i.ws);
                half fresnel=pow(1-saturate(dot(n,v)),4.);
                half2 slope=grain.rg-.5;
                half3 tilt=roof?half3(slope.x,0,slope.y):(endWall?half3(0,slope.y,slope.x):half3(slope,0));
                n=normalize(n+tilt*(.075+.138*dirt));
                InputData d=RuinInput(i,n);
                SurfaceData s=(SurfaceData)0;
                s.alpha=1;
                s.albedo=lerp(half3(.071,.126,.136),half3(.24,.235,.201),dirt);
                s.smoothness=clamp(.93-dirt*.401-.12*(grain.b-.6)-.061*streak,.396,.918);
                s.metallic=0;
                s.occlusion=lerp(.97,.71,side);
                RuinEnclose(s,d);
                half3 rgb=UniversalFragmentPBR(d,s).rgb;
                // 朝向亮天的玻璃把少量天空光散到背光面，破口完全透视。
                Light sun=GetMainLight(d.shadowCoord);
                half sky=saturate(-dot(n,sun.direction))*sun.shadowAttenuation;
                rgb+=sun.color*(.013+.178*sky)*(.17+.83*dirt)*half3(.865,.93,.947);
                half3 refl=GlossyEnvironmentReflection(reflect(-v,n),i.ws,1-s.smoothness,1,d.normalizedScreenSpaceUV);
                rgb+=refl*(.143+.412*fresnel)*(1-.38*dirt);
                half alpha=clamp(.176+.421*dirt+.414*fresnel+.076*side,.16,.823);
                return half4(RuinAir(rgb,i.ws),alpha);
            }
            ENDHLSL
        }
    }
}
