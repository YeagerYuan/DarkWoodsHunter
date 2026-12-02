using UnityEngine;
namespace DarkWoods
{
    public class SampleProp : MonoBehaviour
    {
        public enum Type { 自动门, 武器架, 敌人生成器 }
        public Type 类型;public MonsterData 敌人;public int 武器类型,数量=1;
        public float 重生时间=4,初始等待=5;
        public Transform[] 门板; Vector3[] closed;float next,openness;bool available=true;
        int spawned;Monster live;
        void Start(){next=Time.time+初始等待;if(门板!=null){closed=new Vector3[门板.Length];for(int i=0;i<门板.Length;i++)closed[i]=门板[i].localPosition;}}
        void Update(){
            var h=Hunter.Current;if(!h)return;
            if(类型==Type.敌人生成器){if(!live && spawned<数量 && Time.time>=next){live=h.arena.Spawn(敌人,transform.position);spawned++;next=Time.time+重生时间;}return;}
            float distance=Vector3.Distance(transform.position,h.transform.position);
            if(类型==Type.自动门&&closed!=null){openness=Mathf.MoveTowards(openness,distance<3.1f?1:0,Time.deltaTime*2);for(int i=0;i<closed.Length;i++)门板[i].localPosition=closed[i]+Vector3.up*openness*2.75f;}
            if(类型==Type.武器架){if(!available&&Time.time>=next)SetVisible(true);if(available&&distance<1.7f){h.PickupSample(武器类型);SetVisible(false);next=Time.time+重生时间;}}
        }
        void SetVisible(bool on){available=on;foreach(var r in GetComponentsInChildren<Renderer>())if(r.name=="Mesh")r.enabled=on;}
    }
}
