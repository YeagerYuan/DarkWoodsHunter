using UnityEngine;

namespace DarkWoods
{
    public enum BarrierColor { 黑色, 红色, 蓝色 }

    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("DarkWoods/可破坏障碍物")]
    public class BreakableBarrier : MonoBehaviour
    {
        public BarrierColor 颜色;
        [Min(1), Tooltip("只有有效命中才会扣除次数，每次攻击扣一次。")]
        public int 击破所需命中 = 3;
        [SerializeField, HideInInspector] Renderer 面板;
        [SerializeField, HideInInspector] Material[] 岩层材质, 裂隙材质;
        int hits, painted = -1;
        public int Remaining => Mathf.Max(0, Mathf.Max(1, 击破所需命中) - hits);

        void OnValidate(){击破所需命中=Mathf.Max(1,击破所需命中);painted=-1;}
        void OnEnable(){Paint();}
        void Update(){if(painted!=(int)颜色)Paint();}
        void Paint(){
            if(!面板)return;
            // 港区岩脉的首尾材质槽分别是岩层和裂隙，其余金属、碎石沿用模型原材质。
            if(岩层材质 is {Length:3} && 裂隙材质 is {Length:3}){
                var mats=面板.sharedMaterials;
                int index=(int)颜色;
                if(mats.Length>=2 && (mats[0]!=岩层材质[index] || mats[^1]!=裂隙材质[index])){
                    mats[0]=岩层材质[index];
                    mats[^1]=裂隙材质[index];
                    面板.sharedMaterials=mats;
                }
                painted=index;
                return;
            }
            var block=new MaterialPropertyBlock();
            面板.GetPropertyBlock(block);
            Color tint=颜色==BarrierColor.黑色?new Color(.105f,.12f,.14f):颜色==BarrierColor.红色?new Color(.74f,.065f,.045f):new Color(.045f,.35f,.83f);
            block.SetColor("_Tint",tint);面板.SetPropertyBlock(block);painted=(int)颜色;
        }

        // Neutral weapons and melee pass null. Only the two polarity pistols carry a color.
        public bool Strike(GateColor? gun){
            if(!isActiveAndEnabled || Remaining==0)return false;
            if(!SonnySignals.AllowBarrier(this))return false;
            if(颜色==BarrierColor.红色 && gun!=GateColor.红色 || 颜色==BarrierColor.蓝色 && gun!=GateColor.蓝色 || 颜色==BarrierColor.黑色 && gun!=null)return false;
            hits++;
            if(Remaining==0){
                SonnySignals.Broken(this);ImpactPrint.DetachUnder(transform);gameObject.SetActive(false);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if(DevShipCore)return true;
#endif
                Destroy(gameObject);
            }
            return true;
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal bool DevShipCore;
        internal void DevResetCore(){hits=0;gameObject.SetActive(false);}
#endif
    }
}
