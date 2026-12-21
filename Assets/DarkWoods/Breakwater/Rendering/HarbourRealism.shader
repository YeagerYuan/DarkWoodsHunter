Shader "Hidden/DarkWoods/HarbourRealism"
{
    Properties {}

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull Off
        ZWrite Off
        ZTest Always

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

        float4 _HarbourSunDir;       // xyz = direction TO sun (normalized), w = has sun (0/1)
        float4 _HarbourSunColor;     // rgb = sun color, a = sun intensity
        float4 _HarbourSunScreenPos; // xy = sun uv, z = facing factor [0..1], w = on-screen visibility
        float4 _HarbourFrameParams;  // x = frameCount % 64, y = width, z = height, w = nearExclude

        // Contact Shadows
        float4 _ContactParams;       // x = intensity, y = length, z = steps, w = thickness
        float4 _ContactFadeParams;   // x = maxDistance, y = nearExclude
        float4 _ContactTint;         // rgb = shadow tint

        // SSR
        TEXTURE2D_X(_HarbourSSRTexture);
        float4 _HarbourSSRTexelSize;
        float4 _SSRParams;           // x = intensity, y = maxDistance, z = steps, w = thickness
        float4 _SSRSurfaceParams;    // x = groundWetness, y = wallGrazing, z = edgeFade, w = blurRadius
        float4 _SSRZoneParams;       // x = suppressNearPlanar
        float _HarbourMirrorEnabled; // global set by HarbourWater.cs

        // Atmospheric Height Fog & Sun Shafts
        float4 _AtmosParams;         // x = intensity, y = density, z = startDistance, w = baseHeight
        float4 _AtmosHeightParams;   // x = heightFalloff, y = sunScatterIntensity, z = sunScatterPower, w = skyFogInfluence
        float4 _AtmosFogColor;
        float4 _AtmosSunScatterColor;
        float4 _SunShaftParams;      // x = intensity, y = samples

        float HarbourIGN(float2 pixelCoord)
        {
            float2 p = pixelCoord + _HarbourFrameParams.x * float2(5.588238, 11.176476);
            return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715))));
        }

        bool IsSkyDepth(float rawDepth)
        {
            #if UNITY_REVERSED_Z
                return rawDepth <= 1e-6;
            #else
                return rawDepth >= 1.0 - 1e-6;
            #endif
        }

        float Hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float ValueNoise2D(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            float2 u = f * f * (3.0 - 2.0 * f);
            float a = Hash21(i);
            float b = Hash21(i + float2(1.0, 0.0));
            float c = Hash21(i + float2(0.0, 1.0));
            float d = Hash21(i + float2(1.0, 1.0));
            return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
        }

        float HarbourWetnessMask(float3 worldPos, float3 normalWS, out float puddleMask)
        {
            float up = smoothstep(0.76, 0.97, normalWS.y);

            // Multi-scale rain-slicked puddle & wet-film pattern anchored in world space
            float n0 = ValueNoise2D(worldPos.xz * 0.14);
            float n1 = ValueNoise2D(worldPos.xz * 0.41 + float2(13.7, -9.2));
            float n2 = ValueNoise2D(worldPos.xz * 1.15 + float2(-5.4, 21.1));
            float rainPattern = n0 * 0.52 + n1 * 0.33 + n2 * 0.15;

            // Drier inside B1 underground garage (y < -1.0)
            float outdoor = smoothstep(-2.0, -0.1, worldPos.y);
            float film = up * lerp(0.30, 1.0, outdoor) * smoothstep(0.22, 0.72, rainPattern);
            puddleMask = up * outdoor * smoothstep(0.52, 0.80, rainPattern);

            // Yield gently on flat wet apron zones where HarbourWater planar mirror is already active
            if (_HarbourMirrorEnabled > 0.5 && abs(worldPos.y - 0.14) < 0.12)
            {
                float suppress = saturate(_SSRZoneParams.x);
                film *= (1.0 - suppress * 0.65);
                puddleMask *= (1.0 - suppress);
            }

            return saturate(film * 0.58 + puddleMask * 0.42);
        }

        // =========================================================================
        // Pass 0: Screen Space Contact Shadows
        // =========================================================================
        half4 FragContactShadows(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

            float intensity = _ContactParams.x;
            if (intensity <= 0.001 || _HarbourSunDir.w < 0.5)
                return src;

            float rawDepth = SampleSceneDepth(uv);
            if (IsSkyDepth(rawDepth))
                return src;

            float eyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
            float maxDist = _ContactFadeParams.x;
            float nearExclude = _ContactFadeParams.y;
            if (eyeDepth > maxDist || eyeDepth < nearExclude * 0.85)
                return src;

            float3 worldPos = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
            float3 normalWS = SafeNormalize(SampleSceneNormals(uv));
            float3 sunDir = _HarbourSunDir.xyz;

            float ndl = dot(normalWS, sunDir);
            if (ndl <= 0.02)
                return src;

            float nearFade = smoothstep(nearExclude * 0.85, nearExclude + 0.35, eyeDepth);
            float farFade = 1.0 - smoothstep(maxDist * 0.68, maxDist, eyeDepth);
            float facingFade = smoothstep(0.02, 0.20, ndl);

            int steps = (int)_ContactParams.z;
            float rayLen = _ContactParams.y * lerp(0.75, 1.45, saturate(eyeDepth / 25.0));
            float stepLen = rayLen / max(1.0, (float)steps);
            float thickness = _ContactParams.w * (1.0 + eyeDepth * 0.04);

            // Offset slightly along normal to avoid self-intersection on sloped concrete
            float3 rayOrigin = worldPos + normalWS * (0.012 + eyeDepth * 0.0008);
            float jitter = HarbourIGN(input.positionCS.xy);

            float occluded = 0.0;
            [loop]
            for (int i = 0; i < steps; i++)
            {
                float t = (i + jitter + 0.25) * stepLen;
                float3 sampleWS = rayOrigin + sunDir * t;
                float3 ndc = ComputeNormalizedDeviceCoordinatesWithZ(sampleWS, UNITY_MATRIX_VP);
                if (ndc.x <= 0.0 || ndc.x >= 1.0 || ndc.y <= 0.0 || ndc.y >= 1.0)
                    break;

                float sceneRaw = SampleSceneDepth(ndc.xy);
                if (IsSkyDepth(sceneRaw))
                    continue;

                float sampleEye = LinearEyeDepth(ndc.z, _ZBufferParams);
                float sceneEye = LinearEyeDepth(sceneRaw, _ZBufferParams);
                if (sceneEye < nearExclude)
                    continue;

                float delta = sampleEye - sceneEye;
                if (delta > 0.008 && delta < thickness)
                {
                    float soft = 1.0 - smoothstep(thickness * 0.45, thickness, delta);
                    float distWeight = 1.0 - saturate(t / rayLen);
                    occluded = max(occluded, soft * lerp(0.55, 1.0, distWeight));
                    if (occluded > 0.95)
                        break;
                }
            }

            float shadowAmount = occluded * intensity * nearFade * farFade * facingFade;
            half3 darkened = src.rgb * lerp(half3(1.0, 1.0, 1.0), (half3)_ContactTint.rgb * 0.54h, (half)shadowAmount);
            return half4(darkened, src.a);
        }

        // =========================================================================
        // Pass 1: Screen Space Reflections - Half-Res Ray March Trace
        // =========================================================================
        half4 FragSSRTrace(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;

            float intensity = _SSRParams.x;
            if (intensity <= 0.001)
                return half4(0, 0, 0, 0);

            float rawDepth = SampleSceneDepth(uv);
            if (IsSkyDepth(rawDepth))
                return half4(0, 0, 0, 0);

            float eyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
            float nearExclude = max(0.85, _HarbourFrameParams.w);
            if (eyeDepth < nearExclude || eyeDepth > 180.0)
                return half4(0, 0, 0, 0);

            float3 worldPos = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
            float3 normalWS = SafeNormalize(SampleSceneNormals(uv));
            float3 viewDir = SafeNormalize(_WorldSpaceCameraPos.xyz - worldPos);
            float ndv = saturate(dot(normalWS, viewDir));

            float puddleMask;
            float groundWet = HarbourWetnessMask(worldPos, normalWS, puddleMask) * _SSRSurfaceParams.x;
            float fresnel = pow(1.0 - ndv, 4.0);
            float wallWeight = (1.0 - smoothstep(0.75, 0.95, normalWS.y)) * _SSRSurfaceParams.y * (0.12 + 0.88 * fresnel);
            float groundWeight = groundWet * (0.18 + 0.82 * fresnel) * lerp(0.72, 1.15, puddleMask);

            float surfaceReflectivity = saturate(max(groundWeight, wallWeight));
            if (surfaceReflectivity < 0.025)
                return half4(0, 0, 0, 0);

            float3 reflDir = normalize(reflect(-viewDir, normalWS));
            // Skip rays pointing sharply back toward the camera (cannot hit visible front-side surfaces)
            float camAlign = dot(reflDir, viewDir);
            float backFade = 1.0 - smoothstep(0.35, 0.85, camAlign);
            if (backFade <= 0.01)
                return half4(0, 0, 0, 0);

            int steps = (int)_SSRParams.z;
            float maxDist = _SSRParams.y;
            float baseThickness = _SSRParams.w;

            float3 rayOrigin = worldPos + normalWS * (0.03 + eyeDepth * 0.002);
            float jitter = HarbourIGN(input.positionCS.xy);

            bool hit = false;
            float2 hitUV = 0;
            float hitT = 0;
            float prevT = 0;

            [loop]
            for (int i = 0; i < steps; i++)
            {
                float frac0 = ((float)i + jitter) / max(1.0, (float)steps);
                float t = (0.15 + pow(frac0, 1.45) * maxDist);
                float3 sampleWS = rayOrigin + reflDir * t;
                float3 ndc = ComputeNormalizedDeviceCoordinatesWithZ(sampleWS, UNITY_MATRIX_VP);

                if (ndc.x <= 0.0 || ndc.x >= 1.0 || ndc.y <= 0.0 || ndc.y >= 1.0)
                    break;
                #if UNITY_REVERSED_Z
                    if (ndc.z <= 0.0 || ndc.z >= 1.0) break;
                #else
                    if (ndc.z <= 0.0 || ndc.z >= 1.0) break;
                #endif

                float sceneRaw = SampleSceneDepth(ndc.xy);
                if (IsSkyDepth(sceneRaw))
                {
                    prevT = t;
                    continue;
                }

                float sampleEye = LinearEyeDepth(ndc.z, _ZBufferParams);
                float sceneEye = LinearEyeDepth(sceneRaw, _ZBufferParams);
                if (sceneEye < nearExclude)
                {
                    prevT = t;
                    continue;
                }

                float thickness = baseThickness * (1.0 + t * 0.065 + sampleEye * 0.015);
                float delta = sampleEye - sceneEye;
                if (delta > 0.0 && delta < thickness)
                {
                    // 5-step binary refinement between prevT and t
                    float lo = prevT;
                    float hi = t;
                    float2 refinedUV = ndc.xy;
                    [unroll]
                    for (int b = 0; b < 5; b++)
                    {
                        float mid = 0.5 * (lo + hi);
                        float3 midWS = rayOrigin + reflDir * mid;
                        float3 midNDC = ComputeNormalizedDeviceCoordinatesWithZ(midWS, UNITY_MATRIX_VP);
                        float midSceneRaw = SampleSceneDepth(saturate(midNDC.xy));
                        float midSampleEye = LinearEyeDepth(midNDC.z, _ZBufferParams);
                        float midSceneEye = LinearEyeDepth(midSceneRaw, _ZBufferParams);
                        if (!IsSkyDepth(midSceneRaw) && midSceneEye >= nearExclude && midSampleEye > midSceneEye)
                        {
                            hi = mid;
                            refinedUV = midNDC.xy;
                        }
                        else
                        {
                            lo = mid;
                        }
                    }

                    // Reject grazing hits that land back on first-person viewmodel
                    float finalRaw = SampleSceneDepth(saturate(refinedUV));
                    float finalSceneEye = LinearEyeDepth(finalRaw, _ZBufferParams);
                    if (!IsSkyDepth(finalRaw) && finalSceneEye >= nearExclude)
                    {
                        hit = true;
                        hitUV = saturate(refinedUV);
                        hitT = hi;
                        break;
                    }
                }
                prevT = t;
            }

            if (!hit)
                return half4(0, 0, 0, 0);

            // Screen-edge smooth fade
            float edgeMargin = max(0.02, _SSRSurfaceParams.z);
            float2 edgeDist = min(hitUV, 1.0 - hitUV);
            float edgeFade = smoothstep(0.0, edgeMargin, min(edgeDist.x, edgeDist.y));
            float distFade = 1.0 - smoothstep(maxDist * 0.55, maxDist, hitT);
            float camDistFade = 1.0 - smoothstep(95.0, 175.0, eyeDepth);
            float nearFade = smoothstep(nearExclude, nearExclude + 0.65, eyeDepth);

            half3 hitColor = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, hitUV).rgb;
            // Suppress extreme HDR fireflies while keeping glowing lamps vivid
            float maxChan = max(hitColor.r, max(hitColor.g, hitColor.b));
            if (maxChan > 8.0)
                hitColor *= (half)(8.0 / maxChan);

            float confidence = saturate(surfaceReflectivity * edgeFade * distFade * camDistFade * backFade * nearFade);
            return half4(hitColor, (half)confidence);
        }

        // =========================================================================
        // Pass 2: Screen Space Reflections - Depth/Normal Bilateral Blur & Composite
        // =========================================================================
        half4 FragSSRComposite(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            half4 baseColor = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

            float intensity = _SSRParams.x;
            if (intensity <= 0.001)
                return baseColor;

            float rawDepth = SampleSceneDepth(uv);
            if (IsSkyDepth(rawDepth))
                return baseColor;

            float eyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
            float nearExclude = max(0.85, _HarbourFrameParams.w);
            if (eyeDepth < nearExclude || eyeDepth > 180.0)
                return baseColor;

            float3 worldPos = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
            float3 centerNormal = SafeNormalize(SampleSceneNormals(uv));

            float puddleMask;
            HarbourWetnessMask(worldPos, centerNormal, puddleMask);

            // Sharper reflections in standing puddles, wider glossy blur on damp concrete/walls
            float blurScale = _SSRSurfaceParams.w * lerp(1.50, 0.65, puddleMask);
            float2 texel = _HarbourSSRTexelSize.xy * blurScale;

            static const float2 kOffsets[9] = {
                float2(0, 0),
                float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1),
                float2(1, 1), float2(-1, 1), float2(1, -1), float2(-1, -1)
            };
            static const float kGauss[9] = {
                0.24, 0.12, 0.12, 0.12, 0.12, 0.07, 0.07, 0.07, 0.07
            };

            half3 accumColor = 0;
            half accumAlpha = 0;
            half totalWeight = 0;

            [unroll]
            for (int k = 0; k < 9; k++)
            {
                float2 suv = saturate(uv + kOffsets[k] * texel);
                half4 sampleSSR = SAMPLE_TEXTURE2D_X(_HarbourSSRTexture, sampler_LinearClamp, suv);
                float sRaw = SampleSceneDepth(suv);
                float sEye = LinearEyeDepth(sRaw, _ZBufferParams);
                float3 sNormal = SafeNormalize(SampleSceneNormals(suv));

                float depthDiff = abs(sEye - eyeDepth) / max(0.5, eyeDepth * 0.08);
                float depthWeight = exp(-depthDiff * depthDiff * 2.5);
                float normalWeight = pow(saturate(dot(centerNormal, sNormal)), 6.0);
                half w = (half)(kGauss[k] * depthWeight * normalWeight);

                accumColor += sampleSSR.rgb * sampleSSR.a * w;
                accumAlpha += sampleSSR.a * w;
                totalWeight += w;
            }

            if (totalWeight <= 1e-4h || accumAlpha <= 1e-4h)
                return baseColor;

            half3 reflColor = accumColor / max(accumAlpha, 1e-4h);
            half reflWeight = saturate((accumAlpha / totalWeight) * (half)intensity);

            // Energy-conserving realistic wet reflection blend: dark asphalt picks up crisp reflections,
            // while already bright speculars / emissives are never washed out.
            half3 result = lerp(baseColor.rgb, max(baseColor.rgb * 0.90h, reflColor * 1.05h), reflWeight);
            return half4(result, baseColor.a);
        }

        // =========================================================================
        // Pass 3: Analytical Exponential Height Fog + Sun Scattering + Sun Shafts
        // =========================================================================
        half4 FragAtmosphericFog(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

            float atmosIntensity = _AtmosParams.x;
            if (atmosIntensity <= 0.001)
                return src;

            float rawDepth = SampleSceneDepth(uv);
            bool isSky = IsSkyDepth(rawDepth);
            float nearExclude = max(0.85, _HarbourFrameParams.w);

            // Reconstruct view ray direction cleanly for both sky and geometry
            float3 farWS = ComputeWorldSpacePosition(uv, isSky ? (
                #if UNITY_REVERSED_Z
                    0.0001
                #else
                    0.9999
                #endif
            ) : rawDepth, UNITY_MATRIX_I_VP);
            float3 rayVec = farWS - _WorldSpaceCameraPos.xyz;
            float dist = length(rayVec);
            float3 viewDir = rayVec / max(1e-4, dist);

            // Sun Mie forward scattering term (Henyey-Greenstein-like warm scatter)
            float3 sunDir = _HarbourSunDir.xyz;
            float sunCos = saturate(dot(viewDir, sunDir));
            float sunMie = pow(sunCos, max(1.0, _AtmosHeightParams.z)) * _AtmosHeightParams.y * _HarbourSunDir.w;
            half3 scatterFogColor = (half3)_AtmosFogColor.rgb + (half3)_AtmosSunScatterColor.rgb * (half)sunMie;

            // Screen-space occluded crepuscular sun shafts
            half shaftLight = 0;
            float shaftIntensity = _SunShaftParams.x * _HarbourSunScreenPos.z * _HarbourSunScreenPos.w * _HarbourSunDir.w;
            if (shaftIntensity > 0.002)
            {
                int shaftSteps = (int)_SunShaftParams.y;
                float2 sunUV = _HarbourSunScreenPos.xy;
                float2 deltaUV = (sunUV - uv);
                float maxRayUV = min(length(deltaUV), 0.72);
                float2 stepUV = normalize(deltaUV + float2(1e-5, 0)) * (maxRayUV / max(1.0, (float)shaftSteps));
                float jitter = HarbourIGN(input.positionCS.xy);

                float decay = 1.0;
                float accum = 0.0;
                float weightSum = 0.0;
                [loop]
                for (int s = 0; s < shaftSteps; s++)
                {
                    float2 suv = uv + stepUV * ((float)s + jitter);
                    if (suv.x < 0.0 || suv.x > 1.0 || suv.y < 0.0 || suv.y > 1.0)
                        break;
                    float sRaw = SampleSceneDepth(suv);
                    float skyHit = IsSkyDepth(sRaw) ? 1.0 : 0.0;
                    accum += skyHit * decay;
                    weightSum += decay;
                    decay *= 0.91;
                }
                float shaftFactor = accum / max(1e-4, weightSum);
                // Smooth angular envelope around sun direction
                float sunHalo = pow(sunCos, 2.5);
                shaftLight = (half)(shaftFactor * sunHalo * shaftIntensity);
            }

            if (isSky)
            {
                // Blend subtle coastal horizon haze & sun scatter into lower sky without washing out clouds
                float horizonMask = pow(1.0 - saturate(abs(viewDir.y) * 2.4), 2.0);
                float skyFog = saturate(horizonMask * _AtmosHeightParams.w * atmosIntensity);
                half3 skyResult = lerp(src.rgb, scatterFogColor, (half)skyFog);
                skyResult += (half3)_AtmosSunScatterColor.rgb * (shaftLight * 0.55h * (half)atmosIntensity);
                return half4(skyResult, src.a);
            }

            float eyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
            if (eyeDepth < nearExclude)
                return src;

            float nearFade = smoothstep(nearExclude, nearExclude + 1.0, eyeDepth);

            // Analytical exponential height fog integral
            float startDist = _AtmosParams.z;
            float effectiveDist = max(0.0, dist - startDist);
            float baseH = _AtmosParams.w;
            float falloff = max(0.001, _AtmosHeightParams.x);
            float camH = _WorldSpaceCameraPos.y - baseH;
            float dy = farWS.y - _WorldSpaceCameraPos.y;
            float fdy = falloff * dy;

            float heightIntegral = abs(fdy) > 1e-4
                ? (1.0 - exp(-fdy)) / fdy
                : 1.0;
            float opticalDepth = _AtmosParams.y * effectiveDist * exp(-falloff * max(-12.0, camH)) * heightIntegral;

            // Keep B1 indoor garage clean from exterior sea fog
            float outdoor = smoothstep(-2.4, -0.3, farWS.y) * smoothstep(-2.8, -0.6, _WorldSpaceCameraPos.y);
            float fogFactor = (1.0 - exp(-max(0.0, opticalDepth))) * outdoor * nearFade * atmosIntensity;
            fogFactor = saturate(fogFactor * 0.85);

            half3 result = lerp(src.rgb, scatterFogColor, (half)fogFactor);
            // Add directional sun shafts in front of distant megastructures / overpasses
            float shaftDistFade = smoothstep(6.0, 42.0, eyeDepth) * outdoor;
            result += (half3)_AtmosSunScatterColor.rgb * (shaftLight * (half)(shaftDistFade * atmosIntensity));

            return half4(result, src.a);
        }
        ENDHLSL

        Pass
        {
            Name "HarbourContactShadows"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FragContactShadows
            ENDHLSL
        }

        Pass
        {
            Name "HarbourSSRTrace"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FragSSRTrace
            ENDHLSL
        }

        Pass
        {
            Name "HarbourSSRComposite"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FragSSRComposite
            ENDHLSL
        }

        Pass
        {
            Name "HarbourAtmosphericFog"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment FragAtmosphericFog
            ENDHLSL
        }
    }
}
