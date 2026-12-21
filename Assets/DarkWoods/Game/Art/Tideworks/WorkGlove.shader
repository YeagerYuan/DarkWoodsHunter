Shader "DarkWoods/Harbour/Service weapons"
{
    Properties
    {
        [MainTexture] _BaseMap("涂装", 2D) = "white" {}
        [MainColor] _BaseColor("底色", Color) = (1,1,1,1)
        [Toggle(_ARM_SURFACE)] _ArmSurface("手臂贴图", Float) = 0
        [Normal] _BumpMap("法线", 2D) = "bump" {}
        _MetallicGlossMap("表面参数 · 金属 / 光滑 / 遮蔽", 2D) = "white" {}
        _ArmCoat("手臂涂装", 2D) = "white" {}
        [Toggle(_ORCHID_V10)] _V10("V10 渐变", Float) = 0
        _TrimMap("色带原图", 2D) = "white" {}
        [Enum(Red,0,Blue,1)] _Blue("配色", Float) = 0
        _EmissionStrength("色带发光", Range(0,16)) = 3.8
        _GripGlow("握柄发光", Range(0,1)) = .42
        _Fill("近景补光", Range(0, 1)) = .41
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ _ARM_SURFACE _ORCHID_V10
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap);
            SAMPLER(sampler_MetallicGlossMap);
            #if defined(_ARM_SURFACE)
                TEXTURE2D(_ArmCoat);
            #elif defined(_ORCHID_V10)
                #include "Assets/DarkWoods/Breakwater/Orchid/V10/OrchidSurface.hlsl"
                TEXTURE2D(_TrimMap);
            #endif
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Fill;
                half _Blue, _EmissionStrength, _GripGlow;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                #if defined(_ORCHID_V10)
                    half4 trim : TEXCOORD4;
                #endif
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, float4 tangent : TANGENT, half4 color : COLOR)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                #if defined(_ORCHID_V10)
                    o.trim = color;
                #endif
                o.tangentWS = half4(TransformObjectToWorldDir(tangent.xyz), tangent.w * GetOddNegativeScale());
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                half3 face = NormalizeNormalPerPixel(i.normalWS);
                half3 tangent = normalize(i.tangentWS.xyz);
                half3 bitangent = cross(face, tangent) * i.tangentWS.w;
                half3 detail = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), .74h);
                inputData.normalWS = normalize(mul(detail, half3x3(tangent, bitangent, face)));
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
                surface.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half4 mask = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv);
                #if defined(_ARM_SURFACE)
                    // Preserve the authored arm panel and joint boundaries beneath the new finish.
                    surface.albedo *= SAMPLE_TEXTURE2D(_ArmCoat, sampler_BaseMap, i.uv).rgb * 2.55h;
                #elif defined(_ORCHID_V10)
                    // Keep the detailed coat under the V10 coloured inlays.
                    half3 tex = SAMPLE_TEXTURE2D(_TrimMap, sampler_BaseMap, i.uv).rgb;
                    half3 paint;
                    half trim = OrchidSurface(tex, i.trim, _Blue, _GripGlow, _EmissionStrength.xxx, paint, surface.emission);
                    surface.albedo = lerp(surface.albedo, paint, trim);
                #endif
                surface.metallic = mask.r;
                surface.smoothness = mask.g;
                surface.occlusion = mask.b;
                surface.alpha = 1;
                // Workwear grain sits below the authored panel seams and metal trim.
                half3 fine = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv*8.73h).rgb;
                half scuff = smoothstep(.62h,.89h,fine.r)*fine.b;
                #if defined(_ARM_SURFACE)
                    surface.albedo *= half3(.78,.75,.712) * (.84h+.43h*fine.g);
                    surface.albedo += half3(.061h,.044h,.029h)*scuff;
                    surface.smoothness=saturate(mask.g*.74h+.09h+fine.g*.101h);
                #else
                    surface.albedo=lerp(surface.albedo*half3(.49h,.474h,.445h),surface.albedo,saturate(surface.metallic+.21h));
                    surface.smoothness=saturate(mask.g*.84h+.125h*fine.g);
                #endif
                half4 lit = UniversalFragmentPBR(inputData, surface);
                // Low-level skylight for the near field. Broad rough lobes on the glove,
                // tighter reflections on the exposed alloy. Preserve dark recesses.
                half3 n = TransformWorldToViewDir(inputData.normalWS);
                half3 v = TransformWorldToViewDir(inputData.viewDirectionWS);
                half3 key = normalize(half3(-.64h, .78h, .51h));
                half gloss = surface.smoothness;
                half sheen = pow(saturate(dot(n,normalize(key+v))), 14.0h + 124.0h * gloss * gloss);
                half rim = Pow4(1-saturate(dot(n,v))) * saturate(n.y+.39h);
                half wrap = saturate(dot(n,key)*.68h+.32h);
                half visibility = lerp(.18h,1.0h,surface.occlusion);
                // Use the local probe's broad colour, including the garage and gate.
                half3 ambient = GlossyEnvironmentReflection(inputData.normalWS, i.positionWS,
                    .86h, 1.0h, inputData.normalizedScreenSpaceUV);
                half3 environment = .56h + .56h * saturate(sqrt(max(ambient, 0.0h)) * 1.9h);
                half3 tint = lerp(half3(.86h,.91h,1),sqrt(saturate(surface.albedo)),surface.metallic*.68h);
                half3 diffuse = surface.albedo * (.17h + wrap * .67h) * (1-.39h*surface.metallic);
                half3 spec = tint * (.10h * rim + (.08h+.36h*surface.metallic) * sheen * gloss);
                // The long, soft reflection is visible mainly on upward-facing satin edges.
                half3 reflected = reflect(-v,n);
                half band = 1.0h - smoothstep(.05h, .58h, abs(reflected.y-.57h));
                half sky = saturate(n.y*.83h + .4h);
                spec += tint * (.13h * sky * band * gloss * surface.metallic);
                #if defined(_ARM_SURFACE)
                    // Soft grazing reflection on the rounded fingers, strongest on the outer edge.
                    half grazing = 1.0h - saturate(dot(n,v));
                    spec += half3(.055h,.072h,.086h) * grazing * grazing * (.45h+.55h*sky);
                #endif
                lit.rgb = lit.rgb * (.67h+.33h*visibility) + _Fill * environment * visibility * (diffuse+spec);
                return lit;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
