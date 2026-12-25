using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        public bool Prologue => arena && arena.gameObject.scene.name=="新手教程关_巨构版";
        public bool StoryLocked { get; internal set; }
        public bool PracticedKit, Reloaded;
        public int Deaths { get; private set; }
        public int Scope { get; private set; }
        public float Magnification => Scope==1 ? 2.5f : Scope==2 ? 5f : 1;
        int lastGun;
        readonly Stack[] loaded = new Stack[2];
        bool falling;
        float peak;
        public bool IsMarksman(int i) => EquippedKind(i) is Item.红狙 or Item.蓝狙;

        // Ammunition travels with the individual weapon, including transfers into containers.
        void SaveRounds(int i)
        {
            if (i<2 && loaded[i]!=null) loaded[i].rounds=magazine[i];
        }
        internal void SyncGuns()
        {
            if (!arena.IsPolarity) return;
            for(int i=0;i<2;i++)
            {
                var gun=pack.Equipped(i);
                if(loaded[i]==gun)continue;
                if(slot==i){reloadEnd=0;Scope=0;guard=false;}
                loaded[i]=gun;
                int cap=CapacityFor(i);
                magazine[i]=gun==null?0:gun.rounds<0?cap:Mathf.Min(cap,gun.rounds);
                SaveRounds(i);
            }
        }
        void CycleScope()
        {
            if(IsMarksman(slot) && Time.time>=equipEnd && reloadEnd==0 && !Healing && !Sliding)
            {
                Scope=(Scope+1)%3;
                if(Scope>0) sprintToggled=false;
            }
        }
        public void CycleGun() => CycleGun(1);
        void CycleGun(int direction)
        {
            if(!StoryLocked && Time.time>=stagger && arena.IsPolarity && slot<2 && !Healing && pack.Cycle(slot,direction)) Draw();
        }
        void CheckFall(bool grounded)
        {
            if(arena.gameObject.scene.name!="灰潮港" || landing || Time.time<flightEnd){falling=false;return;}
            float y=transform.position.y;
            if(y < -7.05f){falling=false;peak=y;return;}
            if(!grounded){peak=falling?Mathf.Max(peak,y):y;falling=true;return;}
            if(falling && peak-y>=balance.港区重摔高度 && health>1)
            {
                health=1; incomingDir=Vector3.down; defenseTime=Time.time; defenseColor=new Color(1f,.22f,.12f); absorbed=false; Sound("S_Hit"); Notice("重摔　／　生命垂危（按住 Tab 使用急救包）");
            }
            falling=false;peak=y;
        }

        public static GameObject BuildMarksman(Transform mount,int color)=>BuildMarksman(mount,color,out _);
        public static GameObject BuildMarksman(Transform mount,int color,out Transform muzzle)
        {
            var root=new GameObject(color==0?"远望（红）":"远望（蓝）");
            root.transform.SetParent(mount,false);
            Color steel=new(.21f,.24f,.25f), black=new(.073f,.082f,.09f), tint=Effects.Polar(color);
            void Part(string id,float y,float z,float w,float h,float l,Color c,float x=0,bool round=false)
            {
                var p=Effects.Shape(id,round?PrimitiveType.Cylinder:PrimitiveType.Cube,root.transform,
                    new Vector3(x,y,z),round?new Vector3(w,l/2,w):new Vector3(w,h,l),c);
                if(round)p.transform.localRotation=Quaternion.Euler(90,0,0);
                if(p.TryGetComponent<Collider>(out var col))col.enabled=false;
            }
            Part("机匣",0,.04f,.072f,.097f,.46f,steel);
            Part("托腮板",.012f,-.245f,.067f,.09f,.18f,black);
            Part("弹仓",-.079f,.07f,.052f,.087f,.10f,black);
            Part("前护木",-.006f,.315f,.062f,.064f,.20f,black);
            Part("枪管",.011f,.50f,.031f,0,.45f,steel,0,true);
            Part("制退器",.011f,.717f,.046f,0,.083f,black,0,true);
            Part("锁栓",.017f,-.02f,.065f,.022f,.023f,steel,.048f);
            Part("镜筒",.108f,.03f,.059f,0,.32f,black,0,true);
            for(int i=-1;i<=1;i+=2)
            {
                Part("镜环",.108f,.03f+i*.139f,.081f,0,.064f,steel,0,true);
                Part("识别圈",.108f,.03f+i*.155f,.082f,0,.008f,tint,0,true);
                Part("镜座",.071f,.03f+i*.073f,.048f,.061f,.023f,steel);
                for(int j=0;j<6;j++)Part("散热槽",.008f,.234f+j*.028f,.004f,.024f,.015f,j==0?tint:steel,i*.031f);
            }
            Part("目镜",.108f,-.142f,.064f,0,.003f,new Color(.07f,.18f,.19f),0,true);
            var tip=new GameObject("枪口").transform;
            tip.SetParent(root.transform,false);
            tip.localPosition=new Vector3(0,.011f,.7585f);
            muzzle=tip;
            return root;
        }
    }
}