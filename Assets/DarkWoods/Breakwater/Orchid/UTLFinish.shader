Shader "DarkWoods/UTL Finish"
{
    Properties
    {
        _Fill("近景补光", Range(0,1)) = .53
        _Glow("冰蓝嵌条", Range(0,3)) = 1
        _Grain("表面细纹", Range(0,1)) = .55
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 3.5
            #pragma vertex Vert
            #pragma shader_feature_local_vertex _UTL_VIEW
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "UTLProjection.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Fill;
                half _Glow;
                half _Grain;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 coat : TEXCOORD2;
                half3 finish : TEXCOORD3;
                float2 grainUV : TEXCOORD4;
            };

            // The merged mesh retains the original colour, metalness, smoothness
            // and luminous inset strength across each material boundary.
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL,
                half4 coat : COLOR, float3 finish : TEXCOORD0)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position);
                o.positionCS = UTLPositionCS(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.coat = half4(coat.rgb * coat.rgb, coat.a);
                o.finish = finish;
                o.grainUV = float2(position.x * 96.0, (position.y + position.z * .53) * 570.0);
                return o;
            }

            // Cell noise in the original object space. Fade before the line spacing
            // falls below a pixel to keep the finish stable during motion.
            float FibreHash(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(.1031,.1030,.0973));
                p += dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            half Fibre(float2 uv)
            {
                float2 cell = floor(uv);
                float2 t = smoothstep(0.0,1.0,frac(uv));
                float a = lerp(FibreHash(cell),FibreHash(cell + float2(1,0)),t.x);
                float b = lerp(FibreHash(cell + float2(0,1)),FibreHash(cell + 1),t.x);
                float2 footprint = fwidth(uv);
                return (lerp(a,b,t.y) - .5) * (1.0 - smoothstep(.32,1.2,max(footprint.x, footprint.y)));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = NormalizeNormalPerPixel(i.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    inputData.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                inputData.shadowMask = 1;
                inputData.bakedGI = SampleSH(inputData.normalWS);

                SurfaceData surface = (SurfaceData)0;
                half grain = Fibre(i.grainUV) * _Grain;
                surface.metallic = i.finish.x;
                surface.smoothness = saturate(i.finish.y + grain * .27h);
                surface.albedo = i.coat.rgb * (1.0h + grain * .16h);
                surface.occlusion = lerp(.43h,1.0h,i.coat.a);
                surface.alpha = 1;
                half3 colour = UniversalFragmentPBR(inputData,surface).rgb;

                half3 n = TransformWorldToViewDir(inputData.normalWS);
                half3 v = TransformWorldToViewDir(inputData.viewDirectionWS);
                half3 key = normalize(half3(-.6h,.74h,.57h));
                half wrap = saturate(.55h * dot(n,key) + .45h);
                half rim = Pow4(1.0h - saturate(dot(n,v)));
                half sheen = pow(saturate(dot(n,normalize(key+v))), 18.0h + 90.0h * surface.smoothness);
                half band = 1.0h - smoothstep(.02h,.48h,abs(reflect(-v,n).y - .55h));
                half3 alloy = lerp(.04h,sqrt(surface.albedo),surface.metallic);
                half3 sky = half3(.86h,.93h,1.0h);
                half3 fill = surface.albedo * (.27h + .63h * wrap) * (1.0h - .26h * surface.metallic);
                fill += sky * alloy * (rim * .26h + sheen * .58h + band * .26h);
                colour *= lerp(.74h,1.0h,i.coat.a);
                colour += _Fill * surface.occlusion * fill;

                // Compress the three authored emission levels into the overlay's
                // display range, retaining a blue-white center in non-HDR views.
                half e = i.finish.z;
                half3 luminous = lerp(half3(.22h,.47h,.75h),half3(.77h,.944h,1.0h),step(1.0h,e));
                luminous = lerp(luminous,half3(.5h,.755h,1.0h),step(3.0h,e));
                half intensity = _Glow * e / (1.0h + .53h * e);
                return half4(colour * (1.0h - saturate(intensity * .64h)) + intensity * luminous,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
