using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkWoods
{
    public static class RoadTrainingBuilder
    {
        public const string Folder = "Assets/DarkWoods/Game/Art/TrafficTraining122201";
        const string Game = "Assets/DarkWoods/Game/";
        static readonly Vector3[] Centers = { new(-23,.10f,109), new(-55,.10f,126), new(-20,.10f,143) };
        static readonly float[] Yaw = { -90, 0, 90 };
        static readonly string[] Id = { "RD01", "RD02", "RD03" };

        static T Load<T>(string path) where T : Object
        {
            var item = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!item) throw new InvalidOperationException("道路训练缺少资源 " + path);
            return item;
        }

        // Build in a preview scene. Never open, save or replace any port scene.
        public static void Build() => Build(false);

        static void Build(bool missingOnly)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    if (missingOnly && AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{Id[i]}.prefab")) continue;
                    var root = new GameObject(Id[i]);
                    SceneManager.MoveGameObjectToScene(root, preview);
                    Construct(i, root.transform);
                    PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/{Id[i]}.prefab", out bool ok);
                    if (!ok) throw new InvalidOperationException(Id[i]);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        // Only add missing instances. Preserve downstream door, reward and room wiring.
        public static RoadTraining[] Install(Transform parent)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));
            foreach (var id in Id)
                if (!AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{id}.prefab"))
                {
                    Build(true);
                    break;
                }
            var result = new RoadTraining[3];
            for (int i = 0; i < result.Length; i++)
            {
                var t = parent.Find(Id[i]);
                bool added = !t;
                if (added)
                {
                    var source = Load<GameObject>($"{Folder}/{Id[i]}.prefab");
                    t = ((GameObject)PrefabUtility.InstantiatePrefab(source, parent)).transform;
                    t.SetPositionAndRotation(Centers[i], Quaternion.Euler(0, Yaw[i], 0));
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                result[i] = t.GetComponentInChildren<RoadTraining>(true);
                if (!result[i]) throw new InvalidOperationException("同名对象 " + Id[i]);
                if (added) ApplySixWaves(result[i]);
            }
            if(parent.name=="31  道路训练 · 机修站西线") City122201.CityAssembly.TrainingEdges(parent);
            return result;
        }

        // 仅在新装配的实例上展开六波，旧场景继续读取预制体的 3 / 2 / 2 波训练。
        internal static void ApplySixWaves(RoadTraining rd)
        {
            if (!rd || !PrefabUtility.IsPartOfPrefabInstance(rd) || EditorUtility.IsPersistent(rd))
                throw new InvalidOperationException("六波训练仅适用于场景中的道路预制体实例");
            var original = rd.波次;
            if (rd.编号 == "RD01" && original.Length == 3)
            {
                var nearRed = original[0].红单车;
                var midBlue = original[1].蓝单车;
                var farRed = original[2].红单车;
                var farBlue = original[2].蓝单车;
                rd.波次=new[]
                {
                    new RoadTraining.Wave { 红单车=nearRed, 清场间歇=0.85f },
                    new RoadTraining.Wave { 蓝单车=midBlue, 清场间歇=1.15f },
                    new RoadTraining.Wave { 红单车=farRed, 蓝单车=midBlue, 清场间歇=1.9f },
                    new RoadTraining.Wave { 红单车=farRed, 清场间歇=0.65f },
                    new RoadTraining.Wave { 红单车=nearRed, 蓝单车=farBlue, 清场间歇=1.35f },
                    new RoadTraining.Wave { 红单车=farRed, 蓝单车=farBlue },
                };
            }
            else if (rd.编号 == "RD02" && original.Length == 2)
            {
                var redLane = original[0].汽车;
                var blueLane = original[1].汽车;
                rd.波次=new[]
                {
                    new RoadTraining.Wave { 汽车=redLane, 清场间歇=0.65f },
                    new RoadTraining.Wave { 汽车=blueLane, 蓝车=true, 清场间歇=0.7f },
                    new RoadTraining.Wave { 汽车=blueLane, 蓝车=true, 清场间歇=1.3f, 预告倍率=0.68f, 车速倍率=1.17f },
                    new RoadTraining.Wave { 汽车=redLane, 清场间歇=0.55f, 预告倍率=0.9f, 车速倍率=1.1f },
                    new RoadTraining.Wave { 汽车=redLane, 清场间歇=0.85f, 预告倍率=0.65f, 车速倍率=1.28f },
                    new RoadTraining.Wave { 汽车=blueLane, 蓝车=true, 预告倍率=0.72f, 车速倍率=1.3f },
                };
            }
            else if (rd.编号 == "RD03" && original.Length == 2)
            {
                var nearRed = original[0].红单车;
                var blueLane = original[0].汽车;
                var farBlue = original[1].蓝单车;
                var farRed = original[1].红单车;
                var redLane = original[1].汽车;
                rd.波次=new[]
                {
                    new RoadTraining.Wave { 红单车=farRed, 汽车=redLane, 清场间歇=0.9f, 预告倍率=1.3f, 车速倍率=0.88f },
                    new RoadTraining.Wave { 蓝单车=farBlue, 汽车=blueLane, 蓝车=true, 清场间歇=1f, 预告倍率=1.12f, 车速倍率=0.95f },
                    new RoadTraining.Wave { 红单车=nearRed, 汽车=blueLane, 蓝车=true, 清场间歇=1.05f, 预告倍率=1.15f },
                    new RoadTraining.Wave { 红单车=farRed, 蓝单车=farBlue, 清场间歇=1.8f },
                    new RoadTraining.Wave { 蓝单车=farBlue, 汽车=redLane, 清场间歇=1.1f, 预告倍率=0.96f },
                    new RoadTraining.Wave { 红单车=nearRed, 蓝单车=farBlue, 汽车=blueLane, 蓝车=true, 预告倍率=1.1f, 车速倍率=1.03f },
                };
            }
            else throw new InvalidOperationException("道路训练初始编队已经改变，请检查 " + rd.编号);
            rd.避开已占用出生点 = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(rd);
        }

        static Transform Node(Transform p, string name, float x, float y, float z, float angle = 0)
        {
            var t = new GameObject(name).transform;
            t.SetParent(p, false);
            t.localPosition = new Vector3(x,y,z);
            t.localRotation = Quaternion.Euler(0,angle,0);
            return t;
        }

        static Transform Part(Transform p, string name, string mat, float x, float y, float z,
            float w, float h, float d, bool solid = false, string mesh = null)
        {
            var t = Node(p,name,x,y,z);
            var filter = t.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh == null ? Resources.GetBuiltinResource<Mesh>("Cube.fbx") :
                Load<Mesh>(Game+"Art/HypnosPort/Form/"+mesh+".asset");
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial =
                Load<Material>(Game+"Art/"+(mat.StartsWith("Harbour") || mat.StartsWith("Street") ?
                    "City122201/City_" : "HypnosPort/Finish/")+mat+".mat");
            t.localScale = new Vector3(w,h,d);
            if (solid) t.gameObject.AddComponent<BoxCollider>().size = Vector3.one;
            return t;
        }

        static void Street(Transform root, int width, int length)
        {
            var t = Node(root,"双向辅路 · 承重和标线",0,0,0);
            Part(t,"旧沥青","HarbourTar",0,-.24f,0,width,.48f,length,true);
            for (int i = -1; i <= 1; i += 2)
            {
                Part(t,"边线 "+i,"StreetChalk",i*5.3f,.005f,0,.13f,.01f,length-4);
                for (int z = -length/2+4; z < length/2-2; z+=6)
                    Part(t,$"断续线 {i} {z}","StreetAmber",i*.13f,.005f,z,.10f,.012f,3.6f);
                for (int j=0; j<3; j++)
                    Part(t,$"导流 {i} {j}","StreetChalk",i*.63f,.012f,-length*.31f+j*.85f,
                        .18f,.012f,1.6f).localRotation=Quaternion.Euler(0,-i*55,0);
            }
        }

        static void Rail(Transform p, float x, float z, float yaw=0)
        {
            var t=Node(p,"锚固隔离墩 "+p.childCount,x,0,z,yaw);
            Part(t,"底座","Concrete",0,.18f,0,.85f,.36f,3.7f,true);
            Part(t,"护墙","Slab",0,.63f,0,.54f,.76f,3.62f,true);
            for (int i=-1; i<=1; i+=2)
                Part(t,"反光带 "+i,"Amber",0,.89f,i*1.44f,.56f,.13f,.51f);
        }

        static void Wreck(Transform p, float x, float z, float angle, bool blue)
        {
            var t=Node(p,"侧翻废车 "+p.childCount,x,.02f,z,angle);
            var car=Load<GameObject>(Game+"Resources/PortArt/"+(blue?"C04":"C03")+".prefab");
            var body=(GameObject)PrefabUtility.InstantiatePrefab(car,t);
            body.transform.localPosition=new Vector3(0,1,0);
            body.transform.localRotation=Quaternion.Euler(0,0,90);
            var rust=Load<Material>(Game+"Art/HypnosPort/Finish/Oxide.mat");
            foreach (var r in body.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.Contains("Wheel") || r.name.Contains("Glass") || r.name.Contains("Tyre")) continue;
                var mats=r.sharedMaterials;
                Array.Fill(mats,rust);
                r.sharedMaterials=mats;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            var box=t.gameObject.AddComponent<BoxCollider>();
            box.center=new Vector3(-.76f,1,0);
            box.size=new Vector3(1.5f,2,4.25f);
        }

        static void Stop(Transform p, float x, float z, float yaw, int number)
        {
            var t=Node(p,"候车亭 · 站号 "+number,x,0,z,yaw);
            Part(t,"雨棚","Zinc",0,3,0,2.75f,.18f,7,true);
            Part(t,"折边","Zinc",-1.32f,2.82f,0,.14f,.23f,7);
            Part(t,"灯槽","Light",-1.31f,2.68f,0,.08f,.07f,6.65f);
            for(int i=-1;i<=1;i++)
            {
                Part(t,"立柱 "+i,"Gunmetal",.92f,1.45f,i*3,.18f,2.9f,.16f,true);
                Part(t,"座板 "+i,"Oxide",.26f,.54f,i*1.6f,.66f,.12f,1.51f,true);
                Part(t,"座脚 "+i,"Zinc",.26f,.24f,i*1.6f,.45f,.48f,.21f);
            }
            Part(t,"站牌","Gunmetal",0,2.22f,-3,1.82f,1.14f,.13f);
            Part(t,"线路","Amber",0,2.25f,-3.11f,1,.84f,1,false,"Mark"+number);
            Part(t,"背板","Slab",.91f,1,0,.12f,2,5.9f,true);
        }

        static void Ramp(Transform p,float x,float z)
        {
            var t=Node(p,"维修坡道 · 越过路障",x,0,z);
            Part(t,"检修台","Slab",0,.48f,0,2.75f,.96f,3.3f,true);
            for(int sign=-1; sign<=1; sign+=2)
            {
                var slope=Node(t,"斜坡 "+sign,0,.36f,sign*3.82f);
                slope.localRotation=Quaternion.Euler(sign*12,0,0);
                Part(slope,"旧钢板","Gunmetal",0,0,0,2.75f,.22f,4.55f,true);
                for(int i=-1;i<=1;i+=2)
                    Part(slope,"防滑条 "+i,"Amber",i*1.28f,.12f,0,.12f,.03f,4.4f);
            }
        }

        static void Ruin(Transform root,float x,float z,float angle,int bays)
        {
            var t=Node(root,"坍塌车库 · 折返隔墙",x,0,z,angle);
            for(int i=0;i<bays;i++)
            {
                float q=i*5;
                var bay=Node(t,"框架 "+i,0,0,q);
                Part(bay,"破口","Concrete",0,1.8f,0,3.1f,3.6f,5.12f,true,"Fracture"+i%6);
                Part(bay,"边柱","Slab",-.9f,3.35f,-2.1f,.69f,6.7f,.69f,true);
                Part(bay,"柱脚","Oxide",-.9f,.58f,-2.1f,.83f,1.16f,.83f);
                Part(bay,"断板","Concrete",0,4+i%2*.83f,0,4.12f,.54f,5.2f,true,
                    "Fracture"+(i+2)%6).localRotation=Quaternion.Euler(11-i%3*13,0,5);
                Part(bay,"钢筋","Oxide",-1.67f,4.04f,0,.06f,.075f,5.6f);
                if(i%3==1) Part(bay,"残存楼层","Slab",.22f,7.4f,0,2.1f,7.8f,4.93f,true,"Fracture1");
            }
        }

        static Transform Gate(Transform root,string name,float x,float width)
        {
            var t=Node(root,name,x,0,0);
            for(int i=-1;i<=1;i+=2)
            {
                var leaf=Node(t,i==-1?"左扇":"右扇",i*width/4,0,0);
                Part(leaf,"伸缩护板","Gunmetal",0,1.4f,0,width/2,2.8f,.27f,true);
                Part(leaf,"装甲","Zinc",0,1.4f,-.17f,width/2-.18f,2.42f,.13f);
                Part(leaf,"警示斜纹","Amber",0,.85f,-.265f,width*.37f,.48f,1,false,"Hazard");
                Part(leaf,"锁轨","Zinc",0,2.42f,-.25f,width/2,.14f,.13f);
                Part(leaf,"识别条","Light",-i*(width/4-.22f),1.79f,-.27f,.085f,.83f,.04f);
            }
            return t;
        }

        static RoadTraining.Lane Lane(Transform parent, bool blue, float spawn, float intercept, float end)
        {
            var t=Node(parent,blue?"蓝车道":"红车道",blue?1.85f:-1.85f,.035f,0);
            return new RoadTraining.Lane
            {
                来车=Node(t,"来车",0,0,spawn,180),
                拦截=Node(t,"双箭头拦截点",0,0,intercept),
                回收=Node(t,"漏车回收",0,0,end,180)
            };
        }

        static void Construct(int i, Transform root)
        {
            bool first=i==0, bend=i==1;
            int length=first?46:bend?50:52;
            int width=bend?18:16;
            Street(root,width,length);
            var gates=first?Node(root,"西口",0,0,22.7f):
                bend?Node(root,"东口",8.7f,0,17,90):Node(root,"北口",-7.7f,0,16,-90);
            var main=Gate(gates,"主门",-3,10);
            var rd=main.gameObject.AddComponent<RoadTraining>();
            rd.主门点=main;
            rd.次门点=Gate(gates,"次门",5,6);
            rd.编号=Id[i];
            rd.前提=first?"B2":Id[i-1];
            rd.触发区=new HypnosPort.Volume
            {
                中心=Node(root,"触发区 · "+rd.编号,0,1.5f,0),
                尺寸=new Vector3(width,6,length-1)
            };
            rd.奖励点=Node(root,"清场宝箱",0,.03f,0);
            rd.反弹配置=Load<TrafficNexusSettings>(Game+"Data/交通中枢怪.asset");
            rd.红单车=Load<MonsterData>(Game+"Data/redBike.asset");
            rd.蓝单车=Load<MonsterData>(Game+"Data/Grunt_Bike_Blue.asset");
            var marks=Node(root,"来车与回收",0,0,0);
            if(first)
            {
                rd.波次=new[]
                {
                    new RoadTraining.Wave { 红单车=Node(marks,"01 红单车",.9f,.05f,1,180) },
                    new RoadTraining.Wave { 蓝单车=Node(marks,"02 蓝单车",-1.5f,.05f,14,180) },
                    new RoadTraining.Wave { 红单车=Node(marks,"03 红单车",2.7f,.05f,18,180),
                        蓝单车=Node(marks,"03 蓝单车",-2.4f,.05f,20,180) }
                };
                Stop(root,-6.4f,-6,180,1);
                Wreck(root,4,-10,-23,false);
                Wreck(root,-3.4f,7,18,true);
                Rail(root,2.7f,4,-22);
                Ramp(root,6.2f,11);
                // Inside the U, tall enough to prevent shortcuts while leaving the skyline open.
                Ruin(root,9.8f,-20.5f,0,9);
                for(int j=0;j<5;j++) Rail(root,-7.5f,2+j*4);
            }
            else if(bend)
            {
                rd.波次=new[]
                {
                    new RoadTraining.Wave { 汽车=Lane(marks,false,21,-9,-22) },
                    new RoadTraining.Wave { 汽车=Lane(marks,true,21,-7,-22), 蓝车=true }
                };
                Stop(root,-7.3f,0,180,2);
                Wreck(root,-5.8f,13,-8,true);
                Rail(root,4.3f,6);
                Rail(root,-4.4f,-6);
                Ramp(root,6.35f,-.6f);
                for(int j=0;j<4;j++) Rail(root,-6+j*4,24,90);
            }
            else
            {
                rd.预告秒数=1.75f;
                rd.车速=13;
                rd.波次=new[]
                {
                    new RoadTraining.Wave { 红单车=Node(marks,"01 红单车",2.8f,.05f,2,180),
                        汽车=Lane(marks,true,22,-12,-23), 蓝车=true },
                    new RoadTraining.Wave { 蓝单车=Node(marks,"02 蓝单车",-2.5f,.05f,18,180),
                        红单车=Node(marks,"02 红单车",2.8f,.05f,13,180),
                        汽车=Lane(marks,false,22,-5,-23) }
                };
                Stop(root,6.45f,8,0,3);
                Wreck(root,-4.7f,-2,12,false);
                Wreck(root,6,-13,-16,true);
                Rail(root,-4.1f,5);
                Rail(root,3.95f,-6);
                Ramp(root,6.1f,-.4f);
                Ruin(root,9.85f,-23.5f,0,10);
                for(int j=0;j<4;j++) Rail(root,-6+j*4,25,90);
                // Keep the view through broken piers but close the bypass beside the exit.
                Ruin(root,-6.25f,-23.5f,0,2);
                for(int j=0;j<6;j++) Rail(root,-7.5f,-13.8f+j*3.85f,90);
                // The ten-lane slab begins at world Z=152. Only bridge the metre-wide seam.
                Part(root,"南路伸缩缝","HarbourTar",-8.5f,-.24f,16,1,.48f,16,true);
            }
        }
    }
}
