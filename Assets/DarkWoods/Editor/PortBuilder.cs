using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace DarkWoods.EditorTools
{
    public static partial class PortBuilder
    {
        const string Root="Assets/DarkWoods", Raw=Root+"/Editor/ImportData", Generated=Root+"/Game";
        static readonly Dictionary<string,Mesh> meshes=new Dictionary<string,Mesh>();
        static readonly Dictionary<string,Material> mats=new Dictionary<string,Material>();
        static readonly Dictionary<string,GameObject> prefabs=new Dictionary<string,GameObject>();
        static JObject settings;static GameLibrary library;static Material field;
        static string FileName(string path)=>Path.GetFileName(path);
        static T Asset<T>(string file,Func<T> create) where T:UnityEngine.Object {
            var old=AssetDatabase.LoadAssetAtPath<T>(file);if(old)return old;
            Directory.CreateDirectory(Path.GetDirectoryName(file));var asset=create();AssetDatabase.CreateAsset(asset,file);return asset;
        }
        static Vector3 V(JToken t)=>t==null?Vector3.zero:new Vector3((float)t[0],(float)t[1],(float)t[2]);
        static void TransformRow(Transform t,JToken row){t.position=V(row["p"]);var q=row["q"];t.rotation=new Quaternion((float)q[0],(float)q[1],(float)q[2],(float)q[3]);t.localScale=V(row["s"]);}
        static string[] Files(string dir,string filter)=>Directory.GetFiles(dir,filter,SearchOption.AllDirectories).Select(p=>p.Replace('\\','/')).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
        public static void Bake(){
            if(Directory.Exists(Generated+"/Scenes")&&Files(Generated+"/Scenes","*.unity").Length>0)throw new InvalidOperationException("已有可编辑的场景，导入器不会覆盖它们。");
            settings=JObject.Parse(File.ReadAllText(Raw+"/data.json"));
            Directory.CreateDirectory(Generated);AssetDatabase.Refresh();
            ReadMeshes();library=Asset(Generated+"/游戏资源.asset",()=>ScriptableObject.CreateInstance<GameLibrary>());
            BakeMaterials();
            foreach(string file in Files(Raw+"/Prefabs","*.json")){
                var row=JObject.Parse(File.ReadAllText(file));var go=Visual(row);
                var kind=Path.GetFileNameWithoutExtension(file);go.name=kind;
                if(kind=="LamentPlatform"||kind=="PolarityMedkit"||kind=="PolaritySupplyTable")AddProp(go,kind,row);
                string dir=Generated+"/Prefabs";Directory.CreateDirectory(dir);
                prefabs[kind]=PrefabUtility.SaveAsPrefabAsset(go,dir+"/"+kind+".prefab");UnityEngine.Object.DestroyImmediate(go);
            }
            library.浮台=prefabs["LamentPlatform"];library.回血包=prefabs["PolarityMedkit"];library.补给台=prefabs["PolaritySupplyTable"];
            BakeData();BakeWeapons();library.声音=Files(Root+"/Media","*.wav").Select(p=>new SoundEntry{name=Path.GetFileNameWithoutExtension(p),clip=AssetDatabase.LoadAssetAtPath<AudioClip>(p)}).ToArray();
            var maps=Files(Raw+"/Maps","*.json").OrderByDescending(p=>p.EndsWith("/Gym_FlatGround.json")).ToArray();
            library.关卡=maps.Select(p=>Path.GetFileNameWithoutExtension(p)).ToArray();EditorUtility.SetDirty(library);
            foreach(var map in maps)BakeScene(map);
            InstallBuildScenes();AssetDatabase.SaveAssets();AssetDatabase.Refresh();Validate();
        }
        public static void InstallBuildScenes(){
            var db=AssetDatabase.LoadAssetAtPath<GameLibrary>(Generated+"/游戏资源.asset");if(!db)throw new Exception("游戏资源尚未导入");
            var paths=db.关卡.Select(s=>Generated+"/Scenes/"+s+".unity")
                .Prepend(DarkWoods.Opening.OpeningMenu.Path).Distinct().ToArray();
            EditorBuildSettings.scenes=paths.Select(s=>new EditorBuildSettingsScene(s,true)).Concat(EditorBuildSettings.scenes.Where(s=>!paths.Contains(s.path))).ToArray();
        }
        static void ReadMeshes(){
            foreach(var path in Files(Raw+"/Meshes","*.bytes").Where(p=>!p.EndsWith(".color.bytes"))){
                var key=path.Substring((Raw+"/Meshes").Length);key=key.Substring(0,key.Length-6);
                meshes[key]=Asset(Generated+"/Meshes"+key+".asset",()=>{
                    var mesh=new Mesh{name=FileName(key),indexFormat=IndexFormat.UInt32};var verts=new List<Vector3>();var normals=new List<Vector3>();var uvs=new List<Vector2>();var subs=new List<int[]>();
                    using(var br=new BinaryReader(File.OpenRead(path))){int blocks=br.ReadInt32();for(int s=0;s<blocks;s++){
                        int count=br.ReadInt32(),ni=br.ReadInt32(),start=verts.Count;
                        for(int i=0;i<count;i++){verts.Add(new Vector3(br.ReadSingle(),br.ReadSingle(),br.ReadSingle()));normals.Add(new Vector3(br.ReadSingle(),br.ReadSingle(),br.ReadSingle()));uvs.Add(new Vector2(br.ReadSingle(),br.ReadSingle()));}
                        var tris=new int[ni];for(int i=0;i<ni;i++)tris[i]=start+br.ReadInt32();
                        for(int i=0;i<ni;i+=3){int a=tris[i],b=tris[i+1],c=tris[i+2];if(Vector3.Dot(Vector3.Cross(verts[b]-verts[a],verts[c]-verts[a]),normals[a]+normals[b]+normals[c])<0){tris[i+1]=c;tris[i+2]=b;}}
                        subs.Add(tris);}}
                    mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);mesh.subMeshCount=subs.Count;
                    for(int i=0;i<subs.Count;i++)mesh.SetTriangles(subs[i],i);
                    string paint=path.Substring(0,path.Length-6)+".color.bytes";
                    if(File.Exists(paint)){byte[] raw=File.ReadAllBytes(paint);var color=new Color32[verts.Count];for(int i=0;i<color.Length;i++)color[i]=new Color32(raw[4*i],raw[4*i+1],raw[4*i+2],raw[4*i+3]);mesh.colors32=color;}
                    mesh.RecalculateBounds();return mesh;
                });
            }
        }
        static Material MaterialFor(string key){
            if(key.Contains("M_FieldFinish"))return field;if(mats.TryGetValue(key,out var cached))return cached;
            string storage=string.IsNullOrEmpty(key)?"/Defaults/Surface":key.Split(':')[0];
            if(storage.Length>140)storage="/Defaults/Surface";
            var mat=Asset(Generated+"/Materials"+storage+".mat",()=>new Material(Shader.Find("Universal Render Pipeline/Lit")));
            var row=settings[key];Color color=new Color(.31f,.35f,.38f);
            JArray rgba=(row as JObject)?.Properties().Select(p=>p.Value).OfType<JArray>().FirstOrDefault(a=>a.Count==4);
            if(rgba!=null)color=new Color((float)rgba[0],(float)rgba[1],(float)rgba[2]);
            if(key.Contains("Gem"))color=Color.cyan;
            mat.SetColor("_BaseColor",color);
            if(row is JObject values)foreach(var p in values.Properties()){
                if(p.Value.Type!=JTokenType.String)continue;string file=(string)p.Value;if(!file.StartsWith("/Game/"))continue;
                var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Media"+file+".tga");if(texture&&file.IndexOf("Normal",StringComparison.OrdinalIgnoreCase)<0&&!file.EndsWith("_N")){mat.SetTexture("_BaseMap",texture);break;}
            }
            SourceSurface(mat,key,row as JObject);EditorUtility.SetDirty(mat);return mats[key]=mat;
        }
        static void BakeMaterials(){field=Asset(Generated+"/Materials/模型顶点色.mat",()=>new Material(Shader.Find("DarkWoods/Vertex Finish")));foreach(var p in settings.Properties())if(p.Value["type"]!=null)MaterialFor(p.Name);}
        static GameObject Visual(JObject row){
            var root=new GameObject((string)row["name"]);TransformRow(root.transform,row["t"]);
            foreach(var v in row["parts"]){
                var key=(string)v["mesh"];var obj=new GameObject((string)v["name"]);TransformRow(obj.transform,v["t"]);obj.transform.SetParent(root.transform,true);
                if(meshes.TryGetValue(key,out var mesh)){
                    obj.AddComponent<MeshFilter>().sharedMesh=mesh;var ren=obj.AddComponent<MeshRenderer>();var materials=v["materials"].Values<string>().Select(MaterialFor).ToList();
                    while(materials.Count<mesh.subMeshCount)materials.Add(MaterialFor(""));ren.sharedMaterials=materials.ToArray();
                    if((bool)v["solid"]){var col=obj.AddComponent<MeshCollider>();col.sharedMesh=mesh;}
                }else{
                    var model=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Media"+key+".fbx");if(!model)throw new Exception("缺少模型 "+key);
                    var child=(GameObject)PrefabUtility.InstantiatePrefab(model);child.transform.SetParent(obj.transform,false);
                }
                obj.SetActive((bool)v["visible"]);
            }
            return root;
        }
        static ArenaObject AddProp(GameObject go,string kind,JObject row){
            var role=kind.Contains("PlayerStart")?Role.出生点:kind.Contains("MonsterPoint")||kind.Contains("NPCSpawner")?Role.怪物布设:kind.Contains("Platform")?Role.弹射浮台:kind.Contains("JumpPad")?Role.跳板:kind.Contains("SupplyTable")?Role.弹药桌:kind.Contains("Medkit")?Role.急救包:kind.Contains("Target")&&!kind.Contains("Point")?Role.靶子:kind.Contains("Pickup")?Role.武器拾取:row["tags"].Any(t=>t.ToString().Contains("Dummy"))?Role.木桩出生点:Role.工蜂出生点;
            var o=go.AddComponent<ArenaObject>();o.类型=role;var p=row["props"];
            o.波次=(int?)p["wave_index"]??0;o.生命覆写=(float?)p["override_health"]??0;o.层号=(int?)p["station_tier"]??1;o.飞行时间=(float?)p["travel"]??1.45f;o.原地弹高=((float?)p["free_jump_height"]??320)*.01f;o.补给刷新秒=(float?)p["refill_time"]??18;
            o.无限供应=(bool?)p["infinite"]??true;o.红弹定量=(int?)p["red_stock"]??60;o.蓝弹定量=(int?)p["blue_stock"]??60;
            if(role==Role.怪物布设&&library.怪物!=null)o.怪物=library.Get(Path.GetFileName((string)p["prototype"]??"Grunt_Drone"));
            return o;
        }
        static void BakeWeapons(){
            string[] names={"SM_PolarityPistol_Red","SM_PolarityPistol_Blue","SM_M9","SM_AK","SM_USP"};
            library.手持模型=names.Select((name,index)=>{
                if(index==2){
                    var characterRig=AssetDatabase.LoadAssetAtPath<GameObject>(Generated+"/Prefabs/UTLCharacterFirstPerson.prefab");
                    if(characterRig)return characterRig;
                    var original=AssetDatabase.LoadAssetAtPath<GameObject>(Generated+"/Prefabs/SciFiHandsFirstPerson.prefab");
                    if(original)return original;
                    var characterView=AssetDatabase.LoadAssetAtPath<GameObject>(Generated+"/Prefabs/UTLFirstPerson.prefab");
                    if(characterView)return characterView;
                }
                var go=new GameObject(name);void Model(string id,Vector3 offset){
                    var pair=meshes.First(p=>FileName(p.Key)==id);var o=new GameObject(id);o.transform.SetParent(go.transform,false);o.transform.localPosition=offset;o.AddComponent<MeshFilter>().sharedMesh=pair.Value;o.AddComponent<MeshRenderer>().sharedMaterial=field;}
                Model(name,Vector3.zero);
                if(index==3)Model("SM_AK_Mag",Vector3.zero);
                if(index==4){Model("SM_USP_Mag",Vector3.zero);Model("SM_USP_Slide",Vector3.zero);}
                Model("SM_RightGlove",Vector3.zero);Model(index==2?"SM_KnifeSupport":index==3?"SM_RifleSupport":"SM_PistolSupport",Vector3.zero);
                var prefab=PrefabUtility.SaveAsPrefabAsset(go,Generated+"/Prefabs/"+name+".prefab");UnityEngine.Object.DestroyImmediate(go);return prefab;
            }).ToArray();
        }
    }
}
