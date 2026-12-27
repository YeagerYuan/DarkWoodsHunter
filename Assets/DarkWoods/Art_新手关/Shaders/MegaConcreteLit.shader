Shader "DarkWoods/MegaConcreteLit"
{
    Properties
    {
        [HideInInspector] _SvalDiffuse("库区返光",2D)="black"{}
        [HideInInspector] _SvalLobe("返光方向",2D)="black"{}
        [NoScaleOffset] _Apron("停机坪积冰与鞋印",2D)="black"{}
        [NoScaleOffset] _Seep("地表水与盐析",2D)="black"{}
        [NoScaleOffset] _AlbedoArray ("扫描颜色", 2DArray) = "" {}
        [NoScaleOffset] _NormalArray ("扫描法线", 2DArray) = "" {}
        [NoScaleOffset] _MaskArray ("扫描遮罩（AO、粗糙度、高度）", 2DArray) = "" {}
        [NoScaleOffset] _Cycle ("低温风化层", 2D) = "gray" {}
        [HideInInspector] _Sectors ("库区投影索引", 2D) = "black" {}
        [HideInInspector] _Imprint ("静态遮光与车辙", 2D) = "black" {}
        _WallMeters ("板模墙面尺寸（米）", Float) = 2.71
        _LayerMeters ("浇筑分层尺寸（米）", Float) = 1.55
        _BrushedMeters ("浅色墙面尺寸（米）", Float) = 2.5
        _FloorMeters ("地面尺寸（米）", Float) = 3
        _DamagedMeters ("破损地面尺寸（米）", Float) = 5
        _StainedMeters ("湿斑地面尺寸（米）", Float) = 2
        _MossMeters ("苔藓尺寸（米）", Float) = 3
        _LayerAmount ("浇筑分层混合", Range(0,1)) = 0.62
        _BrushedAmount ("受光大墙浅色混合", Range(0,1)) = 0.48
        _DamageAmount ("地面破损混合", Range(0,1)) = 0.78
        _WetAmount ("潮湿量", Range(0,1)) = 0.75
        _MossAmount ("露天苔藓量", Range(0,1)) = 0.76
        _MacroAmount ("大尺度色调变化", Range(0,1)) = 0.9
        _OverallTint ("整体色调", Color) = (0.98,0.985,0.99,1)
        [HideInInspector] _RoofHeights ("露天遮挡高度", 2D) = "black" {}
        [HideInInspector] _SunDepths ("太阳方向遮挡深度", 2D) = "black" {}
        [HideInInspector] _RoofRect ("露天投影范围", Vector) = (0,0,0,0)
        [HideInInspector] _SunRect ("日照投影范围", Vector) = (0,0,0,0)
        [HideInInspector] _SunU ("日照投影横轴", Vector) = (0,0,0,0)
        [HideInInspector] _SunV ("日照投影纵轴", Vector) = (0,0,0,0)
        [HideInInspector] _ToSun ("朝向太阳", Vector) = (-0.864,0.469,-0.184,0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "UniversalMaterialType"="Lit" }
        Cull Back
        ZWrite On
        HLSLINCLUDE
        #pragma target 4.5
        #include "MegaConcreteSurface.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex ConcreteVertex
            #pragma fragment ConcreteFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #include "../Svalbard/Bounce.hlsl"

            struct VertexInput
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct FragmentInput
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 vertexSH : TEXCOORD2;
                half4 fogAndLights : TEXCOORD3;
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    float4 shadowCoord : TEXCOORD4;
                #endif
                #if defined(USE_APV_PROBE_OCCLUSION)
                    float4 probeOcclusion : TEXCOORD5;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            FragmentInput ConcreteVertex(VertexInput v)
            {
                FragmentInput o = (FragmentInput)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.pos);
                o.positionWS = pos.positionWS;
                o.positionCS = pos.positionCS;
                o.normalWS = TransformObjectToWorldNormal(v.normal);
                #if !defined(_FOG_FRAGMENT)
                    o.fogAndLights.x = ComputeFogFactor(pos.positionCS.z);
                #endif
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    o.fogAndLights.yzw = VertexLighting(pos.positionWS, o.normalWS);
                #endif
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    o.shadowCoord = GetShadowCoord(pos);
                #endif
                OUTPUT_SH4(GetAbsolutePositionWS(pos.positionWS), o.normalWS, GetWorldSpaceNormalizeViewDir(pos.positionWS), o.vertexSH, o.probeOcclusion);
                return o;
            }

            void ConcreteFragment(FragmentInput i, out half4 color : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint renderLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                InputData data = (InputData)0;
                data.positionWS = i.positionWS;
                data.positionCS = i.positionCS;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                data.vertexLighting = i.fogAndLights.yzw;
                data.fogCoord = InitializeInputDataFog(float4(i.positionWS,1), i.fogAndLights.x);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    data.shadowCoord = i.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    data.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                half3 normalWS;
                float3 absolutePosition = GetAbsolutePositionWS(i.positionWS);
                Concrete layer = ProjectConcrete(absolutePosition, normalize(i.normalWS), normalWS);
                data.normalWS = normalWS;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = layer.color;
                surface.normalTS = half3(0,0,1);
                surface.occlusion = saturate(layer.mask.r);
                surface.smoothness = saturate(1.0h - layer.mask.g);
                surface.alpha = 1;
                #if defined(_DBUFFER)
                    ApplyDecalToSurfaceData(i.positionCS, surface, data);
                #endif
                data.shadowMask = 1;
                #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
                    data.bakedGI = SAMPLE_GI(i.vertexSH, absolutePosition, data.normalWS, data.viewDirectionWS, i.positionCS.xy, i.probeOcclusion, data.shadowMask);
                #else
                    data.bakedGI = SampleSHPixel(i.vertexSH, data.normalWS);
                    data.shadowMask = unity_ProbesOcclusion;
                #endif
                data.bakedGI = ColdBounce(absolutePosition,normalWS,data.bakedGI);
                color = UniversalFragmentPBR(data,surface);
                color.rgb = MixFog(color.rgb, data.fogCoord);
                #ifdef _WRITE_RENDERING_LAYERS
                    renderLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex ConcreteMetaVertex
            #pragma fragment ConcreteMetaFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MetaVertex
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };
            struct MetaInterpolators
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };
            MetaInterpolators ConcreteMetaVertex(MetaVertex v)
            {
                MetaInterpolators o;
                o.positionCS = UnityMetaVertexPosition(v.positionOS, v.uv1, v.uv2);
                o.positionWS = GetAbsolutePositionWS(TransformObjectToWorld(v.positionOS));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 ConcreteMetaFragment(MetaInterpolators i) : SV_Target
            {
                half3 normalWS;
                Concrete surface = ProjectConcrete(i.positionWS, normalize(i.normalWS), normalWS);
                MetaInput m = (MetaInput)0;
                m.Albedo = surface.color;
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
