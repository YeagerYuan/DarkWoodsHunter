Shader "DarkWoods/Svalbard/Thaw"
{
    Properties
    {
        [NoScaleOffset] _Cycle("冻融",2D)="gray"{}
        [NoScaleOffset] _Seep("地表水与盐析",2D)="black"{}
        [NoScaleOffset] _Apertures("天窗与遮光",2D)="black"{}
        _Scatter("散射",Range(0,.015))=.0026
        _Glint("水镜",Range(0,1))=.82
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Thaw"
            Cull Off ZTest Always ZWrite Off
            Blend One OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Full
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_Cycle);
            #include "Pool.hlsl"
            #include "Aperture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Scatter;
                float _Glint;
            CBUFFER_END

            float4 Full(uint id:SV_VertexID):SV_POSITION {return GetFullScreenTriangleVertexPosition(id);}
            float SceneDepth(float2 uv)
            {
                uv=ClampAndScaleUVForBilinear(uv,_CameraDepthTexture_TexelSize.xy);
                return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,uv,0).r;
            }

            // 查找反射光线前方的几何交点。折半细化后丢弃跨过薄前景的伪交点与反射屏幕边缘。
            half4 ReflectFloor(float3 p,float3 view,float d)
            {
                half ink=Liquid(WaterLevel(p).r);
                if(ink<=.004)return 0;
                half2 ripple=SAMPLE_TEXTURE2D_LOD(_Cycle,sampler_LinearRepeat,p.xz*.492,2.75).ra-.48;
                float3 normal=normalize(float3(ripple.x*.024,1.,ripple.y*.024));
                float3 ray=reflect(view,normal);
                if(ray.y<.015)return 0;
                float4 clip=ComputeScreenPos(TransformWorldToHClip(p+float3(0.,.009,0.)));
                float4 stepCS=ComputeScreenPos(TransformWorldToHClip(p+ray+float3(0.,.009,0.)))-clip;
                float a=.021;
                UNITY_LOOP for(int k=1;k<=18;k++)
                {
                    float b=.048+min(24.,8.+d*.98)*(k*k/324.);
                    float4 pr=clip+stepCS*b;
                    float2 uv=pr.xy/max(.001,pr.w);
                    if(pr.w<.12||any(abs(uv-.5)>.499))break;
                    float delta=pr.w-LinearEyeDepth(SceneDepth(uv),_ZBufferParams);
                    if(delta>=0.)
                    {
                        UNITY_UNROLL for(int j=0;j<5;j++)
                        {
                            float mid=(a+b)*.5;
                            pr=clip+stepCS*mid;
                            float2 crossUV=pr.xy/pr.w;
                            float offset=pr.w-LinearEyeDepth(SceneDepth(crossUV),_ZBufferParams);
                            if(offset>0.){b=mid;uv=crossUV;delta=offset;}
                            else a=mid;
                        }
                        float fade=1.-smoothstep(.365,.499,max(abs(uv.x-.5),abs(uv.y-.5)));
                        float valid=1.-smoothstep(.039+b*.019,.14+b*.052,delta);
                        float glancing=pow(saturate(1.-ray.y),4.);
                        float amount=_Glint*(.234+.766*glancing)*valid*fade*smoothstep(.029,.17,b)*ink;
                        amount*=1.-smoothstep(19.,34.,d);
                        uv=ClampAndScaleUVForBilinear(uv,_CameraOpaqueTexture_TexelSize.xy);
                        half3 image=SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_LinearClamp,uv,0).rgb;
                        return half4(min(3.58,image)*amount,amount);
                    }
                    a=b;
                }
                return 0;
            }

            half4 Fragment(float4 raster:SV_POSITION):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(raster.xy);
                float raw=SceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    raw=lerp(UNITY_NEAR_CLIP_VALUE,1.,raw);
                #endif
                float3 p=ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
                float3 eye=GetCameraPositionWS();
                float3 path=p-eye;
                float dist=max(.0001,length(path));
                float3 dir=path/dist;
                float3 plane=cross(ddx(p),ddy(p));
                float jitter=frac(52.982*frac(dot(raster.xy,float2(.06711056,.00583715))));
                half4 sum=0;
                UNITY_BRANCH if(dir.y<-.026 && dist<34. && plane.y*plane.y>.967*dot(plane,plane) && _Glint>0)
                    sum=ReflectFloor(p,dir,dist);
                UNITY_BRANCH if(_Scatter>0)
                    sum.rgb+=Aperture(eye,dir,dist,jitter)*_Scatter;
                return sum;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
