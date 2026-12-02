using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Newtonsoft.Json.Linq;
namespace DarkWoods.EditorTools
{
    public static partial class PortBuilder
    {
        public static void BakeNavigationAndSignals(){
            var db=AssetDatabase.LoadAssetAtPath<GameLibrary>(Generated+"/游戏资源.asset");
            var data=JObject.Parse(File.ReadAllText(Raw+"/data.json"));
            foreach(var pair in data.Properties()){var rgba=pair.Value["Color"] as JArray;if(rgba==null)continue;
                var mat=AssetDatabase.LoadAssetAtPath<Material>(Generated+"/Materials"+pair.Name+".mat");if(!mat)continue;
                var color=new Color((float)rgba[0],(float)rgba[1],(float)rgba[2]);mat.SetColor("_BaseColor",color.gamma);
                bool signal=pair.Name.EndsWith("/MI_Signal")||pair.Name.EndsWith("/MI_Blue")||pair.Name.EndsWith("/MI_Red");
                if(signal){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color*.53f);}
                EditorUtility.SetDirty(mat);
            }
            var gem=AssetDatabase.LoadAssetAtPath<Material>(Generated+"/Materials/Game/Polarity/Drones/M_DroneGem.mat");if(gem){gem.EnableKeyword("_EMISSION");gem.SetColor("_EmissionColor",new Color(.02f,.45f,.36f));EditorUtility.SetDirty(gem);}
            var dir=Generated+"/Navigation";Directory.CreateDirectory(dir);AssetDatabase.Refresh();
            foreach(var map in db.关卡){
                var scene=EditorSceneManager.OpenScene(Generated+"/Scenes/"+map+".unity");var arena=UnityEngine.Object.FindFirstObjectByType<Arena>();
                var sources=new List<NavMeshBuildSource>();Bounds bounds=default;bool any=false;
                foreach(var c in UnityEngine.Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None)){
                    if(!c.enabled||!c.sharedMesh||c.GetComponentInParent<Monster>()||c.GetComponentInParent<ArenaObject>())continue;
                    sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=c.sharedMesh,transform=c.transform.localToWorldMatrix,area=0});
                    if(!any){bounds=c.bounds;any=true;}else bounds.Encapsulate(c.bounds);}
                if(!any)continue;bounds.Expand(4);var path=dir+"/"+map+".asset";var nav=AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
                if(!nav){var build=NavMesh.GetSettingsByID(0);nav=NavMeshBuilder.BuildNavMeshData(build,sources,bounds,Vector3.zero,Quaternion.identity);if(!nav)continue;AssetDatabase.CreateAsset(nav,path);}
                var comp=arena.GetComponent<ArenaNavigation>();if(!comp)comp=arena.gameObject.AddComponent<ArenaNavigation>();comp.地面导航=nav;EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();Validate();Debug.Log("DARKWOODS_NAVIGATION_OK");
        }
    }
}
