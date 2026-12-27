Shader "DarkWoods/Svalbard/Condensate"
{
    Properties
    {
        [NoScaleOffset] _Plume("冷凝旋流",2D)="gray"{}
        _Opacity("雾量",Range(0,2))=1
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-40" "DisableBatching"="True"}
        Pass
        {
            Name "ColdAir"
            Tags{"LightMode"="SRPDefaultUnlit"}
            Cull Front
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Plume);
            CBUFFER_START(UnityPerMaterial)
                half _Opacity;
            CBUFFER_END
            // 每个局部雾团的椭球中心和半径保存在网格中。相交段同时受不透明表面和视点约束。
            struct Input {float4 pos:POSITION;float3 center:NORMAL;float2 uv:TEXCOORD0;float4 data:TEXCOORD3;half4 color:COLOR;};
            struct Output {
                float4 pos:SV_POSITION;float3 ray:TEXCOORD0;
                nointerpolation float3 start:TEXCOORD1;nointerpolation float3 inverseExtent:TEXCOORD2;
                nointerpolation half4 tint:COLOR;nointerpolation float3 air:TEXCOORD3;
            };
            Output Vert(Input v)
            {
                Output o;
                float3 world=TransformObjectToWorld(v.pos.xyz);
                o.pos=TransformWorldToHClip(world);
                o.ray=world-GetCameraPositionWS();
                o.inverseExtent=rcp(max(v.data.xyz,.02));
                o.start=(GetCameraPositionWS()-TransformObjectToWorld(v.center))*o.inverseExtent;
                o.tint=v.color;
                o.air=float3(v.uv,v.data.w);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                UNITY_BRANCH if(_CameraDepthTexture_TexelSize.z<4.||unity_OrthoParams.w>.5)discard;
                float3 view=normalize(i.ray);
                float3 perMeter=view*i.inverseExtent;
                float invStep=rsqrt(dot(perMeter,perMeter));
                float3 axis=perMeter*invStep;
                float closest=-dot(i.start,axis);
                float3 middle=i.start+closest*axis;
                float disc=1.-dot(middle,middle);
                clip(disc-.0001);
                float r=sqrt(max(0.,disc));
                float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
                float depth=scene/max(.015,-TransformWorldToViewDir(view).z);
                float lo=max(-r,-closest+.022/invStep);
                float hi=min(r,depth/invStep-closest);
                clip(hi-lo-.002);
                float mode=i.air.x;
                float steam=step(.5,mode)-step(1.5,mode);
                float glow=step(1.5,mode);
                float seed=i.air.y;
                float t=_Time.y*i.air.z;
                float thickness=hi-lo;
                float depthRange=thickness*invStep;
                float fade=smoothstep(.004,.167,depthRange);
                // 天光本体来自灯具，保留高处一层极淡的远雾。
                float density=max(0.,thickness*(disc-(hi*hi+hi*lo+lo*lo)/3.))*.75;
                if(glow>.5)return half4(i.tint.rgb,i.tint.a*density*_Opacity*.27*fade);
                float3 offset=lerp(float3(.103,-.008,.026),float3(.088,.226,-.023),steam)*t;
                float3 q=middle+axis*((hi+lo)*.5);
                float3 v=axis*(thickness*.206);
                float wide=1.-steam;
                // 沿穿透段取两层相干密度，近处不再能看清烟团外壳。流向取决于排气或贴地横风。
                float body=0.;
                float mip=clamp(log2(max(.9,closest*invStep*.075)),.32,3.9);
                UNITY_UNROLL for(int j=0;j<2;j++)
                {
                    float3 p=q+v*(2.*j-1.);
                    float3 z=p*lerp(float3(.435,.181,.536),float3(.288,.341,.35),steam)-offset;
                    float2 u=lerp(z.xz+z.y*float2(.13,-.345),z.xy+z.z*float2(.324,.239),steam)+seed;
                    float4 flow=SAMPLE_TEXTURE2D_LOD(_Plume,sampler_LinearRepeat,u*.675+float2(-.016,.021)*t,mip);
                    float2 curl=(flow.zw-.5)*(.136+.062*steam);
                    float4 eddy=SAMPLE_TEXTURE2D_LOD(_Plume,sampler_LinearRepeat,
                        u*1.163+curl+float2(.026,-.008)*t+float2(.41,.257),mip+.27);
                    float field=.57*flow.r+.69*eddy.r+.236*eddy.g;
                    float3 reach=p;
                    reach.xz+=curl*.94;
                    float jet=saturate(1.-dot(reach,reach));
                    float mask=smoothstep(.36,1.22,field+jet*.37);
                    float grain=clamp(.24+.521*flow.g+.89*eddy.g,.27,1.68);
                    body+=jet*(.061+1.21*mask)*grain;
                }
                float uFog=body*thickness*.375;
                float inside=lerp(.24*density+.816*uFog,uFog,steam);
                float shade=1.-exp(-i.tint.a*inside*_Opacity*(1.135+.212*wide));
                half3 tint=i.tint.rgb*lerp(.917,1.043,saturate(body*.48));
                return half4(tint,shade*fade);
            }
            ENDHLSL
        }
    }
}
