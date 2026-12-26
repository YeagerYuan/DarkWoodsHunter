Shader "DarkWoods/Reconstruction"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _Recovery;
            float hash(float2 x){return frac(52.982*frac(dot(x,float2(.06711056,.00583715))));}
            float3 fetch(float2 uv){return SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).rgb;}
            float lum(float2 uv){return dot(fetch(uv),float3(.24,.66,.10));}
            half4 Frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.texcoord;
                if(_Recovery.y<.01)return half4(fetch(uv)*(1-_Recovery.z),1);
                float t=_Recovery.x;
                float frame=floor(t*18);
                float2 p=uv-.5;
                float r=dot(p,p);
                float row=hash(float2(floor(uv.y*39),frame));
                float block=hash(floor(uv*float2(8,21))+frame*3);
                float energy=.26+.71*exp(-t*3.7)+.18*pow(abs(sin(5.3*t)),12);
                float slip=step(.83,row)*(row-.91)*.58+step(.916,block)*(block-.955)*1.6;
                float2 q=uv+energy*(p*(.044*r+.009*sin(53*r-8*t))+float2(slip,0));
                float2 delta=energy*(p*.039+float2(.004+.004*row,0));
                float3 split=float3(lum(q+delta),lum(q),lum(q-delta));
                float3 col=lerp(split.ggg,split,.76)*float3(.88,.935,1.03);
                float noise=hash(i.positionCS.xy+frame)-.5;
                float scan=sin(i.positionCS.y*2.1);
                col=col*(1.19+.045*scan)+.016+noise*.033;
                col*=1-.95*r;
                col+=float3(.22,.26,.34)*energy*(step(.963,block)+.17*step(.942,row));
                col+=exp(-t*11)*.32;
                return half4(max(0,col)*(1-_Recovery.z),1);
            }
            ENDHLSL
        }
    }
}
