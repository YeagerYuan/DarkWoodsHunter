using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace DarkWoods.EditorTools
{
    public static partial class PortBuilder
    {
        static float Num(JToken row,string key,float fallback)=>row is JObject ? (float?)row[key]??fallback:fallback;
        static string Str(JToken row,string key,string fallback="")=>row is JObject?(string)row[key]??fallback:fallback;
        static Vector3 XYZ(JToken row,Vector3 fallback)=>row is JObject?new Vector3(Num(row,"X",fallback.x),Num(row,"Y",fallback.y),Num(row,"Z",fallback.z)):fallback;
        static Vector3 Offset(JToken row){var xyz=XYZ(row,Vector3.zero);return new Vector3(xyz.y,xyz.z,xyz.x)*.01f;}
        static Vector3 Speeds(JToken row,Vector3 orig)=>new Vector3(Num(row,"Walk",orig.x),Num(row,"Run",orig.y),Num(row,"Crouch",orig.z));
        static WeaponSettings Weapon(JToken row,WeaponSettings w){w.damage=Num(row,"BaseDamage",w.damage);w.headshot=Num(row,"HeadshotMultiplier",w.headshot);w.rpm=Num(row,"FireRate",w.rpm);w.draw=Num(row,"DrawDuration",w.draw);w.reload=Num(row,"TacticalReload",w.reload);w.emptyReload=Num(row,"EmptyReload",w.emptyReload);return w;}
        static PlayerBalance Balance(JToken v,string name){
            var p=Asset(Generated+"/Data/"+name+".asset",()=>ScriptableObject.CreateInstance<PlayerBalance>());
            p.生命上限=Num(v,"player_hp",100);p.体力上限=Num(v,"max_stamina",100);p.奔跑每秒消耗=Num(v,"sprint_stamina_per_second",12);p.跳跃消耗=Num(v,"jump_stamina_cost",20);p.每秒恢复=Num(v,"stamina_regen_per_second",16);
            p.持枪走跑蹲=Speeds(v["gun_speeds"],p.持枪走跑蹲);p.持刀走跑蹲=Speeds(v["knife_speeds"],p.持刀走跑蹲);
            p.红枪=Weapon(v["red_weapon"],p.红枪);p.蓝枪=Weapon(v["blue_weapon"],p.蓝枪);p.刀=Weapon(v["blade_weapon"],p.刀);
            p.切换移速=Num(v,"draw_move_speed",1.5f);p.换弹移速=Num(v,"reload_move_speed",1.8f);p.下蹲过渡=Num(v,"crouch_time",.3f);p.举盾移速系数=Num(v,"guard_speed_ratio",.48f);
            p.正面防护角度=Num(v,"shield_angle",120);p.直线弹消耗=Num(v,"straight_cost",15);p.追踪弹消耗=Num(v,"homing_cost",25);p.破盾时长=Num(v,"break_seconds",1.5f);
            p.弹匣容量=(int)Num(v,"magazine",24);p.每色初始备弹=(int)Num(v,"pistol_reserve",24);p.治疗时间=Num(v,"heal_seconds",3.5f);p.治疗量=Num(v,"heal_amount",75);p.打断伤害=Num(v,"heal_break_damage",20);
            var tac=XYZ(v["tactical_size"],new Vector3(3,3));var store=XYZ(v["storage_size"],new Vector3(4,4));p.战术区=new Vector2Int((int)tac.x,(int)tac.y);p.仓储区=new Vector2Int((int)store.x,(int)store.y);
            EditorUtility.SetDirty(p);return p;
        }
        static Shot Kind(string kind)=>kind=="Rat"?Shot.机械鼠:kind=="Homing"?Shot.空中追踪:kind=="FieldSurge"?Shot.领域:Shot.直线;
        static void ApplyStats(MonsterData m,JToken stats){
            if(!(stats is JObject))return;m.生命=Num(stats,"MaxHealth",120);m.移速=Num(stats,"MoveSpeed",350)*.01f;m.弹速=Num(stats,"ProjectileSpeed",1200)*.01f;m.开火间隔=Num(stats,"FireInterval",2.5f);m.预警=Num(stats,"TelegraphDuration",.6f);m.连发=(int)Num(stats,"BurstCount",1);m.连发间隔=Num(stats,"BurstInterval",.2f);m.换色间隔=Num(stats,"ColorSwapInterval",4);
            string[] types={"Straight","Homing","Rat"};for(int i=0;i<3;i++){var a=stats[types[i]];var o=m.弹种[i];o.权重=Num(a,"Weight",o.权重);o.冷却=Num(a,"Cooldown",o.冷却);o.弹速倍率=Num(a,"SpeedScale",o.弹速倍率);o.预警=Num(a,"Warn",-1);}
        }
        static void BakeData(){
            library.玩家=Balance(settings["/Game/Polarity/DA_PolarityBalance"],"玩家全局数值");var monsters=new List<MonsterData>();
            string[] keys={"Dummy","Standard","Striker","Tanker"};string[] labels={"木桩","标准型","突击型","重装型"};
            foreach(var property in settings.Properties().Where(p=>p.Name.Contains("/Monsters/")||p.Name.Contains("/DA_Drone_"))){
                string key=FileName(property.Name);var v=property.Value;
                var m=Asset(Generated+"/Data/"+key+".asset",()=>ScriptableObject.CreateInstance<MonsterData>());m.name=key;
                int profile=Array.FindIndex(keys,k=>key.EndsWith("_"+k));m.名称=Str(v,"title",profile<0?key:labels[profile]);
                string type=key.Contains("LamentTower")?"LamentTower":key.Contains("LamentStone")?"LamentStone":key.Contains("Pillar")?"PillarOfLament":key.Contains("Queen")?"QueenBee":"PolarityDrone";
                m.外观=prefabs[type];m.种类=type=="LamentTower"?Family.叹息之塔:type=="LamentStone"?Family.叹息之石:type=="PillarOfLament"?Family.叹息之柱:type=="QueenBee"?Family.蜂王:Family.工蜂;
                m.生命=Num(v,"health",120);ApplyStats(m,v["stats"]);
                m.核心挂点=(v["cores"] as JArray??new JArray()).Select(a=>Offset(a["Offset"])).ToArray();
                m.发射器=(v["emitters"] as JArray??new JArray()).Select(a=>new Emitter{名称=Str(a,"Socket"),挂点=Offset(a["Offset"]),弹种=Kind(Str(a,"Kind")),速度=Num(a,"Speed",650)*.01f,转向=Num(a,"Turn",120),间隔=Num(a,"Interval",.3f),数量=(int)Num(a,"Count",1),极性=Str(a,"Color")=="Red"?0:Str(a,"Color")=="Blue"?1:-1}).ToArray();
                m.阶段=(v["phases"] as JArray??new JArray()).Select((a,i)=>new Phase{轮数=(int)Num(a,"Loops",1),阶段名="阶段"+(i+1),阶段生命=Mathf.Max(1,m.生命*(Num(a,"Threshold",1)-(a.Next==null?0:Num(a.Next,"Threshold",0)))),预备=Num(a,"Opening",1.9f),休息=Num(a,"Rest",5),暴露=Num(a,"Exposure",6.5f),预警=Num(a,"Warning",2.5f),序列=((a as JObject)?["Steps"] as JArray??new JArray()).Select(s=>new Step{发射器=Str(s,"Emitter"),并行=s is JObject?(bool?)s["Parallel"]??false:false,延迟=Num(s,"Delay",0),倍速=Num(s,"SpeedScale",1),数量=(int)Num(s,"Count",0)}).ToArray()}).ToArray();
                m.共鸣预警=XYZ(v["warning_seconds"],m.共鸣预警);m.共鸣次数=Vector3Int.RoundToInt(XYZ(v["pulses"],m.共鸣次数));m.共鸣半宽=Num(v,"half_band",105)*.01f;m.共鸣速度=Num(v,"pulse_speed",1250)*.01f;m.共鸣伤害=Num(v,"pulse_damage",42);m.蜂群数量=Vector3Int.RoundToInt(XYZ(v["brood_sizes"],m.蜂群数量));m.蜂王暴露=Num(v,"window",7);
                monsters.Add(m);EditorUtility.SetDirty(m);
            }
            library.怪物=monsters.ToArray();
        }
        static void BakeScene(string file){
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var doc=JObject.Parse(File.ReadAllText(file));string name=Path.GetFileNameWithoutExtension(file);
            var a=new GameObject("关卡规则").AddComponent<Arena>();a.library=library;a.balance=library.玩家;
            a.mode = name.StartsWith("Boss_") || name.StartsWith("Trial_") ? Arena.Mode.首领遭遇 : Arena.Mode.极性战斗;
            var ids=new Dictionary<string,ArenaObject>();var props=new List<(ArenaObject instance,JObject row)>();
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.47f,.54f,.62f);RenderSettings.ambientEquatorColor=new Color(.33f,.35f,.36f);RenderSettings.ambientGroundColor=new Color(.19f,.20f,.21f);
            foreach(JObject row in doc["actors"]){
                string cls=(string)row["type"];var v=row["props"];
                if(cls=="PillarCore"||cls.Contains("BossCoreActor"))continue;
                if(cls.Contains("GymManager")){
                    a.手工波次=(bool?)v["authored_waves"]??false;a.同屏上限=(int?)v["default_density"]??3;a.自动进波=(bool?)v["default_auto_advance"]??true;a.训练场补给=(bool?)v["training_supplies"]??false;a.波次延迟=Num(v,"wave_delay",1.25f);a.工蜂权重=new Vector3(Num(v,"standard_weight",60),Num(v,"striker_weight",25),Num(v,"tanker_weight",15));
                    if(row["balance"] is JObject bal)a.balance=Balance(bal,name+"玩家数值");
                    var list=new List<MonsterData>();foreach(var entry in v["monster_roster"] as JArray??new JArray()){var m=Asset(Generated+"/Data/"+name+"_自定义"+list.Count+".asset",()=>ScriptableObject.CreateInstance<MonsterData>());m.名称=Str(entry,"Name","新怪物");m.外观=prefabs["PolarityDrone"];ApplyStats(m,entry["Stats"]);list.Add(m);EditorUtility.SetDirty(m);}
                    foreach(var w in v["waves"] as JArray??new JArray()){var wave=new Wave{名称=Str(w,"Name","波次")};
                        foreach(var g in (w as JObject)?["Groups"] as JArray??new JArray()){string k=Str(g,"Monster","标准型");var m=list.FirstOrDefault(x=>x.名称==k)??library.Get(k)??library.Get(Path.GetFileName(k));if(!m)throw new Exception(name+" 未解析的怪物 "+k);wave.怪物清单.Add(new Group{怪物=m,数量=(int)Num(g,"Count",1)});}a.波次.Add(wave);}continue;}
                bool prop=cls=="PlayerStart"||cls=="TargetPoint"||cls.Contains("MonsterPoint")||cls.Contains("Platform")||cls.Contains("SupplyTable")||cls.Contains("Medkit")||cls.Contains("RangeTarget")||cls.Contains("JumpPad")||cls.Contains("Pickup")||cls.Contains("NPCSpawner")||cls.Contains("WobbleTarget");
                bool light=cls=="DirectionalLight"||cls=="SpotLight"||cls=="PointLight"||cls=="Light_C";
                if(!prop&&!light&&row["text"]==null&&!row["parts"].Any())continue;
                var go=Visual(row);
                if(prop){var o=AddProp(go,cls,row);ids[(string)row["id"]]=o;props.Add((o,row));}
                if(cls.Contains("LamentStone")||cls.Contains("PillarOfLament")||cls=="QueenBee"||cls=="LamentTower"){
                    string key=Path.GetFileName((string)v["prototype"]??"");var m=go.AddComponent<Monster>();m.data=library.Get(key);if(!m.data)m.data=library.Get(cls=="LamentTower"?"Boss_LamentTower":cls=="QueenBee"?"Boss_QueenBee":cls=="LamentStone"?"Grunt_LamentStone":"Boss_PillarOfLament");}
                if(light){var l=go.AddComponent<Light>();l.type=cls=="DirectionalLight"?LightType.Directional:cls=="SpotLight"?LightType.Spot:LightType.Point;l.intensity=cls=="DirectionalLight"?1.25f:2;l.shadows=cls=="DirectionalLight"?LightShadows.Soft:LightShadows.None;l.range=Num(row["light"],"range",12);if(row["light"]?["color"] is JArray c)l.color=new Color((float)c[0],(float)c[1],(float)c[2]);}
                if(row["text"]!=null){var txt=go.AddComponent<TextMesh>();txt.text=(string)row["text"];txt.characterSize=.12f;txt.fontSize=32;txt.anchor=TextAnchor.MiddleCenter;go.transform.Rotate(0,90,0);}
            }
            foreach(var item in props){if(ids.TryGetValue((string)item.row["lift"]??"",out var lift))item.instance.换层落点=lift;if(ids.TryGetValue((string)item.row["orbit"]??"",out var orbit))item.instance.同层落点=orbit;}
            string folder=Generated+"/Scenes";Directory.CreateDirectory(folder);if(!EditorSceneManager.SaveScene(scene,folder+"/"+name+".unity"))throw new IOException(name);
        }
        public static void Validate(){
            var db=AssetDatabase.LoadAssetAtPath<GameLibrary>(Generated+"/游戏资源.asset");
            var expected = Files(Raw+"/Maps","*.json").Select(p => Path.GetFileNameWithoutExtension(p)).ToArray();
            if (!db || db.关卡 == null || expected.Length == 0 || db.关卡.Length != expected.Length ||
                !new HashSet<string>(db.关卡, StringComparer.Ordinal).SetEquals(expected))
                throw new Exception("内置场景清单与导入地图不一致");
            foreach(string s in db.关卡){
                var scene=EditorSceneManager.OpenScene(Generated+"/Scenes/"+s+".unity");var rule=UnityEngine.Object.FindFirstObjectByType<Arena>();
                if(!rule||!rule.library||!rule.balance||!UnityEngine.Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None).Any(o=>o.类型==Role.出生点))throw new Exception("场景入口不完整 "+s);
                if(s=="Boss_LamentTower_Resonance"){var pads=UnityEngine.Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None).Where(o=>o.类型==Role.弹射浮台).ToArray();if(pads.Length!=12||pads.Any(o=>!o.同层落点||!o.换层落点))throw new Exception("浮台连线丢失");}
                if(scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshFilter>(true)).Any(m=>!m.sharedMesh))throw new Exception("场景网格丢失 "+s);
            }
            EditorSceneManager.OpenScene(Generated+"/Scenes/Gym_FlatGround.unity");Debug.Log("DARKWOODS_EDIT_OK: "+db.关卡.Length+" scenes, "+db.怪物.Length+" monster assets, "+db.声音.Length+" audio clips.");
        }
    }
}
