Shader "DarkWoods/HypnosRuins/DockGlass"
{
    Properties
    {
        [NoScaleOffset]_NoiseMap("风蚀和盐雾", 2D) = "gray"{}
        [NoScaleOffset]_Aging("水印与擦痕", 2D) = "gray"{}
        _Film("积垢", Range(0,1)) = .72
    }
    HLSLINCLUDE
    #pragma target 3.5
    #define _SURFACE_TYPE_TRANSPARENT 1
    #include "../Shaders/RuinsCore.hlsl"
    TEXTURE2D(_NoiseMap);
    TEXTURE2D(_Aging);
    CBUFFER_START(UnityPerMaterial)
        half _Film;
    CBUFFER_END
    struct Part
    {
        float4 pos : POSITION;
        float3 n : NORMAL;
        float2 uv : TEXCOORD0;
        half4 metal : TEXCOORD3;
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
        Cull Back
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
                o.uv=a.uv;o.t=a.metal;o.col=a.color;
                OUTPUT_SH4(o.ws,o.n,GetWorldSpaceNormalizeViewDir(o.ws),o.sh,o.probeOcclusion);
                return o;
            }
            half4 DockFrag(RuinV i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                Fade(i.cs);
                // 玻璃有实体厚度，只画迎光面。配合破口保留真实的透视，不取相机颜色缓存。
                half3 n=normalize(i.n);
                half3 nv=abs(TransformWorldToObjectNormal(n));
                float2 uv=float2(nv.z>nv.x?i.os.x:i.os.z,i.os.y);
                half4 marks=SAMPLE_TEXTURE2D(_Aging,sampler_LinearRepeat,uv*float2(.54,.34));
                half4 extra=SAMPLE_TEXTURE2D(_Aging,sampler_LinearRepeat,uv*.88+.237);
                half rain=smoothstep(.24,.87,marks.g*.86+extra.g*.26);
                half stains=NOISE(uv*float2(.52,.13)).r;
                half film=saturate(.18*stains+.34*rain+.32*marks.r+.14*extra.a);
                half edge=max(step(.95,i.t.w),saturate((1-max(nv.x,nv.z))*1.9));
                half dirt=saturate((film+.44*(1-i.col.a)+.23*edge)*_Film);
                float3 dx=ddx(i.ws),dy=ddy(i.ws);
                float3 tx=cross(dy,n),ty=cross(n,dx);
                float det=dot(tx,dx);
                float h=(marks.b-.45)*.00029+rain*.00057;
                float3 grad=(tx*ddx(h)+ty*ddy(h))*sign(det)/max(abs(det),1e-9);
                n=normalize(n-clamp(grad,-.035,.035));
                InputData d=RuinInput(i,n);
                half fresnel=pow(1-saturate(dot(n,d.viewDirectionWS)),4.);
                SurfaceData s=(SurfaceData)0;
                s.albedo=lerp(i.col.rgb*i.col.rgb*.61,half3(.151,.157,.131),dirt*.61);
                s.smoothness=clamp(.724-dirt*.33-.094*rain-.075*marks.a,.32,.73);
                s.metallic=.02;
                s.occlusion=.91;
                s.alpha=1;
                RuinEnclose(s,d);
                half3 result=UniversalFragmentPBR(d,s).rgb;
                half opacity=saturate(.129+.31*dirt+.42*fresnel+.29*edge+.054*marks.a);
                return half4(RuinAir(result,i.ws),opacity);
            }
            ENDHLSL
        }
    }
}
