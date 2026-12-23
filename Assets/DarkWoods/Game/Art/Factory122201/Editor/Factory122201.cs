using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkWoods
{
    // 以每段入口为原点，d 沿世界 -X，z 向北。各段共用地坪标高，保留港区底板。
    public static partial class Factory122201
    {
        public const string Folder = "Assets/DarkWoods/Game/Art/Factory122201/";
        public static readonly string[] Keys = { "FAC01", "FAC02", "FAC03" };
        static readonly string[] Titles = { "原料分拣区", "加工装配线", "炉前检修区" };
        static readonly int[] X = { -16, -35, -57, -73 };
        static readonly int[] South = { -13, -16, -14 }, North = { 13, 16, 11 }, Height = { 8, 12, 10 };
        static Vector3 P(float d, float y, float z) => new(-d, y, z);

        static Transform Node(Transform parent, string name, float d=0, float y=0, float z=0)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = P(d,y,z);
            return t;
        }

        static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/DarkWoods/Game/" + path) ??
            throw new InvalidOperationException("工厂缺少资源 " + path);

        static readonly Dictionary<string, Material> Finishes = new();
        static Transform Part(Transform parent, string name, string finish, Vector3 position,
                              Vector3 size, bool solid=false, bool round=false)
        {
            if (!Finishes.TryGetValue(finish,out var mat) || !mat)
                Finishes[finish] = mat = Load<Material>("Resources/P15/" + finish + ".mat");
            var go = GameObject.CreatePrimitive(round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent,false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go.transform;
        }

        static Transform Box(Transform p,string label,string m,float d,float y,float z,
                             float length,float height,float width,bool solid=false) =>
            Part(p,label,m,P(d,y,z),new Vector3(length,height,width),solid);

        static Transform Pipe(Transform p,string label,string m,Vector3 a,Vector3 b,float diameter,bool solid=false)
        {
            var t=Part(p,label,m,(a+b)*.5f,new Vector3(diameter,(b-a).magnitude*.5f,diameter),solid,true);
            t.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
            return t;
        }

        static void Beam(Transform p,string m,Vector3 a,Vector3 b,float size)
        {
            var t=Part(p,"斜撑",m,(a+b)*.5f,new Vector3(size,(b-a).magnitude,size));
            t.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
        }

        static void Shell(Transform root,int i,int length)
        {
            int s=South[i], n=North[i], h=Height[i];
            float mid=(s+n)*.5f, half=length*.5f;
            var p=Node(root,"厂房 · 框架与采光带");
            Box(p,"耐磨地坪","Concrete",half,-.16f,mid,length,.32f,n-s,true);
            for(int j=1;j<length;j+=4)
                Box(p,"嵌缝","Trim",j,.004f,mid,.042f,.008f,n-s);
            foreach(int side in new[]{-1,1})
            {
                float z=side<0?s:n;
                Box(p,"挡墙","Concrete",half,h*.5f,z-side*.19f,length,h,.38f,true);
                Box(p,"防撞裙","Firebrick",half,.73f,z-side*.4f,length,1.46f,.09f);
                Box(p,"压条","Ochre",half,1.47f,z-side*.46f,length,.12f,.06f);
                Box(p,"槽钢","Trim",half,h-2,z-side*.5f,length,.46f,.26f);
                Box(p,"肩线","Ochre",half,.012f,side*1.65f,length,.014f,.095f);
                for(float d=1.3f;d<length;d+=4.2f)
                {
                    Box(p,"支墩","Steel",d,h*.5f,z-side*.53f,.52f,h,.44f,true);
                    Box(p,"柱脚","Rust",d,.76f,z-side*.65f,.85f,1.52f,.55f);
                    Box(p,"灯带","Lava",d,3.6f,z-side*.77f,.15f,1.26f,.055f);
                }
                Pipe(p,"回水管","Rust",P(0,h-1,z-side*1.7f),P(length,h-1,z-side*1.7f),.55f);
            }
            // 天窗保留日照。通长桁架和高墙封住行走边界。
            for(float d=1.3f;d<length;d+=4.2f)
            {
                Box(p,"吊梁","Steel",d,h-.45f,mid,.36f,.78f,n-s);
                Box(p,"梁底","Trim",d,h-.86f,mid,.67f,.1f,n-s);
                for(float z=s+1;z<=n-2;z+=4)
                    Beam(p,"Rust",P(d-.21f,h-.77f,z),P(d-.21f,h-.1f,z+2),.13f);
                Box(p,"吊灯","Lava",d,h-.95f,0,.27f,.1f,3.3f);
            }
            Box(p,"雨棚","Steel",half,h-.08f,s+2.5f,length,.16f,5,true);
            if(i==0)
            {
                foreach(int sign in new[]{-1,1})
                    Box(p,"卸货口侧墙","Concrete",.2f,4,sign*8, .4f,8,10,true);
                Box(p,"卸货口过梁","Steel",.2f,6.25f,0,.4f,3.5f,6,true);
            }
            if(i==1)
                foreach(int sign in new[]{-1,1})
                    Box(p,"扩跨收口","Concrete",.2f,6,sign*14.35f,.4f,12,3.3f,true);
        }

        static MonsterGate Door(Transform root,string name,float d,float z,float half)
        {
            var frame=Node(root,name,d,0,z);
            frame.localRotation=Quaternion.Euler(0,90,0);
            var gate=frame.gameObject.AddComponent<MonsterGate>();
            gate.遭遇启动条件.条件=EncounterSignal.进入位置区域; // 仅由港区启动，接入时改为 01 外部调用
            var door=frame.GetComponent<PassageDoor>();
            door.单扇行程=half+.12f;
            door.开关用时=1.2f;
            door.开启后常开=true;
            foreach(int side in new[]{-1,1})
            {
                var leaf=Node(frame,side<0?"左扇":"右扇",-side*half*.5f);
                Box(leaf,"装甲","Steel",0,1.95f,0,half,3.9f,.24f,true);
                for(int k=0;k<4;k++)
                    Box(leaf,"冲压槽","Trim",0,.62f+k*.84f,0,half-.18f,.58f,.28f);
                Box(leaf,"导向线","Ochre",side*(half*.5f-.11f),1.95f,0,.18f,3.9f,.32f);
                Box(leaf,"示宽灯","Beacon",side*(half*.5f-.12f),1.75f,.17f,.09f,.52f,.03f);
                Box(frame,"门套","Rust",-side*(half+.15f),2,.32f,.29f,4,.24f);
                if(side<0)door.左扇=leaf;else door.右扇=leaf;
            }
            Box(frame,"轨道","Trim",0,4,.31f,half*2+.75f,.46f,.35f);
            Box(frame,"引导灯","Lava",0,4,.5f,half*1.4f,.1f,.04f);
            return gate;
        }

        static void MakeRoom(Transform root,int i)
        {
            int length=X[i]-X[i+1];
            float h=Height[i], d=length-.4f;
            Node(root,"入口");
            Node(root,"出口",length);
            Node(root,"中心宝箱",length*.5f,.04f);
            var volume=Node(root,"战斗触发区",length*.5f,h*.5f,(North[i]+South[i])*.5f).gameObject.AddComponent<PlayerRegion>();
            volume.区域大小=new Vector3(length-2,h+1,North[i]-South[i]);
            Shell(root,i,length);
            var wall=Node(root,"出料隔墙");
            void Panel(float a,float b) => Box(wall,"墙垛","Concrete",d,h*.5f,(a+b)*.5f,.58f,h,b-a,true);
            Panel(South[i],-2); Panel(2,5.5f); Panel(8.1f,North[i]);
            Box(wall,"过梁","Concrete",d,(h+3.9f)/2,3.05f,.58f,h-3.9f,10.1f,true);
            var main=Door(root,"主门",d,0,2);
            Door(root,"次门",d,6.8f,1.3f);
            if(i==0) Sort(root,main);
            if(i==1) AssemblyLine(root,main);
            if(i==2) Service(root,main);
            main.波次.Add(new GateWave{名称="警戒"});
            main.波次.Add(new GateWave{名称="增援"});
        }

        static void Unit(MonsterGate gate,int wave,string model,float d,float z,float floor=0,bool fixedPoint=false)
        {
            var t=Node(gate.transform.parent,$"第{wave}波 · {model} · {gate.绑定的出生点.Count+1}",d,floor+.85f,z);
            t.localRotation=Quaternion.Euler(0,90,0);
            var point=t.gameObject.AddComponent<EncounterSpawnPoint>();
            point.怪物清单[0]=new EncounterMonster {
                所属波次=wave, 怪物类型=Load<MonsterData>("Data/DA_Drone_"+model+".asset"), 允许移动=!fixedPoint };
            gate.绑定的出生点.Add(point);
        }

        static void Supply(Transform root,float d,float z)
        {
            var table=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Prefabs/PolaritySupplyTable.prefab"),root);
            table.name="检修补给";
            table.transform.localPosition=P(d,0,z);
        }

        static void Belt(Transform root,float d,float z,float length,float angle)
        {
            var p=Node(root,"辊道 · 分料",d,0,z);
            p.localRotation=Quaternion.Euler(0,angle,0);
            Box(p,"传送带","Rubber",0,.98f,0,length,.23f,1.85f,true);
            foreach(int sign in new[]{-1,1})
            {
                Box(p,"机架","Ochre",0,.81f,sign*.94f,length,.36f,.15f);
                for(float x=1-length*.5f;x<length*.5f;x+=2)
                    Box(p,"底座","Steel",x,.4f,sign*.72f,.25f,.8f,.24f);
            }
            for(float x=.3f-length*.5f;x<length*.5f;x+=.5f)
                Pipe(p,"托辊","Alloy",P(x,1.08f,-.88f),P(x,1.08f,.88f),.15f);
            Box(p,"底盘","Trim",0,.41f,0,length,.82f,1.4f,true);
        }

        static void Stock(Transform root,float d,float z,int count)
        {
            var p=Node(root,"打捆方坯",d,0,z);
            Box(p,"垫木","Rubber",0,.1f,0,2.8f,.2f,1.8f,true);
            for(int k=0;k<count;k++)
                Box(p,"生铁","Rust",0,.39f+k*.41f,0,3.2f,.38f,1.65f,true);
            foreach(int side in new[]{-1,1})
                Box(p,"箍带","Steel",side*1.02f,.21f+.205f*count,0,.16f,.41f*count,1.71f);
        }

        static void Sort(Transform root,MonsterGate g)
        {
            Belt(root,5.4f,-3.2f,7,19);
            Belt(root,12.5f,5,7,-14);
            Stock(root,5,5,5);
            Stock(root,13,-6,3);
            Stock(root,14.5f,-8.3f,5);
            var dock=Node(root,"卸货台 · 封停卷闸");
            for(int bay=0;bay<3;bay++)
            {
                float d=3.7f+bay*5.4f;
                Box(dock,"闸槽","Trim",d,3,-12.26f,4.85f,6,.22f);
                for(int j=0;j<11;j++)
                    Box(dock,"钢帘","Steel",d,1.35f+j*.4f,-12.11f,4.4f,.36f,.14f);
                Box(dock,"月台","Concrete",d,.56f,-11.2f,5.4f,1.12f,2.35f,true);
                Box(dock,"防撞条","Ochre",d,1,-10,5.4f,.18f,.1f);
            }
            var broken=Node(root,"断墙 · 侧绕",10,0,-4);
            for(int j=0;j<4;j++)
                Box(broken,"残墙","Concrete",0,1.38f-.31f*j,-j*.85f,.76f,2.76f-.62f*j,.85f,true);
            for(int j=0;j<4;j++)
                Pipe(broken,"钢筋","Rust",P(0,2.6f,-j*.17f),P(.08f*j,3.5f-.16f*j,-j*.24f),.06f);
            Supply(root,2.1f,-7);
            Unit(g,1,"Standard",12,1.7f);
            Unit(g,1,"Standard",8,-8);
            Unit(g,2,"Striker",15.8f,-2.7f);
            Unit(g,2,"Standard",13,8.7f);
        }

        static void Press(Transform root,float d,float z)
        {
            var p=Node(root,"液压冲床",d,0,z);
            Box(p,"床身","Steel",0,.72f,0,3.4f,1.44f,3,true);
            Box(p,"砧板","Trim",0,1.48f,0,3.6f,.18f,3.2f,true);
            foreach(int side in new[]{-1,1})
            {
                Box(p,"立架","Paint",0,3.5f,side*1.26f,2.8f,4.3f,.5f,true);
                Box(p,"安全线","Ochre",-1.42f,3.4f,side*1.26f,.08f,3.7f,.28f);
                Pipe(p,"导柱","Alloy",P(-1.05f,1.52f,side*.92f),P(-1.05f,5.2f,side*.92f),.17f);
            }
            Box(p,"冲头","Rust",0,3.33f,0,2.75f,.64f,2,true);
            Pipe(p,"油缸","Alloy",P(0,3.55f,0),P(0,6.75f,0),1.35f,true);
            Box(p,"横梁","Steel",0,5.6f,0,3.75f,1.25f,3.3f,true);
            Box(p,"检修灯","Beacon",-1.89f,5.38f,0,.04f,.16f,1.26f);
        }

        static void AssemblyLine(Transform root,MonsterGate g)
        {
            Press(root,7,-2);
            Press(root,14.5f,-6.4f);
            Stock(root,6,-10,3);
            Stock(root,15,2.55f,2);
            var p=Node(root,"检修栈桥 · 双向坡道");
            Box(p,"桥面","Steel",11,3.05f,9,6,.3f,5,true);
            for(int side=-1;side<=1;side+=2)
            {
                // 上表面从 d=2 到 8（或 20 到 14），抬升 3.2 米。
                var ramp=Node(p,"防滑坡道",11+side*6,1.6f,9);
                ramp.localRotation=Quaternion.Euler(0,0,side*28.07249f);
                Box(ramp,"斜面","Steel",0,-.14f,0,6.8f,.28f,5,true);
                for(int j=-7;j<=7;j++)
                    Box(ramp,"齿条","Trim",j*.44f,.01f,0,.06f,.025f,4.55f);
                foreach(int edge in new[]{-1,1})
                {
                    Box(ramp,"警戒边","Ochre",0,.01f,edge*2.38f,6.8f,.04f,.2f);
                    Box(p,"桥墩","Concrete",11+side*2.5f,1.45f,9+edge*1.97f,.55f,2.9f,.55f,true);
                }
                Box(p,"护板","Ochre",11,3.53f,9+side*2.45f,6,.66f,.14f,true);
                for(int j=-3;j<=3;j+=2)
                    Box(p,"护栏柱","Steel",11+j,3.72f,9+side*2.45f,.1f,1.05f,.11f);
                Pipe(p,"扶手","Steel",P(8,4.24f,9+side*2.45f),P(14,4.24f,9+side*2.45f),.09f);
            }
            var crane=Node(root,"桥式起重机",11,0,0);
            foreach(int sign in new[]{-1,1})
            {
                Box(crane,"箱梁","Ochre",sign*1.3f,9,0,.7f,1,31);
                Pipe(crane,"吊索","Trim",P(sign*.6f,8.5f,-2),P(sign*.6f,6.8f,-2),.09f);
            }
            Box(crane,"行车","Rust",0,8.42f,-2,3.8f,.75f,3.4f);
            Box(crane,"磁吸盘","Steel",0,6.55f,-2,2.65f,.5f,2);
            Supply(root,11,10.55f);
            Unit(g,1,"Standard",11,8,3.2f,true);
            Unit(g,1,"Striker",15,-1.3f);
            Unit(g,2,"Standard",9.2f,8.4f,3.2f,true);
            Unit(g,2,"Standard",11,-10.5f);
            Unit(g,2,"Striker",17.6f,4.4f);
        }

        static void Tank(Transform root,float d,float z,float height,float diameter)
        {
            var p=Node(root,"冷却分离罐",d,0,z);
            Pipe(p,"罐体","Steel",Vector3.zero,P(0,height,0),diameter,true);
            foreach(float y in new[]{.26f,1.85f,height-.4f})
                Pipe(p,"环箍","Rust",P(0,y,0),P(0,y+.18f,0),diameter+.2f);
            Pipe(p,"警戒漆","Ochre",P(0,2.15f,0),P(0,2.5f,0),diameter+.035f);
            Pipe(p,"泄压阀","Trim",P(0,height,0),P(0,height+.67f,0),.84f);
            for(float y=.4f;y<height;y+=.46f)
                Box(p,"爬梯","Alloy",-diameter*.5f-.09f,y,0,.22f,.075f,.72f);
        }

        static void Service(Transform root,MonsterGate g)
        {
            Tank(root,5,1.6f,6.8f,3.4f);
            Tank(root,5.8f,-7.4f,5,3.25f);
            Tank(root,11.3f,-9.8f,7.4f,4.4f);
            var p=Node(root,"压力管廊");
            for(int k=0;k<4;k++)
            {
                float z=-3.55f+k*.98f;
                Pipe(p,"蒸汽干管",k==1?"Ochre":"Rust",P(0,4.45f,z),P(7,4.45f,z),.68f);
                foreach(int x in new[]{1,3,6})
                    Pipe(p,"法兰","Steel",P(x,4.45f,z),P(x+.15f,4.45f,z),.88f);
                Pipe(p,"立管","Steel",P(7,4.45f,z),P(7,9,z),.68f);
            }
            foreach(int d in new[]{2,6})
            {
                Box(p,"托架","Trim",d,3.94f,-1.85f,.34f,.31f,5.7f);
                Box(p,"检修灯","Lava",d,3.75f,-1.85f,.21f,.07f,2.3f);
                Box(p,"管架柱","Steel",d,2,-4.53f,.32f,4,.35f,true);
            }
            var rubble=Node(root,"塌方 · 钢筋板",8.8f,0,7.8f);
            for(int j=0;j<4;j++)
                Box(rubble,"碎板","Concrete",j*.34f,j*.47f+.27f,0,4.3f-j*.36f,.64f,3.45f,true)
                    .localRotation=Quaternion.Euler(9*j,16*j,5*j);
            Stock(root,11,-4.5f,2);
            Unit(g,1,"Striker",10.6f,2.5f);
            Unit(g,1,"Standard",12.8f,-6.5f);
            Unit(g,2,"Tanker",13.4f,.2f);
            Unit(g,2,"Standard",4,7.55f);
            Unit(g,2,"Striker",8.9f,-7.1f);
        }

        static string PathAt(int i) => Folder+Keys[i]+".prefab";

        // 只在专项树首次制作用。接入时直接引用已有 prefab，避免重建覆盖手工调整。
        public static void Bake()
        {
            for(int i=0;i<3;i++)
            {
                if(AssetDatabase.LoadMainAssetAtPath(PathAt(i)))
                    throw new InvalidOperationException("已存在，拒绝覆盖 "+PathAt(i));
                var root=Node(null,Keys[i]);
                try
                {
                    MakeRoom(root,i);
                    root.position=new Vector3(X[i],.04f,0);
                    PrefabUtility.SaveAsPrefabAsset(root.gameObject,PathAt(i),out bool saved);
                    if(!saved)throw new InvalidOperationException(PathAt(i));
                }
                finally { Object.DestroyImmediate(root.gameObject); }
            }
        }

        // 独立基线没有 01 新增的序列化字段。仅在编辑期接线，无运行时反射或额外控制器。
        static void RoleOf(MonsterGate gate, MonsterGate primary, Transform center)
        {
            var data=new SerializedObject(gate);
            var role=data.FindProperty("角色");
            role.enumValueIndex=Array.IndexOf(role.enumNames,primary?"次门":"主门");
            data.FindProperty("主门").objectReferenceValue=primary;
            data.FindProperty("战区中心").objectReferenceValue=center;
            data.FindProperty("通关自动开门").boolValue=true;
            var activation=data.FindProperty("遭遇启动条件.条件");
            int index=Array.IndexOf(activation.enumNames,"外部调用");
            if(index<0)throw new InvalidOperationException("需先接入 01 的外部调用");
            activation.enumValueIndex=index;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Wire(Transform root,MonsterGate main,Transform center,Type rewardType)
        {
            var secondary=root.Find("次门").GetComponent<MonsterGate>();
            RoleOf(main,null,center);
            RoleOf(secondary,main,center);
            var existing=main.GetComponent(rewardType);
            var reward=new SerializedObject(existing ? existing : Undo.AddComponent(main.gameObject,rewardType));
            reward.FindProperty("奖励点").objectReferenceValue=root.Find("中心宝箱");
            reward.FindProperty("战区中心").objectReferenceValue=center;
            if(!existing)
                reward.FindProperty("宝箱预制体").objectReferenceValue=Load<LootContainer>("Prefabs/关卡物资/宝箱.prefab");
            reward.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Install(HypnosPort port) => Place(port,true);

        internal static void Place(HypnosPort port,bool requireGates)
        {
            if(!port || !port.gameObject.scene.IsValid() || Application.isPlaying)
                throw new InvalidOperationException("仅可装配编辑态的场景实例");
            var rewardType=typeof(MonsterGate).Assembly.GetType("DarkWoods.EncounterReward");
            if(requireGates && rewardType==null)throw new InvalidOperationException("请先整合 01 主次门和宝箱");
            var rooms=(port.遭遇??Array.Empty<HypnosPort.Room>()).Where(r=>!Keys.Contains(r.编号)).ToList();
            var parent=port.transform.root;
            for(int i=0;i<3;i++)
            {
                var root=parent.Find(Keys[i]);
                if(!root)
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PathAt(i));
                    if(!prefab)throw new InvalidOperationException(PathAt(i));
                    root=((GameObject)PrefabUtility.InstantiatePrefab(prefab,parent)).transform;
                    root.position=new Vector3(X[i],.04f,0);
                    Undo.RegisterCreatedObjectUndo(root.gameObject,"放置工厂生产线");
                }
                var gate=root.Find("主门").GetComponent<MonsterGate>();
                var area=root.Find("战斗触发区").GetComponent<PlayerRegion>();
                if(rewardType!=null)Wire(root,gate,area.transform,rewardType);
                rooms.Add(new HypnosPort.Room{
                    编号=Keys[i],标题=Titles[i],前提=i==0?"":Keys[i-1],波次=gate,
                    触发区=new HypnosPort.Volume{中心=area.transform,尺寸=area.区域大小}
                });
            }
            Undo.RecordObject(port,"接入工厂波次");
            port.遭遇=rooms.ToArray();
            EditorUtility.SetDirty(port);
            PrefabUtility.RecordPrefabInstancePropertyModifications(port);
        }
    }
}
