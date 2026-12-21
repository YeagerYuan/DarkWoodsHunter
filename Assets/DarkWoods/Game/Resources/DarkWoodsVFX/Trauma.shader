Shader "DarkWoods/Trauma"
{
 Properties { _Severity ("Severity", Range(0,1)) = 0 }
 SubShader
 {
  Tags { "Queue"="Overlay" "RenderType"="Transparent" }
  ZTest Always ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #include "UnityCG.cginc"
   float _Severity;
   half4 frag(v2f_img i):SV_Target
   {
     float2 d=abs(i.uv*2-1);
     float edge=pow(d.x,4)+pow(d.y,4);
     float pulse=saturate(sin(_Time.y*7))*saturate(sin(_Time.y*3.5));
     float grain=frac(sin(dot(floor(i.uv*512),float2(41.3,73.5)))*711.3);
     return half4(.37+.23*pulse,.009,.006,saturate(edge*(.64+.16*grain+.15*pulse))*_Severity);
   }
   ENDCG
  }
 }
}