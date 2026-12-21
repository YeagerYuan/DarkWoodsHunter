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
        int hits, painted = -1;
        public int Remaining => Mathf.Max(0, Mathf.Max(1, 击破所需命中) - hits);

        void OnValidate(){击破所需命中=Mathf.Max(1,击破所需命中);painted=-1;}
        void OnEnable(){Paint();}
        void Update(){if(painted!=(int)颜色)Paint();}
        void Paint(){
            if(!面板)return;
            var block=new MaterialPropertyBlock();
            面板.GetPropertyBlock(block);
            Color tint=颜色==BarrierColor.黑色?new Color(.105f,.12f,.14f):颜色==BarrierColor.红色?new Color(.74f,.065f,.045f):new Color(.045f,.35f,.83f);
            block.SetColor("_Tint",tint);面板.SetPropertyBlock(block);painted=(int)颜色;
        }

        // Neutral weapons and melee pass null. Only the two polarity pistols carry a color.
        public bool Strike(GateColor? gun){
            if(!isActiveAndEnabled || Remaining==0)return false;
            if(颜色==BarrierColor.红色 && gun!=GateColor.红色 || 颜色==BarrierColor.蓝色 && gun!=GateColor.蓝色 || 颜色==BarrierColor.黑色 && gun!=null)return false;
            hits++;
            if(Remaining==0){ImpactPrint.DetachUnder(transform);gameObject.SetActive(false);Destroy(gameObject);}
            return true;
        }
    }
}
