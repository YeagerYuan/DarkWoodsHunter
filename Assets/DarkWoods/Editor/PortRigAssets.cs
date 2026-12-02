using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
namespace DarkWoods.EditorTools
{
    public static partial class PortBuilder
    {
        public static void ConvertRigs(){
            MakeAnimators();var data=JObject.Parse(File.ReadAllText(Raw+"/rigs.json"));
            foreach(var p in data.Properties()){
                var type=(string)p.Value["type"];if(type=="PhysicsAsset")PhysicsPrefab(FileName(p.Name),p.Value);
                else if(type.Contains("BlendSpace"))ConvertBlend(FileName(p.Name),p.Value);
            }
            AssetDatabase.SaveAssets();Debug.Log("DARKWOODS_RIG_IMPORT_OK");
        }
        static void PhysicsPrefab(string name,JToken rows){
            string model=name=="PA_Mannequin"?"SKM_Manny_Simple":"SKM_"+name.Substring(3);
            var src=AssetDatabase.FindAssets(model+" t:Model",new[]{Root+"/Media"}).Select(AssetDatabase.GUIDToAssetPath).First(p=>FileName(p)==model+".fbx");
            string dir=Generated+"/Physics";Directory.CreateDirectory(dir);var avatar=new GameObject(name);
            var art=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(src));art.transform.SetParent(avatar.transform,false);
            var bones=art.GetComponentsInChildren<Transform>(true).GroupBy(b=>b.name).ToDictionary(g=>g.Key,g=>g.First());
            var rigid=new Dictionary<string,Rigidbody>();int shapes=0;
            foreach(var b in rows["bodies"]){
                string id=(string)b["bone"];if(!bones.TryGetValue(id,out var bone)){Debug.LogWarning("缺少物理挂点 "+name+"/"+id);continue;}
                var rb=bone.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rigid[id]=rb;
                foreach(var set in ((JObject)b["geometry"]).Properties()){
                    if(!(set.Value is JArray arr))continue;
                    foreach(var item in arr.OfType<JObject>()){
                        float scale=Mathf.Max(.0001f,Mathf.Abs(bone.lossyScale.x));var shape=new GameObject(set.Name);shape.transform.SetParent(bone,false);shape.transform.localPosition=Offset(item["Center"])/scale;
                        JToken rot=item["Rotation"];shape.transform.localRotation=Quaternion.Euler(-Num(rot,"Pitch",0),Num(rot,"Yaw",0),-Num(rot,"Roll",0));
                        if(set.Name=="SphylElems"){var c=shape.AddComponent<CapsuleCollider>();c.radius=Num(item,"Radius",1)*.01f/scale;c.height=Num(item,"Length",2)*.01f/scale+2*c.radius;}
                        else if(set.Name=="SphereElems")shape.AddComponent<SphereCollider>().radius=Num(item,"Radius",1)*.01f/scale;
                        else if(set.Name=="BoxElems")shape.AddComponent<BoxCollider>().size=Offset(item)/scale;
                        else{UnityEngine.Object.DestroyImmediate(shape);continue;}shapes++;
                    }
                }
            }
            int joints=0;foreach(var j in rows["constraints"]){
                if(!rigid.TryGetValue((string)j["ConstraintBone1"],out var b)||!rigid.TryGetValue((string)j["ConstraintBone2"],out var parent))continue;
                var joint=b.gameObject.AddComponent<ConfigurableJoint>();joint.connectedBody=parent;joint.xMotion=joint.yMotion=joint.zMotion=ConfigurableJointMotion.Locked;
                joint.angularXMotion=joint.angularYMotion=joint.angularZMotion=ConfigurableJointMotion.Limited;
                var cone=j["ProfileInstance"]?["ConeLimit"];var twist=j["ProfileInstance"]?["TwistLimit"];float angle=Num(twist,"TwistLimitDegrees",45);
                joint.lowAngularXLimit=new SoftJointLimit{limit=-angle};joint.highAngularXLimit=new SoftJointLimit{limit=angle};joint.angularYLimit=new SoftJointLimit{limit=Num(cone,"Swing1LimitDegrees",45)};joint.angularZLimit=new SoftJointLimit{limit=Num(cone,"Swing2LimitDegrees",45)};joints++;
            }
            PrefabUtility.SaveAsPrefabAsset(avatar,dir+"/"+name+".prefab");UnityEngine.Object.DestroyImmediate(avatar);Debug.Log("DARKWOODS_PHYSICS "+name+" bodies="+rigid.Count+" shapes="+shapes+" joints="+joints);
        }
        static void ConvertBlend(string name,JToken data){
            string file=Generated+"/Animations/"+name+".asset";var tree=Asset(file,()=>new BlendTree());tree.children=Array.Empty<ChildMotion>();bool aim=name.StartsWith("AO_");
            tree.blendType=aim?BlendTreeType.Simple1D:BlendTreeType.FreeformCartesian2D;tree.blendParameter=aim?"Pitch":"Direction";tree.blendParameterY="Speed";tree.useAutomaticThresholds=false;
            foreach(var s in data["samples"]){string path=Root+"/Media"+(string)s["clip"]+".fbx";var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(a=>!a.name.StartsWith("__preview__"));if(!clip)continue;var v=V(s["value"]);if(aim)tree.AddChild(clip,v.x*100);else tree.AddChild(clip,new Vector2(v.z*100,v.x));}
            EditorUtility.SetDirty(tree);
            if(!aim){var ctl=AssetDatabase.LoadAssetAtPath<AnimatorController>(Generated+"/Animations/ABP_Unarmed.controller");if(!ctl.parameters.Any(p=>p.name=="Direction"))ctl.AddParameter("Direction",AnimatorControllerParameterType.Float);ctl.layers[0].stateMachine.defaultState.motion=tree;EditorUtility.SetDirty(ctl);}
            else{var ctl=AssetDatabase.LoadAssetAtPath<AnimatorController>(Generated+"/Animations/"+(name.Contains("Pistol")?"ABP_TP_Pistol":"ABP_TP_Rifle")+".controller");
                if(!ctl.parameters.Any(p=>p.name=="Pitch"))ctl.AddParameter("Pitch",AnimatorControllerParameterType.Float);
                if(!ctl.layers.Any(l=>l.name=="瞄准偏移")){ctl.AddLayer("瞄准偏移");var layers=ctl.layers;var layer=layers[layers.Length-1];layer.blendingMode=AnimatorLayerBlendingMode.Additive;layer.defaultWeight=1;var state=layer.stateMachine.AddState("瞄准");state.motion=tree;layer.stateMachine.defaultState=state;ctl.layers=layers;EditorUtility.SetDirty(ctl);}}
        }
    }
}
