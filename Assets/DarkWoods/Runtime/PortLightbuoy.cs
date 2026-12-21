using UnityEngine;

namespace DarkWoods
{
    [DisallowMultipleComponent, AddComponentMenu("黑暗森林/修普诺斯港/随浪航标")]
    public sealed class PortLightbuoy : MonoBehaviour
    {
        public Material 海面;
        [Range(0,1)] public float 倾斜 = .72f;
        static readonly int Wind = Shader.PropertyToID("_Wind");
        Vector3 rest;
        Quaternion heading;

        void Awake()
        {
            rest=transform.position;
            heading=transform.rotation;
        }

        // Phase and angular velocity match the low frequencies in OuterBreakwater.shader.
        static void AddWave(ref Vector3 wave, Vector3 p, float t, float x,float z,float k,float a,float shift)
        {
            float phase=(p.x*x+p.z*z)*k+shift-t*Mathf.Sqrt(9.81f*k);
            float slope=-Mathf.Cos(phase)*k*a;
            wave+=new Vector3(slope*x,Mathf.Sin(phase)*a,slope*z);
        }

        void LateUpdate()
        {
            var wave=Vector3.zero;
            float t=Time.time;
            AddWave(ref wave,rest,t,-.943f,.332f,.374f,.182f,1.153f);
            AddWave(ref wave,rest,t,-.984f,-.178f,.585f,.096f,1.712f);
            AddWave(ref wave,rest,t,-.498f,.867f,.713f,.064f,3.83f);
            AddWave(ref wave,rest,t,-.717f,-.698f,.946f,.047f,0);
            AddWave(ref wave,rest,t,.19f,.981f,1.156f,.019f,5.77f);
            wave*=海面?海面.GetFloat(Wind):1f;
            var n=new Vector3(wave.x*倾斜,1,wave.z*倾斜);
            transform.SetPositionAndRotation(rest+Vector3.up*wave.y,Quaternion.FromToRotation(Vector3.up,n)*heading);
        }
    }
}