using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Newtonsoft.Json.Linq;
namespace DarkWoods.EditorTools
{
    public static partial class PortBuilder
    {
        public static void CompleteImport(){
            settings=JObject.Parse(File.ReadAllText(Raw+"/data.json"));library=AssetDatabase.LoadAssetAtPath<GameLibrary>(Generated+"/游戏资源.asset");
            if(!library)throw new Exception("缺少资源库");MakeAnimators();UpgradeSamples();InstallBuildScenes();EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();Validate();Debug.Log("DARKWOODS_ASSEMBLIES_OK");
        }
        static void MakeAnimators(){
            string dir=Generated+"/Animations";Directory.CreateDirectory(dir);AssetDatabase.Refresh();
            var clips=new Dictionary<string,AnimationClip>();
            foreach(string path in Files(Root+"/Media/Game/Characters","*.fbx")){
                var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__preview__"));if(clip)clips[Path.GetFileNameWithoutExtension(path)]=clip;
            }
            foreach(string name in new[]{"ABP_Unarmed","ABP_FP_Copy","ABP_FP_Pistol","ABP_FP_Weapon","ABP_TP_Pistol","ABP_TP_Rifle"}){
                string file=dir+"/"+name+".controller";var saved=AssetDatabase.LoadAssetAtPath<AnimatorController>(file);if(saved&&saved.layers.Length>0&&saved.layers[0].stateMachine.defaultState)continue;
                bool pistol=name.Contains("Pistol");bool unarmed=name=="ABP_Unarmed"||name=="ABP_FP_Copy";
                var control=saved?saved:AnimatorController.CreateAnimatorControllerAtPath(file);if(control.layers.Length==0)control.AddLayer("Base Layer");control.AddParameter("Speed",AnimatorControllerParameterType.Float);control.AddParameter("Jump",AnimatorControllerParameterType.Trigger);control.AddParameter("Fire",AnimatorControllerParameterType.Trigger);control.AddParameter("Reload",AnimatorControllerParameterType.Trigger);
                var root=control.layers[0].stateMachine;var tree=new BlendTree{name="移动",blendType=BlendTreeType.Simple1D,blendParameter="Speed",useAutomaticThresholds=false};AssetDatabase.AddObjectToAsset(tree,control);
                AnimationClip Pick(params string[] names){foreach(string k in names)if(clips.TryGetValue(k,out var result))return result;return null;}
                string family=pistol?"Pistol":"Rifle";
                var idle=Pick(unarmed?"MM_Idle":"MF_"+family+"_Idle_ADS","MM_Idle");var walk=Pick(unarmed?"MM_Walk_Fwd":"MF_"+family+"_Walk_Fwd","MF_Rifle_Walk_Fwd");var run=Pick(unarmed?"MM_Run_Fwd":"MF_"+family+"_Jog_Fwd","MF_Pistol_Jog_Fwd");
                if(idle)tree.AddChild(idle,0);if(walk)tree.AddChild(walk,3.3f);if(run)tree.AddChild(run,6.5f);
                var locomotion=root.AddState("移动");locomotion.motion=tree;root.defaultState=locomotion;
                foreach(var pair in new[]{("Jump",Pick("MM_"+family+"_Jump_Start","MM_Rifle_Jump_Start")),("Fire",Pick("MM_"+family+"_Fire")),("Reload",Pick("MM_"+family+"_Reload"))}){
                    if(!pair.Item2)continue;var action=root.AddState(pair.Item1);action.motion=pair.Item2;var to=root.AddAnyStateTransition(action);to.hasExitTime=false;to.duration=.06f;to.AddCondition(AnimatorConditionMode.If,0,pair.Item1);var back=action.AddTransition(locomotion);back.hasExitTime=true;back.exitTime=.9f;back.duration=.1f;
                }
                EditorUtility.SetDirty(control);
            }
            AssetDatabase.SaveAssets();Debug.Log("DARKWOODS_ANIMATIONS "+clips.Count+" clips loaded for native animation controllers");
        }
        static void UpgradeSamples(){
            var drone=library.Get("DA_Drone_Standard");var npc=Asset(Generated+"/Data/射击示例敌人.asset",()=>ScriptableObject.CreateInstance<MonsterData>());
            npc.名称="射击示例敌人";npc.种类=Family.射击敌人;npc.生命=100;npc.换色间隔=0;npc.移速=2;npc.弹种[0].权重=1;npc.弹种[1].权重=npc.弹种[2].权重=0;
            string npcPath=Generated+"/Prefabs/示例射击角色.prefab";var npcView=AssetDatabase.LoadAssetAtPath<GameObject>(npcPath);
            if(!npcView){var character=AssetDatabase.FindAssets("SKM_Manny_Simple t:Model",new[]{Root+"/Media"}).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();var go=new GameObject("射击角色");var body=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(character));body.transform.SetParent(go.transform,false);var anim=body.GetComponent<Animator>();if(!anim)anim=body.AddComponent<Animator>();anim.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<AnimatorController>(Generated+"/Animations/ABP_TP_Rifle.controller");anim.applyRootMotion=false;npcView=PrefabUtility.SaveAsPrefabAsset(go,npcPath);UnityEngine.Object.DestroyImmediate(go);}
            npc.外观=npcView;EditorUtility.SetDirty(npc);
            library.示例武器=new[]{"Rifle","Pistol","GrenadeLauncher"}.Select(k=>AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Media/Game/Weapons/"+k+"/Meshes/SM_"+k+".fbx")).ToArray();
            var pistol=library.手持模型[4];string usp=AssetDatabase.GetAssetPath(pistol);var obj=PrefabUtility.LoadPrefabContents(usp);
            if(!obj.transform.Find("SM_USP_Suppressor")){var part=new GameObject("SM_USP_Suppressor");part.transform.SetParent(obj.transform,false);part.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Generated+"/Meshes/Game/ClassicFPS/Meshes/SM_USP_Suppressor.asset");part.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Generated+"/Materials/模型顶点色.mat");PrefabUtility.SaveAsPrefabAsset(obj,usp);}PrefabUtility.UnloadPrefabContents(obj);
            foreach(var m in library.怪物){
                var row=settings.Properties().FirstOrDefault(p=>FileName(p.Name)==m.name)?.Value;
                m.装甲抵抗=Num(row,"resistance",1);m.核心伤害=m.种类==Family.叹息之石?35:m.种类==Family.叹息之塔?65:m.种类==Family.蜂王?35:70;EditorUtility.SetDirty(m);}
            foreach(string s in new[]{"Lvl_Horror","Lvl_Shooter"}){
                var scene=EditorSceneManager.OpenScene(Generated+"/Scenes/"+s+".unity");var source=JObject.Parse(File.ReadAllText(Raw+"/Maps/"+s+".json"));
                foreach(JObject row in source["actors"]){
                    string type=(string)row["type"];if(type!="BP_DoorFrame_C"&&type!="BP_ShooterNPCSpawner_C"&&type!="BP_ShooterPickup_C")continue;
                    var go=scene.GetRootGameObjects().FirstOrDefault(o=>o.name==(string)row["name"]);if(!go)continue;var p=go.GetComponent<SampleProp>();if(!p)p=go.AddComponent<SampleProp>();
                    if(type=="BP_DoorFrame_C"){p.类型=SampleProp.Type.自动门;p.门板=go.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh&&f.sharedMesh.name=="SM_Door").Select(f=>f.transform).ToArray();}
                    else if(type.Contains("Spawner")){p.类型=SampleProp.Type.敌人生成器;p.敌人=npc;var old=go.GetComponent<ArenaObject>();if(old)UnityEngine.Object.DestroyImmediate(old);}
                    else {p.类型=SampleProp.Type.武器架;string mesh=(string)row["parts"][0]["mesh"];p.武器类型=mesh.Contains("Grenade")?2:mesh.Contains("Pistol")?1:0;}
                }
                EditorSceneManager.SaveScene(scene);
            }
        }
    }
}
