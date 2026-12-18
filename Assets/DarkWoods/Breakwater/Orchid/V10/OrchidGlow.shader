Shader "OrchidV10/Glow"
{
    Properties
    {
        [MainTexture] _MainTex("Base Color", 2D) = "white" {}
        [MainColor] _Color("Surface Tint", Color) = (1,1,1,1)
        [Header(Luminous Trim)]
        [Enum(Rose to Amber,0,Blue to Cyan,1)] _Blue("Palette", Float) = 0
        [HDR] _EmissionColor("Emission Tint", Color) = (1,1,1,1)
        _EmissionStrength("Emission Strength", Range(0,16)) = 3.8
        _GripGlow("Grip Glow", Range(0,1)) = 0.42
        [Header(Surface)]
        _Metallic("Metallic Scale", Range(0,1)) = 1.0
        _Smoothness("Smoothness Scale", Range(0,1)) = 1.0
        _Fill("Ambient Fill", Range(0,0.3)) = 0.08
    }

    SubShader
    {
        PackageRequirements { "com.unity.render-pipelines.universal": "12.0" }
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _Color;
            float4 _EmissionColor;
            float _Blue, _EmissionStrength, _GripGlow;
            float _Metallic, _Smoothness, _Fill;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma editor_sync_compilation
            #pragma vertex OrchidVertex
            #pragma fragment OrchidFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #if UNITY_VERSION >= 600010
                #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
                #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #else
                #pragma multi_compile _ _FORWARD_PLUS
            #endif
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"


            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct OrchidInput
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                half4 tint : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct OrchidInterpolators
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 data : TEXCOORD2;
                half4 lightsAndFog : TEXCOORD3;
                float2 uv : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            OrchidInterpolators OrchidVertex(OrchidInput v)
            {
                OrchidInterpolators o = (OrchidInterpolators)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.position.xyz);
                o.clip = p.positionCS;
                o.world = p.positionWS;
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.data = v.tint;
                o.lightsAndFog = half4(VertexLighting(o.world, o.normal), ComputeFogFactor(p.positionCS.z));
                return o;
            }
            #include "OrchidSurface.hlsl"

            half4 OrchidFragment(OrchidInterpolators v) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
                InputData i = (InputData)0;
                i.positionWS = v.world;
                i.normalWS = NormalizeNormalPerPixel(v.normal);
                i.viewDirectionWS = GetWorldSpaceNormalizeViewDir(v.world);
                i.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.clip);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    i.shadowCoord = ComputeScreenPos(TransformWorldToHClip(v.world));
                #else
                    i.shadowCoord = TransformWorldToShadowCoord(v.world);
                #endif
                i.shadowMask = half4(1,1,1,1);
                i.vertexLighting = v.lightsAndFog.xyz;
                i.fogCoord = v.lightsAndFog.w;
                i.bakedGI = SampleSH(i.normalWS);


                SurfaceData s = (SurfaceData)0;
                s.alpha = 1;
                s.occlusion = 1;
                s.normalTS = half3(0,0,1);
                s.metallic = _Metallic * v.data.r;
                s.smoothness = _Smoothness * v.data.g;
                half3 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, v.uv).rgb;
                OrchidSurface(tex, v.data, _Blue, _GripGlow, _EmissionColor.rgb * _EmissionStrength, s.albedo, s.emission);
                s.albedo *= _Color.rgb;
                s.emission += s.albedo * _Fill;
                half3 rgb = UniversalFragmentPBR(i,s).rgb;
                return half4(MixFog(rgb,i.fogCoord),1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }


    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Standard fullforwardshadows addshadow
        #include "UnityCG.cginc"
        half4 _Color, _EmissionColor;
        half _Blue, _EmissionStrength, _GripGlow;
        half _Metallic, _Smoothness, _Fill;
        sampler2D _MainTex;
        struct Input
        {
            float2 uv_MainTex;
            half4 color : COLOR;
        };
        #include "OrchidSurface.hlsl"

        void surf(Input i, inout SurfaceOutputStandard s)
        {
            half3 paint, glow;
            OrchidSurface(tex2D(_MainTex,i.uv_MainTex).rgb, i.color, _Blue, _GripGlow,
                          _EmissionColor.rgb * _EmissionStrength, paint, glow);
            paint *= _Color.rgb;
            glow += paint * _Fill;
            s.Albedo = paint;
            s.Metallic = _Metallic * i.color.r;
            s.Smoothness = _Smoothness * i.color.g;
            s.Occlusion = 1;
            s.Emission = glow;
            s.Alpha = 1;
        }
        ENDCG
    }
    FallBack Off
}
