Shader "DarkWoods/首领信物拾取轮廓"
{
    Properties
    {
        [HDR] _Color ("轮廓颜色", Color) = (0.09, 2.36, 0.76, 1)
        _Width ("轮廓宽度（像素）", Range(1,6)) = 3.2
        _Center ("物体中心", Vector) = (0,0.125,0,0)
        [HideInInspector] _ClipMin ("遮挡下界", Vector) = (-0.135,0.001,-0.135,0)
        [HideInInspector] _ClipMax ("遮挡上界", Vector) = (0.135,0.27,0.135,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Name "PickupRim"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZTest LEqual ZWrite Off
            Offset 1, 1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Center, _ClipMin, _ClipMax;
                float _Width;
            CBUFFER_END
            struct Input { float3 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 p = TransformObjectToHClip(v.positionOS);
                float4 c = TransformObjectToHClip(_Center.xyz);
                // Expand about one pivot so hard edges between mechanical parts stay joined.
                float2 direction = (p.xy * c.w - c.xy * p.w) * _ScaledScreenParams.xy;
                float2 pixel = direction / max(length(direction), 0.001);
                float width = min(_Width, 0.045 * _ScaledScreenParams.y / max(c.w, 0.01));
                p.xy += pixel * width * (2.0 * p.w) / _ScaledScreenParams.xy;
                o.positionCS = p;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // The PC renderer reserves stencil for the first-person overlay. Reject
                // pixels inside the mesh envelope. Defaults match the three cores.
                #if !defined(SHADER_API_MOBILE)
                    float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                    float depth = SampleSceneDepth(uv);
                    #if !UNITY_REVERSED_Z
                        depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                    #endif
                    float3 local = TransformWorldToObject(ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP));
                    if (all(local > _ClipMin.xyz) && all(local < _ClipMax.xyz)) discard;
                #endif
                return half4(_Color.rgb * (0.91h + 0.09h * sin(_Time.y * 3.0)), 1.0h);
            }
            ENDHLSL
        }
    }
}
