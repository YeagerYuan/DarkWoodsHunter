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

        public void Fire() { flash=.096f; }

        void UpdateLight()
        {
            int state=owner.Changing?2:owner.polarity;
            if(state==last)return;
            var color=Effects.Polar(state);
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