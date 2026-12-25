using UnityEngine;

namespace DarkWoods
{
    // The optical assembly moves independently of the navigation root and never drives damage.
    [DisallowMultipleComponent, AddComponentMenu("黑暗森林/巡逻机器人/灯塔镜组")]
    public sealed class PatrolOptics : MonoBehaviour
    {
        public Renderer 镜组;
        public Transform 左滑盖, 右滑盖, 推进台;
        [Range(0,20)] public float 闭合角度=17.6f;
        Monster owner;
        MaterialPropertyBlock block;
        float angle, flash, offset;
        int last=-1;
        Transform nozzle;
        static readonly int Tint=Shader.PropertyToID("_BaseColor"), Emission=Shader.PropertyToID("_EmissionColor");
        public Vector3 Port => nozzle.position;

        public void Bind(Monster bot)
        {
            owner=bot;
            ApplyFinish(bot.data.近战追踪?(bot.polarity==0?PatrolSkin.赤红:PatrolSkin.海蓝):bot.data.巡逻涂装);
            offset=(GetInstanceID()&255)*.02454f;
            nozzle=推进台.Find("AttackBeacon");
            // LamentVisuals owns the signal colour and duration. Bounce it off the optics.
            var lightSource=nozzle.GetComponentInChildren<Light>(true);
            if(lightSource)
            {
                lightSource.range=1.52f;
                lightSource.transform.localPosition=new Vector3(0,.445f,.205f);
            }
            block=new MaterialPropertyBlock();
            UpdateLight();
        }

        static readonly RaycastHit[] obstruction = new RaycastHit[12];

        public bool ClearPath(Vector3 start, Vector3 end)
        {
            var delta=end-start;
            int n=Physics.RaycastNonAlloc(start, delta.normalized, obstruction, delta.magnitude, -1, QueryTriggerInteraction.Ignore);
            if(n==obstruction.Length)return false;
            for(int i=0;i<n;i++)
                if(!obstruction[i].transform.IsChildOf(owner.transform))return false;
            return true;
        }

        void ApplyFinish(PatrolSkin skin)
        {
            if(skin==PatrolSkin.原装)return;
            var (shell,trim,edge,smooth)=skin switch
            {
                PatrolSkin.玄铁黄铜 => (0x28313B,0xBA8341,0x59616B,.63f),
                PatrolSkin.极地陶瓷 => (0xE6E9E1,0x35444E,0x99ADB6,.76f),
                PatrolSkin.赤红 => (0xBE2630,0xFF7960,0x342B32,.52f),
                PatrolSkin.海蓝 => (0x175EBD,0x64D7FF,0x182F4C,.52f),
                PatrolSkin.救援橙 => (0xE47824,0xF1DEAA,0x332E2B,.44f),
                _ => (0x65704B,0xC5B58B,0x353C2B,.26f)
            };
            foreach(var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if(r==镜组 || r.name=="AttackBeacon")continue;
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                {
                    int rgb=mats[i] ? mats[i].name switch
                    {
                        "Air_Ivory" or "Air_Honey" or "Air_Fade" => shell,
                        "Air_Brass" or "Air_Seam" => trim,
                        "Air_Rim" or "Air_Iron" or "Air_Nickel" => edge,
                        _ => -1
                    } : -1;
                    if(rgb<0)continue;
                    Color c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                    var props=new MaterialPropertyBlock();
                    r.GetPropertyBlock(props,i);
                    props.SetColor(Tint,c);
                    props.SetFloat("_Smoothness",smooth);
                    props.SetFloat("_Metallic",rgb==shell && skin!=PatrolSkin.玄铁黄铜?.12f:.72f);
                    r.SetPropertyBlock(props,i);
                }
            }
        }

        public void Fire() { flash=.096f; }

        void UpdateLight()
        {
            int state=owner.Changing?2:owner.polarity;
            if(state==last)return;
            var color=owner.PolarLight;
            镜组.GetPropertyBlock(block);
            block.SetColor(Tint,color);
            block.SetColor(Emission,color*4.3f);
            镜组.SetPropertyBlock(block);
            last=state;
        }

        void LateUpdate()
        {
            if(!owner)return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(DevDebugController.FrozenAI)return;
#endif
            UpdateLight();
            angle=Mathf.MoveTowards(angle,owner.Changing?闭合角度:0f,Time.deltaTime*288f);
            左滑盖.localRotation=Quaternion.Euler(0,angle,0);
            右滑盖.localRotation=Quaternion.Euler(0,-angle,0);
            float t=Time.time*3.2f+offset;
            flash=Mathf.Max(0,flash-Time.deltaTime);
            // Tiny suspension travel. Keep the eye centred in its original hit volume.
            推进台.localRotation=Quaternion.Euler(1.4f*Mathf.Sin(t)+flash*34,0,1.53f*Mathf.Cos(t));
            transform.localPosition=Vector3.up*(.014f*Mathf.Sin(t)) - Vector3.forward*(flash*.27f);
        }
    }
}